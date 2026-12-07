// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.Auth;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class BanchoAuthorizationSettings : SettingsSubsection
    {
        protected override LocalisableString Header => SpecialSettingsStrings.BanchoAuthorizationHeader;

        [BackgroundDependencyLoader(true)]
        private void load(SpecialConfigManager config, IAuthBlobProvisioner? provisioner, IDialogOverlay? dialogOverlay)
        {
            var authMode = config.GetBindable<AuthMode>(SpecialSetting.AuthMode);

            // The signer is installed before the game host is created, so a change only takes
            // effect on the next launch.
            var item = new SettingsItemV2(new AuthModeDropdown
            {
                Caption = SpecialSettingsStrings.AuthModeLabel,
                HintText = SpecialSettingsStrings.AuthModeTooltip,
                Current = authMode,
            });

            item.ShowRestartRequiredNoteWhenChanged(authMode, authMode.Value, SettingsStrings.RestartRequiredNote);
            Add(item);

            Add(createNote(SpecialSettingsStrings.BanchoAuthorizationInfo));

            bool redownloadAvailable = provisioner != null;

            Add(new DangerousSettingsButtonV2
            {
                Text = SpecialSettingsStrings.ClearAuthFiles,
                TooltipText = redownloadAvailable ? SpecialSettingsStrings.ClearAuthFilesTooltip : SpecialSettingsStrings.ClearAuthFilesUnavailable,
                Enabled = { Value = redownloadAvailable },
                Action = () =>
                {
                    if (provisioner == null)
                        return;

                    dialogOverlay?.Push(new ConfirmDialog(
                        SpecialSettingsStrings.ClearAuthFilesConfirmation,
                        provisioner.Redownload));
                },
            });

            if (!redownloadAvailable)
                Add(createNote(SpecialSettingsStrings.ClearAuthFilesUnavailable));
        }

        private static Container createNote(LocalisableString message) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Padding = SettingsPanel.CONTENT_PADDING,
            Child = new SettingsNote
            {
                RelativeSizeAxes = Axes.X,
                Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                Current = { Value = new SettingsNote.Data(message, SettingsNote.Type.Informational) },
            },
        };

        private partial class AuthModeDropdown : FormDropdown<AuthMode>
        {
            public AuthModeDropdown()
            {
                Items = Enum.GetValues<AuthMode>();
            }

            protected override LocalisableString GenerateItemText(AuthMode item) => item.GetLocalisableDescription();
        }
    }
}
