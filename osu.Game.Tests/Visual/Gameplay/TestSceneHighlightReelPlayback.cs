// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Screens;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Screens.Play;
using osu.Game.Scoring;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneHighlightReelPlayback : RateAdjustedBeatmapTestScene
    {
        [Test]
        public void TestAnalysisReconstructsActualJudgements()
        {
            HighlightReelSnapshot? result = null;
            HighlightReelAnalysisPlayer player = null!;
            Score score = null!;

            AddStep("create replay", () => score = createReplay());
            AddStep("analyse replay", () => LoadScreen(player = new HighlightReelAnalysisPlayer(score, snapshot => result = snapshot)));
            AddUntilStep("analysis completed", () => result != null);
            AddAssert("judgements reconstructed", () => result!.HitEvents.Count > 0);
            AddAssert("source score untouched", () => score.ScoreInfo.HitEvents.Count == 0);
            AddUntilStep("analysis screen exited", () => !player.IsCurrentScreen());
        }

        [TestCase(true, 1.5)]
        [TestCase(false, 0.75)]
        public void TestAnalysisClockFollowsSpeedMods(bool doubleTime, double expectedRate)
        {
            HighlightReelAnalysisPlayer player = null!;
            HighlightReelSnapshot? result = null;
            AddStep("create rate-adjusted replay", () =>
            {
                Mod speedMod = doubleTime ? new OsuModDoubleTime() : new OsuModHalfTime();
                var score = createReplay(speedMod);
                LoadScreen(player = new HighlightReelAnalysisPlayer(score, snapshot => result = snapshot));
            });
            AddUntilStep("analysis clock has original playback rate", () => player.IsCurrentScreen()
                && player.ChildrenOfType<GameplayClockContainer>().Any(clock => Math.Abs(clock.Rate - expectedRate) < 0.001));
            AddUntilStep("analysis completed", () => result != null);
            AddAssert("judgements reconstructed", () => result!.HitEvents.Count > 0);
        }

        [Test]
        public void TestAnalysisIgnoresSelectedMods()
        {
            HighlightReelAnalysisPlayer player = null!;
            HighlightReelSnapshot? result = null;

            AddStep("select double time and create unmodded replay", () =>
            {
                SelectedMods.Value = new Mod[] { new OsuModDoubleTime() };
                var score = createReplay();
                LoadScreen(player = new HighlightReelAnalysisPlayer(score, snapshot => result = snapshot));
            });
            AddUntilStep("analysis clock ignores selected mods", () => player.IsCurrentScreen()
                && player.ChildrenOfType<GameplayClockContainer>().Any(clock => Math.Abs(clock.Rate - 1) < 0.001));
            AddUntilStep("analysis completed", () => result != null);
        }

        [Test]
        public void TestPlaybackIgnoresSelectedMods()
        {
            HighlightReelPlayer player = null!;

            AddStep("select double time and create unmodded reel", () =>
            {
                SelectedMods.Value = new Mod[] { new OsuModDoubleTime() };
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 0));
            });
            AddUntilStep("first clip playing", () => player.IsCurrentScreen() && !player.IsTransitioning);
            AddAssert("selected mods not applied", () => !player.GameplayState.Mods.OfType<ModDoubleTime>().Any());
        }

        [Test]
        public void TestPlaybackUsesSnapshotMods()
        {
            HighlightReelPlayer player = null!;

            AddStep("create modded reel with unmodded selection", () =>
            {
                var score = createReplay(new OsuModDoubleTime());
                SelectedMods.Value = Array.Empty<Mod>();
                var snapshot = new HighlightReelSnapshot { Score = score, Mods = score.ScoreInfo.Mods, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 0));
            });
            AddUntilStep("first clip playing", () => player.IsCurrentScreen() && !player.IsTransitioning);
            AddAssert("snapshot mods applied", () => player.GameplayState.Mods.OfType<ModDoubleTime>().Any());
        }

        [Test]
        public void TestPlaybackCanSkipAndExit()
        {
            HighlightReelPlayer player = null!;
            int finished = 0;

            AddStep("create reel", () =>
            {
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                    new HighlightClip(HighlightMomentType.AimBurst, 2000, 3000, 2500, 1, "Second"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 100) { Finished = () => finished++ });
            });
            AddUntilStep("first clip visible", () => player.IsCurrentScreen() && player.Overlay != null);
            AddAssert("ambient effects present", () => player.Overlay!.ChildrenOfType<TrianglesV2>().Any());
            AddAssert("moment labels visible", () => player.Overlay!.ChildrenOfType<TruncatingSpriteText>().Any(t => t.Text == "Perfect Chain")
                                                  && player.Overlay!.ChildrenOfType<TruncatingSpriteText>().Any(t => t.Text == "First"));
            AddUntilStep("frame stays inside overlay", () =>
            {
                var overlay = player.Overlay!;
                var bounds = overlay.ScreenSpaceDrawQuad.AABBFloat;
                var frame = overlay.ChildrenOfType<Container>().Single(c => c.Name == "Highlight frame");
                return frame.ChildrenOfType<Box>().Count() == 4 && frame.ChildrenOfType<Box>().All(edge =>
                {
                    var edgeBounds = edge.ScreenSpaceDrawQuad.AABBFloat;
                    return edgeBounds.Left > bounds.Left && edgeBounds.Right < bounds.Right
                           && edgeBounds.Top > bounds.Top && edgeBounds.Bottom < bounds.Bottom;
                });
            });
            AddStep("skip clip", () => player.SkipClip());
            AddUntilStep("second clip", () => player.CurrentClipIndex == 1);
            AddUntilStep("reel completed", () => finished == 1);
            AddUntilStep("reel exited", () => !player.IsCurrentScreen());
        }

        [Test]
        public void TestTransitionFadesAudioAndVideo()
        {
            HighlightReelPlayer player = null!;

            AddStep("create reel", () =>
            {
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                    new HighlightClip(HighlightMomentType.AimBurst, 2000, 3000, 2500, 1, "Second"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 400));
            });
            AddUntilStep("first clip playing", () => player.IsCurrentScreen() && !player.IsTransitioning);
            AddAssert("audio audible", () => player.MapVolume > 0.99);

            AddStep("skip clip", () => player.SkipClip());
            AddAssert("audio fades out from audible level", () => player.MapVolume > 0);
            AddUntilStep("video fading out", () => player.Overlay!.TransitionAlpha > 0);
            AddUntilStep("audio fading out", () => player.MapVolume < 0.5);

            AddUntilStep("second clip playing", () => player.CurrentClipIndex == 1 && !player.IsTransitioning);
            AddAssert("audio restored", () => player.MapVolume > 0.99);
            AddAssert("video revealed", () => player.Overlay!.TransitionAlpha < 0.01);
        }

        [Test]
        public void TestZeroTransitionDisablesFade()
        {
            HighlightReelPlayer player = null!;

            AddStep("create reel without transitions", () =>
            {
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                    new HighlightClip(HighlightMomentType.AimBurst, 2000, 3000, 2500, 1, "Second"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 0));
            });
            AddUntilStep("first clip playing", () => player.IsCurrentScreen() && !player.IsTransitioning);
            AddAssert("audio audible", () => player.MapVolume > 0.99);

            AddStep("skip clip", () =>
            {
                player.SkipClip();
                Assert.That(player.MapVolume, Is.EqualTo(0).Within(0.001));
                Assert.That(player.Overlay!.TransitionAlpha, Is.EqualTo(1).Within(0.001));
                Assert.That(player.IsTransitioning, Is.True);
            });
            AddUntilStep("second clip playing", () => player.CurrentClipIndex == 1 && !player.IsTransitioning);
            AddAssert("audio restored", () => player.MapVolume > 0.99);
            AddAssert("video revealed", () => player.Overlay!.TransitionAlpha < 0.01);
        }

        [Test]
        public void TestFarClipTransitionSkipsIntermediateReplayFrames()
        {
            HighlightReelPlayer player = null!;

            AddStep("create reel with distant clips", () =>
            {
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 60000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                    new HighlightClip(HighlightMomentType.AimBurst, 50000, 60000, 50500, 1, "Second"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, 0));
            });
            AddUntilStep("first clip playing", () => player.IsCurrentScreen() && !player.IsTransitioning);
            AddStep("skip to distant clip", () => player.SkipClip());
            AddWaitStep("allow seek frames", 5);
            AddAssert("second clip playing", () => player.CurrentClipIndex == 1 && !player.IsTransitioning);
            AddAssert("seeked directly to distant clip", () => player.PlaybackTime >= 50000 && player.PlaybackTime < 60000);
        }

        private Score createReplay(params Mod[] mods)
        {
            var ruleset = new OsuRuleset();
            Beatmap.Value = CreateWorkingBeatmap(ruleset.RulesetInfo);
            Ruleset.Value = ruleset.RulesetInfo;
            var score = ruleset.GetAutoplayMod()!.CreateScoreFromReplayData(Beatmap.Value.GetPlayableBeatmap(ruleset.RulesetInfo, mods), mods);
            score.ScoreInfo.Mods = mods;
            return score;
        }
    }
}
