// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osuTK;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal sealed class OsuVisualDetector : IHighlightMomentDetector
    {
        private const double window_ms = 3000;
        private const double max_gap_ms = 450;
        private const double correction_ms = 120;

        public HighlightMomentType Type { get; }

        public OsuVisualDetector(HighlightMomentType type) => Type = type;

        public bool Supports(HighlightReelSnapshot snapshot) => snapshot.RulesetInfo.ShortName == "osu"
            // Dynamic target geometry is not represented by the static hit object or replay coordinates.
            && !snapshot.Mods.Any(mod => mod is ModAutoplay or OsuModAutopilot or ModTouchDevice or OsuModMagnetised
                or OsuModRepel or OsuModWiggle or OsuModDepth or OsuModTransform or OsuModObjectScaleTween or OsuModBubbles)
            && (Type != HighlightMomentType.SpeedControl || !snapshot.Mods.Any(mod => mod is ModRelax));

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (!Supports(snapshot))
                return Array.Empty<HighlightMomentCandidate>();

            var hits = snapshot.OsuHits;
            if (Type == HighlightMomentType.AimSave)
                return findSaves(snapshot, cancellationToken);

            int minimum = Type == HighlightMomentType.SpeedControl ? 8 : 5;
            var windows = new List<(HighlightMomentCandidate Candidate, double Strength)>();
            var baseline = new List<(double Time, double Strength)>();
            double[] strengths = new double[hits.Count];
            int start = 0;
            double sum = 0;
            double elapsed = 0;
            double[] breaks = snapshot.HitEvents.Where(hit => hit.Result.BreaksCombo()).Select(hit => hit.Time).OrderBy(time => time).ToArray();
            int nextBreak = 0;

            for (int i = 1; i < hits.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                OsuHighlightHit previous = hits[i - 1];
                OsuHighlightHit hit = hits[i];
                double delta = (hit.Time - previous.Time) / Math.Max(hit.Rate, 0.01);
                while (nextBreak < breaks.Length && breaks[nextBreak] <= previous.Time)
                    nextBreak++;
                bool broken = nextBreak < breaks.Length && breaks[nextBreak] <= hit.Time;
                if (!valid(previous) || previous.IsSliderHead || !valid(hit) || broken || delta <= 0 || delta > max_gap_ms)
                {
                    start = i;
                    sum = elapsed = 0;
                    baseline.Add((hit.Time, 0));
                    continue;
                }

                double distance = Vector2.Distance(previous.Centre, hit.Centre) / hit.Radius;
                double moved = Vector2.Distance(previous.Position!.Value, hit.Position!.Value) / hit.Radius;
                double error = Vector2.Distance(hit.Position!.Value, hit.Centre) / hit.Radius;
                double speed = Math.Min(distance, moved) * 1000 / delta;
                double timing = Math.Max(0, 1 - Math.Abs(hit.Offset) / 80);
                double strength = Type switch
                {
                    HighlightMomentType.AimBurst => distance >= 2 && error <= 0.65 ? speed * (1 - error) * timing / 20 : 0,
                    HighlightMomentType.EdgeChain => distance >= 1 && error is >= 0.82 and <= 1.05 ? Math.Min(speed / 15, 2) * error : 0,
                    HighlightMomentType.SpeedControl => delta <= 150 && distance >= 0.65 && moved >= 0.5 && error <= 0.85 ? (100 / delta) * Math.Min(speed / 10, 2) * timing : 0,
                    _ => 0,
                };
                strengths[i] = strength;
                sum += strength;
                elapsed += delta;

                while (elapsed > window_ms && start < i)
                {
                    start++;
                    sum -= strengths[start];
                    elapsed -= (hits[start].Time - hits[start - 1].Time) / Math.Max(hits[start].Rate, 0.01);
                }

                int count = i - start;
                double average = sum / count;
                baseline.Add((hit.Time, average));
                if (count < minimum - 1 || elapsed < 500)
                    continue;
                int strongCount = 0;
                int strongRun = 0;
                int longestStrongRun = 0;
                for (int j = start + 1; j <= i; j++)
                {
                    if (strengths[j] >= 0.45)
                    {
                        strongCount++;
                        longestStrongRun = Math.Max(longestStrongRun, ++strongRun);
                    }
                    else
                        strongRun = 0;
                }
                if (average < 0.65 || strongCount < Math.Max(minimum - 1, count * 0.7)
                    || (Type == HighlightMomentType.EdgeChain && longestStrongRun < minimum - 1))
                    continue;

                double peak = hits[Array.IndexOf(strengths, strengths.Skip(start + 1).Take(count).Max(), start + 1, count)].Time;
                string caption = Type switch
                {
                    HighlightMomentType.AimBurst => "Fast, accurate jumps",
                    HighlightMomentType.EdgeChain => "Near-edge hit streak",
                    HighlightMomentType.SpeedControl => "Rapid taps with controlled aim",
                    _ => Type.GetTitle(),
                };
                windows.Add((new HighlightMomentCandidate(Type, hits[start].Time, hit.Time, peak, 0, caption), average));
            }

            double[] orderedStrengths = baseline.Select(value => value.Strength).OrderBy(value => value).ToArray();
            double median = orderedStrengths.Length == 0 ? 0 : orderedStrengths[orderedStrengths.Length / 2];
            var peaks = new List<HighlightMomentCandidate>();
            int previousCount = 0;
            double previousSum = 0;
            foreach (var window in windows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                while (previousCount < baseline.Count && baseline[previousCount].Time < window.Candidate.StartTime)
                    previousSum += baseline[previousCount++].Strength;

                // Compare with the map as a whole, and with gameplay before this particular sequence.
                double reference = previousCount >= 3 ? Math.Min(median, previousSum / previousCount) : median;
                if (window.Strength < Math.Max(0.65, reference * 1.2))
                    continue;
                double quality = 0.65 * window.Strength + 0.35 * (window.Strength - reference);
                peaks.Add(window.Candidate with { Rank = quality / (1 + quality) });
            }
            return selectPeaks(peaks);
        }

        private IReadOnlyList<HighlightMomentCandidate> findSaves(HighlightReelSnapshot snapshot, CancellationToken token)
        {
            var candidates = new List<HighlightMomentCandidate>();
            var frames = snapshot.OsuCursor;
            int frameStart = 0;
            for (int i = 1; i < snapshot.OsuHits.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var hit = snapshot.OsuHits[i];
                var previous = snapshot.OsuHits[i - 1];
                if (!valid(hit) || !valid(previous) || previous.IsSliderHead || Vector2.Distance(previous.Centre, hit.Centre) < hit.Radius * 2)
                    continue;

                double rate = Math.Max(hit.Rate, 0.01);
                if ((hit.Time - previous.Time) / rate is <= 0 or > max_gap_ms)
                    continue;
                double start = Math.Max(previous.Time, hit.Time - correction_ms * rate);
                while (frameStart < frames.Count && frames[frameStart].Time < start)
                    frameStart++;

                // Require observed movement outside the target followed by a sharp correction towards it.
                Vector2 direction = Vector2.Normalize(hit.Centre - previous.Centre);
                for (int j = frameStart + 1; j + 1 < frames.Count && frames[j + 1].Time <= hit.Time; j++)
                {
                    var before = frames[j - 1];
                    var overshoot = frames[j];
                    var after = frames[j + 1];
                    Vector2 incoming = overshoot.Position - before.Position;
                    Vector2 outgoing = after.Position - overshoot.Position;
                    double beyond = Vector2.Dot(overshoot.Position - hit.Centre, direction) / hit.Radius;
                    double distance = Vector2.Distance(overshoot.Position, hit.Centre) / hit.Radius;
                    bool reversal = beyond >= 1.15 && Vector2.Dot(incoming, direction) >= hit.Radius
                                    && Vector2.Dot(outgoing, direction) <= -hit.Radius * 0.35;
                    bool lateralCorrection = distance >= 1.5 && incoming.Length >= hit.Radius && outgoing.Length >= hit.Radius * 0.35
                                             && Vector2.Dot(incoming, outgoing) <= 0.25 * incoming.Length * outgoing.Length;
                    if ((!reversal && !lateralCorrection)
                        || (overshoot.Time - before.Time) / rate > 80 || (after.Time - overshoot.Time) / rate > 80
                        || (hit.Time - overshoot.Time) / rate > 80
                        || Vector2.Distance(after.Position, hit.Centre) >= Vector2.Distance(overshoot.Position, hit.Centre))
                        continue;

                    candidates.Add(new HighlightMomentCandidate(Type, before.Time, hit.Time, hit.Time,
                        0.55 + 0.45 * distance / (distance + 3), "Last-second aim correction"));
                    break;
                }
            }

            return selectPeaks(candidates);
        }

        private static bool valid(OsuHighlightHit hit) => hit.Result.IsHit() && hit.Position.HasValue && hit.Radius > 0
            && double.IsFinite(hit.Rate) && Vector2.Distance(hit.Position.Value, hit.Centre) <= hit.Radius * 1.05;

        private static IReadOnlyList<HighlightMomentCandidate> selectPeaks(IEnumerable<HighlightMomentCandidate> candidates)
        {
            var selected = new List<HighlightMomentCandidate>();
            foreach (var candidate in candidates.OrderByDescending(c => c.Rank).ThenBy(c => c.PeakTime))
            {
                if (selected.All(existing => candidate.StartTime > existing.EndTime + 1000 || candidate.EndTime < existing.StartTime - 1000))
                    selected.Add(candidate);
            }
            return selected.OrderBy(c => c.PeakTime).ToArray();
        }
    }
}
