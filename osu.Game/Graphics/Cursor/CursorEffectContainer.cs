// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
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
        private readonly CursorMotion motion = new CursorMotion();
        private readonly Container direction;
        private readonly Container deformation;
        private readonly Container visual;
        private float rotation;

        private Bindable<bool> deformationEnabled = new BindableBool(true);
        private Bindable<float> deformationStrength = new BindableFloat(0.35f);
        private Bindable<float> deformationLimit = new BindableFloat(1.35f);
        private Bindable<double> deformationSmoothing = new BindableDouble(45);
        private Bindable<double> rotationSmoothing = new BindableDouble(60);
        private Bindable<double> springFrequency = new BindableDouble(8);
        private Bindable<double> springDamping = new BindableDouble(0.55);
        private Bindable<float> pressedScale = new BindableFloat(1.3f);
        private Bindable<CursorScalingMode> scalingMode = new Bindable<CursorScalingMode>(CursorScalingMode.Elastic);
        private Bindable<CursorRotationMode> rotationMode = new Bindable<CursorRotationMode>(CursorRotationMode.Movement);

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

        public CursorScalingMode ScalingMode => scalingMode.Value;

        public CursorRotationMode RotationMode => rotationMode.Value;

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
        private void load(SpecialConfigManager? config)
        {
            if (config == null)
                return;

            deformationEnabled = config.GetBindable<bool>(SpecialSetting.CursorDeformationEnabled);
            deformationStrength = config.GetBindable<float>(SpecialSetting.CursorDeformationStrength);
            deformationLimit = config.GetBindable<float>(SpecialSetting.CursorDeformationLimit);
            deformationSmoothing = config.GetBindable<double>(SpecialSetting.CursorDeformationSmoothing);
            rotationSmoothing = config.GetBindable<double>(SpecialSetting.CursorRotationSmoothing);
            springFrequency = config.GetBindable<double>(SpecialSetting.CursorSpringFrequency);
            springDamping = config.GetBindable<double>(SpecialSetting.CursorSpringDamping);
            pressedScale = config.GetBindable<float>(SpecialSetting.CursorPressedScale);
            scalingMode = config.GetBindable<CursorScalingMode>(SpecialSetting.CursorScalingMode);
            rotationMode = config.GetBindable<CursorRotationMode>(SpecialSetting.CursorRotationMode);
        }

        public void Reset(bool releaseButtons = true)
        {
            if (releaseButtons)
                Pressed = false;

            spring.Reset(1);
            motion.Reset();
            rotation = 0;
            deformation.Scale = Vector2.One;
            direction.Rotation = 0;
            visual.Rotation = 0;
            Scale = Vector2.One;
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

            double target = Pressed && ScalingMode == CursorScalingMode.Elastic ? pressedScale.Value : 1;
            spring.Update(target, elapsed, springFrequency.Value, springDamping.Value);
            Scale = new Vector2(ScalingMode == CursorScalingMode.Elastic ? (float)spring.Value : 1);
            motion.Update(LogicalPosition, elapsed, deformationSmoothing.Value);
            deformation.Scale = deformationEnabled.Value
                ? motion.Deformation(deformationStrength.Value, deformationLimit.Value)
                : Vector2.One;
            direction.Rotation = motion.Direction;
            rotation = CursorMotion.SmoothAngle(rotation, motion.Direction, elapsed, rotationSmoothing.Value);
            visual.Rotation = -motion.Direction + (RotationMode == CursorRotationMode.Movement ? rotation : 0);
        }
    }
}
