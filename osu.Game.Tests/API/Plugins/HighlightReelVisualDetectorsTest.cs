// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Replays.Legacy;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Scoring;
using osuTK;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class HighlightReelVisualDetectorsTest
    {
        [TestCase("AimBurst", 160, 4, 0.1)]
        [TestCase("EdgeChain", 180, 3, 0.94)]
        [TestCase("SpeedControl", 95, 1.5, 0.2)]
        public void TestLocalPeak(string type, double interval, double distance, double error)
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 400, 0.5, 0.1, 12);
            addRun(hits, 10000, interval, distance, error, 16);
            addRun(hits, 20000, 400, 0.5, 0.1, 12);
            var candidates = detect(Enum.Parse<HighlightMomentType>(type), hits);
            Assert.That(candidates, Has.Count.EqualTo(1));
            Assert.That(candidates[0].PeakTime, Is.InRange(10000, 14000));
        }

        [TestCase("AimBurst")]
        [TestCase("EdgeChain")]
        [TestCase("SpeedControl")]
        public void TestEasyUniformPlay(string type)
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 400, 0.5, 0.1, 40);
            Assert.That(detect(Enum.Parse<HighlightMomentType>(type), hits), Is.Empty);
        }

        [Test]
        public void TestUniformDifficultPlayHasNoDistinctPeak()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 160, 4, 0.1, 50);
            Assert.That(detect(HighlightMomentType.AimBurst, hits), Is.Empty);
        }

        [Test]
        public void TestSparseMapWithOneBurst()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 1000, 0.5, 0.1, 15);
            addRun(hits, 20000, 160, 4, 0.1, 12);
            Assert.That(detect(HighlightMomentType.AimBurst, hits), Has.Count.EqualTo(1));
        }

        [Test]
        public void TestSliderHeadsAreNotJumpDepartures()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 160, 4, 0.1, 24);
            for (int i = 0; i < hits.Count; i += 2)
                hits[i] = hits[i] with { IsSliderHead = true };
            Assert.That(detect(HighlightMomentType.AimBurst, hits), Is.Empty);
        }

        [Test]
        public void TestRateAdjustedPeak()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 400, 0.5, 0.1, 15);
            addRun(hits, 10000, 160, 4, 0.1, 12);
            var original = detect(HighlightMomentType.AimBurst, hits).Single();
            var adjusted = detect(HighlightMomentType.AimBurst, hits.Select(hit => hit with { Time = hit.Time * 1.5, Rate = 1.5 }).ToList()).Single();
            Assert.That(adjusted.PeakTime / 1.5, Is.EqualTo(original.PeakTime));
            Assert.That(adjusted.Rank, Is.EqualTo(original.Rank).Within(0.0001));
        }

        [Test]
        public void TestSeparatePeaksOfSameType()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 400, 0.5, 0.1, 20);
            addRun(hits, 12000, 160, 4, 0.1, 12);
            addRun(hits, 20000, 400, 0.5, 0.1, 20);
            addRun(hits, 35000, 160, 4, 0.1, 12);
            Assert.That(detect(HighlightMomentType.AimBurst, hits), Has.Count.EqualTo(2));
        }

        [Test]
        public void TestMissesInterruptEdgeChain()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 180, 3, 0.94, 24);
            for (int i = 3; i < hits.Count; i += 4)
                hits[i] = hits[i] with { Result = HitResult.Miss };
            Assert.That(detect(HighlightMomentType.EdgeChain, hits), Is.Empty);
        }

        [Test]
        public void TestSpeedControlIgnoresRelaxAndAimIgnoresAutopilot()
        {
            var detector = new OsuVisualDetector(HighlightMomentType.SpeedControl);
            Assert.That(detector.Supports(new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                Mods = new[] { new OsuModRelax() },
            }), Is.False);
            Assert.That(new OsuVisualDetector(HighlightMomentType.AimBurst).Supports(new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                Mods = new[] { new OsuModAutopilot() },
            }), Is.False);
        }

        [Test]
        public void TestCpsFallbackIgnoresUnsuccessfulPresses()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 1000, 3, 0.2, 4);
            var snapshot = new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                OsuHits = hits,
                PressTimes = Enumerable.Range(0, 20).Select(i => 1000d + i * 50).ToArray(),
            };
            Assert.That(new CpsPeakDetector().Detect(snapshot), Is.Empty);
        }

        [Test]
        public void TestCpsFallbackFindsSuccessfulPresses()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 100, 1, 0.2, 8);
            var snapshot = new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                OsuHits = hits,
                PressTimes = hits.Select(hit => hit.Time).ToArray(),
            };
            Assert.That(new CpsPeakDetector().Detect(snapshot), Has.Count.EqualTo(1));
        }

        [Test]
        public void TestDynamicTargetGeometryIsUnsupported()
        {
            Assert.That(new OsuVisualDetector(HighlightMomentType.AimSave).Supports(new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                Mods = new[] { new OsuModWiggle() },
            }), Is.False);
        }

        [Test]
        public void TestCursorExtractionSupportsLegacyAndNativeFrames()
        {
            var frames = new ReplayFrame[]
            {
                new OsuReplayFrame(20, new Vector2(30, 40)),
                new LegacyReplayFrame(10, 5, 8, ReplayButtonState.None),
                new LegacyReplayFrame(0, null, null, ReplayButtonState.None),
            };
            Assert.That(HighlightReelSnapshotFactory.ExtractOsuCursor(frames), Is.EqualTo(new[]
            {
                new OsuHighlightCursor(10, new Vector2(5, 8)),
                new OsuHighlightCursor(20, new Vector2(30, 40)),
            }));
        }

        [Test]
        public void TestAimSaveRequiresCorrection()
        {
            var hits = new List<OsuHighlightHit>();
            addRun(hits, 1000, 200, 3, 0.2, 8);
            OsuHighlightHit hit = hits[5];
            var frames = new[]
            {
                new OsuHighlightCursor(hit.Time - 80, hit.Centre - new Vector2(70, 0)),
                new OsuHighlightCursor(hit.Time - 40, hit.Centre + new Vector2(40, 0)),
                new OsuHighlightCursor(hit.Time - 20, hit.Centre + new Vector2(25, 0)),
                new OsuHighlightCursor(hit.Time, hit.Position!.Value),
            };
            Assert.That(detect(HighlightMomentType.AimSave, hits, frames), Has.Count.EqualTo(1));
            Assert.That(detect(HighlightMomentType.AimSave, hits, frames.Take(1).ToArray()), Is.Empty);
        }

        private static IReadOnlyList<HighlightMomentCandidate> detect(HighlightMomentType type, List<OsuHighlightHit> hits, OsuHighlightCursor[]? frames = null)
        {
            var snapshot = new HighlightReelSnapshot
            {
                RulesetInfo = new OsuRuleset().RulesetInfo,
                OsuHits = hits,
                OsuCursor = frames ?? Array.Empty<OsuHighlightCursor>(),
            };
            return HighlightMomentDetectors.All.Single(d => d.Type == type).Detect(snapshot);
        }

        private static void addRun(List<OsuHighlightHit> hits, double start, double interval, double distance, double error, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var centre = new Vector2((i % 2) * (float)(distance * 24), 100);
                hits.Add(new OsuHighlightHit(start + i * interval, 1, 0, HitResult.Great, centre, 24, centre + new Vector2((float)(error * 24), 0)));
            }
        }
    }
}
