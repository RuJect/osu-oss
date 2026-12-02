// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class NotificationSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Notifications";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormEnumDropdown<NotificationPanelPosition>
                {
                    Caption = "Notification panel position",
                    Current = config.GetBindable<NotificationPanelPosition>(SpecialSetting.NotificationPanelPosition),
                }),
                new SettingsItemV2(new FormEnumDropdown<NotificationDisplayPosition>
                {
                    Caption = "Notification display position",
                    Current = config.GetBindable<NotificationDisplayPosition>(SpecialSetting.NotificationDisplayPosition),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Mute pop-up notifications",
                    Current = config.GetBindable<bool>(SpecialSetting.MuteToastNotifications),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Notification transparency",
                    Current = config.GetBindable<bool>(SpecialSetting.NotificationTransparency),
                }),
            });
        }
    }
}
