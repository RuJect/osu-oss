// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.UI.Camera;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Tests.Visual;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    public partial class TestSceneDanserGameplayCamera : PlayerTestScene
    {
        [Cached]
        private readonly SpecialConfigManager specialConfig = new SpecialConfigManager(new TemporaryNativeStorage($"danser-camera-{Guid.NewGuid():N}"));

        private bool autoplay;

        protected override bool HasCustomSteps => true;
        protected override bool AllowBackwardsSeeks => true;
        protected override bool Autoplay => autoplay;
        protected override Ruleset CreatePlayerRuleset() => new OsuRuleset();

        private GameplayCameraPass[] passes => Player.ChildrenOfType<GameplayCameraPass>().ToArray();
        private GameplayCameraController camera => passes[0].Camera;
        private OsuCursorContainer cursor => (OsuCursorContainer)Player.DrawableRuleset.Cursor;

        private void enableCamera(bool enabled)
        {
            specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, enabled);
            specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, enabled);
            specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, enabled);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestSharedPassesAndUnchangedInput(bool auto)
        {
            Vector2 probe = Vector2.Zero;
            Vector2 originalLogical = Vector2.Zero;
            autoplay = auto;

            AddStep("disable camera", () => enableCamera(false));
            CreateTest();
            AddAssert("playfield, cursor and HUD passes", () => passes.Length, () => Is.EqualTo(3));
            AddAssert("camera bypassed", () => !camera.Enabled);
            AddStep("record logical mapping", () =>
            {
                probe = Player.DrawableRuleset.Playfield.ToScreenSpace(new Vector2(448, 320));
                originalLogical = Player.DrawableRuleset.Playfield.ScreenSpaceToGamefield(probe);
                InputManager.MoveMouseTo(probe);
            });
            AddStep("enable effects live", () => enableCamera(true));
            AddUntilStep("camera follows cursor", () => camera.Enabled && camera.Position.LengthSquared > 0.01f);
            AddAssert("all passes share state", () => passes.All(pass => ReferenceEquals(pass.Camera, camera)));
            AddAssert("matching capture rectangles", () => passes.All(pass => pass.ScreenSpaceDrawQuad.AABBFloat.Equals(passes[0].ScreenSpaceDrawQuad.AABBFloat)));
            AddAssert("logical mapping unchanged", () => Vector2.Distance(originalLogical, Player.DrawableRuleset.Playfield.ScreenSpaceToGamefield(probe)) < 0.001f);

            if (!auto)
                AddAssert("cursor keeps logical position", () => Vector2.Distance(cursor.ActiveCursor.Position, originalLogical) < 0.001f);

            AddStep("disable effects live", () => enableCamera(false));
            AddUntilStep("camera bypassed again", () => !camera.Enabled && camera.Follow == Vector2.Zero && camera.Tilt == Vector2.Zero && camera.Fisheye == 0);
        }

        [Test]
        public void TestPauseSeekAndRestart()
        {
            Vector2 frozen = Vector2.Zero;
            GameplayCameraController? previous = null;
            autoplay = false;

            AddStep("enable camera", () => enableCamera(true));
            CreateTest();
            AddStep("move to corner", () => InputManager.MoveMouseTo(Player.DrawableRuleset.Playfield.ToScreenSpace(new Vector2(448, 320))));
            AddUntilStep("camera moved", () => camera.Position.LengthSquared > 0.01f);
            AddStep("pause clock", () => Player.GameplayClockContainer.Stop());
            AddStep("record frozen position", () => frozen = camera.Position);
            AddStep("move while paused", () => InputManager.MoveMouseTo(Player.DrawableRuleset.Playfield.ToScreenSpace(new Vector2(64, 64))));
            AddWaitStep("wait paused", 3);
            AddAssert("camera stays frozen", () => camera.Position == frozen);
            AddStep("resume clock", () => Player.GameplayClockContainer.Start());
            AddUntilStep("camera moves again", () => Vector2.Distance(camera.Position, frozen) > 0.05f);
            AddStep("pause before seek", () => Player.GameplayClockContainer.Stop());
            AddStep("small forward seek", () => Player.GameplayClockContainer.Seek(Player.GameplayClockContainer.CurrentTime + 50));
            AddWaitStep("apply seek", 3);
            AddAssert("seek resets inertia", () => camera.Position == Vector2.Zero);
            AddStep("remember camera", () => previous = camera);
            AddStep("restart player", LoadPlayer);
            AddUntilStep("new player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            AddAssert("restart creates fresh controller", () => !ReferenceEquals(camera, previous));
        }

        [TestCase(1.7f, 1)]
        [TestCase(0.65f, 1.3f)]
        public void TestLayoutChangesUpdateAllPasses(float width, float height)
        {
            autoplay = false;

            AddStep("enable camera", () => enableCamera(true));
            CreateTest();
            AddStep("resize player viewport", () =>
            {
                Player.Size = new Vector2(width, height);
            });
            AddWaitStep("apply new viewport", 2);
            AddAssert("viewport size applied", () => Player.Size == new Vector2(width, height));
            AddAssert("field width matches layout", () => Math.Abs(camera.FieldWidth - Player.DrawableRuleset.Playfield.ScreenSpaceDrawQuad.Width) < 0.001f);
            AddAssert("centre matches layout", () => Vector2.Distance(camera.Centre, Player.DrawableRuleset.Playfield.ToScreenSpace(Player.DrawableRuleset.Playfield.DrawSize / 2)) < 0.001f);
            AddAssert("all captures match after resize", () => passes.All(pass => pass.ScreenSpaceDrawQuad.AABBFloat.Equals(passes[0].ScreenSpaceDrawQuad.AABBFloat)));
            AddAssert("capture dimensions remain finite", () => passes.All(p => float.IsFinite(p.ScreenSpaceDrawQuad.Width) && float.IsFinite(p.ScreenSpaceDrawQuad.Height)));
            AddStep("restore player size", () => Player.Size = Vector2.One);
        }

        [TestCase("HR")]
        [TestCase("Mirror")]
        [TestCase("DT")]
        public void TestAutoplayJudgementsWithCamera(string modName)
        {
            Mod mod = modName switch
            {
                "HR" => new OsuModHardRock(),
                "Mirror" => new OsuModMirror { Reflection = { Value = OsuModMirror.MirrorType.Both } },
                "DT" => new OsuModDoubleTime(),
                _ => throw new ArgumentOutOfRangeException(nameof(modName)),
            };

            autoplay = true;
            AddStep("enable camera", () => enableCamera(true));
            AddStep($"load autoplay with {modName}", () => LoadPlayer(new[] { mod }));
            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            AddUntilStep("at least three objects judged", () => Player.ScoreProcessor.JudgedHits >= 3);
            AddAssert("camera active", () => camera.Enabled);
            AddAssert("autoplay keeps perfect accuracy", () => Player.ScoreProcessor.Accuracy.Value == 1);
        }

        protected override void Dispose(bool isDisposing)
        {
            specialConfig.Dispose();
            base.Dispose(isDisposing);
        }
    }
}
