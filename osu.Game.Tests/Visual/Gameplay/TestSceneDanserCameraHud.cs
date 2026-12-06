// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using osu.Game.Rulesets.UI.Camera;
using osu.Game.Tests.Beatmaps;
using osuTK;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneDanserCameraHud : PlayerTestScene
    {
        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        private int mode;
        private bool autoplay;

        protected override bool HasCustomSteps => true;
        protected override bool Autoplay => autoplay;

        protected override IBeatmap CreateBeatmap(RulesetInfo ruleset) => new TestBeatmap(new OsuRuleset().RulesetInfo);

        protected override Ruleset CreatePlayerRuleset() => mode switch
        {
            1 => new TaikoRuleset(),
            2 => new CatchRuleset(),
            3 => new ManiaRuleset(),
            _ => new OsuRuleset(),
        };

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TestHudAndPlayfieldShareCamera(int ruleset)
        {
            mode = ruleset;
            autoplay = false;

            AddStep("disable camera", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, false);
            });

            CreateTest();

            var fieldAndHud = () => Player.ChildrenOfType<GameplayCameraPass>().ToArray();

            AddAssert("HUD uses a camera pass", () => Player.HUDOverlay.HasProxy &&
                                                      Player.HUDOverlay.Parent.ChildrenOfType<GameplayCameraPass>().Any());
            AddAssert("playfield uses a camera pass", () => Player.DrawableRuleset.Playfield.HasProxy);
            AddAssert("passes share their camera", () => fieldAndHud().Length >= 2 &&
                                                          fieldAndHud().All(p => ReferenceEquals(p.Camera, fieldAndHud()[0].Camera)));
            AddAssert("disabled camera renders flat", () => fieldAndHud().All(p => !p.Camera.Enabled));
            AddStep("enable fisheye", () => specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, true));
            AddUntilStep("every pass uses fisheye", () => fieldAndHud().All(p => p.Camera.Enabled && p.Camera.Fisheye > 0));
            AddStep("switch to cursor-follow only", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, true);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, false);
            });

            if (mode is 1 or 3)
                AddUntilStep("no cursor avoids a needless camera pass", () => fieldAndHud().All(p => !p.Camera.Enabled && p.Camera.Follow == Vector2.Zero));

            AddStep("turn all camera effects off", () => specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, false));
            AddUntilStep("all views return to the flat path", () => fieldAndHud().All(p => !p.Camera.Enabled && p.Camera.Fisheye == 0));
        }

        [Test]
        public void TestCatchCameraTracksTheCatcherWithoutShowingACursor()
        {
            mode = 2;
            autoplay = true;
            AddStep("enable follow and tilt", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, true);
                specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, true);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, false);
            });

            CreateTest();

            AddAssert("the hidden cursor is not the camera target", () => Player.DrawableRuleset.Cursor.CameraTarget == null);
            AddUntilStep("camera follows the catcher horizontally", () =>
            {
                var camera = Player.ChildrenOfType<GameplayCameraPass>().First().Camera;
                return camera.Enabled && Math.Abs(camera.Follow.X) > 0.005f && Math.Abs(camera.Follow.Y) < 0.001f
                       && Math.Abs(camera.Tilt.Y) > 0.005f;
            });
        }
    }
}
