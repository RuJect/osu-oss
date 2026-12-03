// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class GameplaySettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Gameplay";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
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
                    Caption = "Show system mods",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowSystemMods),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Allow skipping break times",
                    Current = config.GetBindable<bool>(SpecialSetting.AllowBreakSkip),
                }),
                new SettingsItemV2(new FormEnumDropdown<AutoSkipMode>
                {
                    Caption = "Automatically skip",
                    Current = config.GetBindable<AutoSkipMode>(SpecialSetting.AutoSkip),
                }),
            });
        }
    }
}
