// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Overlays;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;

namespace osu.Game.Tests.Visual.Menus
{
    [HeadlessTest]
    public partial class TestSceneBlenderModOverlay : OsuTestScene
    {
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Green);

        [Resolved]
        private IRulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        [Test]
        public void TestModsConfigureTheMix()
        {
            BlenderModOverlay overlay = null!;

            AddStep("open the Blender mod panel", () =>
            {
                var standard = rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "osu");

                overlay = new BlenderModOverlay(rulesets)
                {
                    Ruleset = { Value = standard },
                    Beatmap = { Value = CreateWorkingBeatmap(standard) },
                };

                Child = overlay;
                overlay.Show();
            });

            AddAssert("starts with the four layer slots", () => overlay.AllAvailableMods.Count() == BlenderConfiguration.MAX_LAYERS);

            AddStep("select layer #1", () => overlay.ChildrenOfType<ModPanel>().Single(panel => panel.Mod.Acronym == "R1").TriggerClick());
            AddUntilStep("first layer selected independently", () => overlay.Selection.Slots[0].Value != null && overlay.Selection.Slots.Skip(1).All(slot => slot.Value == null));
            AddUntilStep("selection opens a ruleset dropdown", () => overlay.ChildrenOfType<SettingsDropdown<RulesetInfo>>().Any());
            AddUntilStep("catalog includes the active ruleset's mods", () => overlay.AllAvailableMods.Any(state => state.Mod.Acronym == "DT"));

            AddStep("select layer #2", () => overlay.ChildrenOfType<ModPanel>().Single(panel => panel.Mod.Acronym == "R2").TriggerClick());
            AddUntilStep("second layer is different", () => overlay.Selection.Slots[1].Value != null && overlay.Selection.Slots[1].Value != overlay.Selection.Slots[0].Value);
            AddUntilStep("Double Time has one mod tile", () => overlay.AllAvailableMods.Count(state => state.Mod.Acronym == "DT") == 1);

            AddStep("select the shared Double Time", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "DT").Active.Value = true);
            AddUntilStep("Double Time is enabled on both layers", () => overlay.Selection.Snapshot().Layers.All(layer => layer.Mods.Any(mod => mod.Acronym == "DT")));

            AddStep("use the Deselect All action", () => overlay.DeselectAll());
            AddUntilStep("all layers and mods are cleared", () => overlay.Selection.Snapshot().Layers.Count == 0 && overlay.AllAvailableMods.Count() == BlenderConfiguration.MAX_LAYERS);
        }

        [Test]
        public void TestIncompatibleModsCanBeSelectedWhenAllowed()
        {
            BlenderModOverlay overlay = null!;

            AddStep("allow incompatible mods", () => specialConfig.SetValue(SpecialSetting.AllowIncompatibleMods, true));

            AddStep("open the Blender mod panel", () =>
            {
                var standard = rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "osu");

                overlay = new BlenderModOverlay(rulesets)
                {
                    Ruleset = { Value = standard },
                    Beatmap = { Value = CreateWorkingBeatmap(standard) },
                };

                Child = overlay;
                overlay.Show();
            });

            AddUntilStep("layer slots are present", () => overlay.ChildrenOfType<ModPanel>().Any(panel => panel.Mod.Acronym == "R1"));
            AddStep("select layer #1", () => overlay.ChildrenOfType<ModPanel>().Single(panel => panel.Mod.Acronym == "R1").TriggerClick());
            AddUntilStep("catalog includes the active ruleset's mods", () => overlay.AllAvailableMods.Any(state => state.Mod.Acronym == "DT"));

            AddStep("select Double Time", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "DT").Active.Value = true);
            AddUntilStep("Double Time selected", () => overlay.Selection.Snapshot().Layers.Single().Mods.Any(mod => mod.Acronym == "DT"));

            AddStep("select Half Time", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "HT").Active.Value = true);
            AddUntilStep("both rate mods are selected", () =>
            {
                var mods = overlay.Selection.Snapshot().Layers.Single().Mods.Select(mod => mod.Acronym).ToArray();
                return mods.Contains("DT") && mods.Contains("HT");
            });

            AddStep("restore the setting", () => specialConfig.SetValue(SpecialSetting.AllowIncompatibleMods, false));
        }
    }
}
