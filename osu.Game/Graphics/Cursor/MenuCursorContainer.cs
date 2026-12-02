// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Configuration;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    public partial class MenuCursorContainer : CursorContainer
    {
        private readonly IBindable<bool> screenshotCursorVisibility = new Bindable<bool>(true);
        public override bool IsPresent => screenshotCursorVisibility.Value && base.IsPresent;

        private bool hideCursorOnNonMouseInput;

        public bool HideCursorOnNonMouseInput
        {
            get => hideCursorOnNonMouseInput;
            set
            {
                if (hideCursorOnNonMouseInput == value)
                    return;

                hideCursorOnNonMouseInput = value;
                updateState();
            }
        }

        protected override Drawable CreateCursor() => activeCursor = new Cursor();

        private Cursor activeCursor = null!;

        private DragRotationState dragRotationState;
        private Vector2 positionMouseDown;
        private Vector2 lastMovePosition;

        private Bindable<bool> cursorRotate = null!;
        private Sample tapSample = null!;

        private MouseInputDetector mouseInputDetector = null!;

        private bool visible;

        private MenuCursorTrail trail = null!;

        private CursorGhosting ghosting = null!;
        private CursorRippleLayer ripples = null!;
        private readonly Bindable<bool> showRipples = new BindableBool();

        private readonly Bindable<bool> useSkinCursor = new Bindable<bool>();
        private readonly Bindable<bool> trailEnabled = new Bindable<bool>(true);
        private readonly Bindable<bool> showTrail = new Bindable<bool>();

        [Resolved]
        private SpecialConfigManager? specialConfig { get; set; }

        [Resolved]
        private IRulesetConfigCache? rulesetConfigs { get; set; }

        [Resolved]
        private IRulesetStore? rulesetStore { get; set; }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config, CursorTrailSettings trailSettings,
                          ScreenshotManager? screenshotManager, AudioManager audio)
        {
            cursorRotate = config.GetBindable<bool>(OsuSetting.CursorRotation);

            if (screenshotManager != null)
                screenshotCursorVisibility.BindTo(screenshotManager.CursorVisibility);

            tapSample = audio.Samples.Get(@"UI/cursor-tap");

            Add(mouseInputDetector = new MouseInputDetector());
            Add(ripples = new CursorRippleLayer());

            Add(trail = new MenuCursorTrail
            {
                Depth = 1,
                Alpha = 0,
                CreateCursorVisual = () => new SkinnableGameplayCursor(snapshot: true),
            });

            Add(ghosting = new CursorGhosting(() => new SkinnableGameplayCursor(snapshot: true))
            {
                Depth = 2,
                Active = false,
            });

            if (specialConfig != null)
                specialConfig.BindWith(SpecialSetting.UseSkinCursor, useSkinCursor);

            trailEnabled.BindTo(trailSettings.Enabled);

            useSkinCursor.BindValueChanged(_ => updateTrailState());
            trailEnabled.BindValueChanged(_ => updateTrailState());
            showTrail.BindValueChanged(_ => updateTrailState());
        }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindable<bool> lastInputWasMouse = new BindableBool();
        private readonly IBindable<bool> gameActive = new BindableBool(true);
        private readonly IBindable<bool> gameIdle = new BindableBool();

        protected override void LoadComplete()
        {
            base.LoadComplete();

            lastInputWasMouse.BindTo(mouseInputDetector.LastInputWasMouseSource);
            lastInputWasMouse.BindValueChanged(_ => updateState(), true);

            if (game != null)
            {
                gameIdle.BindTo(game.IsIdle);
                gameIdle.BindValueChanged(_ => updateState());

                gameActive.BindTo(game.IsActive);
                gameActive.BindValueChanged(_ => updateState());
            }

            Schedule(updateTrailBinding);
        }

        protected override void UpdateState(ValueChangedEvent<Visibility> state) => updateState();

        private void updateState()
        {
            bool combinedVisibility = getCursorVisibility();

            if (visible == combinedVisibility)
                return;

            visible = combinedVisibility;

            if (visible)
                PopIn();
            else
                PopOut();

            updateTrailState();
        }

        private void updateTrailBinding()
        {
            showTrail.UnbindBindings();
            showTrail.Value = false;

            if (rulesetConfigs == null || rulesetStore == null)
                return;

            IRulesetInfo? osuRuleset = rulesetStore.GetRuleset("osu");

            if (osuRuleset == null)
                return;

            var config = rulesetConfigs.GetConfigFor(osuRuleset.CreateInstance());

            if (config is ICursorTrailConfig cursorTrailConfig)
                ((IBindable<bool>)showTrail).BindTo(cursorTrailConfig.ShowCursorTrail);

            showRipples.UnbindBindings();

            if (config is ICursorEffectsConfig cursorEffects)
            {
                showRipples.BindTo(cursorEffects.ShowCursorRipples);
                ripples.CreateVisual = cursorEffects.CreateCursorRipple;
            }

            updateTrailState();
        }

        private void updateTrailState()
        {
            trail.FadeTo(visible && useSkinCursor.Value && trailEnabled.Value && showTrail.Value ? 1 : 0, 200,
                Easing.OutQuint);
            ghosting.Active = visible && useSkinCursor.Value;
            ripples.Alpha = visible && useSkinCursor.Value ? 1 : 0;
        }

        private bool getCursorVisibility()
        {
            // do not display when explicitly set to hidden state.
            if (State.Value == Visibility.Hidden)
                return false;

            // only hide cursor when game is focused, otherwise it should always be displayed.
            if (gameActive.Value)
            {
                // do not display when last input is not mouse.
                if (hideCursorOnNonMouseInput && !lastInputWasMouse.Value)
                    return false;

                // do not display when game is idle.
                if (gameIdle.Value)
                    return false;
            }

            return true;
        }

        protected override void Update()
        {
            base.Update();

            if (activeCursor.SkinCursor is { } skinCursor)
            {
                skinCursor.LogicalPosition = CursorMotion.MenuPosition(activeCursor.Position, DrawHeight);
                ripples.CursorScale = new Vector2(skinCursor.CursorScale);
                trail.CursorScale = new Vector2(skinCursor.CursorScale);
                trail.NewPartScale = skinCursor.CurrentEffectScale;
                trail.PartRotation = skinCursor.DeformationRotation;
                trail.PartInnerRotation = skinCursor.InnerRotation;

                ghosting.CursorScale = new Vector2(skinCursor.CursorScale);
                ghosting.NewPartScale = skinCursor.CurrentEffectScale;
                ghosting.PartRotation = skinCursor.DeformationRotation;
                ghosting.PartInnerRotation = skinCursor.InnerRotation;
            }

            if (dragRotationState != DragRotationState.NotDragging
                && Vector2.Distance(positionMouseDown, lastMovePosition) > 60)
            {
                // make the rotation centre point floating.
                positionMouseDown = Interpolation.ValueAt(0.04f, positionMouseDown, lastMovePosition, 0,
                    Clock.ElapsedFrameTime);
            }
        }

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            if (dragRotationState != DragRotationState.NotDragging)
            {
                lastMovePosition = e.MousePosition;

                float distance = Vector2Extensions.Distance(lastMovePosition, positionMouseDown);

                // don't start rotating until we're moved a minimum distance away from the mouse down location,
                // else it can have an annoying effect.
                if (dragRotationState == DragRotationState.DragStarted && distance > 80)
                    dragRotationState = DragRotationState.Rotating;

                // don't rotate when distance is zero to avoid NaN
                if (dragRotationState == DragRotationState.Rotating && distance > 0)
                {
                    Vector2 offset = e.MousePosition - positionMouseDown;
                    float degrees = float.RadiansToDegrees(MathF.Atan2(-offset.X, offset.Y)) + 24.3f;

                    // Always rotate in the direction of least distance
                    float diff = (degrees - activeCursor.Rotation) % 360;
                    if (diff < -180) diff += 360;
                    if (diff > 180) diff -= 360;
                    degrees = activeCursor.Rotation + diff;

                    activeCursor.RotateTo(degrees, 120, Easing.OutQuint);
                }
            }

            return base.OnMouseMove(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (State.Value == Visibility.Visible)
            {
                // only trigger animation for main mouse buttons
                if (activeCursor.UsesSkinCursor)
                {
                    activeCursor.Expand();
                    if (showRipples.Value)
                        ripples.Emit(e.MousePosition);
                }
                else
                {
                    activeCursor.Scale = new Vector2(1);
                    activeCursor.ScaleTo(0.90f, 800, Easing.OutQuint);

                    activeCursor.AdditiveLayer.Alpha = 0;
                    activeCursor.AdditiveLayer.FadeInFromZero(800, Easing.OutQuint);
                }

                if (!activeCursor.UsesSkinCursor && cursorRotate.Value &&
                    dragRotationState != DragRotationState.Rotating)
                {
                    // if cursor is already rotating don't reset its rotate origin
                    dragRotationState = DragRotationState.DragStarted;
                    positionMouseDown = e.MousePosition;
                }

                playTapSample();
            }

            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            if (!e.HasAnyButtonPressed)
            {
                if (activeCursor.UsesSkinCursor)
                {
                    activeCursor.Contract();
                }
                else
                {
                    activeCursor.AdditiveLayer.FadeOutFromOne(500, Easing.OutQuint);
                    activeCursor.ScaleTo(1, 500, Easing.OutElastic);
                }

                if (dragRotationState != DragRotationState.NotDragging)
                {
                    activeCursor.RotateTo(0, 400 * (0.5f + Math.Abs(activeCursor.Rotation / 960)),
                        Easing.OutElasticQuarter);
                    dragRotationState = DragRotationState.NotDragging;
                }

                if (State.Value == Visibility.Visible)
                    playTapSample(0.8);
            }

            base.OnMouseUp(e);
        }

        protected override void PopIn()
        {
            ghosting.Reset();
            trail.Reset();

            activeCursor.FadeTo(1, 250, Easing.OutQuint);
            activeCursor.ScaleTo(1, 400, Easing.OutQuint);

            if (dragRotationState == DragRotationState.NotDragging)
                activeCursor.RotateTo(0, 400, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            ghosting.Reset();
            trail.Reset();

            activeCursor.FadeTo(0, 250, Easing.OutQuint);
            activeCursor.ScaleTo(0.6f, 250, Easing.In);

            if (dragRotationState == DragRotationState.NotDragging)
                activeCursor.RotateTo(0, 400, Easing.OutQuint);
        }

        private void playTapSample(double baseFrequency = 1f)
        {
            const float random_range = 0.02f;
            SampleChannel channel = tapSample.GetChannel();

            // Scale to [-0.75, 0.75] so that the sample isn't fully panned left or right (sounds weird)
            channel.Balance.Value = (activeCursor.X / DrawWidth * 2 - 1) * OsuGameBase.SFX_STEREO_STRENGTH;
            channel.Frequency.Value = baseFrequency - random_range / 2f + RNG.NextDouble(random_range);
            channel.Volume.Value = baseFrequency;

            channel.Play();
        }

        public partial class Cursor : Container
        {
            private Container cursorContainer = null!;
            private SkinnableGameplayCursor? skinCursor;

            private Bindable<float> menuCursorScale = null!;
            private Bindable<bool> useSkinCursor = null!;

            private TextureStore textures = null!;
            private OsuColour colour = null!;

            private const float base_scale = 0.15f;

            public Sprite AdditiveLayer = null!;

            public bool UsesSkinCursor => skinCursor != null;

            public SkinnableGameplayCursor? SkinCursor => skinCursor;

            public Cursor()
            {
                AutoSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load(OsuConfigManager config, SpecialConfigManager? specialConfig, TextureStore textures,
                              OsuColour colour)
            {
                this.textures = textures;
                this.colour = colour;

                menuCursorScale = config.GetBindable<float>(OsuSetting.MenuCursorSize);
                useSkinCursor = specialConfig?.GetBindable<bool>(SpecialSetting.UseSkinCursor) ?? new Bindable<bool>();

                menuCursorScale.BindValueChanged(_ => updateDefaultCursorScale());
                useSkinCursor.BindValueChanged(_ => buildCursor(), true);
            }

            public void Expand() => skinCursor?.Expand();

            public void Contract() => skinCursor?.Contract();

            private void buildCursor()
            {
                Clear();
                skinCursor = null;

                if (useSkinCursor.Value)
                {
                    AutoSizeAxes = Axes.None;
                    Size = new Vector2(SkinnableGameplayCursor.BASE_SIZE);
                    Origin = Anchor.Centre;

                    skinCursor = new SkinnableGameplayCursor();

                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Children = new Drawable[]
                            {
                                skinCursor,
                                AdditiveLayer = new Sprite
                                {
                                    Blending = BlendingParameters.Additive,
                                    Colour = colour.Pink,
                                    Alpha = 0,
                                },
                            },
                        },
                    };
                }
                else
                {
                    AutoSizeAxes = Axes.Both;
                    Origin = Anchor.TopLeft;

                    Children = new Drawable[]
                    {
                        cursorContainer = new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                new Sprite
                                {
                                    Texture = textures.Get(@"Cursor/menu-cursor"),
                                },
                                AdditiveLayer = new Sprite
                                {
                                    Blending = BlendingParameters.Additive,
                                    Colour = colour.Pink,
                                    Alpha = 0,
                                    Texture = textures.Get(@"Cursor/menu-cursor-additive"),
                                },
                            }
                        }
                    };

                    updateDefaultCursorScale();
                }
            }

            private void updateDefaultCursorScale()
            {
                if (skinCursor == null && cursorContainer != null)
                    cursorContainer.Scale = new Vector2(menuCursorScale.Value * base_scale);
            }
        }

        private partial class MouseInputDetector : Component
        {
            /// <summary>
            /// Whether the last input applied to the game is sourced from mouse.
            /// </summary>
            public IBindable<bool> LastInputWasMouseSource => lastInputWasMouseSource;

            private readonly Bindable<bool> lastInputWasMouseSource = new Bindable<bool>();

            public MouseInputDetector()
            {
                RelativeSizeAxes = Axes.Both;
            }

            protected override bool Handle(UIEvent e)
            {
                switch (e)
                {
                    case MouseDownEvent:
                    case MouseMoveEvent:
                        lastInputWasMouseSource.Value = true;
                        return false;

                    case KeyDownEvent keyDown when !keyDown.Repeat:
                    case JoystickPressEvent:
                    case MidiDownEvent:
                        lastInputWasMouseSource.Value = false;
                        return false;
                }

                return false;
            }
        }

        private enum DragRotationState
        {
            NotDragging,
            DragStarted,
            Rotating,
        }
    }
}
