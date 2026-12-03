// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Rulesets.Osu.UI.Camera;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneDanserCameraHud : OsuPlayerTestScene
    {
        [Test]
        public void TestHudIsRenderedThroughGameplayCamera()
        {
            AddAssert("hud is proxied", () => Player.HUDOverlay.HasProxy);
            AddAssert("hud has camera pass",
                () => Player.HUDOverlay.Parent.ChildrenOfType<GameplayCameraPass>().Any());
        }
    }
}
