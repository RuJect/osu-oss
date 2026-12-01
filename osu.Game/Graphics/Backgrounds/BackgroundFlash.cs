// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osuTK;
using osuTK.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// A rhythm-synced additive flash which pulses over a beatmap background.
    /// </summary>
    public partial class BackgroundFlash : BeatSyncedContainer
    {
        private const int texture_size = 256;

        /// <summary>
        /// An additional gate controlled by the screen hosting this flash.
        /// </summary>
        /// <remarks>
        /// The global config setting is applied separately, so both this and the config setting have to be enabled for flashes to occur.
        /// </remarks>
        public readonly Bindable<bool> Enabled = new BindableBool(true);

        private readonly Container flashContainer;
        private readonly Sprite core;
        private readonly Sprite halo;

        private Bindable<bool> configEnabled = new BindableBool(true);
        private Bindable<float> intensity = new BindableFloat(0.22f);
        private Bindable<double> duration = new BindableDouble(300);
        private Bindable<float> sharpness = new BindableFloat(0.65f);
        private Bindable<BackgroundFlashTrigger> trigger = new Bindable<BackgroundFlashTrigger>(BackgroundFlashTrigger.EverySecondBeat);

        private Texture? coreTexture;
        private Texture? haloTexture;

        private static readonly Color4 neutral_tint = Color4.White;
        private static readonly Color4 kiai_tint = new Color4(1f, 0.91f, 0.8f, 1f);

        public BackgroundFlash()
        {
            RelativeSizeAxes = Axes.Both;

            AddInternal(flashContainer = new Container
            {
                Name = @"flash",
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
                Children = new Drawable[]
                {
                    halo = new Sprite
                    {
                        Name = @"halo",
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fill,
                        Alpha = 0.3f,
                        Blending = BlendingParameters.Additive,
                    },
                    core = new Sprite
                    {
                        Name = @"core",
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fit,
                        Alpha = 0.9f,
                        Blending = BlendingParameters.Additive,
                    },
                },
            });
        }

        [Resolved(canBeNull: true)]
        private SpecialConfigManager? specialConfig { get; set; }

        [BackgroundDependencyLoader]
        private void load(IRenderer renderer)
        {
            coreTexture = createRadialTexture(renderer, 3.2f);
            haloTexture = createRadialTexture(renderer, 1.25f);

            core.Texture = coreTexture;
            halo.Texture = haloTexture;

            if (specialConfig != null)
            {
                configEnabled = specialConfig.GetBindable<bool>(SpecialSetting.BackgroundFlashEnabled);
                intensity = specialConfig.GetBindable<float>(SpecialSetting.BackgroundFlashIntensity);
                duration = specialConfig.GetBindable<double>(SpecialSetting.BackgroundFlashDuration);
                sharpness = specialConfig.GetBindable<float>(SpecialSetting.BackgroundFlashSharpness);
                trigger = specialConfig.GetBindable<BackgroundFlashTrigger>(SpecialSetting.BackgroundFlashTrigger);
            }

            sharpness.BindValueChanged(_ => updateVisualSettings());
            configEnabled.BindValueChanged(_ => updateActiveState());
            Enabled.BindValueChanged(_ => updateActiveState());

            updateVisualSettings();
            updateActiveState();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            updateVisualSettings();
            updateActiveState();
        }

        protected override void OnNewBeat(int beatIndex, TimingControlPoint timingPoint, EffectControlPoint effectPoint, ChannelAmplitudes amplitudes)
        {
            base.OnNewBeat(beatIndex, timingPoint, effectPoint, amplitudes);

            if (!IsBeatSyncedWithTrack || BeatSyncSource.ControlPoints == null)
                return;

            if (!Enabled.Value || !configEnabled.Value || intensity.Value <= 0)
                return;

            if (beatIndex < 0 || !shouldFlash(beatIndex, timingPoint, effectPoint))
                return;

            bool kiai = effectPoint.KiaiMode;
            float peakAlpha = Math.Clamp(intensity.Value * (kiai ? 1.2f : 1f), 0, 1);

            flash(peakAlpha, kiai);
        }

        private bool shouldFlash(int beatIndex, TimingControlPoint timingPoint, EffectControlPoint effectPoint)
        {
            switch (trigger.Value)
            {
                case BackgroundFlashTrigger.EveryBeat:
                    return true;

                case BackgroundFlashTrigger.EverySecondBeat:
                    return beatIndex % 2 == 0;

                case BackgroundFlashTrigger.EveryBar:
                    return beatIndex % Math.Max(1, timingPoint.TimeSignature.Numerator) == 0;

                case BackgroundFlashTrigger.KiaiOnly:
                    return effectPoint.KiaiMode;

                default:
                    return false;
            }
        }

        private void flash(float peakAlpha, bool kiai)
        {
            double attack = attackDuration;
            double decay = duration.Value;

            flashContainer.FinishTransforms();
            core.FinishTransforms();
            halo.FinishTransforms();

            Color4 tint = kiai ? kiai_tint : neutral_tint;
            core.Colour = tint;
            halo.Colour = tint;

            core.Scale = new Vector2(lerp(0.92f, 0.97f, sharpness.Value));
            core.ScaleTo(lerp(1.08f, 1.02f, sharpness.Value), attack + decay, Easing.OutQuint);

            halo.Scale = new Vector2(0.88f);
            halo.ScaleTo(1.42f, attack + decay, Easing.OutCubic);

            flashContainer.FadeTo(peakAlpha, attack, Easing.OutQuint)
                          .Then()
                          .FadeOut(decay, Easing.OutCubic);
        }

        private void updateVisualSettings()
        {
            EarlyActivationMilliseconds = attackDuration;

            halo.Alpha = lerp(0.34f, 0.18f, sharpness.Value);
        }

        private void updateActiveState()
        {
            if (Enabled.Value && configEnabled.Value)
                return;

            flashContainer.FinishTransforms();
            core.FinishTransforms();
            halo.FinishTransforms();

            flashContainer.Alpha = 0;
            core.Scale = Vector2.One;
            halo.Scale = Vector2.One;
        }

        private double attackDuration => lerp(55, 6, sharpness.Value);

        private static float lerp(float from, float to, float amount) => from + (to - from) * Math.Clamp(amount, 0, 1);

        private static Texture createRadialTexture(IRenderer renderer, float falloff)
        {
            Texture texture = renderer.CreateTexture(texture_size, texture_size, false, TextureFilteringMode.Linear);

            var image = new Image<Rgba32>(texture_size, texture_size);
            float half = texture_size / 2f;

            for (int y = 0; y < texture_size; y++)
            {
                for (int x = 0; x < texture_size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float distance = MathF.Sqrt(dx * dx + dy * dy);
                    float alpha = MathF.Pow(Math.Clamp(1 - distance, 0, 1), falloff);

                    image[x, y] = new Rgba32(255, 255, 255, (byte)(alpha * 255));
                }
            }

            // the upload takes ownership of the image and disposes it once it has been submitted to the GPU.
            texture.SetData(new TextureUpload(image));
            return texture;
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (isDisposing)
            {
                coreTexture?.Dispose();
                haloTexture?.Dispose();
            }
        }
    }
}
