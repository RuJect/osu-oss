// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using osu.Framework.Audio;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender.Mods
{
    /// <summary>
    /// Carries the <see cref="BlenderConfiguration"/> into gameplay.
    /// </summary>
    /// <remarks>
    /// The mod select overlay presents per-ruleset slots and mod groups as subclasses of this mod so that the
    /// selected mods still belong to the Blender ruleset. Every selected instance shares the same configuration.
    /// </remarks>
    public class BlenderMixMod : Mod, IApplicableToBeatmapConverter, IApplicableToRate, IApplicableToAudio
    {
        public override string Name => "Blender";
        public override string Acronym => "BL";
        public override LocalisableString Description => "Play several rulesets at the same time.";
        public override ModType Type => ModType.Conversion;
        public override bool HasImplementation => true;

        /// <summary>
        /// The selected layers. All selected instances share the same configuration.
        /// </summary>
        public virtual BlenderConfiguration Configuration { get; set; } = BlenderConfiguration.Empty;

        public void ApplyToBeatmapConverter(IBeatmapConverter beatmapConverter)
        {
            if (beatmapConverter is BlenderBeatmapConverter blenderConverter)
                blenderConverter.Configuration = Configuration;
        }

        public double ApplyToRate(double time, double rate = 1) => rate * Configuration.Rate;

        private static readonly ConditionalWeakTable<IAdjustableAudioComponent, object> applied_tracks = new ConditionalWeakTable<IAdjustableAudioComponent, object>();
        private static readonly ConditionalWeakTable<IAdjustableAudioComponent, object> applied_samples = new ConditionalWeakTable<IAdjustableAudioComponent, object>();

        public void ApplyToTrack(IAdjustableAudioComponent track)
        {
            // Every selected pseudo-mod shares this implementation, so only apply the layer rate mods once per track.
            if (applied_tracks.TryGetValue(track, out _))
                return;

            applied_tracks.Add(track, new object());

            // All layers run at the same validated rate, so applying one layer's rate mods is sufficient.
            foreach (var mod in representativeLayerMods.OfType<IApplicableToTrack>())
                mod.ApplyToTrack(track);
        }

        public void ApplyToSample(IAdjustableAudioComponent sample)
        {
            if (applied_samples.TryGetValue(sample, out _))
                return;

            applied_samples.Add(sample, new object());

            foreach (var mod in representativeLayerMods.OfType<IApplicableToSample>())
                mod.ApplyToSample(sample);
        }

        private IReadOnlyList<Mod> representativeLayerMods => Configuration.Layers.Count > 0 ? Configuration.Layers[0].Mods : Array.Empty<Mod>();

        public override Mod DeepClone()
        {
            var clone = (BlenderMixMod)base.DeepClone();
            clone.Configuration = Configuration;
            return clone;
        }
    }
}
