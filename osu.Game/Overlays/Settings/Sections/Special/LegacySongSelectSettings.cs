// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    /// <summary>
    /// Appearance options for the song select interface.
    /// </summary>
    public partial class LegacySongSelectSettings : SettingsSubsection
    {
        protected override LocalisableString Header => UserInterfaceStrings.SongSelectAppearanceHeader;

        // so the toggle below is forced on and disabled.
        // They are assigned in load() with the config's bindable directly (not new + BindTo a temporary): framework
        // bindings are weak references, so an unstored temporary bound copy gets garbage-collected and the toggle
        private Bindable<bool> stableSongSelect = null!;

        // The user's real preference for the standalone legacy footer (what is saved to config).
        private Bindable<bool> footerPref = null!;
        private Bindable<bool> modSelectPref = null!;
        private readonly BindableBool modSelectDisplay = new BindableBool();

        // The writeback to footerPref only persists real clicks by the user.
        private readonly BindableBool footerDisplay = new BindableBool();

        // Suppress flag (same pattern as PotatoModeToggleAndRestart / AuraSettings): when syncDisplay() writes
        // footerDisplay.Value programmatically, the change event fires synchronously. Without this flag the writeback
        // below would run while Disabled is still false (it is set afterwards) and overwrite footerPref.
        private bool syncingDisplay;

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            stableSongSelect = config.GetBindable<bool>(SpecialSetting.LegacyFooterUseSkin);
            footerPref = config.GetBindable<bool>(SpecialSetting.LegacySongSelectFooter);
            modSelectPref = config.GetBindable<bool>(SpecialSetting.LegacyModSelect);

            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.LegacySongSelect,
                    Current = config.GetBindable<bool>(SpecialSetting.LegacyFooterUseSkin),
                    HintText = UserInterfaceStrings.LegacySongSelectDescription,
                })
                {
                    Keywords = new[] { @"footer", @"skin", @"song", @"select", @"legacy", @"bottom", @"buttons", @"legacy" },
                },
                new SettingsItemV2(new FormEnumDropdown<LegacySongSelectAspectRatio>
                {
                    Caption = UserInterfaceStrings.LegacySongSelectAspectRatio,
                    Current = config.GetBindable<LegacySongSelectAspectRatio>(SpecialSetting.LegacySongSelectAspectRatio),
                    HintText = UserInterfaceStrings.LegacySongSelectAspectRatioDescription,
                })
                {
                    Keywords = new[] { @"skin", @"aspect", @"ratio", @"16:9", @"16:10", @"letterbox", @"gameplay", @"loading", @"results" },
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.LegacyModSelect,
                    Current = modSelectDisplay,
                    HintText = UserInterfaceStrings.LegacyModSelectDescription,
                })
                {
                    Keywords = new[] { @"mod", @"mods", @"legacy", @"legacy", @"selection", @"dialog" },
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.UseInterFont,
                    Current = config.GetBindable<bool>(SpecialSetting.LegacyFont),
                    HintText = UserInterfaceStrings.UseInterFontDescription,
                })
                {
                    Keywords = new[] { @"font", @"inter", @"typeface", @"legacy", @"legacy", @"song", @"select" },
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.LegacySongSelectFooter,
                    Current = footerDisplay,
                    HintText = UserInterfaceStrings.LegacySongSelectFooterDescription,
                })
                {
                    Keywords = new[] { @"footer", @"legacy", @"legacy", @"bottom", @"buttons", @"song", @"select" },
                },
            };

            stableSongSelect.BindValueChanged(_ => syncDisplay(), true);
            footerPref.BindValueChanged(_ => syncDisplay());
            modSelectPref.BindValueChanged(_ => syncDisplay());
            modSelectDisplay.BindValueChanged(e =>
            {
                if (!syncingDisplay)
                    modSelectPref.Value = e.NewValue;
            });

            // Writeback: only persist when the change came from a real click by the user
            // (not during syncDisplay, which is only possible while the checkbox is not disabled).
            footerDisplay.BindValueChanged(e =>
            {
                if (!syncingDisplay)
                    footerPref.Value = e.NewValue;
            });
        }

        private void syncDisplay()
        {
            syncingDisplay = true;

            bool stableOn = stableSongSelect.Value;

            // Clear Disabled before touching Value, so a locked bindable is never written.
            footerDisplay.Disabled = false;
            footerDisplay.Value = stableOn || footerPref.Value;
            footerDisplay.Disabled = stableOn;

            modSelectDisplay.Disabled = false;
            modSelectDisplay.Value = stableOn || modSelectPref.Value;
            modSelectDisplay.Disabled = stableOn;

            syncingDisplay = false;
        }
    }
}
