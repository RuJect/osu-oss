// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Rulesets.Configuration;
using osu.Game.Rulesets.Osu.Configuration;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class CursorEffectsConfigTest
    {
        [Test]
        public void TestSharedRippleSwitch()
        {
            using var config = new OsuRulesetConfigManager(null, new OsuRuleset().RulesetInfo);
            var menu = ((ICursorEffectsConfig)config).ShowCursorRipples;
            Assert.That(menu.Value, Is.True);
            config.SetValue(OsuRulesetSetting.ShowCursorRipples, false);
            Assert.That(menu.Value, Is.False);
            menu.Value = true;
            Assert.That(config.Get<bool>(OsuRulesetSetting.ShowCursorRipples), Is.True);
        }

        [Test]
        public void TestRippleSwitchDefaultMatchesForkDefaults()
        {
            using var config = new OsuRulesetConfigManager(null, new OsuRuleset().RulesetInfo, forkDefaultsEnabled: false);
            Assert.That(((ICursorEffectsConfig)config).ShowCursorRipples.Value, Is.False);
        }
    }
}
