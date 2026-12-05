// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Rulesets.Scoring;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Score multiplier calculator for a Blender mix.
    /// </summary>
    /// <remarks>
    /// Blender is a local-only composite ruleset, so the stock multiplier is sufficient for now.
    /// </remarks>
    public class BlenderScoreMultiplierCalculator : ScoreMultiplierCalculator
    {
        public BlenderScoreMultiplierCalculator(ScoreMultiplierContext context)
            : base(context)
        {
        }
    }
}
