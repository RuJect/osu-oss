// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Replays.Legacy;
using osu.Game.Rulesets.Replays;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class HighlightReelDetectorsTest
    {
        [Test]
        public void TestPerfectChainFindsLongestSequenceOfTopHits()
        {
            var snapshot = createSnapshot(hitEvents: new[]
            {
                hit(1000, HitResult.Great),
                hit(1200, HitResult.Perfect),
                hit(1400, HitResult.Great),
                hit(1600, HitResult.Good),
                hit(1800, HitResult.Great),
                hit(2000, HitResult.Perfect),
                hit(2200, HitResult.Great),
                hit(2400, HitResult.Perfect),
                hit(2600, HitResult.Great),
                hit(2800, HitResult.Perfect),
                hit(3000, HitResult.Good),
            });

            var detector = new PerfectChainDetector();
            var moments = detector.Detect(snapshot);

            ClassicAssert.IsTrue(detector.Supports(snapshot));
            ClassicAssert.AreEqual(1, moments.Count);
            ClassicAssert.AreEqual(1800, moments[0].StartTime);
            ClassicAssert.AreEqual(2800, moments[0].EndTime);
            ClassicAssert.AreEqual(6, extractCount(moments[0].Caption));
        }

        [Test]
        public void TestPerfectChainIgnoresShortSequences()
        {
            var snapshot = createSnapshot(hitEvents: new[]
            {
                hit(1000, HitResult.Great),
                hit(1200, HitResult.Great),
                hit(1400, HitResult.Perfect),
            });

            ClassicAssert.IsEmpty(new PerfectChainDetector().Detect(snapshot));
        }

        [Test]
        public void TestPerfectChainIgnoresSlowUniformSequence()
        {
            var snapshot = createSnapshot(hitEvents: Enumerable.Range(0, 20).Select(i => hit(1000 + i * 500, HitResult.Great)));
            Assert.That(new PerfectChainDetector().Detect(snapshot), Is.Empty);
        }

        [Test]
        public void TestPerfectChainIgnoresSimultaneousChord()
        {
            var snapshot = createSnapshot(hitEvents: Enumerable.Repeat(hit(1000, HitResult.Great), 8));
            Assert.That(new PerfectChainDetector().Detect(snapshot), Is.Empty);
        }

        [Test]
        public void TestClutchRecoveryDetectsDropAndRecover()
        {
            var snapshot = createSnapshot(healthGraph: new[]
            {
                health(0, 0.8),
                health(1000, 0.6),
                health(2000, 0.15),
                health(3000, 0.45),
                health(4000, 0.9),
            });

            var detector = new ClutchRecoveryDetector();
            var moments = detector.Detect(snapshot);

            ClassicAssert.IsTrue(detector.Supports(snapshot));
            ClassicAssert.AreEqual(1, moments.Count);
            ClassicAssert.AreEqual(2000, moments[0].StartTime);
            ClassicAssert.AreEqual(3000, moments[0].EndTime);
            ClassicAssert.Greater(moments[0].Rank, 0);
        }

        [Test]
        public void TestClutchRecoveryIgnoresStableHealth()
        {
            var snapshot = createSnapshot(healthGraph: new[]
            {
                health(0, 0.9),
                health(1000, 0.7),
                health(2000, 0.85),
                health(3000, 0.95),
            });

            ClassicAssert.IsEmpty(new ClutchRecoveryDetector().Detect(snapshot));
        }

        [Test]
        public void TestCpsPeakFindsBusiestWindow()
        {
            var presses = new List<double> { 1000, 1200, 1400, 1600, 1800, 2000, 2200, 5000, 5100, 5200 };

            var snapshot = createSnapshot(ruleset: new TaikoRuleset(), pressTimes: presses);
            var detector = new CpsPeakDetector();
            var moments = detector.Detect(snapshot);

            ClassicAssert.IsTrue(detector.Supports(snapshot));
            ClassicAssert.AreEqual(1, moments.Count);
            ClassicAssert.AreEqual(1000, moments[0].StartTime);
            ClassicAssert.AreEqual(2000, moments[0].EndTime);
            ClassicAssert.AreEqual(6, extractCount(moments[0].Caption));
        }

        [Test]
        public void TestManiaPressesUseColumnMask()
        {
            var beatmap = new TestBeatmap(new OsuRuleset().RulesetInfo);
            var frames = new ReplayFrame[]
            {
                new LegacyReplayFrame(1000, 3, null, ReplayButtonState.None),
                new LegacyReplayFrame(1100, 3, null, ReplayButtonState.None),
                new LegacyReplayFrame(1200, 2, null, ReplayButtonState.None),
                new LegacyReplayFrame(1300, 6, null, ReplayButtonState.None),
                new LegacyReplayFrame(1400, 1, null, ReplayButtonState.None),
            };

            Assert.That(HighlightReelSnapshotFactory.ExtractPressTimes(frames, beatmap, "mania"),
                Is.EqualTo(new[] { 1000d, 1000d, 1300d, 1400d }));
        }

        [Test]
        public void TestAnalysisCanBeCancelled()
        {
            var snapshot = createSnapshot(pressTimes: new[] { 1000d, 1100, 1200, 1300 });
            Assert.Throws<OperationCanceledException>(() => new CpsPeakDetector().Detect(snapshot, new CancellationToken(true)));
        }

        [Test]
        public void TestCpsPeakIsDisabledForCatch()
        {
            var snapshot = createSnapshot(ruleset: new CatchRuleset(), pressTimes: new[] { 1000d, 1100, 1200, 1300, 1400, 1500 });

            ClassicAssert.IsFalse(new CpsPeakDetector().Supports(snapshot));
        }

        [Test]
        public void TestCpsPeakRequiresMinimumCadence()
        {
            var snapshot = createSnapshot(pressTimes: new[] { 1000d, 1100, 1200 });

            ClassicAssert.IsEmpty(new CpsPeakDetector().Detect(snapshot));
        }

        [Test]
        public void TestPpSurgeOnOsuScore()
        {
            var ruleset = new OsuRuleset();
            var beatmap = new TestBeatmap(ruleset.RulesetInfo);
            var hitEvents = new List<HitEventSample>();

            for (int i = 0; i < 400; i++)
                hitEvents.Add(hit(1000 + i * 80, HitResult.Great));

            var snapshot = createSnapshot(ruleset: ruleset, workingBeatmap: new TestWorkingBeatmap(beatmap), beatmapInfo: beatmap.BeatmapInfo,
                hitEvents: hitEvents, score: new Score
                {
                    ScoreInfo = new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo)
                    {
                        TotalScore = 1_000_000,
                        Accuracy = 1,
                        MaxCombo = 60,
                    },
                });

            var detector = new PpSurgeDetector();

            ClassicAssert.IsTrue(detector.Supports(snapshot));

            var moments = detector.Detect(snapshot);

            ClassicAssert.AreEqual(1, moments.Count);
            ClassicAssert.AreEqual(HighlightMomentType.PPSurge, moments[0].Type);
            ClassicAssert.That(moments[0].Caption, Does.StartWith("+"));
            ClassicAssert.That(moments[0].Caption, Does.EndWith(" PP surge"));
            Assert.That(moments[0].EndTime - moments[0].StartTime, Is.LessThanOrEqualTo(5000));
        }

        [Test]
        public void TestPlannerSelectsHighestRankedNonOverlappingClips()
        {
            var snapshot = createSnapshot(beatmapLength: 60_000);
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.CpsPeak, 10_000, 11_000, 10_500, 0.4, "first"),
                new HighlightMomentCandidate(HighlightMomentType.ClutchRecovery, 12_000, 14_000, 13_000, 0.9, "overlaps first"),
                new HighlightMomentCandidate(HighlightMomentType.PerfectChain, 30_000, 32_000, 31_000, 0.8, "second"),
                new HighlightMomentCandidate(HighlightMomentType.PPSurge, 55_000, 59_000, 57_000, 0.7, "edge"),
            };

            List<HighlightClip> clips = HighlightClipPlanner.BuildClips(snapshot, candidates, maxClips: 3, minDurationSeconds: 6, maxDurationSeconds: 12, paddingMs: 1000);

            ClassicAssert.AreEqual(3, clips.Count);
            ClassicAssert.AreEqual(10_000, clips[0].StartTime);
            ClassicAssert.AreEqual(16_000, clips[0].EndTime);
            ClassicAssert.AreEqual("overlaps first", clips[0].Caption);
            ClassicAssert.AreEqual(28_000, clips[1].StartTime);
            ClassicAssert.AreEqual(34_000, clips[1].EndTime);
            ClassicAssert.AreEqual(54_000, clips[2].StartTime);
            ClassicAssert.AreEqual(60_000, clips[2].EndTime);

            foreach (HighlightClip clip in clips)
            {
                ClassicAssert.GreaterOrEqual(clip.Duration, 5000);
                ClassicAssert.LessOrEqual(clip.Duration, 20_000);
                ClassicAssert.GreaterOrEqual(clip.StartTime, 0);
                ClassicAssert.LessOrEqual(clip.EndTime, 60_000);
            }

            for (int i = 1; i < clips.Count; i++)
                ClassicAssert.LessOrEqual(clips[i - 1].EndTime, clips[i].StartTime);
        }

        [Test]
        public void TestPlannerPrioritisesVisualHighlights()
        {
            var snapshot = createSnapshot();
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.CpsPeak, 10000, 12000, 11000, 1, "statistic"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 10000, 12000, 11000, 0.6, "visual"),
                new HighlightMomentCandidate(HighlightMomentType.PPSurge, 30000, 32000, 31000, 0.9, "fallback"),
            };
            var clips = HighlightClipPlanner.BuildClips(snapshot, candidates, 2, 6, 12, 1000);
            Assert.That(clips.Select(clip => clip.Caption), Is.EqualTo(new[] { "visual", "fallback" }));
        }

        [Test]
        public void TestPlannerPrefersDistinctCategoriesAndBestPeak()
        {
            var snapshot = createSnapshot();
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 5000, 7000, 6000, 0.63, "ordinary aim"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 15000, 17000, 16000, 0.65, "second aim"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 25000, 27000, 26000, 0.66, "third aim"),
                new HighlightMomentCandidate(HighlightMomentType.EdgeChain, 35000, 37000, 36000, 0.5, "edge"),
                new HighlightMomentCandidate(HighlightMomentType.PPSurge, 45000, 47000, 46000, 0.7, "pp"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 65000, 67000, 66000, 0.85, "best aim"),
            };
            var clips = HighlightClipPlanner.BuildClips(snapshot, candidates, 4, 6, 16, 1500);
            Assert.That(clips.Select(clip => clip.Caption), Is.EqualTo(new[] { "edge", "pp", "best aim" }));
        }

        [Test]
        public void TestPlannerAllowsOnlyExceptionalRepeatAfterRepresentingOtherCategories()
        {
            var snapshot = createSnapshot();
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 5000, 7000, 6000, 0.95, "best"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 15000, 17000, 16000, 0.9, "exceptional repeat"),
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 25000, 27000, 26000, 0.89, "third repeat"),
                new HighlightMomentCandidate(HighlightMomentType.SpeedControl, 35000, 37000, 36000, 0.55, "speed"),
            };
            var clips = HighlightClipPlanner.BuildClips(snapshot, candidates, 4, 6, 16, 1500);
            Assert.That(clips.Select(clip => clip.Caption), Is.EqualTo(new[] { "best", "exceptional repeat", "speed" }));
            var limited = HighlightClipPlanner.BuildClips(snapshot, candidates, 2, 6, 16, 1500);
            Assert.That(limited.Select(clip => clip.Caption), Is.EqualTo(new[] { "best", "speed" }));
        }

        [Test]
        public void TestPlannerTriesAnotherPeakWhenBestCategoryCandidateOverlaps()
        {
            var snapshot = createSnapshot();
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.AimBurst, 10000, 12000, 11000, 0.9, "aim"),
                new HighlightMomentCandidate(HighlightMomentType.EdgeChain, 10000, 12000, 11000, 0.8, "overlap"),
                new HighlightMomentCandidate(HighlightMomentType.EdgeChain, 30000, 32000, 31000, 0.6, "edge"),
            };
            var clips = HighlightClipPlanner.BuildClips(snapshot, candidates, 4, 6, 16, 1500);
            Assert.That(clips.Select(clip => clip.Caption), Is.EqualTo(new[] { "aim", "edge" }));
        }

        [Test]
        public void TestPlannerClampsDurationsAndRespectsMaxClips()
        {
            var snapshot = createSnapshot(beatmapLength: 30_000);
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.CpsPeak, 2_000, 3_000, 2_500, 1.0, "short"),
                new HighlightMomentCandidate(HighlightMomentType.PPSurge, 8_000, 20_000, 14_000, 0.9, "long"),
                new HighlightMomentCandidate(HighlightMomentType.ClutchRecovery, 24_000, 28_000, 26_000, 0.8, "outside"),
            };

            List<HighlightClip> clips = HighlightClipPlanner.BuildClips(snapshot, candidates, maxClips: 2, minDurationSeconds: 6, maxDurationSeconds: 12, paddingMs: 0);

            ClassicAssert.AreEqual(2, clips.Count);
            ClassicAssert.AreEqual(0, clips[0].StartTime);
            ClassicAssert.AreEqual(6000, clips[0].Duration);
            ClassicAssert.GreaterOrEqual(clips[1].StartTime, 0);
            ClassicAssert.LessOrEqual(clips[1].EndTime, 30_000);
            ClassicAssert.AreEqual(12_000, clips[1].Duration);
        }


        [Test]
        public void TestPlannerAppliesPaddingInMilliseconds()
        {
            var snapshot = createSnapshot(beatmapLength: 60_000);
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.ClutchRecovery, 10_000, 16_000, 13_000, 1.0, "padded"),
            };

            List<HighlightClip> clips = HighlightClipPlanner.BuildClips(snapshot, candidates, maxClips: 1, minDurationSeconds: 6, maxDurationSeconds: 20, paddingMs: 1500);

            ClassicAssert.AreEqual(1, clips.Count);
            ClassicAssert.AreEqual(8500, clips[0].StartTime);
            ClassicAssert.AreEqual(17500, clips[0].EndTime);
        }

        [Test]
        public void TestPlannerRejectsClipsSeparatedByLessThanGap()
        {
            var snapshot = createSnapshot(beatmapLength: 60_000);
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.CpsPeak, 10_000, 15_000, 12_500, 0.9, "first"),
                new HighlightMomentCandidate(HighlightMomentType.ClutchRecovery, 15_100, 20_100, 17_600, 0.8, "too close"),
            };

            List<HighlightClip> clips = HighlightClipPlanner.BuildClips(snapshot, candidates, maxClips: 4, minDurationSeconds: 5, maxDurationSeconds: 10, paddingMs: 0);

            ClassicAssert.AreEqual(1, clips.Count);
            ClassicAssert.AreEqual("first", clips[0].Caption);
            ClassicAssert.AreEqual(10_000, clips[0].StartTime);
            ClassicAssert.AreEqual(15_000, clips[0].EndTime);
        }

        [Test]
        public void TestPlannerIgnoresMomentsBeyondAvailableReplay()
        {
            var snapshot = createSnapshot(beatmapLength: 3000);
            var candidates = new[]
            {
                new HighlightMomentCandidate(HighlightMomentType.ClutchRecovery, 5000, 10000, 7500, 1, "unrecorded"),
                new HighlightMomentCandidate(HighlightMomentType.CpsPeak, 1000, 2000, 1500, 0.5, "recorded"),
            };

            var clips = HighlightClipPlanner.BuildClips(snapshot, candidates, 4, 6, 16, 1500);
            Assert.That(clips, Has.Count.EqualTo(1));
            Assert.That(clips[0].Caption, Is.EqualTo("recorded"));
            Assert.That(clips[0].StartTime, Is.Zero);
            Assert.That(clips[0].EndTime, Is.EqualTo(3000));
        }

        private static HighlightReelSnapshot createSnapshot(
            Ruleset? ruleset = null,
            WorkingBeatmap? workingBeatmap = null,
            BeatmapInfo? beatmapInfo = null,
            IEnumerable<HitEventSample>? hitEvents = null,
            IEnumerable<HealthSample>? healthGraph = null,
            IEnumerable<double>? pressTimes = null,
            double beatmapLength = 75_000,
            Score? score = null)
        {
            ruleset ??= new OsuRuleset();
            RulesetInfo rulesetInfo = ruleset.RulesetInfo;

            if (workingBeatmap == null)
            {
                var beatmap = new TestBeatmap(rulesetInfo);
                workingBeatmap = new TestWorkingBeatmap(beatmap);
                beatmapInfo ??= beatmap.BeatmapInfo;
            }

            return new HighlightReelSnapshot
            {
                WorkingBeatmap = workingBeatmap,
                Ruleset = ruleset,
                RulesetInfo = rulesetInfo,
                Mods = Array.Empty<Mod>(),
                Score = score ?? new Score
                {
                    ScoreInfo = new ScoreInfo(beatmapInfo ?? workingBeatmap.BeatmapInfo, rulesetInfo)
                    {
                        TotalScore = 1_000_000,
                        Accuracy = 1,
                        MaxCombo = 100,
                    },
                },
                HitEvents = hitEvents?.ToArray() ?? Array.Empty<HitEventSample>(),
                HealthGraph = healthGraph?.ToArray() ?? Array.Empty<HealthSample>(),
                PressTimes = pressTimes?.ToArray() ?? Array.Empty<double>(),
                BeatmapLength = beatmapLength,
            };
        }

        private static HitEventSample hit(double time, HitResult result) => new HitEventSample(time, 0, result, 1);

        private static HealthSample health(double time, double value) => new HealthSample(time, value);

        private static int extractCount(string caption)
        {
            string digits = new string(caption.SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
            return int.Parse(digits);
        }
    }
}
