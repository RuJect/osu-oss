// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Game.Configuration;

namespace osu.Game.Graphics.Cursor
{
    public enum CursorTrailColourMode
    {
        Skin,
        Solid,
        Gradient,
    }

    public enum CursorTrailGradientMode
    {
        PerPart,
        AlongTrail,
    }

    public enum CursorTrailGradientDirection
    {
        Horizontal,
        Vertical,
        Diagonal,
    }

    public enum CursorTrailBlendMode
    {
        Skin,
        Normal,
        Additive,
    }

    public enum CursorTrailOverrideMode
    {
        Skin,
        Enabled,
        Disabled,
    }

    public enum CursorTrailOriginMode
    {
        Skin,
        Centre,
        TopLeft,
    }

    /// <summary>
    /// Appearance settings applied on top of every cursor trail effect.
    /// </summary>
    public class CursorTrailSettings
    {
        public readonly Bindable<bool> Enabled = new BindableBool(true);
        public readonly Bindable<string> EffectId = new Bindable<string>(CursorTrailEffectRegistry.SKIN);
        public readonly Bindable<CursorTrailColourMode> ColourMode = new Bindable<CursorTrailColourMode>();
        public readonly Bindable<Colour4> PrimaryColour = new Bindable<Colour4>(Colour4.White);
        public readonly Bindable<Colour4> SecondaryColour = new Bindable<Colour4>(Colour4.White);
        public readonly Bindable<CursorTrailGradientMode> GradientMode = new Bindable<CursorTrailGradientMode>();
        public readonly Bindable<CursorTrailGradientDirection> GradientDirection = new Bindable<CursorTrailGradientDirection>();
        public readonly Bindable<float> Opacity = new BindableFloat(1);
        public readonly Bindable<float> Length = new BindableFloat(1);
        public readonly Bindable<float> Density = new BindableFloat(1);
        public readonly Bindable<float> PartScale = new BindableFloat(1);
        public readonly Bindable<float> FadeExponent = new BindableFloat(1);
        public readonly Bindable<CursorTrailBlendMode> BlendMode = new Bindable<CursorTrailBlendMode>();
        public readonly Bindable<CursorTrailOverrideMode> RotationMode = new Bindable<CursorTrailOverrideMode>();
        public readonly Bindable<CursorTrailOriginMode> OriginMode = new Bindable<CursorTrailOriginMode>();
        public readonly Bindable<CursorTrailOverrideMode> InterpolateMovementsMode = new Bindable<CursorTrailOverrideMode>();
        public readonly Bindable<CursorTrailOverrideMode> AvoidNearCursorMode = new Bindable<CursorTrailOverrideMode>();

        /// <summary>
        /// Raised when a setting that does not require rebuilding the trail has changed.
        /// </summary>
        public event Action? AppearanceChanged;

        public CursorTrailSettings(SpecialConfigManager config)
        {
            config.BindWith(SpecialSetting.CursorTrailEnabled, Enabled);
            config.BindWith(SpecialSetting.CursorTrailEffect, EffectId);
            config.BindWith(SpecialSetting.CursorTrailColourMode, ColourMode);
            config.BindWith(SpecialSetting.CursorTrailPrimaryColour, PrimaryColour);
            config.BindWith(SpecialSetting.CursorTrailSecondaryColour, SecondaryColour);
            config.BindWith(SpecialSetting.CursorTrailGradientMode, GradientMode);
            config.BindWith(SpecialSetting.CursorTrailGradientDirection, GradientDirection);
            config.BindWith(SpecialSetting.CursorTrailOpacity, Opacity);
            config.BindWith(SpecialSetting.CursorTrailLength, Length);
            config.BindWith(SpecialSetting.CursorTrailDensity, Density);
            config.BindWith(SpecialSetting.CursorTrailPartScale, PartScale);
            config.BindWith(SpecialSetting.CursorTrailFadeExponent, FadeExponent);
            config.BindWith(SpecialSetting.CursorTrailBlendMode, BlendMode);
            config.BindWith(SpecialSetting.CursorTrailRotationMode, RotationMode);
            config.BindWith(SpecialSetting.CursorTrailOrigin, OriginMode);
            config.BindWith(SpecialSetting.CursorTrailInterpolateMovements, InterpolateMovementsMode);
            config.BindWith(SpecialSetting.CursorTrailAvoidNearCursor, AvoidNearCursorMode);

            registerAppearance(ColourMode);
            registerAppearance(PrimaryColour);
            registerAppearance(SecondaryColour);
            registerAppearance(GradientMode);
            registerAppearance(GradientDirection);
            registerAppearance(Opacity);
            registerAppearance(Length);
            registerAppearance(Density);
            registerAppearance(PartScale);
            registerAppearance(FadeExponent);
            registerAppearance(RotationMode);
            registerAppearance(OriginMode);
            registerAppearance(InterpolateMovementsMode);
            registerAppearance(AvoidNearCursorMode);
        }

        private void registerAppearance<T>(Bindable<T> bindable)
            => bindable.BindValueChanged(_ => AppearanceChanged?.Invoke());

        /// <summary>
        /// Applies every appearance setting to <paramref name="trail"/>.
        /// </summary>
        public void ApplyTo(CursorTrail trail)
        {
            trail.Opacity = Opacity.Value;
            trail.FadeDurationMultiplier = Length.Value;
            trail.DensityMultiplier = Density.Value;
            trail.PartScaleMultiplier = PartScale.Value;
            trail.FadeExponentMultiplier = FadeExponent.Value;

            trail.AllowPartRotationOverride = RotationMode.Value switch
            {
                CursorTrailOverrideMode.Enabled => true,
                CursorTrailOverrideMode.Disabled => false,
                _ => null,
            };

            trail.InterpolateMovementsOverride = InterpolateMovementsMode.Value switch
            {
                CursorTrailOverrideMode.Enabled => true,
                CursorTrailOverrideMode.Disabled => false,
                _ => null,
            };

            trail.AvoidDrawingNearCursorOverride = AvoidNearCursorMode.Value switch
            {
                CursorTrailOverrideMode.Enabled => true,
                CursorTrailOverrideMode.Disabled => false,
                _ => null,
            };

            trail.TrailOriginOverride = OriginMode.Value switch
            {
                CursorTrailOriginMode.Centre => Anchor.Centre,
                CursorTrailOriginMode.TopLeft => Anchor.TopLeft,
                _ => null,
            };

            trail.BlendingOverride = BlendMode.Value switch
            {
                CursorTrailBlendMode.Normal => BlendingParameters.Mixture,
                CursorTrailBlendMode.Additive => BlendingParameters.Additive,
                _ => null,
            };

            applyColours(trail);
        }

        private void applyColours(CursorTrail trail)
        {
            trail.UseEffectColours = ColourMode.Value == CursorTrailColourMode.Skin;

            switch (ColourMode.Value)
            {
                case CursorTrailColourMode.Solid:
                    trail.GradientStart = null;
                    trail.GradientEnd = null;
                    trail.Colour = PrimaryColour.Value;
                    break;

                case CursorTrailColourMode.Gradient:
                    if (GradientMode.Value == CursorTrailGradientMode.AlongTrail)
                    {
                        trail.Colour = Colour4.White;
                        trail.GradientStart = PrimaryColour.Value;
                        trail.GradientEnd = SecondaryColour.Value;
                    }
                    else
                    {
                        trail.GradientStart = null;
                        trail.GradientEnd = null;
                        trail.Colour = createPerPartGradient(PrimaryColour.Value, SecondaryColour.Value, GradientDirection.Value);
                    }

                    break;

                default:
                    trail.GradientStart = null;
                    trail.GradientEnd = null;
                    trail.Colour = Colour4.White;
                    break;
            }
        }

        private static ColourInfo createPerPartGradient(Colour4 first, Colour4 second, CursorTrailGradientDirection direction)
        {
            switch (direction)
            {
                case CursorTrailGradientDirection.Vertical:
                    return ColourInfo.GradientVertical(first, second);

                case CursorTrailGradientDirection.Diagonal:
                    Colour4 middle = lerp(first.ToLinear(), second.ToLinear(), 0.5f).ToSRGB();

                    return new ColourInfo
                    {
                        TopLeft = first,
                        BottomLeft = middle,
                        TopRight = middle,
                        BottomRight = second,
                        HasSingleColour = false,
                    };

                default:
                    return ColourInfo.GradientHorizontal(first, second);
            }
        }

        private static Colour4 lerp(Colour4 start, Colour4 end, float t)
            => new Colour4(
                start.R + (end.R - start.R) * t,
                start.G + (end.G - start.G) * t,
                start.B + (end.B - start.B) * t,
                start.A + (end.A - start.A) * t);
    }
}
