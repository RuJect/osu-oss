// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Screens.Play;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    public enum CursorScalingMode
    {
        Skin,
        Elastic,
        Off,
    }

    public enum CursorRotationMode
    {
        Skin,
        Movement,
        Off,
    }

    /// <summary>
    /// Live cursor effects. Snapshot drawables are deliberately created outside this container.
    /// </summary>
    public partial class CursorEffectContainer : Container
    {
        private readonly EffectSpring spring = new EffectSpring();
        private SpecialConfigManager? config;
        private readonly CursorMotion motion = new CursorMotion();
        private readonly Container direction;
        private readonly Container deformation;
        private readonly Container visual;
        private float rotation;

        [Resolved]
        private GameHost? host { get; set; }

        [Resolved]
        private IGameplayClock? gameplayClock { get; set; }

        protected override Container<Drawable> Content => visual;
        public Vector2 LogicalPosition { get; set; }
        public Vector2 EffectScale => Scale * deformation.Scale;
        public float EffectRotation => direction.Rotation + visual.Rotation;
        public float DeformationRotation => direction.Rotation;
        public float InnerRotation => visual.Rotation;

        public bool SimulationEnabled { get; set; } = true;
        public bool Pressed { get; set; }
        public float ExpandedScale => Scale.X;

        public CursorScalingMode ScalingMode => config?.Get<CursorScalingMode>(SpecialSetting.CursorScalingMode) ??
                                                CursorScalingMode.Elastic;

        public CursorRotationMode RotationMode => config?.Get<CursorRotationMode>(SpecialSetting.CursorRotationMode) ??
                                                  CursorRotationMode.Movement;

        public CursorEffectContainer()
        {
            RelativeSizeAxes = Axes.Both;
            Anchor = Origin = Anchor.Centre;
            spring.Reset(1);
            InternalChild = direction = centredContainer();
            direction.Child = deformation = centredContainer();
            deformation.Child = visual = centredContainer();
        }

        private static Container centredContainer() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager? config) => this.config = config;

        public void Reset(bool releaseButtons = true)
        {
            if (releaseButtons)
                Pressed = false;

            spring.Reset(1);
            motion.Reset();
            deformation.Scale = Vector2.One;
            this.ScaleTo(1);
        }

        protected override void Update()
        {
            base.Update();
            if (!SimulationEnabled)
                return;

            double elapsed = Clock.ElapsedFrameTime / 1000;

            if (!double.IsFinite(elapsed) || elapsed < 0 || elapsed > 0.25 || host?.IsActive.Value == false ||
                gameplayClock?.IsRewinding == true)
            {
                Reset();
                return;
            }

            double target = Pressed && ScalingMode == CursorScalingMode.Elastic
                ? config?.Get<float>(SpecialSetting.CursorPressedScale) ?? 1.3f
                : 1;
            spring.Update(target, Clock.ElapsedFrameTime / 1000,
                config?.Get<double>(SpecialSetting.CursorSpringFrequency) ?? 8,
                config?.Get<double>(SpecialSetting.CursorSpringDamping) ?? 0.55);
            this.ScaleTo(ScalingMode == CursorScalingMode.Elastic ? (float)spring.Value : 1);
            motion.Update(LogicalPosition, Clock.ElapsedFrameTime / 1000,
                config?.Get<double>(SpecialSetting.CursorDeformationSmoothing) ?? 45);
            deformation.Scale = config?.Get<bool>(SpecialSetting.CursorDeformationEnabled) != false
                ? motion.Deformation(config?.Get<float>(SpecialSetting.CursorDeformationStrength) ?? 0.35f,
                    config?.Get<float>(SpecialSetting.CursorDeformationLimit) ?? 1.35f)
                : Vector2.One;
            direction.Rotation = motion.Direction;
            rotation = CursorMotion.SmoothAngle(rotation, motion.Direction, Clock.ElapsedFrameTime / 1000,
                config?.Get<double>(SpecialSetting.CursorRotationSmoothing) ?? 60);
            visual.Rotation = -motion.Direction + (RotationMode == CursorRotationMode.Movement ? rotation : 0);
        }
    }
}
