// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.Play;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneBlenderPlayer : ScreenTestScene
    {
        protected override void BackButtonPressed()
        {
            if (Stack.CurrentScreen is not BlenderPlayer player || !player.OnBackButton())
                base.BackButtonPressed();
        }

        [Test]
        public void TestStandardAndManiaCanHitAtTheSameTime()
        {
            BlenderPlayer player = null!;
            var referenceClock = new FramedClock(new ManualClock());
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            AddStep("start a standard and mania mix", () =>
            {
                var source = new Beatmap
                {
                    BeatmapInfo = { Ruleset = osu.RulesetInfo },
                    HitObjects =
                    {
                        new HitCircle { StartTime = 1000, Position = OsuPlayfield.BASE_SIZE / 2 },
                        new HitCircle { StartTime = 4000, Position = OsuPlayfield.BASE_SIZE / 2 },
                    },
                };
                Ruleset.Value = osu.RulesetInfo;
                Beatmap.Value = new ClockBackedTestWorkingBeatmap(source, null!, referenceClock, Audio);
                player = new BlenderPlayer(Beatmap.Value, new[]
                {
                    new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
                    new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4() }),
                });

                LoadScreen(player);
            });

            AddUntilStep("gameplay loaded", () => player.IsLoaded);
            AddAssert("one master clock", () => player.ChildrenOfType<MasterGameplayClockContainer>().Count() == 1);

            AddStep("advance to the first objects", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().Seek(1000));
            AddUntilStep("gameplay clock catches up", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().CurrentTime >= 980);

            AddStep("hit the circle and the mania note", () =>
            {
                var field = player.ChildrenOfType<DrawableOsuRuleset>().Single().Playfield;
                InputManager.MoveMouseTo(field.GamefieldToScreenSpace(OsuPlayfield.BASE_SIZE / 2));
                InputManager.PressKey(Key.Z);
                InputManager.PressKey(Key.D);
                InputManager.PressKey(Key.F);
                InputManager.PressKey(Key.J);
                InputManager.PressKey(Key.K);
            });

            AddUntilStep("both layers scored", () => player.ChildrenOfType<ScoreProcessor>().Count(processor => processor.TotalScore.Value > 0) == 2);
            AddStep("release keys and pause", () =>
            {
                InputManager.ReleaseKey(Key.Z);
                InputManager.ReleaseKey(Key.D);
                InputManager.ReleaseKey(Key.F);
                InputManager.ReleaseKey(Key.J);
                InputManager.ReleaseKey(Key.K);
                InputManager.PressKey(Key.Escape);
                InputManager.ReleaseKey(Key.Escape);
            });
            AddUntilStep("master clock paused", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().IsPaused.Value);
            AddStep("resume", () =>
            {
                InputManager.PressKey(Key.Escape);
                InputManager.ReleaseKey(Key.Escape);
            });
            AddUntilStep("shared clock resumed", () => !player.ChildrenOfType<MasterGameplayClockContainer>().Single().IsPaused.Value);

            AddStep("advance past the last objects", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().Seek(4500));
            AddUntilStep("both layers completed", () => player.ChildrenOfType<ScoreProcessor>().Count(processor => processor.HasCompleted.Value) == 2);
            AddAssert("shared results show difficulty and performance", () => player.ChildrenOfType<OsuSpriteText>()
                .Select(text => text.Text.ToString())
                .Any(text => text.StartsWith("Passed", StringComparison.Ordinal) && !text.Contains('—') && text.EndsWith("pp", StringComparison.Ordinal)));
        }

        [Test]
        public void TestFailInOneLayerEndsMix()
        {
            BlenderPlayer player = null!;

            AddStep("start a mix with Sudden Death on standard", () =>
            {
                var osu = new OsuRuleset();
                var mania = new ManiaRuleset();
                var source = new Beatmap
                {
                    BeatmapInfo = { Ruleset = osu.RulesetInfo },
                    HitObjects =
                    {
                        new HitCircle { StartTime = 1000, Position = OsuPlayfield.BASE_SIZE / 2 },
                        new HitCircle { StartTime = 4000, Position = OsuPlayfield.BASE_SIZE / 2 },
                    },
                };
                Ruleset.Value = osu.RulesetInfo;
                Beatmap.Value = new ClockBackedTestWorkingBeatmap(source, null!, new FramedClock(new ManualClock()), Audio);
                player = new BlenderPlayer(Beatmap.Value, new[]
                {
                    new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModSuddenDeath() }),
                    new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()),
                });
                LoadScreen(player);
            });
            AddUntilStep("gameplay loaded", () => player.IsLoaded);
            AddStep("miss the first circle", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().Seek(1500));
            AddUntilStep("shared failure shown", () => player.ChildrenOfType<OsuSpriteText>().Any(text => text.Text.ToString().StartsWith("Failed", StringComparison.Ordinal)));
            AddAssert("shared clock stopped", () => player.ChildrenOfType<MasterGameplayClockContainer>().Single().IsPaused.Value);
        }
    }
}
