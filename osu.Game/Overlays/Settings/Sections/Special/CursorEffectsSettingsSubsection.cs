// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Configuration;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class CursorEffectsSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Cursor effects";
        private readonly Bindable<bool> showRipples = new BindableBool();

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config, IRulesetConfigCache configs, IRulesetStore store)
        {
            var ruleset = store.GetRuleset("osu");
            if (ruleset != null && configs.GetConfigFor(ruleset.CreateInstance()) is ICursorEffectsConfig effects)
                showRipples.BindTo(effects.ShowCursorRipples);

            AddRange(new Drawable[]
            {
                new SettingsCheckbox
                {
                    LabelText = "Velocity deformation",
                    Current = config.GetBindable<bool>(SpecialSetting.CursorDeformationEnabled)
                },
                new SettingsSlider<float>
                {
                    LabelText = "Deformation strength",
                    Current = config.GetBindable<float>(SpecialSetting.CursorDeformationStrength), KeyboardStep = 0.01f
                },
                new SettingsSlider<float>
                {
                    LabelText = "Maximum stretch",
                    Current = config.GetBindable<float>(SpecialSetting.CursorDeformationLimit), KeyboardStep = 0.01f
                },
                new SettingsSlider<double>
                {
                    LabelText = "Deformation smoothing (ms)",
                    Current = config.GetBindable<double>(SpecialSetting.CursorDeformationSmoothing), KeyboardStep = 1
                },
                new SettingsEnumDropdown<CursorRotationMode>
                {
                    LabelText = "Cursor rotation",
                    Current = config.GetBindable<CursorRotationMode>(SpecialSetting.CursorRotationMode)
                },
                new SettingsSlider<double>
                {
                    LabelText = "Rotation smoothing (ms)",
                    Current = config.GetBindable<double>(SpecialSetting.CursorRotationSmoothing), KeyboardStep = 1
                },
                new SettingsEnumDropdown<CursorScalingMode>
                {
                    LabelText = "Click scaling",
                    Current = config.GetBindable<CursorScalingMode>(SpecialSetting.CursorScalingMode)
                },
                new SettingsSlider<float>
                {
                    LabelText = "Held cursor scale",
                    Current = config.GetBindable<float>(SpecialSetting.CursorPressedScale), KeyboardStep = 0.01f
                },
                new SettingsSlider<double>
                {
                    LabelText = "Cursor spring frequency (Hz)",
                    Current = config.GetBindable<double>(SpecialSetting.CursorSpringFrequency), KeyboardStep = 0.1f
                },
                new SettingsSlider<double>
                {
                    LabelText = "Cursor spring damping",
                    Current = config.GetBindable<double>(SpecialSetting.CursorSpringDamping), KeyboardStep = 0.01f
                },
                new SettingsCheckbox { LabelText = "Click ripples", Current = showRipples },
                new SettingsSlider<double>
                {
                    LabelText = "Ripple duration (ms)",
                    Current = config.GetBindable<double>(SpecialSetting.CursorRippleDuration), KeyboardStep = 10
                },
                new SettingsSlider<float>
                {
                    LabelText = "Ripple size", Current = config.GetBindable<float>(SpecialSetting.CursorRippleSize),
                    KeyboardStep = 0.05f
                },
                new SettingsSlider<float>
                {
                    LabelText = "Ripple thickness",
                    Current = config.GetBindable<float>(SpecialSetting.CursorRippleThickness), KeyboardStep = 0.5f
                },
                new SettingsPercentageSlider<float>
                {
                    LabelText = "Ripple opacity",
                    Current = config.GetBindable<float>(SpecialSetting.CursorRippleOpacity), KeyboardStep = 0.01f
                },
            });
        }
    }
}
