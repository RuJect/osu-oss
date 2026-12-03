// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Game.Configuration;

namespace osu.Game.Graphics.Cursor
{
    public enum TrailMotionBlurBlendMode
    {
        Normal,
        Additive,
    }

    /// <summary>
    /// Tuning settings for <see cref="TrailMotionBlurContainer"/>.
    /// </summary>
    public class TrailMotionBlurSettings
    {
        /// <summary>
        /// The largest number of display frames which can be blended together.
        /// </summary>
        public const int MAX_FRAMES = 32;

        public readonly BindableBool Enabled = new BindableBool();

        public readonly BindableInt Frames = new BindableInt(MotionBlurWeights.DANSER_BLEND_FRAMES)
        {
            MinValue = 2,
            MaxValue = MAX_FRAMES,
        };

        public readonly Bindable<MotionBlurBlendFunction> BlendFunction = new Bindable<MotionBlurBlendFunction>(MotionBlurBlendFunction.GaussSymmetric);

        public readonly BindableFloat GaussMultiplier = new BindableFloat(MotionBlurWeights.DANSER_GAUSS_MULTIPLIER)
        {
            MinValue = 0,
            MaxValue = 10,
            Precision = 0.01f,
        };

        public readonly BindableFloat Opacity = new BindableFloat(1)
        {
            MinValue = 0,
            MaxValue = 1,
            Precision = 0.01f,
        };

        public readonly Bindable<TrailMotionBlurBlendMode> BlendMode = new Bindable<TrailMotionBlurBlendMode>(TrailMotionBlurBlendMode.Additive);

        /// <summary>
        /// Raised when a setting which affects the rendered trail blur changes.
        /// </summary>
        public event Action? SettingsChanged;

        public TrailMotionBlurSettings(SpecialConfigManager config)
        {
            config.BindWith(SpecialSetting.CursorTrailMotionBlurEnabled, Enabled);
            config.BindWith(SpecialSetting.CursorTrailMotionBlurFrames, Frames);
            config.BindWith(SpecialSetting.CursorTrailMotionBlurBlendFunction, BlendFunction);
            config.BindWith(SpecialSetting.CursorTrailMotionBlurGaussMultiplier, GaussMultiplier);
            config.BindWith(SpecialSetting.CursorTrailMotionBlurOpacity, Opacity);
            config.BindWith(SpecialSetting.CursorTrailMotionBlurBlendMode, BlendMode);

            Enabled.BindValueChanged(_ => SettingsChanged?.Invoke());
            Frames.BindValueChanged(_ => SettingsChanged?.Invoke());
            BlendFunction.BindValueChanged(_ => SettingsChanged?.Invoke());
            GaussMultiplier.BindValueChanged(_ => SettingsChanged?.Invoke());
            Opacity.BindValueChanged(_ => SettingsChanged?.Invoke());
            BlendMode.BindValueChanged(_ => SettingsChanged?.Invoke());
        }
    }
}
