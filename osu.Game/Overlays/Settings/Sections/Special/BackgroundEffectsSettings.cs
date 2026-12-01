// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class BackgroundEffectsSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Background Effects";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsCheckbox
                {
                    LabelText = "Enable background flashes",
                    TooltipText = "Pulse the beatmap background to the beat in song select and gameplay.",
                    Current = config.GetBindable<bool>(SpecialSetting.BackgroundFlashEnabled),
                },
                new SettingsPercentageSlider<float>
                {
                    LabelText = "Flash intensity",
                    TooltipText = "The peak brightness of a background flash.",
                    Current = config.GetBindable<float>(SpecialSetting.BackgroundFlashIntensity),
                    KeyboardStep = 0.01f,
                },
                new SettingsSlider<double>
                {
                    LabelText = "Flash duration (ms)",
                    TooltipText = "How long a background flash takes to fade out.",
                    Current = config.GetBindable<double>(SpecialSetting.BackgroundFlashDuration),
                    KeyboardStep = 10,
                },
                new SettingsPercentageSlider<float>
                {
                    LabelText = "Flash sharpness",
                    TooltipText = "Higher values make the flash hit faster and keep the glow tighter.",
                    Current = config.GetBindable<float>(SpecialSetting.BackgroundFlashSharpness),
                    KeyboardStep = 0.01f,
                },
                new SettingsEnumDropdown<BackgroundFlashTrigger>
                {
                    LabelText = "Flash trigger",
                    Current = config.GetBindable<BackgroundFlashTrigger>(SpecialSetting.BackgroundFlashTrigger),
                },
            });
        }
    }
}
