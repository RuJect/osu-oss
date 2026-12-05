// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.Server;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class IntegrityModeSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Integrity Mode";

        [BackgroundDependencyLoader(true)]
        private void load(SpecialConfigManager config, OsuGame? game, IServerManager? serverManager)
        {
            bool requiredByServer = serverManager?.ActiveServer.Value.Capabilities.RequiresIntegrityMode == true;
            bool startupActive = game?.IntegrityModeActive ?? false;

            FormCheckBox checkBox;
            SettingsItemV2 item;

            if (requiredByServer)
            {
                // The server requirement cannot be turned off by the user, so show the mode as
                // enabled without writing to the persisted user setting.
                checkBox = new FormCheckBox
                {
                    Caption = "Integrity Mode",
                    HintText = "The active server requires Integrity Mode. Plugins and JavaScript are disabled for this session.",
                    Current = new BindableBool(true) { Disabled = true },
                };

                item = new SettingsItemV2(checkBox)
                {
                    ShowRevertToDefaultButton = false,
                    Note = { Value = new SettingsNote.Data("Required by the active server.", SettingsNote.Type.Informational) },
                };
            }
            else
            {
                Bindable<bool> userSetting = config.GetBindable<bool>(SpecialSetting.IntegrityMode);

                checkBox = new FormCheckBox
                {
                    Caption = "Integrity Mode",
                    HintText = "Starts the game without loading plugins or the JavaScript runtime. Requires a restart.",
                    Current = userSetting,
                };

                item = new SettingsItemV2(checkBox);
                item.ShowRestartRequiredNoteWhenChanged(userSetting, startupActive, SettingsStrings.RestartRequiredNote);
            }

            Add(item);
        }
    }
}
