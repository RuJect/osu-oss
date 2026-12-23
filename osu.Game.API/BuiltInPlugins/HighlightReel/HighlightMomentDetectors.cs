// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal enum HighlightMomentType
    {
        PPSurge,
        CpsPeak,
        AimBurst,
        EdgeChain,
        SpeedControl,
        AimSave,
        PerfectChain,
        ClutchRecovery,
    }

    internal static class HighlightMomentTypeExtensions
    {
        public static string GetTitle(this HighlightMomentType type) => type switch
        {
            HighlightMomentType.PPSurge => "PP Surge",
            HighlightMomentType.CpsPeak => "CPS Peak",
            HighlightMomentType.AimBurst => "Aim Burst",
            HighlightMomentType.EdgeChain => "Edge Chain",
            HighlightMomentType.SpeedControl => "Speed Control",
            HighlightMomentType.AimSave => "Aim Save",
            HighlightMomentType.PerfectChain => "Perfect Chain",
            HighlightMomentType.ClutchRecovery => "Clutch Recovery",
            _ => "Highlight",
        };
    }

    internal sealed record HighlightMomentCandidate(
        HighlightMomentType Type,
        double StartTime,
        double EndTime,
        double PeakTime,
        double Rank,
        string Caption);

    internal interface IHighlightMomentDetector
    {
        HighlightMomentType Type { get; }
        bool Supports(HighlightReelSnapshot snapshot);
        IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default);
    }

    internal static class HighlightMomentDetectors
    {
        public static IReadOnlyList<IHighlightMomentDetector> All { get; } = new IHighlightMomentDetector[]
        {
            new PpSurgeDetector(),
            new CpsPeakDetector(),
            new OsuVisualDetector(HighlightMomentType.AimBurst),
            new OsuVisualDetector(HighlightMomentType.EdgeChain),
            new OsuVisualDetector(HighlightMomentType.SpeedControl),
            new OsuVisualDetector(HighlightMomentType.AimSave),
            new PerfectChainDetector(),
            new ClutchRecoveryDetector(),
        };
    }

    internal sealed class PpSurgeDetector : IHighlightMomentDetector
    {
        private const double sample_interval_ms = 1000;
        private const double surge_window_ms = 5000;

        public HighlightMomentType Type => HighlightMomentType.PPSurge;

        public bool Supports(HighlightReelSnapshot snapshot) => snapshot.Ruleset.CreatePerformanceCalculator() != null;

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (snapshot.HitEvents.Count == 0)
                return Array.Empty<HighlightMomentCandidate>();

            PerformanceCalculator? performanceCalculator = snapshot.Ruleset.CreatePerformanceCalculator();

            if (performanceCalculator == null)
                return Array.Empty<HighlightMomentCandidate>();

            List<TimedDifficultyAttributes> difficultyAttributes = snapshot.Ruleset.CreateDifficultyCalculator(snapshot.WorkingBeatmap).CalculateTimed(snapshot.Mods, cancellationToken);
            if (difficultyAttributes.Count == 0)
                return Array.Empty<HighlightMomentCandidate>();

            using ScoreProcessor scoreProcessor = snapshot.Ruleset.CreateScoreProcessor();

            ScoreInfo partialScore = snapshot.Score.ScoreInfo.DeepClone();
            partialScore.Mods = snapshot.Mods.ToArray();
            var statistics = new Dictionary<HitResult, int>();
            partialScore.Statistics = statistics;
            partialScore.MaximumStatistics = new Dictionary<HitResult, int>();
            partialScore.LegacyTotalScore = 0;

            var samples = new List<(double Time, double Pp)>();
            int combo = 0;
            int maxCombo = 0;
            double baseScore = 0;
            double maximumBaseScore = 0;

            for (int i = 0; i < snapshot.HitEvents.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                HitEventSample hitEvent = snapshot.HitEvents[i];
                HitResult result = hitEvent.Result;

                statistics[result] = statistics.GetValueOrDefault(result) + 1;

                if (result.AffectsCombo())
                {
                    if (result.IsHit())
                        combo++;
                    else
                        combo = 0;

                    maxCombo = Math.Max(maxCombo, combo);
                }

                HitResult maximumResult = hitEvent.MaximumResult;
                partialScore.MaximumStatistics[maximumResult] = partialScore.MaximumStatistics.GetValueOrDefault(maximumResult) + 1;
                if (maximumResult.AffectsAccuracy())
                    maximumBaseScore += scoreProcessor.GetBaseScoreForResult(maximumResult);
                if (result.AffectsAccuracy())
                    baseScore += scoreProcessor.GetBaseScoreForResult(result);

                if (samples.Count > 0 && hitEvent.Time - samples[^1].Time < sample_interval_ms && i != snapshot.HitEvents.Count - 1)
                    continue;

                double accuracy = maximumBaseScore > 0 ? Math.Clamp(baseScore / maximumBaseScore, 0, 1) : 1;

                partialScore.MaxCombo = maxCombo;
                partialScore.Combo = combo;
                partialScore.Accuracy = accuracy;
                // The stock PP calculators use judgement counts, accuracy, and combo.
                // A replay without frame headers does not contain its intermediate total scores.
                partialScore.TotalScore = 0;
                partialScore.TotalScoreWithoutMods = 0;

                int index = difficultyAttributes.BinarySearch(new TimedDifficultyAttributes(hitEvent.Time - hitEvent.TimeOffset, null!));
                if (index < 0)
                    index = ~index - 1;
                DifficultyAttributes attributes = difficultyAttributes[Math.Clamp(index, 0, difficultyAttributes.Count - 1)].Attributes;

                double pp = performanceCalculator.Calculate(partialScore, attributes).Total;
                if (double.IsFinite(pp))
                    samples.Add((hitEvent.Time, pp));
            }

            if (samples.Count == 0)
                return Array.Empty<HighlightMomentCandidate>();

            double finalPp = Math.Max(0, samples[^1].Pp);
            double bestGain = 0;
            int bestStartIndex = 0;
            int bestEndIndex = 0;

            for (int i = 0; i < samples.Count - 1; i++)
            {
                for (int j = i + 1; j < samples.Count; j++)
                {
                    double window = samples[j].Time - samples[i].Time;

                    if (window > surge_window_ms)
                        break;

                    double gain = samples[j].Pp - samples[i].Pp;

                    if (gain > bestGain)
                    {
                        bestGain = gain;
                        bestStartIndex = i;
                        bestEndIndex = j;
                    }
                }
            }

            double minimumGain = Math.Max(0.5, finalPp * 0.02);

            if (bestGain < minimumGain)
                return Array.Empty<HighlightMomentCandidate>();

            double startTime = samples[bestStartIndex].Time;
            double endTime = samples[bestEndIndex].Time;
            double rank = Math.Clamp(bestGain / Math.Max(1, finalPp * 0.15), 0, 1);

            return new[]
            {
                new HighlightMomentCandidate(
                    HighlightMomentType.PPSurge,
                    startTime,
                    endTime,
                    endTime,
                    rank,
                    $"+{bestGain:0.0} PP surge")
            };
        }
    }

    internal sealed class CpsPeakDetector : IHighlightMomentDetector
    {
        private const double window_ms = 1000;
        private const int minimum_peak = 4;

        public HighlightMomentType Type => HighlightMomentType.CpsPeak;

        public bool Supports(HighlightReelSnapshot snapshot)
            => (snapshot.RulesetInfo.ShortName is "osu" or "taiko" or "mania")
               && !snapshot.Mods.Any(mod => mod is ModAutoplay or IHasNoTimedInputs);

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Supports(snapshot))
                return Array.Empty<HighlightMomentCandidate>();

            IReadOnlyList<double> presses = snapshot.RulesetInfo.ShortName == "osu"
                ? successfulPresses(snapshot, cancellationToken)
                : snapshot.PressTimes;

            if (presses.Count < minimum_peak)
                return Array.Empty<HighlightMomentCandidate>();

            int bestCount = 0;
            int bestStart = 0;
            int bestEnd = 0;

            int j = 0;
            for (int i = 0; i < presses.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                j = Math.Max(i, j);

                while (j + 1 < presses.Count && presses[j + 1] - presses[i] <= window_ms)
                    j++;

                int count = j - i + 1;

                if (count > bestCount)
                {
                    bestCount = count;
                    bestStart = i;
                    bestEnd = j;
                }
            }

            if (bestCount < minimum_peak)
                return Array.Empty<HighlightMomentCandidate>();

            double startTime = presses[bestStart];
            double endTime = presses[bestEnd];
            double rank = Math.Clamp(bestCount / 12.0, 0, 1);

            return new[]
            {
                new HighlightMomentCandidate(
                    HighlightMomentType.CpsPeak,
                    startTime,
                    endTime,
                    (startTime + endTime) / 2,
                    rank,
                    $"{bestCount} CPS peak")
            };
        }

        private static IReadOnlyList<double> successfulPresses(HighlightReelSnapshot snapshot, CancellationToken cancellationToken)
        {
            var result = new List<double>();
            int pressIndex = 0;
            foreach (OsuHighlightHit hit in snapshot.OsuHits)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!hit.Result.IsHit() || !hit.Position.HasValue)
                    continue;
                double tolerance = 20 * Math.Max(hit.Rate, 0.01);
                while (pressIndex < snapshot.PressTimes.Count && snapshot.PressTimes[pressIndex] < hit.Time - tolerance)
                    pressIndex++;
                if (pressIndex < snapshot.PressTimes.Count && snapshot.PressTimes[pressIndex] <= hit.Time + tolerance)
                    result.Add(snapshot.PressTimes[pressIndex++]);
            }
            return result;
        }
    }

    internal sealed class PerfectChainDetector : IHighlightMomentDetector
    {
        private const int minimum_chain = 5;

        public HighlightMomentType Type => HighlightMomentType.PerfectChain;

        public bool Supports(HighlightReelSnapshot snapshot) => true;

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            const double window_ms = 3000;
            const double max_gap_ms = 650;
            var run = new Queue<HitEventSample>();
            HighlightMomentCandidate? best = null;
            double previousTime = double.NegativeInfinity;

            foreach (HitEventSample hit in snapshot.HitEvents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!hit.Result.IsBasic())
                {
                    if (hit.Result.BreaksCombo())
                        run.Clear();
                    continue;
                }

                double rate = Math.Max(hit.GameplayRate ?? 1, 0.01);
                if ((hit.Time - previousTime) / rate > max_gap_ms || hit.Result < HitResult.Great || !hit.Result.IsHit())
                    run.Clear();
                previousTime = hit.Time;
                if (hit.Result < HitResult.Great || !hit.Result.IsHit())
                    continue;

                run.Enqueue(hit);
                while ((hit.Time - run.Peek().Time) / rate > window_ms)
                    run.Dequeue();
                if (run.Count < minimum_chain)
                    continue;

                double duration = (hit.Time - run.Peek().Time) / rate;
                double density = run.Count / Math.Max(1, duration / 1000);
                if (duration < 500 || density < 4)
                    continue;

                double rank = Math.Clamp(density / 14 + run.Count / 80.0, 0, 1);
                if (best == null || rank > best.Rank)
                    best = new HighlightMomentCandidate(Type, run.Peek().Time, hit.Time, hit.Time, rank, $"Perfect chain x{run.Count}");
            }

            return best == null ? Array.Empty<HighlightMomentCandidate>() : new[] { best };
        }
    }

    internal sealed class ClutchRecoveryDetector : IHighlightMomentDetector
    {
        private const double low_health_threshold = 0.35;
        private const double minimum_recovery = 0.2;

        public HighlightMomentType Type => HighlightMomentType.ClutchRecovery;

        public bool Supports(HighlightReelSnapshot snapshot) => true;

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (snapshot.HealthGraph.Count < 2)
                return Array.Empty<HighlightMomentCandidate>();

            List<HealthSample> points = snapshot.HealthGraph.OrderBy(h => h.Time).ToList();

            double minimumHealth = double.MaxValue;
            double minimumTime = points[0].Time;
            double bestMinimumHealth = double.MaxValue;
            double bestMinimumTime = 0;
            double bestRecoveryTime = 0;
            double bestRank = 0;

            foreach (HealthSample point in points)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (point.Health < minimumHealth)
                {
                    minimumHealth = point.Health;
                    minimumTime = point.Time;
                }

                if (minimumHealth > low_health_threshold)
                    continue;

                double recovery = point.Health - minimumHealth;

                if (recovery < minimum_recovery)
                    continue;

                double rank = Math.Clamp(recovery * (0.4 + (low_health_threshold - minimumHealth)), 0, 1);

                if (rank > bestRank)
                {
                    bestRank = rank;
                    bestMinimumHealth = minimumHealth;
                    bestMinimumTime = minimumTime;
                    bestRecoveryTime = point.Time;
                }

                minimumHealth = point.Health;
                minimumTime = point.Time;
            }

            if (bestRank <= 0 || bestMinimumHealth > low_health_threshold)
                return Array.Empty<HighlightMomentCandidate>();

            return new[]
            {
                new HighlightMomentCandidate(
                    HighlightMomentType.ClutchRecovery,
                    bestMinimumTime,
                    bestRecoveryTime,
                    bestRecoveryTime,
                    bestRank,
                    $"Clutch recovery from {bestMinimumHealth:P0} health")
            };
        }
    }
}
