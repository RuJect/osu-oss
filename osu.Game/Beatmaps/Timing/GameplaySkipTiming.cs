// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;

namespace osu.Game.Beatmaps.Timing
{
    /// <summary>
    /// Shared timing rules for skipping skippable gameplay periods (currently mid-map breaks).
    /// </summary>
    public static class GameplaySkipTiming
    {
        /// <summary>
        /// The amount of time before the end of a break which should remain playable, so the player has a lead-in before gameplay resumes.
        /// </summary>
        public const double MINIMUM_LEAD_IN = 1000;

        /// <summary>
        /// The margin left between resuming gameplay and the next object becoming visible.
        /// </summary>
        public const double RESUME_MARGIN = 250;

        /// <summary>
        /// The minimum duration for which a break is worth skipping.
        /// </summary>
        public const double MINIMUM_SKIP_DURATION = 2 * MINIMUM_LEAD_IN;

        /// <summary>
        /// Breaks longer than this are ignored, matching the maximum accepted by beatmap processors.
        /// </summary>
        public const double MAXIMUM_BREAK_DURATION = 10 * 60 * 1000;

        /// <summary>
        /// Returns the breaks of <paramref name="beatmap"/> which have an effect and are safe to consider for skipping.
        /// </summary>
        public static BreakPeriod[] GetBreaks(IBeatmap beatmap)
        {
            return beatmap.Breaks
                          .Where(b => b.HasEffect)
                          .Distinct()
                          .OrderBy(b => b.StartTime)
                          .ToArray();
        }

        /// <summary>
        /// Returns the time gameplay should resume from if the given break is skipped.
        /// </summary>
        /// <remarks>
        /// The target leaves <see cref="MINIMUM_LEAD_IN"/> of the break playable, and is clamped so that the next object
        /// has not yet entered its preempt window when gameplay resumes. Breaks which cannot be skipped safely return
        /// their own start time.
        /// </remarks>
        public static double GetBreakTarget(IBeatmap beatmap, BreakPeriod period)
        {
            if (!double.IsFinite(period.StartTime)
                || !double.IsFinite(period.EndTime)
                || period.StartTime < 0
                || period.Duration < MINIMUM_SKIP_DURATION
                || period.Duration > MAXIMUM_BREAK_DURATION)
                return period.StartTime;

            double target = period.EndTime - MINIMUM_LEAD_IN;

            foreach (HitObject hitObject in beatmap.HitObjects)
            {
                // An authored break must not allow skipping the tail of an object which is still active.
                if (hitObject.StartTime < period.StartTime && hitObject.GetEndTime() > period.StartTime)
                    return period.StartTime;

                if (hitObject.StartTime < period.StartTime)
                    continue;

                double preempt = hitObject is IHasTimePreempt timed ? timed.TimePreempt : 2000;
                target = Math.Min(target, hitObject.StartTime - Math.Max(0, preempt) - RESUME_MARGIN);
            }

            return target;
        }
    }
}
