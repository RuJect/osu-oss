// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class VisualEffectsSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Visual Effects";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Parallax during gameplay",
                    HintText = "Moves the beatmap background with the cursor during gameplay.",
                    Current = config.GetBindable<bool>(SpecialSetting.GameplayParallax),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable background flashes",
                    HintText = "Pulse the beatmap background to the beat in song select and gameplay.",
                    Current = config.GetBindable<bool>(SpecialSetting.BackgroundFlashEnabled),
                }),
                new SettingsItemV2(new FormEnumDropdown<BackgroundFlashTrigger>
                {
                    Caption = "Flash trigger",
                    Current = config.GetBindable<BackgroundFlashTrigger>(SpecialSetting.BackgroundFlashTrigger),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Flash intensity",
                    HintText = "The peak brightness of a background flash.",
                    Current = config.GetBindable<float>(SpecialSetting.BackgroundFlashIntensity),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Flash duration (ms)",
                    HintText = "How long a background flash takes to fade out.",
                    Current = config.GetBindable<double>(SpecialSetting.BackgroundFlashDuration),
                    KeyboardStep = 10,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Flash sharpness",
                    HintText = "Higher values make the flash hit faster and keep the glow tighter.",
                    Current = config.GetBindable<float>(SpecialSetting.BackgroundFlashSharpness),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
            });
        }
    }
}
