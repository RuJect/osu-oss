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
using osu.Game.Utils;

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

            AddStep("enforce normal mod compatibility", () => specialConfig.SetValue(SpecialSetting.AllowIncompatibleMods, false));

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
            AddAssert("both slots are compatible under the normal gameplay check", () =>
                overlay.SelectedMods.Value.Count == 2 && ModUtils.CheckValidForGameplay(overlay.SelectedMods.Value, out _));

            AddUntilStep("Double Time has one mod tile", () => overlay.AllAvailableMods.Count(state => state.Mod.Acronym == "DT") == 1);

            AddStep("select the shared Double Time", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "DT").Active.Value = true);
            AddUntilStep("Double Time is enabled on both layers", () => overlay.Selection.Snapshot().Layers.All(layer => layer.Mods.Any(mod => mod.Acronym == "DT")));

            AddUntilStep("Half Time is visually marked incompatible", () =>
                overlay.ChildrenOfType<IncompatibilityDisplayingModPanel>()
                       .Any(panel => panel.Mod.Acronym == "HT" && panel.IsIncompatible));

            AddAssert("slots and the shared mod are compatible", () =>
                overlay.SelectedMods.Value.Count == 3 && ModUtils.CheckValidForGameplay(overlay.SelectedMods.Value, out _));

            AddStep("set playfield opacity on the first slot", () =>
            {
                var section = overlay.ChildrenOfType<ModCustomisationSection>().Single(s => s.Mod.Acronym == "R1");
                section.ChildrenOfType<SettingsPercentageSlider<float>>().Single().Current.Value = 0.5f;
            });

            AddAssert("opacity is set on that slot only", () =>
                overlay.Selection.Snapshot().Layers.Select(layer => layer.PlayfieldOpacity).SequenceEqual(new[] { 0.5f, 1f }));

            AddStep("swap the two rulesets from the first dropdown", () =>
            {
                var section = overlay.ChildrenOfType<ModCustomisationSection>().Single(s => s.Mod.Acronym == "R1");
                var dropdown = section.ChildrenOfType<SettingsDropdown<RulesetInfo>>().Single();

                Assert.That(dropdown.Items, Is.EquivalentTo(rulesets.AvailableRulesets.OfType<RulesetInfo>()
                                                                     .Where(ruleset => ruleset.ShortName != BlenderRuleset.SHORT_NAME)));

                dropdown.Current.Value = overlay.Selection.Slots[1].Value!;
            });

            AddUntilStep("both dropdowns show their swapped rulesets", () =>
                overlay.ChildrenOfType<ModCustomisationSection>().Where(s => s.Mod.Acronym is "R1" or "R2")
                       .Select(s => s.ChildrenOfType<SettingsDropdown<RulesetInfo>>().Single().Current.Value)
                       .SequenceEqual(overlay.Selection.Slots.Take(2).Select(slot => slot.Value)));

            AddAssert("Double Time stayed selected on both rulesets", () =>
                overlay.Selection.Snapshot().Layers.All(layer => layer.Mods.Any(mod => mod.Acronym == "DT")));

            AddAssert("opacity stays with the slot", () => overlay.Selection.Snapshot().Layers[0].PlayfieldOpacity == 0.5f);

            AddStep("restore detached mods as when returning from gameplay", () =>
            {
                var saved = overlay.SelectedMods.Value.Select(mod => mod.DeepClone()).ToArray();
                overlay.SelectedMods.Value = saved;
            });

            AddUntilStep("cloned mods preserve both slots and shared Double Time", () =>
                overlay.SelectedMods.Value.Count == 3 && overlay.Selection.Snapshot().Layers.All(layer => layer.Mods.Any(mod => mod.Acronym == "DT")));

            AddStep("deselect only layer #1", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "R1").Active.Value = false);
            AddUntilStep("layer #2 remains selected", () => overlay.Selection.Slots[0].Value == null && overlay.Selection.Slots[1].Value != null);

            AddStep("use the Deselect All action", () => overlay.DeselectAll());
            AddUntilStep("all layers and mods are cleared", () => overlay.Selection.Snapshot().Layers.Count == 0 && overlay.AllAvailableMods.Count() == BlenderConfiguration.MAX_LAYERS);
        }

        [Test]
        public void TestAutomationModsAreSelectedPerLayer()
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

            AddStep("choose osu and catch layers", () =>
            {
                overlay.Selection.Slots[0].Value = rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "osu");
                overlay.Selection.Slots[1].Value = rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "fruits");
            });

            AddUntilStep("Relax has one tile per layer", () =>
                overlay.AllAvailableMods.Count(state => state.Mod.Acronym == "RX") == 2);

            AddStep("select osu Relax", () =>
                overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "RX" && state.Mod.Name.Contains("(osu!)")).Active.Value = true);

            AddUntilStep("only osu Relax is selected", () =>
            {
                var layers = overlay.Selection.Snapshot().Layers;

                return layers.Single(layer => layer.Ruleset.ShortName == "osu").Mods.Any(mod => mod.Acronym == "RX")
                       && layers.Single(layer => layer.Ruleset.ShortName == "fruits").Mods.All(mod => mod.Acronym != "RX");
            });

            AddAssert("only osu Relax tile is active", () =>
                overlay.AllAvailableMods.Count(state => state.Mod.Acronym == "RX" && state.Active.Value) == 1);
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
                string[] mods = overlay.Selection.Snapshot().Layers.Single().Mods.Select(mod => mod.Acronym).ToArray();
                return mods.Contains("DT") && mods.Contains("HT");
            });

            AddStep("restore the setting", () => specialConfig.SetValue(SpecialSetting.AllowIncompatibleMods, false));
        }
    }
}
