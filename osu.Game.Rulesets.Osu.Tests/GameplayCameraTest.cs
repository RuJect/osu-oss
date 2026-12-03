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

        [TestCase(0, 0)]
        [TestCase(0.08726646f, -0.08726646f)]
        [TestCase(-0.2617994f, 0.2617994f)]
        public void TestPerspectiveRoundTrip(float x, float y)
        {
            Vector2 tilt = new Vector2(x, y);
            Vector2 follow = new Vector2(0.08f, -0.06f);

            foreach (Vector2 point in new[]
                         { Vector2.Zero, new Vector2(-1, -0.375f), new Vector2(1, 0.375f), new Vector2(1.7f, 0.5f) })
            {
                Vector2 projected = GameplayCameraProjection.Project(point, follow, tilt);
                Vector2 restored = GameplayCameraProjection.Unproject(projected, follow, tilt);
                Assert.That(Vector2.Distance(restored, point), Is.LessThan(1e-5));
            }
        }

        [TestCase(0)]
        [TestCase(0.08f)]
        [TestCase(0.5f)]
        public void TestFisheyeAfterPerspective(float strength)
        {
            Vector2 point = new Vector2(1.7f, 0.375f);
            Vector2 tilt = new Vector2(0.08f, -0.08f);
            Vector2 follow = new Vector2(0.08f, 0.06f);
            Vector2 projected = GameplayCameraProjection.Project(point, follow, tilt);
            Vector2 distorted = GameplayCameraProjection.Distort(projected, strength);
            Vector2 restored =
                GameplayCameraProjection.Unproject(GameplayCameraProjection.Undistort(distorted, strength), follow,
                    tilt);
            Assert.That(Vector2.Distance(restored, point), Is.LessThan(1e-5));
            Assert.That(GameplayCameraProjection.Undistort(Vector2.Zero, strength), Is.EqualTo(Vector2.Zero));
        }
    }
}
