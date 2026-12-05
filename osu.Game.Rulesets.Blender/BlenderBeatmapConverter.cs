// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// The combined beatmap shown to the stock player.
    /// </summary>
    /// <remarks>
    /// <see cref="Beatmap{T}.HitObjects"/> contains the union of all layer hit objects so that the stock
    /// score and health processors can compute combined results. The actual gameplay visuals are provided by
    /// the prepared layers.
    /// </remarks>
    public class BlenderBeatmap : Beatmap<HitObject>
    {
        public BlenderConfiguration Configuration { get; set; } = BlenderConfiguration.Empty;

        public IReadOnlyList<BlenderPreparedLayer> PreparedLayers { get; set; } = new List<BlenderPreparedLayer>();
    }

    public class BlenderBeatmapConverter : BeatmapConverter<HitObject>
    {
        /// <summary>
        /// The default layer configuration when no mods were selected.
        /// </summary>
        public BlenderConfiguration Configuration { get; set; }

        private readonly List<Mod> selectedMods = new List<Mod>();

        internal void AddMod(Mod mod) => selectedMods.Add(mod);

        public BlenderBeatmapConverter(IBeatmap beatmap, Ruleset ruleset)
            : base(beatmap, ruleset)
        {
            Configuration = BlenderConfiguration.FromMods(Array.Empty<Mod>(), beatmap);
        }

        public override bool CanConvert() => true;

        protected override Beatmap<HitObject> CreateBeatmap() => new BlenderBeatmap();

        protected override Beatmap<HitObject> ConvertBeatmap(IBeatmap original, CancellationToken cancellationToken)
        {
            var configuration = selectedMods.Count > 0 ? BlenderConfiguration.FromMods(selectedMods, original) : Configuration;
            var prepared = configuration.Prepare(original, cancellationToken);

            var result = new BlenderBeatmap
            {
                HitObjects = prepared.SelectMany(layer => layer.Beatmap.HitObjects)
                                     .OrderBy(hitObject => hitObject.StartTime)
                                     .ToList(),
                PreparedLayers = prepared,
                // Conversion may choose settings such as the seed for Random. Preserve the actual mix
                // without keeping references to the mod instances which will be attached to gameplay.
                Configuration = new BlenderConfiguration(prepared.Select(layer => new BlenderLayer(layer.Ruleset.RulesetInfo,
                    layer.Mods.Select(mod => mod.DeepClone()).ToArray(), layer.PlayfieldOpacity)).ToArray(), configuration.AllowIncompatibleMods),
            };

            CopyCommonProperties(original, result);

            return result;
        }
    }
}
