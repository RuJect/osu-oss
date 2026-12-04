// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class InterfaceLayoutSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Layout";

        [BackgroundDependencyLoader(true)]
        private void load(SpecialConfigManager config, OsuGame? game)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormEnumDropdown<ToolbarPosition>
                {
                    Caption = "Toolbar position",
                    Current = config.GetBindable<ToolbarPosition>(SpecialSetting.ToolbarPosition),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Invert toolbar contents",
                    Current = config.GetBindable<bool>(SpecialSetting.InvertToolbar),
                }),
                new SettingsItemV2(new FormEnumDropdown<SettingsPanelPosition>
                {
                    Caption = "Settings panel position",
                    Current = config.GetBindable<SettingsPanelPosition>(SpecialSetting.SettingsPanelPosition),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Icon-only settings sidebar",
                    HintText = "Show only section icons in the settings sidebar.",
                    Current = config.GetBindable<bool>(SpecialSetting.IconOnlySettingsSidebar),
                }),
            });

            if (game?.Toolbar is Toolbar.Toolbar toolbar)
                Add(new ToolbarLayoutEditor(toolbar));
        }
    }
}
