// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Rulesets;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class ModsSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Mods";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config, IRulesetStore rulesets)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Allow incompatible mods",
                    Current = config.GetBindable<bool>(SpecialSetting.AllowIncompatibleMods),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Allow out-of-range mod settings",
                    HintText = "Adds exact numerical input to local mod sliders. You are responsible for entering values that the game can use.",
                    Current = config.GetBindable<bool>(SpecialSetting.AllowOutOfRangeModSettings),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show system mods",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowSystemMods),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable osu!blender",
                    Current = config.GetBindable<bool>(SpecialSetting.EnableBlender),
                }),
            });

            foreach (var ruleset in rulesets.AvailableRulesets)
            {
                Add(new SettingsItemV2(new RulesetModPresetDropdown(ruleset.ShortName)
                {
                    Caption = $"Default mod preset — {ruleset.Name}",
                    HintText = "Applied on startup and when switching rulesets. None keeps the usual mod selection behaviour.",
                }));
            }
        }
    }
}
