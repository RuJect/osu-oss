// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;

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
        private void load(OsuConfigManager config, CursorTrailEffectRegistry registry)
        {
            this.registry = registry;

            configEffect = config.GetBindable<string>(OsuSetting.CursorTrailEffect);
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
                new SettingsCheckbox
                {
                    LabelText = "Use custom settings",
                    TooltipText = "Apply the effect and appearance settings below. When disabled, gameplay uses the stock osu! cursor trail and the menu trail is hidden.",
                    Current = config.GetBindable<bool>(OsuSetting.CursorTrailEnabled),
                },
                new SettingsDropdown<CursorTrailEffect>
                {
                    LabelText = "Effect",
                    TooltipText = "The style of the cursor trail.",
                    Current = selectedEffect,
                    ItemSource = availableEffects,
                },
                new SettingsEnumDropdown<CursorTrailColourMode>
                {
                    LabelText = "Colour mode",
                    TooltipText = "Leave the trail's colours untouched, use a single colour, or use a gradient.",
                    Current = config.GetBindable<CursorTrailColourMode>(OsuSetting.CursorTrailColourMode),
                },
                new SettingsColour
                {
                    LabelText = "Primary colour",
                    TooltipText = "The main trail colour.",
                    Current = config.GetBindable<Colour4>(OsuSetting.CursorTrailPrimaryColour),
                },
                new SettingsColour
                {
                    LabelText = "Secondary colour",
                    TooltipText = "The second colour used by gradients.",
                    Current = config.GetBindable<Colour4>(OsuSetting.CursorTrailSecondaryColour),
                },
                new SettingsEnumDropdown<CursorTrailGradientMode>
                {
                    LabelText = "Gradient mode",
                    TooltipText = "Apply the gradient within each trail part, or along the whole trail.",
                    Current = config.GetBindable<CursorTrailGradientMode>(OsuSetting.CursorTrailGradientMode),
                },
                new SettingsEnumDropdown<CursorTrailGradientDirection>
                {
                    LabelText = "Gradient direction",
                    TooltipText = "PerPart only. On ribbons, Horizontal follows the trail and Vertical crosses its width.",
                    Current = config.GetBindable<CursorTrailGradientDirection>(OsuSetting.CursorTrailGradientDirection),
                },
                new SettingsPercentageSlider<float>
                {
                    LabelText = "Opacity",
                    TooltipText = "Overall trail opacity.",
                    Current = config.GetBindable<float>(OsuSetting.CursorTrailOpacity),
                    KeyboardStep = 0.01f,
                },
                new SettingsSlider<float>
                {
                    LabelText = "Length",
                    TooltipText = "Multiplier applied to the trail fade duration.",
                    Current = config.GetBindable<float>(OsuSetting.CursorTrailLength),
                    KeyboardStep = 0.05f,
                },
                new SettingsSlider<float>
                {
                    LabelText = "Density",
                    TooltipText = "Higher values place trail parts closer together.",
                    Current = config.GetBindable<float>(OsuSetting.CursorTrailDensity),
                    KeyboardStep = 0.05f,
                },
                new SettingsSlider<float>
                {
                    LabelText = "Part size",
                    TooltipText = "Multiplier applied to the size of trail parts.",
                    Current = config.GetBindable<float>(OsuSetting.CursorTrailPartScale),
                    KeyboardStep = 0.05f,
                },
                new SettingsEnumDropdown<CursorTrailBlendMode>
                {
                    LabelText = "Blending",
                    TooltipText = "How the trail is blended into the scene.",
                    Current = config.GetBindable<CursorTrailBlendMode>(OsuSetting.CursorTrailBlendMode),
                },
                new SettingsEnumDropdown<CursorTrailOverrideMode>
                {
                    LabelText = "Rotate with cursor",
                    TooltipText = "Whether trail parts follow the cursor's rotation.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(OsuSetting.CursorTrailRotationMode),
                },
                new SettingsEnumDropdown<CursorTrailOriginMode>
                {
                    LabelText = "Part origin",
                    TooltipText = "The point of each trail part used to position it.",
                    Current = config.GetBindable<CursorTrailOriginMode>(OsuSetting.CursorTrailOrigin),
                },
                new SettingsSlider<float>
                {
                    LabelText = "Fade exponent",
                    TooltipText = "Multiplier applied to the trail fade curve.",
                    Current = config.GetBindable<float>(OsuSetting.CursorTrailFadeExponent),
                    KeyboardStep = 0.05f,
                },
                new SettingsEnumDropdown<CursorTrailOverrideMode>
                {
                    LabelText = "Smooth movements",
                    TooltipText = "Interpolate mouse movements when placing trail parts.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(OsuSetting.CursorTrailInterpolateMovements),
                },
                new SettingsEnumDropdown<CursorTrailOverrideMode>
                {
                    LabelText = "Clear near cursor",
                    TooltipText = "Avoid drawing trail parts directly underneath the cursor.",
                    Current = config.GetBindable<CursorTrailOverrideMode>(OsuSetting.CursorTrailAvoidNearCursor),
                },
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
