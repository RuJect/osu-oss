// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Utils;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Utils;

namespace osu.Game.Tests.NonVisual.Blender
{
    /// <summary>
    /// Only actual rate mods affect the shared track.
    /// </summary>
    [TestFixture]
    public class BlenderRateTest
    {
        [Test]
        public void TestRateIsNotCompoundedBySlotsAndNonRateMods()
        {
            var mods = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
            {
                new BlenderLayer(new OsuRuleset().RulesetInfo, new Mod[] { new OsuModDoubleTime(), new OsuModHidden() }),
            }));

            Assert.That(ModUtils.CalculateRateWithMods(mods), Is.EqualTo(1.5).Within(Precision.DOUBLE_EPSILON));
        }
    }
}
