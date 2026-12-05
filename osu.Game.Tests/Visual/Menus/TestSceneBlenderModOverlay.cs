// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Testing;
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

        [Test]
        public void TestMagicModsConfigureTheVanillaCatalog()
        {
            var selection = new BlenderSelection();
            selection.Active.Value = true;
            BlenderModOverlay overlay = null!;

            AddStep("open the vanilla mod panel for Blender", () =>
            {
                var standard = rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.OnlineID == 0);
                overlay = new BlenderModOverlay(selection, rulesets)
                {
                    Ruleset = { Value = standard },
                    Beatmap = { Value = CreateWorkingBeatmap(standard) },
                };
                Children = new Drawable[] { overlay, overlay.CreateFooterContent() };
                overlay.Show();
            });

            AddAssert("starts with the four ruleset mods", () => overlay.AllAvailableMods.Count() == 4);
            AddStep("select Ruleset #1", () => overlay.ChildrenOfType<ModPanel>().Single(panel => panel.Mod.Acronym == "R1").TriggerClick());
            AddUntilStep("first ruleset selected independently", () => selection.Slots[0].Value != null && selection.Slots.Skip(1).All(slot => slot.Value == null));
            AddUntilStep("selection opens a ruleset dropdown", () => overlay.ChildrenOfType<SettingsDropdown<RulesetInfo>>().Any());
            AddUntilStep("catalog includes the active ruleset's mods", () => overlay.AllAvailableMods.Any(state => state.Mod.Acronym == "DT"));

            AddStep("select Ruleset #2", () => overlay.ChildrenOfType<ModPanel>().Single(panel => panel.Mod.Acronym == "R2").TriggerClick());
            AddUntilStep("second ruleset is different", () => selection.Slots[1].Value != null && selection.Slots[1].Value != selection.Slots[0].Value);
            AddUntilStep("Double Time has one mod tile", () => overlay.AllAvailableMods.Count(state => state.Mod.Acronym == "DT") == 1);
            AddStep("select the shared Double Time", () => overlay.AllAvailableMods.Single(state => state.Mod.Acronym == "DT").Active.Value = true);
            AddAssert("Double Time is enabled on both layers", () => selection.Snapshot().All(layer => layer.Mods.Any(mod => mod.Acronym == "DT")));

            AddStep("use the vanilla Deselect All action", () => overlay.DeselectAll());
            AddUntilStep("all layers and gameplay mods are cleared", () => selection.Snapshot().Length == 0 && overlay.AllAvailableMods.Count() == 4);
        }
    }
}
