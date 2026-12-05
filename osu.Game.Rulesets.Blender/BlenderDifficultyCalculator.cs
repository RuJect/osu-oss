// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Difficulty calculator for a Blender mix, derived from the individual layer difficulties.
    /// </summary>
    public class BlenderDifficultyCalculator : DifficultyCalculator
    {
        public BlenderDifficultyCalculator(BlenderRuleset ruleset, IWorkingBeatmap beatmap)
            : base(ruleset.RulesetInfo, beatmap)
        {
        }

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            double starRating = 0;
            int maxCombo = 0;

            if (beatmap is BlenderBeatmap { PreparedLayers.Count: > 0 } blenderBeatmap)
            {
                double totalStarRating = 0;

                foreach (var layer in blenderBeatmap.PreparedLayers)
                {
                    var attributes = layer.Ruleset.CreateDifficultyCalculator(WorkingBeatmap).Calculate(layer.Mods);
                    totalStarRating += attributes.StarRating;
                    maxCombo += attributes.MaxCombo;
                }

                starRating = totalStarRating / blenderBeatmap.PreparedLayers.Count;
            }

            return new DifficultyAttributes(mods, starRating)
            {
                MaxCombo = maxCombo,
            };
        }

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods) =>
            Array.Empty<DifficultyHitObject>();

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => Array.Empty<Skill>();
    }
}
