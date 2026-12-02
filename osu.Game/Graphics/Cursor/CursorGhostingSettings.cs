// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Game.Configuration;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Tuning settings for <see cref="CursorGhosting"/>.
    /// </summary>
    public class CursorGhostingSettings
    {
        public readonly BindableBool Enabled = new BindableBool();

        public readonly BindableInt Oversample = new BindableInt(MotionBlurWeights.DANSER_OVERSAMPLE)
        {
            MinValue = 1,
            MaxValue = 512,
        };

        public readonly BindableInt BlendFrames = new BindableInt(MotionBlurWeights.DANSER_BLEND_FRAMES)
        {
            MinValue = 2,
            MaxValue = 512,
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

        public readonly BindableDouble ReferenceFps = new BindableDouble(MotionBlurWeights.DANSER_REFERENCE_FPS)
        {
            MinValue = 1,
            MaxValue = 1000,
            Precision = 1,
        };

        /// <summary>
        /// Raised when a setting which affects the generated weights or the visible sample window changes.
        /// </summary>
        public event Action? SettingsChanged;

        public CursorGhostingSettings(SpecialConfigManager config)
        {
            config.BindWith(SpecialSetting.CursorGhostingEnabled, Enabled);
            config.BindWith(SpecialSetting.CursorGhostingOversample, Oversample);
            config.BindWith(SpecialSetting.CursorGhostingBlendFrames, BlendFrames);
            config.BindWith(SpecialSetting.CursorGhostingBlendFunction, BlendFunction);
            config.BindWith(SpecialSetting.CursorGhostingGaussMultiplier, GaussMultiplier);
            config.BindWith(SpecialSetting.CursorGhostingOpacity, Opacity);
            config.BindWith(SpecialSetting.CursorGhostingReferenceFps, ReferenceFps);

            Enabled.BindValueChanged(_ => SettingsChanged?.Invoke());
            Oversample.BindValueChanged(_ => SettingsChanged?.Invoke());
            BlendFrames.BindValueChanged(_ => SettingsChanged?.Invoke());
            BlendFunction.BindValueChanged(_ => SettingsChanged?.Invoke());
            GaussMultiplier.BindValueChanged(_ => SettingsChanged?.Invoke());
            Opacity.BindValueChanged(_ => SettingsChanged?.Invoke());
            ReferenceFps.BindValueChanged(_ => SettingsChanged?.Invoke());
        }

        /// <summary>
        /// The time between the oldest and newest ghost sample, in seconds.
        /// </summary>
        public double Window => MotionBlurWeights.CalculateWindow(BlendFrames.Value, ReferenceFps.Value, Oversample.Value);
    }
}
