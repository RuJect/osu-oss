// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Game.Configuration;
using osu.Game.Skinning;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRulesetSkins : OsuGameTestScene
    {
        [Test]
        public void TestRulesetSkinsAndNone()
        {
            AddStep("configure skins", () =>
            {
                Game.SpecialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, "osu", SkinInfo.RETRO_SKIN.ToString());
                Game.SpecialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, "mania", SkinInfo.CLASSIC_SKIN.ToString());
            });
            switchRuleset("mania");
            AddAssert("mania uses classic", () => Game.Dependencies.Get<SkinManager>().CurrentSkinInfo.Value.ID == SkinInfo.CLASSIC_SKIN);
            switchRuleset("osu");
            AddAssert("osu uses retro", () => Game.Dependencies.Get<SkinManager>().CurrentSkinInfo.Value.ID == SkinInfo.RETRO_SKIN);
            AddStep("set mania to none", () => Game.SpecialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, "mania", string.Empty));
            switchRuleset("mania");
            AddAssert("none keeps current skin", () => Game.Dependencies.Get<SkinManager>().CurrentSkinInfo.Value.ID == SkinInfo.RETRO_SKIN);
            AddStep("set missing skin", () => Game.SpecialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, "osu", Guid.NewGuid().ToString()));
            switchRuleset("osu");
            AddAssert("missing skin ignored", () => Game.Dependencies.Get<SkinManager>().CurrentSkinInfo.Value.ID == SkinInfo.RETRO_SKIN);
        }

        private void switchRuleset(string shortName)
            => AddStep($"switch to {shortName}", () => Game.Ruleset.Value = Game.AvailableRulesets.Single(r => r.ShortName == shortName));
    }
}
