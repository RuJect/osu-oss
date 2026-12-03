// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Theming;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class ThemeSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Theme";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            Bindable<bool> aggressiveTinting = config.GetBindable<bool>(SpecialSetting.AggressiveTinting);
            Bindable<bool> glassEffects = config.GetBindable<bool>(SpecialSetting.ThemeGlassEffects);

            SettingsItemV2 aggressiveTintingItem;
            SettingsItemV2 glassEffectsItem;

            AddRange(new Drawable[]
            {
                new ThemeSettings(),
                aggressiveTintingItem = new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Aggressive theme tinting",
                    HintText = "Forces every colour in the selected theme to the theme's main hue. The theme preview updates immediately.",
                    Current = aggressiveTinting,
                }),
                glassEffectsItem = new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable glass effects",
                    HintText = "Allows themes to blur and tint the game content behind panels.",
                    Current = glassEffects,
                }),
            });

            aggressiveTintingItem.ShowRestartRequiredNoteWhenChanged(
                aggressiveTinting,
                value => value == ThemeManager.AggressiveTinting,
                SettingsStrings.RestartRequiredNote);

            glassEffectsItem.ShowRestartRequiredNoteWhenChanged(
                glassEffects,
                value => value == ThemeManager.GlassEffectsAllowed,
                SettingsStrings.RestartRequiredNote);
        }
    }
}
