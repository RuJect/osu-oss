// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Beatmaps;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>
    /// Applies changes to a converted beatmap before combo processing, defaults and nested hit objects,
    /// with access to the complete conversion mod set and cancellation token.
    /// </summary>
    public interface IApplicableAfterBeatmapConversionWithContext : IApplicableMod
    {
        void ApplyToBeatmap(IBeatmap beatmap, BeatmapConversionContext context);
    }
}
