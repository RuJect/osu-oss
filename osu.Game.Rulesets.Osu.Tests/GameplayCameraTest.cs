// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Rulesets.Osu.UI.Camera;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class GameplayCameraTest
    {
        [TestCase(30, true)]
        [TestCase(60, true)]
        [TestCase(144, true)]
        [TestCase(240, true)]
        [TestCase(30, false)]
        [TestCase(240, false)]
        public void TestFrameRateIndependentFollow(int fps, bool spring)
        {
            var camera = new GameplayCameraController();
            for (int i = 0; i < fps * 5; i++)
                camera.Update(Vector2.One, 1.0 / fps, spring);
            Assert.That(camera.Position.X, Is.EqualTo(1).Within(1e-5));
            Assert.That(camera.Position.Y, Is.EqualTo(1).Within(1e-5));
        }

        [Test]
        public void TestSeekClearsInertia()
        {
            var camera = new GameplayCameraController();
            camera.Update(Vector2.One, 0.1, true);
            camera.Update(Vector2.One, -0.1, true);
            Assert.That(camera.Position, Is.EqualTo(Vector2.Zero));
            camera.Update(new Vector2(float.NaN), 0.01, true);
            Assert.That(camera.Position, Is.EqualTo(Vector2.Zero));
        }
    }
}
