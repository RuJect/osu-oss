// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Graphics.Cursor;
using osuTK;

namespace osu.Game.Tests.Gameplay
{
    [TestFixture]
    public class CursorMotionTest
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        [TestCase(240)]
        public void TestDeformationPreservesArea(int fps)
        {
            var motion = new CursorMotion();
            motion.Update(Vector2.Zero, 1.0 / fps, 45);
            for (int i = 1; i <= fps; i++)
                motion.Update(new Vector2(2000f * i / fps, 0), 1.0 / fps, 45);
            Vector2 scale = motion.Deformation(0.35f, 1.35f);
            Assert.That(scale.X, Is.EqualTo(1.35).Within(1e-5));
            Assert.That(scale.X * scale.Y, Is.EqualTo(1).Within(1e-6));
        }

        [Test]
        public void TestStationaryAndDiscontinuity()
        {
            var motion = new CursorMotion();
            motion.Update(Vector2.Zero, 0.01, 45);
            Assert.That(motion.Deformation(1, 2), Is.EqualTo(Vector2.One));
            motion.Update(new Vector2(100, 100), 0.01, 45);
            motion.Update(Vector2.Zero, -1, 45);
            Assert.That(motion.Velocity, Is.EqualTo(Vector2.Zero));
            motion.Update(new Vector2(float.NaN), 0.01, 45);
            Assert.That(motion.Velocity, Is.EqualTo(Vector2.Zero));
        }

        [TestCase(179, -179, 180)]
        [TestCase(-179, 179, -180)]
        public void TestShortestAngle(float current, float target, float expected)
        {
            Assert.That(CursorMotion.SmoothAngle(current, target, 0.06 * Math.Log(2), 60),
                Is.EqualTo(expected).Within(1e-4));
        }

        [Test]
        public void TestDirectionPersistsAtRest()
        {
            var motion = new CursorMotion();
            motion.Update(Vector2.Zero, 0.01, 0);
            motion.Update(new Vector2(0, 10), 0.01, 0);
            motion.Update(new Vector2(0, 10), 0.01, 0);
            Assert.That(motion.Direction, Is.EqualTo(90));
        }

        [Test]
        public void TestResetClearsDirection()
        {
            var motion = new CursorMotion();
            motion.Update(Vector2.Zero, 0.01, 0);
            motion.Update(new Vector2(0, 10), 0.01, 0);
            Assert.That(motion.Direction, Is.EqualTo(90));

            motion.Reset();

            Assert.That(motion.Direction, Is.Zero);
            Assert.That(motion.Velocity, Is.EqualTo(Vector2.Zero));
        }

        [TestCase(480)]
        [TestCase(768)]
        [TestCase(1440)]
        public void TestMenuSpeedUsesGameplayUnits(float viewportHeight)
        {
            var motion = new CursorMotion();
            const double seconds = 1.0 / 60;
            float menuSpeed = 2000 * viewportHeight / 480;

            for (int i = 0; i <= 60; i++)
                motion.Update(CursorMotion.MenuPosition(new Vector2(menuSpeed * (float)seconds * i, 0), viewportHeight), seconds, 45);

            Assert.That(motion.Velocity.X, Is.EqualTo(2000).Within(0.01));
            Assert.That(motion.Deformation(0.35f, 1.35f).X, Is.EqualTo(1.35f).Within(1e-5));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void TestNonFiniteTimeDoesNotCorruptAngle(double seconds)
        {
            Assert.That(CursorMotion.Smoothing(seconds, 60), Is.Zero);
            Assert.That(CursorMotion.SmoothAngle(90, 180, seconds, 60), Is.EqualTo(90));
        }

        [Test]
        public void TestNonFiniteParametersRemainFinite()
        {
            var motion = new CursorMotion();
            motion.Update(Vector2.Zero, 0.01, double.NaN);
            motion.Update(new Vector2(10), 0.01, double.NaN);
            Assert.That(motion.Deformation(float.NaN, float.NaN), Is.EqualTo(Vector2.One));
            Assert.That(float.IsFinite(CursorMotion.SmoothAngle(float.MaxValue, -float.MaxValue, 0.01, 60)), Is.True);
            Assert.That(CursorMotion.MenuPosition(Vector2.One, float.NaN), Is.EqualTo(Vector2.Zero));
        }
    }
}
