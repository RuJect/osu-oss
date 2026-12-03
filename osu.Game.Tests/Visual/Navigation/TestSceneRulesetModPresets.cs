// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRulesetModPresets : OsuGameTestScene
    {
        [Test]
        public void TestSwitchingAndFirstOpeningApplyPreset()
        {
            Guid presetId = Guid.NewGuid();
            AddStep("create default preset", () =>
            {
                Game.Realm.Write(r => r.Add(new ModPreset
                {
                    ID = presetId,
                    Name = "Default hidden",
                    Ruleset = r.All<RulesetInfo>().Single(info => info.ShortName == "osu"),
                    Mods = new Mod[] { new OsuModHidden() },
                }));
                Game.SpecialConfig.SetRulesetDefault(SpecialSetting.DefaultModPresets, "osu", presetId.ToString());
            });
            switchRuleset("mania");
            switchRuleset("osu");
            AddAssert("default selected", () => string.Join(",", Game.CurrentMods.Select(m => m.Acronym)), () => Is.EqualTo("HD"));
            AddStep("clear mods", () => Game.ClearMods());
            AddStep("open mod selection while mods are locked", () =>
            {
                Game.SelectedMods.Disabled = true;
                Game.NotifyModSelectionOpening();
                Game.SelectedMods.Disabled = false;
            });
            AddAssert("mods stay unchanged while locked", () => Game.CurrentMods.Count == 0);
            AddStep("first unlocked mod select opening", () => Game.NotifyModSelectionOpening());
            AddAssert("first opening applies default", () => Game.CurrentMods.SingleOrDefault() is OsuModHidden);
            AddStep("clear mods again", () => Game.ClearMods());
            AddStep("later mod select opening", () => Game.NotifyModSelectionOpening());
            AddAssert("later opening keeps manual selection", () => Game.CurrentMods.Count == 0);
            AddStep("delete preset", () => Game.Realm.Write(r => r.Find<ModPreset>(presetId)!.DeletePending = true));
            switchRuleset("mania");
            switchRuleset("osu");
            AddAssert("deleted preset ignored", () => Game.CurrentMods.Count == 0);
        }

        private void switchRuleset(string shortName)
            => AddStep($"switch to {shortName}", () => Game.Ruleset.Value = Game.AvailableRulesets.Single(r => r.ShortName == shortName));
    }
}
