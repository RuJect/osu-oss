// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Osu;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderRulesetVisibilityTest
    {
        [Test]
        public void TestEnabledByDefaultAndCanBeDisabled()
        {
            using var storage = new TemporaryNativeStorage(nameof(BlenderRulesetVisibilityTest));
            using (var config = new SpecialConfigManager(storage))
            {
                Assert.That(config.Get<bool>(SpecialSetting.EnableBlender), Is.True);
                config.SetValue(SpecialSetting.EnableBlender, false);
            }

            using var reloaded = new SpecialConfigManager(storage);
            Assert.That(reloaded.Get<bool>(SpecialSetting.EnableBlender), Is.False);
        }

        [Test]
        public void TestDisabledBlenderIsFilteredFromAvailableRulesets()
        {
            using var store = new TestRulesetStore(new OsuRuleset().RulesetInfo, new BlenderRuleset().RulesetInfo);
            using var storage = new TemporaryNativeStorage($"{nameof(BlenderRulesetVisibilityTest)}-filter");
            using var config = new SpecialConfigManager(storage);

            store.RulesetFilter = ruleset => config.Get<bool>(SpecialSetting.EnableBlender)
                                              || !ruleset.ShortName.Equals(BlenderRuleset.SHORT_NAME, StringComparison.OrdinalIgnoreCase);

            Assert.That(store.AvailableRulesets.Select(ruleset => ruleset.ShortName), Does.Contain(BlenderRuleset.SHORT_NAME));

            config.SetValue(SpecialSetting.EnableBlender, false);

            Assert.That(store.AvailableRulesets.Select(ruleset => ruleset.ShortName), Does.Not.Contain(BlenderRuleset.SHORT_NAME));
        }

        private class TestRulesetStore : RulesetStore
        {
            private readonly RulesetInfo[] rulesets;

            public TestRulesetStore(params RulesetInfo[] rulesets)
                : base(null, false)
            {
                this.rulesets = rulesets;
            }

            public override IEnumerable<RulesetInfo> AvailableRulesets => FilterRulesets(rulesets);
        }
    }
}
