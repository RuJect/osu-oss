// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Tests.Gameplay
{
    [TestFixture]
    public class EffectSpringTest
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        [TestCase(240)]
        public void TestFrameRateIndependence(int fps)
        {
            var spring = new EffectSpring();
            var reference = new EffectSpring();
            reference.Update(1, 0.2, 8, 0.55);
            for (int i = 0; i < fps; i++)
                spring.Update(1, 0.2 / fps, 8, 0.55);
            Assert.That(spring.Value, Is.EqualTo(reference.Value).Within(1e-10));
            Assert.That(spring.Velocity, Is.EqualTo(reference.Velocity).Within(1e-10));
        }

        [TestCase(-1)]
        [TestCase(5)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void TestDiscontinuityResetsVelocity(double seconds)
        {
            var spring = new EffectSpring();
            spring.Update(1.3, 0.01, 8, 0.55);
            spring.Update(1, seconds, 8, 0.55);
            Assert.That(spring.Value, Is.EqualTo(1));
            Assert.That(spring.Velocity, Is.Zero);
        }

        [Test]
        public void TestReleaseConverges()
        {
            var spring = new EffectSpring();
            spring.Reset(1.3);
            for (int i = 0; i < 240; i++)
                spring.Update(1, 1.0 / 60, 8, 0.55);
            Assert.That(spring.Value, Is.EqualTo(1).Within(1e-8));
            Assert.That(spring.Velocity, Is.EqualTo(0).Within(1e-8));
        }
    }
}
