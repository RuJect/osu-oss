// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class CursorTrailSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Cursor Trail";

        private readonly Bindable<CursorTrailEffect> selectedEffect = new Bindable<CursorTrailEffect>();
        private readonly BindableList<CursorTrailEffect> availableEffects = new BindableList<CursorTrailEffect>();

        private CursorTrailEffectRegistry registry = null!;
        private Bindable<string> configEffect = null!;

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config, CursorTrailEffectRegistry registry)
        {
            this.registry = registry;

            configEffect = config.GetBindable<string>(SpecialSetting.CursorTrailEffect);
            selectedEffect.Default = registry.GetOrDefault(configEffect.Default);

            if (string.IsNullOrWhiteSpace(configEffect.Value))
                configEffect.SetDefault();

            selectedEffect.Value = registry.GetOrDefault(configEffect.Value);

            selectedEffect.ValueChanged += onSelectedEffectChanged;

            configEffect.ValueChanged += onConfigEffectChanged;

            registry.EffectsChanged += refreshEffects;
            refreshEffects();

            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Use custom settings",
                    HintText = "Apply the effect and appearance settings below. When disabled, gameplay uses the stock osu! cursor trail and the menu trail is hidden.",
                    Current = config.GetBindable<bool>(SpecialSetting.CursorTrailEnabled),
                }),
                new SettingsItemV2(new FormDropdown<CursorTrailEffect>
                {
                    Caption = "Effect",
                    HintText = "The style of the cursor trail.",
                    Current = selectedEffect,
                    ItemSource = availableEffects,
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailColourMode>
                {
                    Caption = "Colour mode",
                    HintText = "Leave the trail's colours untouched, use a single colour, or use a gradient.",
                    Current = config.GetBindable<CursorTrailColourMode>(SpecialSetting.CursorTrailColourMode),
                }),
                new SettingsItemV2(new FormColour
                {
                    Caption = "Primary colour",
                    HintText = "The main trail colour.",
                    Current = config.GetBindable<Colour4>(SpecialSetting.CursorTrailPrimaryColour),
                }),
                new SettingsItemV2(new FormColour
                {
                    Caption = "Secondary colour",
                    HintText = "The second colour used by gradients.",
                    Current = config.GetBindable<Colour4>(SpecialSetting.CursorTrailSecondaryColour),
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailGradientMode>
                {
                    Caption = "Gradient mode",
                    HintText = "Apply the gradient within each trail part, or along the whole trail.",
                    Current = config.GetBindable<CursorTrailGradientMode>(SpecialSetting.CursorTrailGradientMode),
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailGradientDirection>
                {
                    Caption = "Gradient direction",
                    HintText = "PerPart only. On ribbons, Horizontal follows the trail and Vertical crosses its width.",
                    Current = config.GetBindable<CursorTrailGradientDirection>(SpecialSetting.CursorTrailGradientDirection),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Opacity",
                    HintText = "Overall trail opacity.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorTrailOpacity),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Length",
                    HintText = "Multiplier applied to the trail fade duration.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorTrailLength),
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Density",
                    HintText = "Higher values place trail parts closer together.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorTrailDensity),
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Part size",
                    HintText = "Multiplier applied to the size of trail parts.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorTrailPartScale),
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailBlendMode>
                {
                    Caption = "Blending",
                    HintText = "How the trail is blended into the scene.",
                    Current = config.GetBindable<CursorTrailBlendMode>(SpecialSetting.CursorTrailBlendMode),
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailOverrideMode>
                {
                    Caption = "Rotate with cursor",
                    HintText = "Whether trail parts follow the cursor's rotation.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(SpecialSetting.CursorTrailRotationMode),
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailOriginMode>
                {
                    Caption = "Part origin",
                    HintText = "The point of each trail part used to position it.",
                    Current = config.GetBindable<CursorTrailOriginMode>(SpecialSetting.CursorTrailOrigin),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Fade exponent",
                    HintText = "Multiplier applied to the trail fade curve.",
                    Current = config.GetBindable<float>(SpecialSetting.CursorTrailFadeExponent),
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailOverrideMode>
                {
                    Caption = "Smooth movements",
                    HintText = "Interpolate mouse movements when placing trail parts.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(SpecialSetting.CursorTrailInterpolateMovements),
                }),
                new SettingsItemV2(new FormEnumDropdown<CursorTrailOverrideMode>
                {
                    Caption = "Clear near cursor",
                    HintText = "Avoid drawing trail parts directly underneath the cursor.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(SpecialSetting.CursorTrailAvoidNearCursor),
                }),
            });
        }

        private void onSelectedEffectChanged(ValueChangedEvent<CursorTrailEffect> e)
        {
            if (e.NewValue != null)
                configEffect.Value = e.NewValue.Id;
        }

        private void onConfigEffectChanged(ValueChangedEvent<string> e)
        {
            CursorTrailEffect effect = registry.GetOrDefault(e.NewValue);

            if (!ReferenceEquals(selectedEffect.Value, effect))
                selectedEffect.Value = effect;
        }

        private void refreshEffects()
        {
            availableEffects.Clear();

            foreach (CursorTrailEffect effect in registry.All)
                availableEffects.Add(effect);

            if (!availableEffects.Contains(selectedEffect.Value))
                selectedEffect.Value = registry.GetOrDefault(configEffect.Value);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (registry != null)
                registry.EffectsChanged -= refreshEffects;

            selectedEffect.ValueChanged -= onSelectedEffectChanged;

            if (configEffect != null)
                configEffect.ValueChanged -= onConfigEffectChanged;

            base.Dispose(isDisposing);
        }
    }
}
