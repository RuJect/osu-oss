// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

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
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Fisheye distortion",
                    HintText = "Apply a fisheye lens distortion to the playfield. osu! ruleset only.",
                    Current = config.GetBindable<bool>(SpecialSetting.CameraFisheyeEnabled),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Fisheye strength",
                    HintText = "How strongly the playfield is distorted.",
                    Current = config.GetBindable<float>(SpecialSetting.CameraFisheyeStrength),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Perspective tilt",
                    HintText = "Tilt the playfield based on cursor position. osu! ruleset only.",
                    Current = config.GetBindable<bool>(SpecialSetting.CameraTiltEnabled),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Maximum tilt",
                    HintText = "The maximum playfield tilt, in degrees.",
                    Current = config.GetBindable<float>(SpecialSetting.CameraTiltLimit),
                    KeyboardStep = 0.5f,
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Follow cursor",
                    HintText = "Shift the playfield slightly towards the cursor. osu! ruleset only.",
                    Current = config.GetBindable<bool>(SpecialSetting.CameraFollowEnabled),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Spring camera",
                    HintText = "Smooth camera movement instead of following the cursor directly.",
                    Current = config.GetBindable<bool>(SpecialSetting.CameraSpringEnabled),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Follow strength",
                    HintText = "How far the playfield shifts towards the cursor.",
                    Current = config.GetBindable<float>(SpecialSetting.CameraFollowStrength),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Camera spring frequency",
                    HintText = "Frequency of the camera spring, in hertz.",
                    Current = config.GetBindable<double>(SpecialSetting.CameraSpringFrequency),
                    KeyboardStep = 0.1f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Camera spring damping",
                    HintText = "Damping of the camera spring.",
                    Current = config.GetBindable<double>(SpecialSetting.CameraSpringDamping),
                    KeyboardStep = 0.01f,
                }),
            });
        }
    }
}
