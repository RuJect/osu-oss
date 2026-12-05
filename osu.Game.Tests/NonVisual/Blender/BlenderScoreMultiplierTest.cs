// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Utils;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Tests.NonVisual.Blender
{
    /// <summary>
    /// Blender can present several mods of the same type, so the score multiplier calculator must tolerate them.
    /// </summary>
    [TestFixture]
    public class BlenderScoreMultiplierTest
    {
        [Test]
        public void TestDuplicateModTypesApplySingleMultiplierOnce()
        {
            var calculator = new TestScoreMultiplierCalculator();

            Assert.That(calculator.CalculateFor(new Mod[]
            {
                new OsuModDoubleTime(),
                new OsuModDoubleTime(),
                new OsuModHardRock(),
            }), Is.EqualTo(0.75).Within(Precision.DOUBLE_EPSILON));
        }

        [Test]
        public void TestDuplicateModTypesApplyCombinationMultiplierOnce()
        {
            var calculator = new TestScoreMultiplierCalculator
            {
                CombinationMultiplier = 2,
            };

            Assert.That(calculator.CalculateFor(new Mod[]
            {
                new OsuModDoubleTime(),
                new OsuModDoubleTime(),
                new OsuModHardRock(),
                new OsuModHardRock(),
            }), Is.EqualTo(2).Within(Precision.DOUBLE_EPSILON));
        }

        private class TestScoreMultiplierCalculator : ScoreMultiplierCalculator
        {
            public double? CombinationMultiplier
            {
                set
                {
                    if (value is double multiplier)
                        Combination<OsuModDoubleTime, OsuModHardRock>((_, _) => multiplier);
                }
            }

            public TestScoreMultiplierCalculator()
                : base(new ScoreMultiplierContext(new BeatmapDifficulty()))
            {
                Single<OsuModDoubleTime>(0.5);
                Single<OsuModHardRock>(1.5);
            }
        }
    }
}
