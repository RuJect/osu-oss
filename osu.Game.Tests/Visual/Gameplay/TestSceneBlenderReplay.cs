// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Storyboards;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneBlenderReplay : PlayerTestScene
    {
        [Resolved]
        private AudioManager audio { get; set; } = null!;

        [Resolved]
        private IRulesetStore rulesets { get; set; } = null!;

        protected override bool HasCustomSteps => true;

        protected override Ruleset CreatePlayerRuleset() => new BlenderRuleset();

        protected override IBeatmap CreateBeatmap(RulesetInfo ruleset) => new Beatmap
        {
            BeatmapInfo =
            {
                Ruleset = new OsuRuleset().RulesetInfo,
                MD5Hash = "ab123456789012345678901234567890",
            },
            HitObjects =
            {
                new HitCircle { StartTime = 1000, Position = OsuPlayfield.BASE_SIZE / 2 },
                new HitCircle { StartTime = 4000, Position = OsuPlayfield.BASE_SIZE / 2 },
            },
        };

        protected override WorkingBeatmap CreateWorkingBeatmap(IBeatmap beatmap, Storyboard? storyboard = null) =>
            new ClockBackedTestWorkingBeatmap(beatmap, storyboard, new FramedClock(new ManualClock { Rate = 1 }), audio);

        [Test]
        public void TestRecordWatchAndSeekMixedPlay()
        {
            Score restored = null!;
            TestReplayPlayer replayPlayer = null!;
            HitResult[] recordedResults = Array.Empty<HitResult>();
            long recordedScore = 0;

            AddStep("start manual osu and autoplay mania", () => LoadPlayer(new Mod[]
            {
                new BlenderMixMod
                {
                    Configuration = new BlenderConfiguration(new[]
                    {
                        new BlenderLayer(new OsuRuleset().RulesetInfo, Array.Empty<Mod>()),
                        new BlenderLayer(new ManiaRuleset().RulesetInfo, new Mod[] { new ManiaModAutoplay() }),
                    }),
                },
            }));

            AddUntilStep("recording player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            hitCircle(1000);
            hitCircle(4000);
            seekRecordingTo(5000);

            AddUntilStep("both manual and autoplay hits scored", () => Player.Results.Count(result => result.IsHit) == 4);

            AddStep("save and reload recording", () =>
            {
                Player.DrawableRuleset.SetRecordTarget(null!);
                var captured = (BlenderReplay)Player.Score.Replay;
                Assert.That(captured.LayerFrames[0].OfType<OsuReplayFrame>().Any(frame => frame.Actions.Contains(OsuAction.LeftButton)), Is.True);

                var format = new BlenderReplayFormat();
                using var stream = new MemoryStream();
                format.Write(Player.Score, stream);
                stream.Position = 0;
                restored = format.Read(stream, rulesets, _ => Beatmap.Value.BeatmapInfo);
                recordedResults = Player.Results.Select(result => result.Type).OrderBy(result => result).ToArray();
                recordedScore = Player.ScoreProcessor.TotalScore.Value;
            });

            AddStep("exit live play", () => Stack.Exit());
            AddUntilStep("live play exited", () => Stack.CurrentScreen != Player);

            AddStep("watch the reloaded replay", () =>
            {
                SelectedMods.Value = restored.ScoreInfo.Mods;
                replayPlayer = new TestReplayPlayer(restored);
                LoadScreen(replayPlayer);
            });

            AddUntilStep("both layers are reading replay input", () => replayPlayer.IsLoaded && replayPlayer.Alpha == 1
                && replayPlayer.ChildrenOfType<DrawableRuleset>().Count(child => child.HasReplayLoaded.Value) == 3);

            AddStep("seek to the end of playback", () => replayPlayer.SeekTo(5000));
            AddUntilStep("all recorded results play back", () => replayPlayer.Results.SequenceEqual(recordedResults));
            AddAssert("playback matches the recorded total", () => replayPlayer.TotalScore == recordedScore);

            AddStep("rewind both layers", () => replayPlayer.SeekTo(0));
            AddUntilStep("results from both layers are rewound", () => !replayPlayer.Results.Any() && replayPlayer.Combo == 0);

            AddStep("advance again", () => replayPlayer.SeekTo(5000));
            AddUntilStep("results are unchanged after replaying again", () => replayPlayer.Results.SequenceEqual(recordedResults));
            AddAssert("the recorded total survives rewind", () => replayPlayer.TotalScore == recordedScore);
        }

        private void hitCircle(double time)
        {
            seekRecordingTo(time);
            AddStep("press Z on the circle", () =>
            {
                var osu = Player.ChildrenOfType<DrawableOsuRuleset>().Single();
                var circle = osu.Playfield.HitObjectContainer.AliveObjects.Single(hitObject => hitObject.HitObject.StartTime == time);
                InputManager.MoveMouseTo(circle);
                InputManager.PressKey(Key.Z);
            });
            seekRecordingTo(time + 35);
            AddStep("release Z", () => InputManager.ReleaseKey(Key.Z));
        }

        private void seekRecordingTo(double time)
        {
            AddStep($"seek live mix to {time} ms", () => Player.GameplayClockContainer.Seek(time));
            AddUntilStep("all live clocks reached the target", () =>
                Player.ChildrenOfType<DrawableRuleset>().Select(layer => layer.FrameStableClock.CurrentTime).ToArray(),
                () => Is.All.EqualTo(time).Within(20));
        }

        private partial class TestReplayPlayer : ReplayPlayer
        {
            public TestReplayPlayer(Score score)
                : base(score, new PlayerConfiguration { ShowResults = false })
            {
            }

            public IEnumerable<HitResult> Results => ScoreProcessor.Statistics.OrderBy(pair => pair.Key)
                                                                  .SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value));

            public int Combo => ScoreProcessor.Combo.Value;

            public long TotalScore => ScoreProcessor.TotalScore.Value;

            public void SeekTo(double time) => GameplayClockContainer.Seek(time);
        }
    }
}
