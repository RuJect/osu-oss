// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Input;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Input.Handlers;
using osu.Game.Replays;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Rulesets.Osu.UI.Camera;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osuTK;

namespace osu.Game.Rulesets.Osu.UI
{
    public partial class DrawableOsuRuleset : DrawableRuleset<OsuHitObject>
    {
        private Bindable<bool>? cursorHideEnabled;
        private readonly GameplayCameraController camera = new GameplayCameraController();
        private IShader? cameraShader;
        private GameplayCameraShaderManager? cameraShaders;
        private bool cameraAttached;
        private double previousCameraTime = double.NaN;

        private Bindable<bool> cameraFollowEnabled = new BindableBool();
        private Bindable<bool> cameraTiltEnabled = new BindableBool();
        private Bindable<bool> cameraFisheyeEnabled = new BindableBool();
        private Bindable<bool> cameraSpringEnabled = new BindableBool();
        private Bindable<float> cameraFisheyeStrength = new BindableFloat(0.08f);
        private Bindable<float> cameraTiltLimit = new BindableFloat(5);
        private Bindable<float> cameraFollowStrength = new BindableFloat(0.08f);
        private Bindable<double> cameraSpringFrequency = new BindableDouble(3);
        private Bindable<double> cameraSpringDamping = new BindableDouble(0.75);

        private OsuCursorContainer gameplayCursor => (OsuCursorContainer)Cursor.AsNonNull();

        [Resolved]
        private SpecialConfigManager? specialConfig { get; set; }

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private IGameplayClock? gameplayClock { get; set; }

        public override Drawable CreateGameplayCursorProxy()
        {
            cameraAttached = true;

            if (cameraShader == null)
                return gameplayCursor.CreateProxy();

            var fieldPass = new GameplayCameraPass(camera, cameraShader, Playfield.CreateProxy());
            fieldPass.Depth = float.MaxValue;
            Overlays.Add(fieldPass);
            return new GameplayCameraPass(camera, cameraShader, gameplayCursor.CreateProxy());
        }

        public override Drawable? CreateGameplayCameraView(Drawable content)
        {
            if (cameraShader == null)
                return null;

            return new GameplayCameraPass(camera, cameraShader, content.CreateProxy());
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            cacheCameraBindables();

            if (gameplayClock is GameplayClockContainer clock)
                clock.OnSeek += onSeek;
        }

        private void cacheCameraBindables()
        {
            if (specialConfig == null)
                return;

            cameraFollowEnabled = specialConfig.GetBindable<bool>(SpecialSetting.CameraFollowEnabled);
            cameraTiltEnabled = specialConfig.GetBindable<bool>(SpecialSetting.CameraTiltEnabled);
            cameraFisheyeEnabled = specialConfig.GetBindable<bool>(SpecialSetting.CameraFisheyeEnabled);
            cameraSpringEnabled = specialConfig.GetBindable<bool>(SpecialSetting.CameraSpringEnabled);
            cameraFisheyeStrength = specialConfig.GetBindable<float>(SpecialSetting.CameraFisheyeStrength);
            cameraTiltLimit = specialConfig.GetBindable<float>(SpecialSetting.CameraTiltLimit);
            cameraFollowStrength = specialConfig.GetBindable<float>(SpecialSetting.CameraFollowStrength);
            cameraSpringFrequency = specialConfig.GetBindable<double>(SpecialSetting.CameraSpringFrequency);
            cameraSpringDamping = specialConfig.GetBindable<double>(SpecialSetting.CameraSpringDamping);
        }

        private void onSeek()
        {
            camera.Reset();
            previousCameraTime = double.NaN;
            if (cameraAttached)
                gameplayCursor.ResetEffects();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (gameplayClock is GameplayClockContainer clock)
                clock.OnSeek -= onSeek;
            base.Dispose(isDisposing);
            cameraShaders?.Dispose();
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            if (!cameraAttached) return;

            camera.Centre = Playfield.ToScreenSpace(Playfield.DrawSize / 2);
            camera.FieldWidth = Math.Max(1, Playfield.ScreenSpaceDrawQuad.Width);
            camera.Enabled = cameraFollowEnabled.Value || cameraTiltEnabled.Value || cameraFisheyeEnabled.Value;
            double now = gameplayClock?.CurrentTime ?? Time.Current;
            double seconds = double.IsFinite(previousCameraTime) ? (now - previousCameraTime) / 1000 : 0;
            previousCameraTime = now;

            if (!double.IsFinite(now) || !host.IsActive.Value || seconds < 0 || seconds > 0.25 || gameplayClock?.IsRewinding == true)
            {
                camera.Reset();
                gameplayCursor.ResetEffects();
            }
            else if (IsPaused.Value || gameplayClock?.IsPaused.Value == true || !camera.Enabled)
                camera.Reset();
            else
            {
                Vector2 logical =
                    gameplayCursor.ActiveCursor.Position * new Vector2(2 / OsuPlayfield.BASE_SIZE.X,
                        2 / OsuPlayfield.BASE_SIZE.Y) - Vector2.One;
                camera.Update(logical, seconds, cameraSpringEnabled.Value,
                    cameraSpringFrequency.Value,
                    cameraSpringDamping.Value);
            }

            camera.Fisheye = cameraFisheyeEnabled.Value ? cameraFisheyeStrength.Value : 0;
            camera.Tilt = cameraTiltEnabled.Value
                ? Vector2.Clamp(new Vector2(camera.Position.Y, -camera.Position.X), -Vector2.One, Vector2.One) *
                  (cameraTiltLimit.Value * MathF.PI / 180)
                : Vector2.Zero;
            camera.Follow = cameraFollowEnabled.Value
                ? camera.Position * new Vector2(1, 0.75f) * cameraFollowStrength.Value
                : Vector2.Zero;
        }

        public new OsuInputManager KeyBindingInputManager => (OsuInputManager)base.KeyBindingInputManager;

        public new OsuPlayfield Playfield => (OsuPlayfield)base.Playfield;

        protected new OsuRulesetConfigManager Config => (OsuRulesetConfigManager)base.Config;

        public DrawableOsuRuleset(Ruleset ruleset, IBeatmap beatmap, IReadOnlyList<Mod>? mods = null)
            : base(ruleset, beatmap, mods)
        {
        }

        [BackgroundDependencyLoader]
        private void load(ReplayPlayer? replayPlayer, ShaderManager shaders, IRenderer renderer)
        {
            cameraShaders = new GameplayCameraShaderManager(renderer, shaders);
            cameraShader = cameraShaders.Load(VertexShaderDescriptor.TEXTURE_2, @"GameplayCamera");

            if (replayPlayer != null)
            {
                ReplayAnalysisOverlay analysisOverlay;
                PlayfieldAdjustmentContainer.Add(analysisOverlay =
                    new ReplayAnalysisOverlay(replayPlayer.Score.Replay));
                Overlays.Add(analysisOverlay.CreateProxy().With(p => p.Depth = float.NegativeInfinity));
                replayPlayer.AddSettings(new ReplayAnalysisSettings(Config));

                cursorHideEnabled = Config.GetBindable<bool>(OsuRulesetSetting.ReplayCursorHideEnabled);

                // I have little faith in this working (other things touch cursor visibility) but haven't broken it yet.
                // Let's wait for someone to report an issue before spending too much time on it.
                cursorHideEnabled.BindValueChanged(enabled => Playfield.Cursor.FadeTo(enabled.NewValue ? 0 : 1), true);
            }
        }

        public override DrawableHitObject<OsuHitObject>? CreateDrawableRepresentation(OsuHitObject h) => null;

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) =>
            true; // always show the gameplay cursor

        protected override Playfield CreatePlayfield() => new OsuPlayfield();

        protected override PassThroughInputManager CreateInputManager() => new OsuInputManager(Ruleset.RulesetInfo);

        public override PlayfieldAdjustmentContainer CreatePlayfieldAdjustmentContainer() =>
            new OsuPlayfieldAdjustmentContainer { AlignWithStoryboard = true };

        protected override ResumeOverlay CreateResumeOverlay()
        {
            if (Mods.Any(m => m is OsuModAutopilot or OsuModTouchDevice))
                return new DelayedResumeOverlay { Scale = new Vector2(0.65f) };

            return new OsuResumeOverlay();
        }

        protected override ReplayInputHandler CreateReplayInputHandler(Replay replay) =>
            new OsuFramedReplayInputHandler(replay);

        protected override ReplayRecorder CreateReplayRecorder(Score score) => new OsuReplayRecorder(score);

        public override double GameplayStartTime
        {
            get
            {
                if (Objects.FirstOrDefault() is OsuHitObject first)
                    return first.StartTime - Math.Max(2000, first.TimePreempt);

                return 0;
            }
        }
    }
}
