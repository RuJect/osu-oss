// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Configuration;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Online.API;
using osu.Game.Scoring;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Tests.Mods
{
    [TestFixture]
    public class UnrestrictedModSettingsTest
    {
        [Test]
        public void TestNumericValueAndRestore()
        {
            var value = new BindableDouble(1.5) { MinValue = 1, MaxValue = 2, Precision = 0.01 };
            Assert.That(UnrestrictedModSettings.TrySet(value, "3.125"), Is.True);
            Assert.That(value.Value, Is.EqualTo(3.125));
            Assert.That(UnrestrictedModSettings.IsOutsideRange(value), Is.True);
            Assert.That(UnrestrictedModSettings.TrySet(value, "NaN"), Is.False);
            UnrestrictedModSettings.Restore(value);
            Assert.That(value.Value, Is.EqualTo(2));
            Assert.That(value.Precision, Is.EqualTo(0.01));
        }

        [Test]
        public void TestLocalModRoundTripAndStockDecode()
        {
            var mod = new OsuModDoubleTime();
            Assert.That(UnrestrictedModSettings.TrySet(mod.SpeedChange, "3.125"), Is.True);
            Assert.That(((OsuModDoubleTime)mod.DeepClone()).SpeedChange.Value, Is.EqualTo(3.125));

            var configured = new APIMod(mod);
            var ruleset = new OsuRuleset();
            var restored = (OsuModDoubleTime)ruleset.ResolveLocalConfiguredMods(new[] { configured })[0];
            Assert.That(restored.SpeedChange.Value, Is.EqualTo(3.125));
            Assert.That(UnrestrictedModSettings.IsOutsideRange(restored), Is.True);
            Assert.That(((OsuModDoubleTime)configured.ToMod(ruleset)).SpeedChange.Value, Is.EqualTo(2));
        }

        [Test]
        public void TestDifficultyValueAndRestore()
        {
            var value = new DifficultyBindable { ExtendedMaxValue = 11 };
            Assert.That(UnrestrictedModSettings.TrySet(value, "-2.25"), Is.True);
            Assert.That(value.Value, Is.EqualTo(-2.25f));
            UnrestrictedModSettings.Restore(value);
            Assert.That(value.Value, Is.Zero);

            value.ExtendedLimits.Value = true;
            Assert.That(UnrestrictedModSettings.TrySet(value, "10.5"), Is.True);
            Assert.That(UnrestrictedModSettings.IsOutsideRange(value), Is.False);
            value.ExtendedLimits.Value = false;
            Assert.That(UnrestrictedModSettings.IsOutsideRange(value), Is.True);
        }
    }
}
