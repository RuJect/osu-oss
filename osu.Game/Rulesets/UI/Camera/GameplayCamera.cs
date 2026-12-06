// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Screens.Play;
using osuTK;

namespace osu.Game.Rulesets.UI.Camera
{
    /// <summary>
    /// Maintains one screen-space camera for a gameplay view. It never changes the input hierarchy.
    /// </summary>
    internal partial class GameplayCamera : Drawable
    {
        private readonly IReadOnlyList<Playfield> playfields;
        private readonly IBindable<bool> paused;
        private readonly GameplayCameraController camera = new GameplayCameraController();

        private GameplayCameraShaderManager shaders = null!;
        private IShader shader = null!;
        private double previousTime = double.NaN;

        private IBindable<bool> followEnabled = new BindableBool();
        private IBindable<bool> tiltEnabled = new BindableBool();
        private IBindable<bool> fisheyeEnabled = new BindableBool();
        private IBindable<bool> springEnabled = new BindableBool();
        private IBindable<float> fisheyeStrength = new BindableFloat();
        private IBindable<float> tiltLimit = new BindableFloat();
        private IBindable<float> followStrength = new BindableFloat();
        private IBindable<double> springFrequency = new BindableDouble();
        private IBindable<double> springDamping = new BindableDouble();

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private GameplayClockContainer? gameplayClock { get; set; }

        public GameplayCamera(IReadOnlyList<Playfield> playfields, IBindable<bool> paused)
        {
            this.playfields = playfields;
            this.paused = paused;
        }

        [BackgroundDependencyLoader]
        private void load(ShaderManager parentShaders, IRenderer renderer, SpecialConfigManager? config)
        {
            shaders = new GameplayCameraShaderManager(renderer, parentShaders);
            shader = shaders.Load(VertexShaderDescriptor.TEXTURE_2, @"GameplayCamera");

            if (config == null)
                return;

            followEnabled = config.GetBindable<bool>(SpecialSetting.CameraFollowEnabled);
            tiltEnabled = config.GetBindable<bool>(SpecialSetting.CameraTiltEnabled);
            fisheyeEnabled = config.GetBindable<bool>(SpecialSetting.CameraFisheyeEnabled);
            springEnabled = config.GetBindable<bool>(SpecialSetting.CameraSpringEnabled);
            fisheyeStrength = config.GetBindable<float>(SpecialSetting.CameraFisheyeStrength);
            tiltLimit = config.GetBindable<float>(SpecialSetting.CameraTiltLimit);
            followStrength = config.GetBindable<float>(SpecialSetting.CameraFollowStrength);
            springFrequency = config.GetBindable<double>(SpecialSetting.CameraSpringFrequency);
            springDamping = config.GetBindable<double>(SpecialSetting.CameraSpringDamping);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (gameplayClock is { } clock)
                clock.OnSeek += reset;
        }

        public GameplayCameraPass CreateView(Drawable proxy) => new GameplayCameraPass(camera, shader, proxy);

        protected override void Update()
        {
            base.Update();

            double now = gameplayClock?.CurrentTime ?? Time.Current;
            double seconds = double.IsFinite(previousTime) ? (now - previousTime) / 1000 : 0;
            bool discontinuity = !double.IsFinite(now) || !host.IsActive.Value || seconds < 0 || seconds > 0.25 || gameplayClock?.IsRewinding == true;

            if (discontinuity)
                reset();

            previousTime = now;

            bool followsTarget = followEnabled.Value || tiltEnabled.Value;
            if (!followsTarget && !fisheyeEnabled.Value)
            {
                disable();
                return;
            }

            var (field, target) = chooseReference();
            if (!followsTarget)
                target = null;

            camera.Enabled = fisheyeEnabled.Value || target.HasValue;

            if (!camera.Enabled)
            {
                disable();
                return;
            }

            var bounds = field.ScreenSpaceDrawQuad;
            camera.Centre = bounds.Centre;
            camera.FieldWidth = Math.Max(1, bounds.Width);

            if (target is Vector2 screenPosition && !discontinuity && !paused.Value && gameplayClock?.IsPaused.Value != true)
            {
                Vector2 size = Vector2.ComponentMax(field.DrawSize, Vector2.One);
                Vector2 local = field.ToLocalSpace(screenPosition);
                Vector2 logical = new Vector2(local.X / size.X, local.Y / size.Y) * 2 - Vector2.One;
                camera.Update(logical, seconds, springEnabled.Value, springFrequency.Value, springDamping.Value);
            }
            else if (!target.HasValue)
                camera.Reset();

            camera.Fisheye = fisheyeEnabled.Value ? fisheyeStrength.Value : 0;
            camera.Tilt = tiltEnabled.Value
                ? Vector2.Clamp(new Vector2(camera.Position.Y, -camera.Position.X), -Vector2.One, Vector2.One) * (tiltLimit.Value * MathF.PI / 180)
                : Vector2.Zero;
            camera.Follow = followEnabled.Value ? camera.Position * new Vector2(1, 0.75f) * followStrength.Value : Vector2.Zero;
        }

        private (Playfield Field, Vector2? Target) chooseReference()
        {
            // In a mix the actual aiming cursor takes precedence over a movement target such as the catcher.
            // Projecting everything from the same reference keeps the layers, cursor and HUD aligned.
            foreach (var field in playfields)
            {
                if (field.Cursor?.CameraTarget is Vector2 position)
                    return (field, position);
            }

            foreach (var field in playfields)
            {
                if (field.CameraTarget is Vector2 position)
                    return (field, position);
            }

            return (playfields[0], null);
        }

        private void disable()
        {
            camera.Enabled = false;
            camera.Reset();
            camera.Follow = camera.Tilt = Vector2.Zero;
            camera.Fisheye = 0;
        }

        private void reset()
        {
            previousTime = double.NaN;
            camera.Reset();

            foreach (var field in playfields)
                field.Cursor?.ResetEffects();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (gameplayClock is { } clock)
                clock.OnSeek -= reset;

            shaders?.Dispose();
            base.Dispose(isDisposing);
        }
    }
}
