// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets.Objects.Legacy;
using osu.Game.Rulesets.Osu.Skinning;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.UI.Cursor
{
    public partial class OsuCursor : SkinReloadableDrawable
    {
        public const float SIZE = 28;

        private bool cursorExpand;
        private CursorEffectContainer effects = null!;

        private SkinnableDrawable cursorSprite;
        private Container cursorScaleContainer = null!;

        private SkinnableCursor skinnableCursor => cursorSprite?.Drawable as SkinnableCursor;
        private SkinnableCursor previousSkinCursor;
        private CursorScalingMode? previousScalingMode;

        /// <summary>
        /// The current expanded scale of the cursor.
        /// </summary>
        public Vector2 CurrentExpandedScale =>
            effects.EffectScale * (skinnableCursor?.ExpandTarget?.Scale ?? Vector2.One);

        /// <summary>
        /// The current rotation of the cursor.
        /// </summary>
        public float CurrentRotation => effects.EffectRotation + (skinnableCursor?.ExpandTarget?.Rotation ?? 0);

        public float DeformationRotation => effects.DeformationRotation;
        public float InnerRotation => effects.InnerRotation + (skinnableCursor?.ExpandTarget?.Rotation ?? 0);

        public IBindable<float> CursorScale => cursorScale;

        /// <summary>
        /// Mods which want to adjust cursor size should do so via this bindable.
        /// </summary>
        public readonly Bindable<float> ModScaleAdjust = new Bindable<float>(1);

        private readonly Bindable<float> cursorScale = new BindableFloat(1);

        private Bindable<float> userCursorScale = null!;
        private Bindable<bool> autoCursorScale = null!;

        [Resolved(canBeNull: true)]
        private GameplayState state { get; set; }

        [Resolved(canBeNull: true)]
        private IBeatmap drawableBeatmap { get; set; }

        [Resolved]
        private OsuConfigManager config { get; set; }

        public OsuCursor()
        {
            Origin = Anchor.Centre;

            Size = new Vector2(SIZE);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = CreateCursorContent();

            userCursorScale = config.GetBindable<float>(OsuSetting.GameplayCursorSize);
            userCursorScale.ValueChanged += _ => cursorScale.Value = CalculateCursorScale();

            autoCursorScale = config.GetBindable<bool>(OsuSetting.AutoCursorSize);
            autoCursorScale.ValueChanged += _ => cursorScale.Value = CalculateCursorScale();

            ModScaleAdjust.ValueChanged += _ => cursorScale.Value = CalculateCursorScale();

            cursorScale.BindValueChanged(e => cursorScaleContainer.Scale = new Vector2(e.NewValue), true);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            cursorScale.Value = CalculateCursorScale();
        }

        protected virtual Drawable CreateCursorContent() => cursorScaleContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Origin = Anchor.Centre,
            Anchor = Anchor.Centre,
            Child = effects = new CursorEffectContainer { Child = cursorSprite = createSkinCursor() },
        };

        internal static Drawable CreateTrailVisual() => new Container
        {
            Size = new Vector2(SIZE),
            Origin = Anchor.Centre,
            Anchor = Anchor.Centre,
            Child = createSkinCursor(snapshot: true),
        };

        private static SkinnableDrawable createSkinCursor(bool snapshot = false) => new CursorDrawable(snapshot)
        {
            Origin = Anchor.Centre,
            Anchor = Anchor.Centre,
        };

        private partial class CursorDrawable : SkinnableDrawable
        {
            private readonly bool snapshot;

            public CursorDrawable(bool snapshot)
                : base(new OsuSkinComponentLookup(OsuSkinComponents.Cursor), _ => new DefaultCursor(),
                    confineMode: ConfineMode.NoScaling)
            {
                this.snapshot = snapshot;
            }

            protected override void SkinChanged(ISkinSource skin)
            {
                base.SkinChanged(skin);
                if (Drawable is LegacyCursor legacy)
                    legacy.SkinRotationEnabled = !snapshot;
            }
        }

        protected virtual float CalculateCursorScale()
        {
            float scale = userCursorScale.Value * ModScaleAdjust.Value;

            // In a composite ruleset the player beatmap need not have the cursor's layer-specific difficulty.
            var beatmap = drawableBeatmap ?? state?.Beatmap;
            if (autoCursorScale.Value && beatmap != null)
                scale *= GetScaleForCircleSize(beatmap.Difficulty.CircleSize);

            return scale;
        }

        protected override void SkinChanged(ISkinSource skin)
        {
            effects?.Reset(releaseButtons: false);
            cursorExpand = skin.GetConfig<OsuSkinConfiguration, bool>(OsuSkinConfiguration.CursorExpand)?.Value ?? true;
        }

        public void ResetEffects()
        {
            effects.Reset();
            skinnableCursor?.Contract();
        }

        public void Expand()
        {
            effects.Pressed = true;
            if (!cursorExpand || effects.ScalingMode != CursorScalingMode.Skin) return;

            skinnableCursor?.Expand();
        }

        public void Contract()
        {
            effects.Pressed = false;
            if (effects.ScalingMode == CursorScalingMode.Skin)
                skinnableCursor?.Contract();
        }

        protected override void Update()
        {
            base.Update();
            effects.LogicalPosition = Position;

            var skinCursor = skinnableCursor;
            if (previousSkinCursor != skinCursor || previousScalingMode != effects.ScalingMode)
            {
                previousSkinCursor = skinCursor;
                previousScalingMode = effects.ScalingMode;

                if (skinCursor != null)
                {
                    if (effects.ScalingMode != CursorScalingMode.Skin)
                        skinCursor.ExpandTarget?.Scale = Vector2.One;
                    else if (effects.Pressed && cursorExpand)
                        skinCursor.Expand();
                    else
                        skinCursor.Contract();
                }
            }

            if (skinCursor is LegacyCursor legacy)
                legacy.SkinRotationEnabled = effects.RotationMode == CursorRotationMode.Skin;
        }

        /// <summary>
        /// Get the scale applicable to the ActiveCursor based on a beatmap's circle size.
        /// </summary>
        public static float GetScaleForCircleSize(float circleSize) =>
            1.8f * LegacyRulesetExtensions.CalculateScaleFromCircleSize(circleSize);

        private partial class DefaultCursor : SkinnableCursor
        {
            public DefaultCursor()
            {
                RelativeSizeAxes = Axes.Both;

                Anchor = Anchor.Centre;
                Origin = Anchor.Centre;

                InternalChildren = new[]
                {
                    ExpandTarget = new CircularContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        BorderThickness = SIZE / 6,
                        BorderColour = Color4.White,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Shadow,
                            Colour = Color4.Pink.Opacity(0.5f),
                            Radius = 5,
                        },
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Alpha = 0,
                                AlwaysPresent = true,
                            },
                            new CircularContainer
                            {
                                Origin = Anchor.Centre,
                                Anchor = Anchor.Centre,
                                RelativeSizeAxes = Axes.Both,
                                Masking = true,
                                BorderThickness = SIZE / 3,
                                BorderColour = Color4.White.Opacity(0.5f),
                                Children = new Drawable[]
                                {
                                    new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Alpha = 0,
                                        AlwaysPresent = true,
                                    },
                                },
                            },
                        },
                    },
                    new Circle
                    {
                        Origin = Anchor.Centre,
                        Anchor = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Scale = new Vector2(0.14f),
                        Colour = new Color4(34, 93, 204, 255),
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Glow,
                            Radius = 8,
                            Colour = Color4.White,
                        },
                    },
                };
            }
        }
    }
}
