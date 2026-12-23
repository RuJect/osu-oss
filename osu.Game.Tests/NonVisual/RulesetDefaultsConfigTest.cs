// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Testing;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RulesetDefaultsConfigTest
    {
        [Test]
        public void TestDefaultsPersistIndependentlyAndCanBeCleared()
        {
            using var storage = new TemporarySpecialStorage("ruleset-defaults");
            using (var config = storage.CreateConfigManager())
            {
                Assert.That(config.GetRulesetDefault(SpecialSetting.DefaultModPresets, "osu"), Is.Empty);
                config.SetRulesetDefault(SpecialSetting.DefaultModPresets, "osu", "preset-one");
                config.SetRulesetDefault(SpecialSetting.DefaultModPresets, "mania", "preset-two");
                config.SetRulesetDefault(SpecialSetting.DefaultModPresets, "osu", string.Empty);
                config.SetRulesetDefault(SpecialSetting.RulesetSkins, "mania", "skin-one");
            }

            using var reloaded = storage.CreateConfigManager();
            Assert.That(reloaded.GetRulesetDefault(SpecialSetting.DefaultModPresets, "osu"), Is.Empty);
            Assert.That(reloaded.GetRulesetDefault(SpecialSetting.DefaultModPresets, "mania"), Is.EqualTo("preset-two"));
            Assert.That(reloaded.GetRulesetDefault(SpecialSetting.RulesetSkins, "mania"), Is.EqualTo("skin-one"));
        }

        [TestCase("invalid json")]
        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("{\"osu\":null}")]
        public void TestMalformedConfigFallsBackToNone(string json)
        {
            using var storage = new TemporarySpecialStorage("ruleset-defaults-invalid");
            using var config = storage.CreateConfigManager();
            config.SetValue(SpecialSetting.DefaultModPresets, json);
            Assert.That(config.GetRulesetDefault(SpecialSetting.DefaultModPresets, "osu"), Is.Empty);
            config.SetRulesetDefault(SpecialSetting.DefaultModPresets, "osu", "preset");
            Assert.That(config.GetRulesetDefault(SpecialSetting.DefaultModPresets, "osu"), Is.EqualTo("preset"));
        }
    }
}
