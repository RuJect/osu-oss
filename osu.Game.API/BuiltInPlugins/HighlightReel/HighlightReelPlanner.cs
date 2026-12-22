// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal sealed record HighlightClip(
        HighlightMomentType Type,
        double StartTime,
        double EndTime,
        double PeakTime,
        double Rank,
        string Caption)
    {
        public double Duration => EndTime - StartTime;
        public string Title => Type.GetTitle();
    }

    internal static class HighlightClipPlanner
    {
        private const double OVERLAP_GAP_MS = 250;
        private const double MINIMUM_REPEAT_RANK = 0.75;
        private const double REPEAT_RELATIVE_RANK = 0.9;

        public static List<HighlightClip> BuildClips(
            HighlightReelSnapshot snapshot,
            IEnumerable<HighlightMomentCandidate> candidates,
            int maxClips,
            double minDurationSeconds,
            double maxDurationSeconds,
            double paddingMs)
        {
            var result = new List<HighlightClip>();

            if (maxClips <= 0 || !double.IsFinite(snapshot.BeatmapLength) || snapshot.BeatmapLength <= 0)
                return result;

            double beatmapLength = snapshot.BeatmapLength;
            double minDuration = Math.Clamp(minDurationSeconds, HighlightReelConstants.MIN_CLIP_SECONDS, HighlightReelConstants.MAX_CLIP_SECONDS) * 1000;
            double maxDuration = Math.Clamp(maxDurationSeconds, minDuration / 1000, HighlightReelConstants.MAX_CLIP_SECONDS) * 1000;

            double effectiveMin = Math.Min(minDuration, beatmapLength);
            double effectiveMax = Math.Min(maxDuration, beatmapLength);
            double padding = Math.Max(0, paddingMs);

            var normalized = new List<HighlightClip>();

            foreach (HighlightMomentCandidate candidate in candidates)
            {
                if (!double.IsFinite(candidate.StartTime) || !double.IsFinite(candidate.EndTime) || !double.IsFinite(candidate.PeakTime)
                    || !double.IsFinite(candidate.Rank) || candidate.EndTime < candidate.StartTime || candidate.EndTime < 0 || candidate.StartTime > beatmapLength)
                    continue;

                double start = candidate.StartTime - padding;
                double end = candidate.EndTime + padding;
                double peak = Math.Clamp(candidate.PeakTime, 0, beatmapLength);

                (start, end) = normalizeWindow(start, end, peak, effectiveMin, effectiveMax, beatmapLength);

                double clippedPeak = Math.Clamp(candidate.PeakTime, start, end);
                double rank = Math.Clamp(candidate.Rank, 0, 1);

                normalized.Add(new HighlightClip(
                    candidate.Type,
                    start,
                    end,
                    clippedPeak,
                    rank,
                    candidate.Caption));
            }

            var ordered = normalized.OrderByDescending(c => snapshot.RulesetInfo.ShortName == "osu" && c.Type is HighlightMomentType.AimBurst or HighlightMomentType.EdgeChain or HighlightMomentType.SpeedControl or HighlightMomentType.AimSave)
                                    .ThenByDescending(c => c.Rank).ThenBy(c => c.StartTime).ToArray();
            var selected = new List<HighlightClip>();
            var represented = new HashSet<HighlightMomentType>();

            // Give each category one opportunity before allowing exceptional repeats.
            foreach (HighlightClip clip in ordered)
            {
                if (selected.Count >= maxClips)
                    break;
                if (represented.Contains(clip.Type) || overlapsSelected(clip))
                    continue;

                selected.Add(clip);
                represented.Add(clip.Type);
            }

            // The configured clip count is an upper bound. Repeats must stand on their own merits.
            var bestRanks = ordered.GroupBy(clip => clip.Type).ToDictionary(group => group.Key, group => group.Max(clip => clip.Rank));
            foreach (HighlightClip clip in ordered)
            {
                if (selected.Count >= maxClips)
                    break;
                if (clip.Rank < Math.Max(MINIMUM_REPEAT_RANK, bestRanks[clip.Type] * REPEAT_RELATIVE_RANK)
                    || selected.Count(existing => existing.Type == clip.Type) >= 2 || overlapsSelected(clip))
                    continue;

                selected.Add(clip);
            }

            bool overlapsSelected(HighlightClip clip) => selected.Any(existing =>
                clip.StartTime < existing.EndTime + OVERLAP_GAP_MS &&
                clip.EndTime + OVERLAP_GAP_MS > existing.StartTime);

            selected.Sort((a, b) => a.StartTime.CompareTo(b.StartTime));
            result.AddRange(selected);
            return result;
        }

        private static (double Start, double End) normalizeWindow(double start, double end, double peak, double minDuration, double maxDuration, double limit)
        {
            double duration = end - start;

            if (duration < minDuration)
            {
                double center = Math.Clamp(peak, 0, limit);
                duration = minDuration;
                start = center - duration / 2;
                end = center + duration / 2;
            }
            else if (duration > maxDuration)
            {
                double center = Math.Clamp(peak, start, end);
                duration = maxDuration;
                start = center - duration / 2;
                end = center + duration / 2;
            }

            if (start < 0)
            {
                end -= start;
                start = 0;
            }

            if (end > limit)
            {
                start -= end - limit;
                end = limit;
            }

            if (start < 0)
                start = 0;

            return (start, end);
        }
    }
}
