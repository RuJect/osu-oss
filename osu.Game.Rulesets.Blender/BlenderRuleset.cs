// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps;
using osu.Game.Overlays.Mods;
using osu.Game.Replays;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Skinning;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Blender
{
    public class BlenderRuleset : Ruleset, IProvideModSelectOverlay
    {
        public const string SHORT_NAME = "blender";

        public override string Description => "osu!blender";
        public override string ShortName => SHORT_NAME;
        public override string PlayingVerb => "Blending rulesets";

        public override Drawable CreateIcon() => new SpriteIcon { Icon = FontAwesome.Solid.Blender };

        public override IBeatmapConverter CreateBeatmapConverter(IBeatmap beatmap) => new BlenderBeatmapConverter(beatmap, this);

        public override DrawableRuleset CreateDrawableRulesetWith(IBeatmap beatmap, IReadOnlyList<Mod>? mods = null)
        {
            if (beatmap is not BlenderBeatmap blenderBeatmap)
                throw new BeatmapInvalidForRulesetException($"{nameof(BlenderRuleset)} requires a {nameof(BlenderBeatmap)}.");

            return new BlenderDrawableRuleset(this, blenderBeatmap, mods);
        }

        public override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new BlenderDifficultyCalculator(this, beatmap);

        public override IEnumerable<Mod> GetModsFor(ModType type) =>
            BlenderModProvider.CreateCatalog(type);

        public override Mod[] CreateGameplayMods(IReadOnlyList<Mod> mods) => BlenderModProvider.BindToLayers(mods);

        public override Mod[] ResolveConfiguredMods(IEnumerable<IConfiguredMod> mods) =>
            BlenderModProvider.BindToLayers(base.ResolveConfiguredMods(mods));

        public override Mod[] ResolveLocalConfiguredMods(IEnumerable<IConfiguredMod> mods) =>
            BlenderModProvider.BindToLayers(base.ResolveLocalConfiguredMods(mods));

        public override RulesetReplayFormat ReplayFormat { get; } = new BlenderReplayFormat();

        public override ScoreMultiplierCalculator CreateScoreMultiplierCalculator(ScoreMultiplierContext context) => new BlenderScoreMultiplierCalculator(context);

        public override ISkin? CreateSkinTransformer(ISkin skin, IBeatmap beatmap) =>
            skin is LegacySkin ? new BlenderLegacySkinTransformer(skin) : null;

        public ModSelectOverlay CreateModSelectOverlay(IRulesetStore rulesets) => new BlenderModOverlay(rulesets)
        {
            ShowPresets = true,
        };
    }
}
