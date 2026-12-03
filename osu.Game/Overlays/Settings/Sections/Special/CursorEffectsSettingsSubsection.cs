// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class CursorEffectsSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Cursor effects";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Velocity deformation",
                    HintText = "Stretch the cursor while it moves quickly.",
                    Current = config.GetBindable<bool>(SpecialSetting.CursorDeformationEnabled),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Deformation strength",
                    HintText = "How strongly cursor movement stretches the cursor.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorDeformationStrength),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Maximum stretch",
                    HintText = "The maximum amount the cursor can be stretched.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorDeformationLimit),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Deformation smoothing",
                    HintText = "How quickly the deformation follows cursor movement, in milliseconds.",
                    Current = config.GetBindable<double>(SpecialSetting.CursorDeformationSmoothing),
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorRotationMode>
                {
                    Caption = "Cursor rotation",
                    HintText = "Rotate the cursor while it moves, or leave rotation to the skin.",
                    Current = config.GetBindable<CursorRotationMode>(SpecialSetting.CursorRotationMode),
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Rotation smoothing",
                    HintText = "How quickly cursor rotation follows movement, in milliseconds.",
                    Current = config.GetBindable<double>(SpecialSetting.CursorRotationSmoothing),
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorScalingMode>
                {
                    Caption = "Click scaling",
                    HintText = "Scale the cursor when it is held, or leave scaling to the skin.",
                    Current = config.GetBindable<CursorScalingMode>(SpecialSetting.CursorScalingMode),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Held cursor scale",
                    HintText = "The cursor scale applied while a button is held.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorPressedScale),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Cursor spring frequency",
                    HintText = "Frequency of the elastic cursor scaling spring, in hertz.",
                    Current = config.GetBindable<double>(SpecialSetting.CursorSpringFrequency),
                    KeyboardStep = 0.1f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Cursor spring damping",
                    HintText = "Damping of the elastic cursor scaling spring.",
                    Current = config.GetBindable<double>(SpecialSetting.CursorSpringDamping),
                    KeyboardStep = 0.01f,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Ripple duration",
                    HintText = "How long a click ripple takes to fade out, in milliseconds.",
                    Current = config.GetBindable<double>(SpecialSetting.CursorRippleDuration),
                    KeyboardStep = 10,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Ripple size",
                    HintText = "Multiplier applied to the size of click ripples.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorRippleSize),
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Ripple thickness",
                    HintText = "Thickness of click ripples in osu! pixels.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorRippleThickness),
                    KeyboardStep = 0.5f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Ripple opacity",
                    HintText = "Overall opacity of click ripples.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorRippleOpacity),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
            });
        }
    }
}
