// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class SkinningSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Skins";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Use skin cursor",
                    HintText = "Replaces the menu cursor with the cursor from your skin.",
                    Current = config.GetBindable<bool>(SpecialSetting.UseSkinCursor),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Use skin mod icons",
                    HintText = "Use mod icons from the current skin when available.",
                    Current = config.GetBindable<bool>(SpecialSetting.UseSkinModIcons),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show beatmap skin download button",
                    HintText = "Show a download button for beatmaps that include a custom skin.",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowBeatmapSkinDownloadButton),
                }),
            });
        }
    }
}
