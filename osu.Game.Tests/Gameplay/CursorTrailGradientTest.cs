// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Tests.Gameplay
{
    public class CursorTrailGradientTest
    {
        [Test]
        public void TestHorizontalRibbonGradient()
        {
            var colours = ColourInfo.GradientHorizontal(Colour4.Red, Colour4.Blue);
            var first = CursorTrail.SampleRibbonEdge(colours, 0, 48);
            var turn = CursorTrail.SampleRibbonEdge(colours, 48, 48);
            var repeat = CursorTrail.SampleRibbonEdge(colours, 96, 48);

            Assert.That(first.Left, Is.EqualTo(first.Right));
            Assert.That(turn.Left, Is.EqualTo(turn.Right));
            Assert.That(turn.Left, Is.Not.EqualTo(first.Left));
            Assert.That(repeat, Is.EqualTo(first));
        }

        [Test]
        public void TestVerticalRibbonGradient()
        {
            var colours = ColourInfo.GradientVertical(Colour4.Red, Colour4.Blue);
            var first = CursorTrail.SampleRibbonEdge(colours, 0, 48);
            var turn = CursorTrail.SampleRibbonEdge(colours, 48, 48);

            Assert.That(first.Left, Is.Not.EqualTo(first.Right));
            Assert.That(turn, Is.EqualTo(first));
        }

        [Test]
        public void TestDiagonalRibbonGradient()
        {
            var colours = new ColourInfo
            {
                TopLeft = Colour4.Red,
                TopRight = Colour4.Purple,
                BottomLeft = Colour4.Purple,
                BottomRight = Colour4.Blue,
            };
            var start = CursorTrail.SampleRibbonEdge(colours, 0, 48);
            var end = CursorTrail.SampleRibbonEdge(colours, 48, 48);

            Assert.That(start.Left, Is.Not.EqualTo(end.Left));
            Assert.That(start.Right.R, Is.EqualTo(end.Left.R).Within(1e-6f));
            Assert.That(start.Right.G, Is.EqualTo(end.Left.G).Within(1e-6f));
            Assert.That(start.Right.B, Is.EqualTo(end.Left.B).Within(1e-6f));
            Assert.That(end.Right, Is.Not.EqualTo(start.Right));
        }

        [TestCase(0, 100, 0, 2, 0)]
        [TestCase(20, 100, 1, 2, 0.2f)]
        [TestCase(150, 100, 2, 2, 1)]
        [TestCase(0, 0, 1, 2, 0.5f)]
        [TestCase(0, 0, 0, 0, 0)]
        public void TestAlongTrailProgress(float distance, float length, double samples, double sampleSpan, float expected)
            => Assert.That(CursorTrail.AlongTrailProgress(distance, length, samples, sampleSpan), Is.EqualTo(expected));
    }
}
