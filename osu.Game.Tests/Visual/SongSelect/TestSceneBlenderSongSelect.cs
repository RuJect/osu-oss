// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneBlenderSongSelect : SongSelectTestScene
    {
        static TestSceneBlenderSongSelect()
        {
            // Ensure the Blender assembly is loaded before the ruleset store discovers rulesets from the app domain.
            _ = typeof(BlenderRuleset);
        }

        [Test]
        public void TestCreateAndApplyBlenderPreset()
        {
            const string preset_name = "Two layer mix";
            BlenderModOverlay overlay() => this.ChildrenOfType<BlenderModOverlay>().Single();
            ModPresetPanel? presetPanel() => overlay().ChildrenOfType<ModPresetPanel>()
                                                      .SingleOrDefault(panel => panel.Title.ToString() == preset_name);

            AddStep("select Blender ruleset", () => Ruleset.Value = Rulesets.AvailableRulesets.Single(ruleset => ruleset.ShortName == BlenderRuleset.SHORT_NAME));
            LoadSongSelect();

            AddStep("open the Blender mod overlay", () => overlay().Show());
            AddUntilStep("personal presets column is present", () => overlay().ChildrenOfType<AddPresetButton>().Any(button => button.IsLoaded));

            AddStep("configure osu!catch and osu! layers with their own Relax mods", () =>
            {
                RulesetInfo catchRuleset = Rulesets.AvailableRulesets.Single(ruleset => ruleset.ShortName == "fruits");
                RulesetInfo osu = Rulesets.AvailableRulesets.Single(ruleset => ruleset.ShortName == "osu");
                overlay().SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
                {
                    new BlenderLayer(catchRuleset, new Mod[]
                    {
                        new CatchModRelax(),
                        new CatchModDoubleTime { SpeedChange = { Value = 1.25 } },
                    }, 0.5f),
                    new BlenderLayer(osu, new Mod[]
                    {
                        new OsuModRelax(),
                        new OsuModDoubleTime { SpeedChange = { Value = 1.25 } },
                    }, 0.75f),
                }));
            });

            AddUntilStep("mix is selected", () => overlay().SelectedMods.Value.Count == 5);
            AddStep("start creating preset", () => overlay().ChildrenOfType<AddPresetButton>().Single().TriggerClick());
            AddUntilStep("create popover is present", () => this.ChildrenOfType<AddPresetPopover>().Any(popover => popover.IsLoaded && popover.IsPresent));
            AddStep("name and save preset", () =>
            {
                var popover = this.ChildrenOfType<AddPresetPopover>().Single();
                popover.ChildrenOfType<LabelledTextBox>().First().Current.Value = preset_name;
                popover.ChildrenOfType<ShearedButton>().Single(button => button.Text.Equals(ModSelectOverlayStrings.AddPreset)).TriggerClick();
            });

            AddUntilStep("saved mix is recognised as active", () => presetPanel()?.Active.Value == true);
            AddStep("toggle the preset off", () => presetPanel()!.Toggle());
            AddUntilStep("selection clears", () => overlay().SelectedMods.Value.Count == 0 && !presetPanel()!.Active.Value);
            AddStep("reapply the saved mix", () => presetPanel()!.Toggle());

            AddUntilStep("preset is active again", () => presetPanel()?.Active.Value == true);
            AddAssert("original layer order, opacities and mods are restored", () =>
            {
                var layers = overlay().Selection.Snapshot().Layers;
                return layers.Select(layer => layer.Ruleset.ShortName).SequenceEqual(new[] { "fruits", "osu" })
                       && layers.Select(layer => layer.PlayfieldOpacity).SequenceEqual(new[] { 0.5f, 0.75f })
                       && layers[0].Mods.OfType<CatchModRelax>().Any()
                       && layers[1].Mods.OfType<OsuModRelax>().Any()
                       && layers.All(layer => layer.Mods.OfType<ModDoubleTime>().Single().SpeedChange.Value == 1.25);
            });
        }

        [Test]
        public void TestModSelectOverlayFollowsRuleset()
        {
            LoadSongSelect();

            AddAssert("Blender available", () => Rulesets.AvailableRulesets.OfType<RulesetInfo>().Any(ruleset => ruleset.ShortName == BlenderRuleset.SHORT_NAME));
            AddStep("open the stock mod overlay", () => this.ChildrenOfType<UserModSelectOverlay>().Single().Show());
            AddUntilStep("stock mod overlay is open", () => this.ChildrenOfType<UserModSelectOverlay>()
                                                              .Any(overlay => overlay.State.Value == Visibility.Visible));

            AddStep("select Blender ruleset", () => Ruleset.Value = Rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == BlenderRuleset.SHORT_NAME));
            AddUntilStep("Blender mod overlay remains open", () => this.ChildrenOfType<BlenderModOverlay>()
                                                                      .Any(overlay => overlay.State.Value == Visibility.Visible));

            AddStep("select osu! ruleset", () => Ruleset.Value = Rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "osu"));
            AddUntilStep("stock mod overlay remains open", () => this.ChildrenOfType<UserModSelectOverlay>()
                                                                     .Any(overlay => overlay is not BlenderModOverlay && overlay.State.Value == Visibility.Visible));
            AddUntilStep("Blender mod overlay removed", () => !this.ChildrenOfType<BlenderModOverlay>().Any());
        }
    }
}
