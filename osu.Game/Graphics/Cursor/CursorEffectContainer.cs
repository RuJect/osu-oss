// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;

namespace osu.Game.Graphics.Cursor
{
    public enum CursorScalingMode
    {
        Skin,
        Elastic,
        Off,
    }

    /// <summary>
    /// Live cursor effects. Snapshot drawables are deliberately created outside this container.
    /// </summary>
    public partial class CursorEffectContainer : Container
    {
        private readonly EffectSpring spring = new EffectSpring();
        private SpecialConfigManager? config;

        public bool SimulationEnabled { get; set; } = true;
        public bool Pressed { get; set; }
        public float ExpandedScale => Scale.X;
        public CursorScalingMode ScalingMode => config?.Get<CursorScalingMode>(SpecialSetting.CursorScalingMode) ?? CursorScalingMode.Elastic;

        public CursorEffectContainer()
        {
            RelativeSizeAxes = Axes.Both;
            Anchor = Origin = Anchor.Centre;
            spring.Reset(1);
        }

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager? config) => this.config = config;

        public void Reset()
        {
            Pressed = false;
            spring.Reset(1);
            this.ScaleTo(1);
        }

        protected override void Update()
        {
            base.Update();
            if (!SimulationEnabled) return;
            double target = Pressed && ScalingMode == CursorScalingMode.Elastic ? config?.Get<float>(SpecialSetting.CursorPressedScale) ?? 1.3f : 1;
            spring.Update(target, Clock.ElapsedFrameTime / 1000, config?.Get<double>(SpecialSetting.CursorSpringFrequency) ?? 8,
                config?.Get<double>(SpecialSetting.CursorSpringDamping) ?? 0.55);
            this.ScaleTo(ScalingMode == CursorScalingMode.Elastic ? (float)spring.Value : 1);
        }
    }
}
