// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Utils;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Utils;

namespace osu.Game.Tests.NonVisual.Blender
{
    /// <summary>
    /// Every selected Blender tile carries the same configuration, so the shared rate must only be applied once.
    /// </summary>
    [TestFixture]
    public class BlenderRateTest
    {
        [Test]
        public void TestRateIsNotCompoundedByMultipleMixMods()
        {
            var mix = new BlenderMixMod
            {
                Configuration = new BlenderConfiguration(new[]
                {
                    new BlenderLayer(new OsuRuleset().RulesetInfo, new Mod[] { new OsuModDoubleTime() }),
                }),
            };

            Assert.That(ModUtils.CalculateRateWithMods(new Mod[] { mix, mix.DeepClone() }), Is.EqualTo(1.5).Within(Precision.DOUBLE_EPSILON));
        }
    }
}
