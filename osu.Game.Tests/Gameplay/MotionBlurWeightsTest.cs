// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Tests.Gameplay
{
    public class MotionBlurWeightsTest
    {
        [Test]
        public void TestDanserDefaultWeightsAreNormalisedAndSymmetric()
        {
            float[] weights = MotionBlurWeights.Calculate(MotionBlurWeights.DANSER_BLEND_FRAMES, MotionBlurBlendFunction.GaussSymmetric, MotionBlurWeights.DANSER_GAUSS_MULTIPLIER);

            Assert.That(weights, Has.Length.EqualTo(MotionBlurWeights.DANSER_BLEND_FRAMES));
            Assert.That(weights.Sum(), Is.EqualTo(1).Within(1e-5));

            for (int i = 0; i < weights.Length; i++)
                Assert.That(weights[i], Is.EqualTo(weights[weights.Length - 1 - i]).Within(1e-6));
        }

        [Test]
        public void TestGaussWeightsFavourNewestSample()
        {
            float[] weights = MotionBlurWeights.Calculate(24, MotionBlurBlendFunction.Gauss, 1.5f);

            for (int i = 1; i < weights.Length; i++)
                Assert.That(weights[i], Is.GreaterThan(weights[i - 1]));
        }

        [Test]
        public void TestFlatWeightsAreUniform()
        {
            float[] weights = MotionBlurWeights.Calculate(16, MotionBlurBlendFunction.Flat, 1.5f);

            foreach (float weight in weights)
                Assert.That(weight, Is.EqualTo(1f / weights.Length).Within(1e-6));
        }

        [Test]
        public void TestWindowMatchesDanserDefaults()
        {
            Assert.That(MotionBlurWeights.CalculateWindow(24, 60, 16), Is.EqualTo(23.0 / 960).Within(1e-12));
        }

        [Test]
        public void TestSampleOffsets()
        {
            Assert.That(MotionBlurWeights.GetSampleTimeOffset(23, 24, 60, 16), Is.EqualTo(0));
            Assert.That(MotionBlurWeights.GetSampleTimeOffset(0, 24, 60, 16), Is.EqualTo(-23.0 / 960).Within(1e-12));
        }
    }
}
