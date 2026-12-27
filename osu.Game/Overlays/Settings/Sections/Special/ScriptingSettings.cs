// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.IO;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class ScriptingSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Scripting";

        private OsuGame? game;
        private Bindable<bool>? scriptingEnabled;
        private Bindable<bool>? allowClrAccess;
        private SettingsItemV2? allowClrItem;
        private SettingsButtonV2? consoleButton;
        private SettingsButtonV2? scriptsFolderButton;

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config, OsuGame? game, Storage storage)
        {
            this.game = game;

            if (game?.IntegrityModeActive == true)
                return;

            scriptingEnabled = config.GetBindable<bool>(SpecialConfigManager.ScriptingEnabledSetting);
            allowClrAccess = config.GetBindable<bool>(SpecialConfigManager.AllowClrAccessSetting);

            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable JavaScript scripting",
                    HintText = "Allow scripts to run. Turning this off stops any running scripts.",
                    Current = scriptingEnabled,
                }),
                allowClrItem = new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Allow scripts to use .NET (CLR)",
                    HintText = "Lets scripts call arbitrary .NET code. Turning this off stops any running scripts. Only enable this if you trust every script.",
                    Current = allowClrAccess,
                }),
                consoleButton = new SettingsButtonV2
                {
                    Text = "Open scripting console",
                    TooltipText = "Open the script editor and output console. Also bound to Ctrl+F4 on desktop.",
                    Action = () => game?.ToggleScriptingConsole?.Invoke(),
                },
                scriptsFolderButton = new SettingsButtonV2
                {
                    Text = "Open scripts folder",
                    Action = () => SpecialStorage.GetRoot(storage).PresentFileExternally(SpecialStorage.SCRIPTS_FOLDER),
                },
            });

            scriptingEnabled.BindValueChanged(_ => updateAvailability());
            updateAvailability();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (game == null || scriptingEnabled == null)
                return;

            game.OnLoadComplete += _ => updateAvailability();
            updateAvailability();
        }

        private void updateAvailability()
        {
            if (scriptingEnabled == null || allowClrAccess == null || allowClrItem == null || consoleButton == null || scriptsFolderButton == null)
                return;

            bool available = scriptingEnabled.Value && game?.IntegrityModeActive != true;

            allowClrAccess.Disabled = !available;
            setShown(allowClrItem, available);
            setShown(consoleButton, available);
            setShown(scriptsFolderButton, available && RuntimeInfo.IsDesktop);

            consoleButton.Enabled.Value = available && game?.ToggleScriptingConsole != null;
            scriptsFolderButton.Enabled.Value = available;
        }

        private static void setShown(SettingsItemV2 item, bool shown)
        {
            item.CanBeShown.Value = shown;

            if (!item.IsLoaded)
            {
                // Avoid a flash of hidden settings while the subsection is still loading.
                item.Alpha = shown ? 1 : 0;
                return;
            }

            if (shown)
                item.Show();
            else
                item.Hide();
        }

        private static void setShown(SettingsButtonV2 button, bool shown)
        {
            button.CanBeShown.Value = shown;

            if (!button.IsLoaded)
            {
                button.Alpha = shown ? 1 : 0;
                return;
            }

            if (shown)
                button.Show();
            else
                button.Hide();
        }
    }
}
