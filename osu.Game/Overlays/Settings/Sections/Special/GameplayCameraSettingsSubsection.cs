// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class GameplayCameraSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Gameplay camera";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsCheckbox
                {
                    LabelText = "Fisheye distortion",
                    Current = config.GetBindable<bool>(SpecialSetting.CameraFisheyeEnabled)
                },
                new SettingsSlider<float>
                {
                    LabelText = "Fisheye strength",
                    Current = config.GetBindable<float>(SpecialSetting.CameraFisheyeStrength), KeyboardStep = 0.01f
                },
                new SettingsCheckbox
                {
                    LabelText = "Perspective tilt", Current = config.GetBindable<bool>(SpecialSetting.CameraTiltEnabled)
                },
                new SettingsSlider<float>
                {
                    LabelText = "Maximum tilt (degrees)",
                    Current = config.GetBindable<float>(SpecialSetting.CameraTiltLimit), KeyboardStep = 0.5f
                },
                new SettingsCheckbox
                {
                    LabelText = "Follow cursor", Current = config.GetBindable<bool>(SpecialSetting.CameraFollowEnabled)
                },
                new SettingsCheckbox
                {
                    LabelText = "Spring camera", Current = config.GetBindable<bool>(SpecialSetting.CameraSpringEnabled)
                },
                new SettingsSlider<float>
                {
                    LabelText = "Follow strength",
                    Current = config.GetBindable<float>(SpecialSetting.CameraFollowStrength), KeyboardStep = 0.01f
                },
                new SettingsSlider<double>
                {
                    LabelText = "Camera spring frequency (Hz)",
                    Current = config.GetBindable<double>(SpecialSetting.CameraSpringFrequency), KeyboardStep = 0.1f
                },
                new SettingsSlider<double>
                {
                    LabelText = "Camera spring damping",
                    Current = config.GetBindable<double>(SpecialSetting.CameraSpringDamping), KeyboardStep = 0.01f
                },
            });
        }
    }
}
