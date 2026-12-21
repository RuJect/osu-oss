// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal enum HighlightMomentType
    {
        PPSurge,
        CpsPeak,
        Flow,
        PerfectChain,
        ClutchRecovery,
    }

    internal static class HighlightMomentTypeExtensions
    {
        public static string GetTitle(this HighlightMomentType type) => type switch
        {
            HighlightMomentType.PPSurge => "PP Surge",
            HighlightMomentType.CpsPeak => "CPS Peak",
            HighlightMomentType.Flow => "Flow State",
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
            new FlowDetector(),
            new PerfectChainDetector(),
            new ClutchRecoveryDetector(),
        };
    }

    internal sealed class PpSurgeDetector : IHighlightMomentDetector
    {
        private const double SAMPLE_INTERVAL_MS = 1000;
        private const double SURGE_WINDOW_MS = 5000;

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

                if (samples.Count > 0 && hitEvent.Time - samples[^1].Time < SAMPLE_INTERVAL_MS && i != snapshot.HitEvents.Count - 1)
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

                    if (window > SURGE_WINDOW_MS)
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
        private const double WINDOW_MS = 1000;
        private const int MINIMUM_PEAK = 4;

        public HighlightMomentType Type => HighlightMomentType.CpsPeak;

        public bool Supports(HighlightReelSnapshot snapshot)
            => snapshot.RulesetInfo.ShortName is "osu" or "taiko" or "mania";

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<double> presses = snapshot.PressTimes;

            if (presses.Count < MINIMUM_PEAK)
                return Array.Empty<HighlightMomentCandidate>();

            int bestCount = 0;
            int bestStart = 0;
            int bestEnd = 0;

            int j = 0;
            for (int i = 0; i < presses.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                j = Math.Max(i, j);

                while (j + 1 < presses.Count && presses[j + 1] - presses[i] <= WINDOW_MS)
                    j++;

                int count = j - i + 1;

                if (count > bestCount)
                {
                    bestCount = count;
                    bestStart = i;
                    bestEnd = j;
                }
            }

            if (bestCount < MINIMUM_PEAK)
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
    }

    internal sealed class FlowDetector : IHighlightMomentDetector
    {
        private const int MINIMUM_HITS = 8;
        private const double MINIMUM_SPAN_MS = 4000;

        public HighlightMomentType Type => HighlightMomentType.Flow;

        public bool Supports(HighlightReelSnapshot snapshot) => true;

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            int runStart = -1;
            int runCount = 0;
            double runFirstTime = 0;
            double runLastTime = 0;

            HighlightMomentCandidate? best = null;

            void finishRun()
            {
                int count = runCount;
                bool valid = runStart >= 0 && count >= MINIMUM_HITS;
                runStart = -1;
                runCount = 0;
                double span = runLastTime - runFirstTime;

                if (!valid || span < MINIMUM_SPAN_MS)
                    return;

                double rank = Math.Clamp(count / 40.0 * 0.6 + span / 12000.0 * 0.4, 0, 1);

                var candidate = new HighlightMomentCandidate(
                    HighlightMomentType.Flow,
                    runFirstTime,
                    runLastTime,
                    (runFirstTime + runLastTime) / 2,
                    rank,
                    $"{count}-hit flow streak");

                if (best == null || candidate.Rank > best.Rank)
                    best = candidate;
            }

            for (int i = 0; i < snapshot.HitEvents.Count; i++)
            {
                HitEventSample hitEvent = snapshot.HitEvents[i];

                cancellationToken.ThrowIfCancellationRequested();
                if (!hitEvent.Result.IsBasic())
                {
                    if (hitEvent.Result.BreaksCombo())
                        finishRun();
                    continue;
                }

                if (hitEvent.Result.IsHit() && hitEvent.Result >= HitResult.Good)
                {
                    if (runStart < 0)
                    {
                        runStart = i;
                        runCount = 0;
                        runFirstTime = hitEvent.Time;
                    }

                    runCount++;
                    runLastTime = hitEvent.Time;
                }
                else
                    finishRun();
            }

            finishRun();

            return best == null ? Array.Empty<HighlightMomentCandidate>() : new[] { best };
        }
    }

    internal sealed class PerfectChainDetector : IHighlightMomentDetector
    {
        private const int MINIMUM_CHAIN = 5;

        public HighlightMomentType Type => HighlightMomentType.PerfectChain;

        public bool Supports(HighlightReelSnapshot snapshot) => true;

        public IReadOnlyList<HighlightMomentCandidate> Detect(HighlightReelSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            int runCount = 0;
            double runFirstTime = 0;
            double runLastTime = 0;
            int bestCount = 0;
            double bestFirstTime = 0;
            double bestLastTime = 0;

            void finishRun()
            {
                if (runCount > bestCount)
                {
                    bestCount = runCount;
                    bestFirstTime = runFirstTime;
                    bestLastTime = runLastTime;
                }

                runCount = 0;
            }

            for (int i = 0; i < snapshot.HitEvents.Count; i++)
            {
                HitEventSample hitEvent = snapshot.HitEvents[i];

                cancellationToken.ThrowIfCancellationRequested();
                if (!hitEvent.Result.IsBasic())
                {
                    if (hitEvent.Result.BreaksCombo())
                        finishRun();
                    continue;
                }

                if (hitEvent.Result.IsHit() && hitEvent.Result >= HitResult.Great)
                {
                    if (runCount == 0)
                        runFirstTime = hitEvent.Time;

                    runCount++;
                    runLastTime = hitEvent.Time;
                }
                else
                    finishRun();
            }

            finishRun();

            if (bestCount < MINIMUM_CHAIN)
                return Array.Empty<HighlightMomentCandidate>();

            double rank = Math.Clamp(bestCount / 40.0, 0, 1);

            return new[]
            {
                new HighlightMomentCandidate(
                    HighlightMomentType.PerfectChain,
                    bestFirstTime,
                    bestLastTime,
                    (bestFirstTime + bestLastTime) / 2,
                    rank,
                    $"Perfect chain x{bestCount}")
            };
        }
    }

    internal sealed class ClutchRecoveryDetector : IHighlightMomentDetector
    {
        private const double LOW_HEALTH_THRESHOLD = 0.35;
        private const double MINIMUM_RECOVERY = 0.2;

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

                if (minimumHealth > LOW_HEALTH_THRESHOLD)
                    continue;

                double recovery = point.Health - minimumHealth;

                if (recovery < MINIMUM_RECOVERY)
                    continue;

                double rank = Math.Clamp(recovery * (0.4 + (LOW_HEALTH_THRESHOLD - minimumHealth)), 0, 1);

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

            if (bestRank <= 0 || bestMinimumHealth > LOW_HEALTH_THRESHOLD)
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
