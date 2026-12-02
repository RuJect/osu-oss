// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Graphics.Shapes;
using osu.Game.Configuration;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    public partial class CursorRippleLayer : CompositeDrawable
    {
        private readonly DrawablePool<Ripple> pool;
        private SpecialConfigManager? config;

        public Func<Drawable>? CreateVisual { get; set; }
        public Vector2 CursorScale { get; set; } = Vector2.One;

        public CursorRippleLayer()
        {
            RelativeSizeAxes = Axes.Both;
            InternalChild = pool = new RipplePool(this);
        }

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager? config) => this.config = config;

        public void Emit(Vector2 position)
        {
            AddInternal(pool.Get(r =>
            {
                r.Position = position;
                r.Scale = CursorScale * (config?.Get<float>(SpecialSetting.CursorRippleSize) ?? 1);
            }));
        }

        private partial class RipplePool : DrawablePool<Ripple>
        {
            private readonly CursorRippleLayer owner;

            public RipplePool(CursorRippleLayer owner)
                : base(0, 100)
            {
                this.owner = owner;
            }

            protected override Ripple CreateNewDrawable() => new Ripple { Owner = owner };
        }

        private partial class Ripple : PoolableDrawable
        {
            public CursorRippleLayer Owner = null!;
            private Drawable visual = null!;

            public Ripple()
            {
                Size = new Vector2(128);
                Origin = Anchor.Centre;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChild = visual = Owner.CreateVisual?.Invoke() ?? new CircularContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    BorderThickness = Owner.config?.Get<float>(SpecialSetting.CursorRippleThickness) ?? 3,
                    BorderColour = Colour4.White,
                    Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                };
                visual.Anchor = visual.Origin = Anchor.Centre;
            }

            protected override void PrepareForUse()
            {
                base.PrepareForUse();
                ClearTransforms(true);
                double duration = Owner.config?.Get<double>(SpecialSetting.CursorRippleDuration) ?? 700;
                float opacity = Owner.config?.Get<float>(SpecialSetting.CursorRippleOpacity) ?? 0.3f;
                if (visual is CircularContainer ring)
                    ring.BorderThickness = Owner.config?.Get<float>(SpecialSetting.CursorRippleThickness) ?? 3;
                visual.ScaleTo(0.1f).ScaleTo(1, duration, Easing.Out);
                this.FadeTo(opacity).FadeOut(duration).Expire(true);
            }
        }
    }
}
