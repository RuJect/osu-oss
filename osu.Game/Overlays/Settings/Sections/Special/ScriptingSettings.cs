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
        private Bindable<bool> scriptingEnabled = null!;
        private Bindable<bool> allowClrAccess = null!;
        private SettingsButtonV2 consoleButton = null!;
        private SettingsButtonV2 scriptsFolderButton = null!;

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config, OsuGame? game, Storage storage)
        {
            this.game = game;

            scriptingEnabled = config.GetBindable<bool>(SpecialConfigManager.ScriptingEnabledSetting);
            allowClrAccess = config.GetBindable<bool>(SpecialConfigManager.AllowClrAccessSetting);

            SettingsItemV2 scriptingEnabledItem;

            AddRange(new Drawable[]
            {
                scriptingEnabledItem = new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable JavaScript scripting",
                    HintText = "Allow scripts to run. Turning this off stops any running scripts.",
                    Current = scriptingEnabled,
                }),
                new SettingsItemV2(new FormCheckBox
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
                    CanBeShown = { Value = RuntimeInfo.IsDesktop },
                    Action = () => SpecialStorage.GetRoot(storage).PresentFileExternally(SpecialStorage.SCRIPTS_FOLDER),
                },
            });

            if (game?.IntegrityModeActive == true)
            {
                // Leave the persisted values intact so they apply again when Integrity Mode is off.
                scriptingEnabled.Disabled = true;
                allowClrAccess.Disabled = true;

                scriptingEnabledItem.Note.Value = new SettingsNote.Data("Scripting is unavailable in Integrity Mode.", SettingsNote.Type.Informational);
            }

            scriptingEnabled.BindValueChanged(_ => updateAvailability());
            updateAvailability();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (game == null)
                return;

            game.OnLoadComplete += _ => updateAvailability();
            updateAvailability();
        }

        private void updateAvailability()
        {
            bool available = scriptingEnabled.Value && game?.IntegrityModeActive != true;

            allowClrAccess.Disabled = !available;
            consoleButton.Enabled.Value = available && game?.ToggleScriptingConsole != null;
            scriptsFolderButton.Enabled.Value = available;
        }
    }
}
