// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Development;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Game.Graphics.Containers;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets;
using osu.Game.Theming;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Toolbar
{
    public partial class Toolbar : OverlayContainer, IKeyBindingHandler<GlobalAction>
    {
        public const float HEIGHT = 40;
        public const float TOOLTIP_HEIGHT = 30;

        /// <summary>
        /// Whether the user hid this <see cref="Toolbar"/> with <see cref="GlobalAction.ToggleToolbar"/>.
        /// In this state, automatic toggles should not occur, respecting the user's preference to have no toolbar.
        /// </summary>
        private bool hiddenByUser;

        private bool suppressedByScreen;
        private volatile bool disposed;
        private Scheduler updateScheduler;

        public Action OnHome;

        private ToolbarUserButton userButton;

        private Container layout;
        private Container leftButtons;
        private Container rulesetContainer;
        private Container rightButtons;
        private FillFlowContainer leftFlow;
        private FillFlowContainer rightFlow;
        private ToolbarBackground background;

        private bool rulesetBuilt;
        private bool rulesetVertical;
        private Box rulesetGradient;

        private ToolbarPosition placement = ToolbarPosition.Top;
        private bool inverted;
        private FillFlowContainer centerFlow;
        private OsuScrollContainer centerScroll;
        private OsuScrollContainer leftScroll;
        private OsuScrollContainer rightScroll;
        private readonly Container hiddenWidgets = new Container { Alpha = 0 };
        private readonly Dictionary<string, Drawable> widgets = new Dictionary<string, Drawable>();
        public ToolbarLayout WidgetLayout { get; } = new ToolbarLayout();
        internal ToolbarLayoutPreferences LayoutPreferences { get; private set; }

        private Bindable<ToolbarPosition> placementBindable;
        private Bindable<bool> invertBindable;

        private const double transition_time = 500;

        protected readonly IBindable<OverlayActivation> OverlayActivationMode = new Bindable<OverlayActivation>(OverlayActivation.All);

        // Toolbar and its components need keyboard input even when hidden.
        public override bool PropagateNonPositionalInputSubTree => OverlayActivationMode.Value != OverlayActivation.Disabled;

        /// <summary>
        /// The screen edge this toolbar is docked to.
        /// </summary>
        public ToolbarPosition Placement => placement;

        /// <summary>
        /// The distance the toolbar currently extends from its docked screen edge.
        /// Used by <see cref="OsuGame"/> to reserve space for the toolbar.
        /// </summary>
        public float CurrentInset
        {
            get
            {
                switch (placement)
                {
                    case ToolbarPosition.Bottom:
                        return Math.Max(0, DrawHeight - Position.Y);

                    case ToolbarPosition.Left:
                        return Math.Max(0, Position.X + DrawWidth);

                    case ToolbarPosition.Right:
                        return Math.Max(0, DrawWidth - Position.X);

                    default:
                        return Math.Max(0, Position.Y + DrawHeight);
                }
            }
        }

        public Toolbar()
        {
            RelativeSizeAxes = Axes.X;
            Size = new Vector2(1, HEIGHT);
            AlwaysPresent = true;

            registerBuiltIn("settings", "Settings", ToolbarGroup.Start, () => new ToolbarSettingsButton());
            registerBuiltIn("home", "Home", ToolbarGroup.Start, () => new ToolbarHomeButton { Action = () => OnHome?.Invoke() });
            registerBuiltIn("rulesets", "Rulesets", ToolbarGroup.Center, () =>
            {
                var rulesetSelector = new ToolbarRulesetSelector();
                rulesetSelector.Current.BindTo(ruleset);
                return rulesetSelector;
            });
            registerBuiltIn("news", "News", ToolbarGroup.End, () => new ToolbarNewsButton());
            registerBuiltIn("changelog", "Changelog", ToolbarGroup.End, () => new ToolbarChangelogButton());
            registerBuiltIn("wiki", "Wiki", ToolbarGroup.End, () => new ToolbarWikiButton());
            registerBuiltIn("rankings", "Rankings", ToolbarGroup.End, () => new ToolbarRankingsButton());
            registerBuiltIn("beatmaps", "Beatmaps", ToolbarGroup.End, () => new ToolbarBeatmapListingButton());
            registerBuiltIn("chat", "Chat", ToolbarGroup.End, () => new ToolbarChatButton());
            registerBuiltIn("social", "Social", ToolbarGroup.End, () => new ToolbarSocialButton());
            registerBuiltIn("music", "Music", ToolbarGroup.End, () => new ToolbarMusicButton());
            registerBuiltIn("user", "User", ToolbarGroup.End, () => userButton = new ToolbarUserButton());
            registerBuiltIn("clock", "Clock", ToolbarGroup.End, () => new ToolbarClock());
            registerBuiltIn("notifications", "Notifications", ToolbarGroup.End, () => new ToolbarNotificationButton());
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            updateGroupPositions();

            // this only needed to be set for the initial LoadComplete/Update, so layout completes and gets buttons in a state they can correctly handle keyboard input for hotkeys.
            AlwaysPresent = false;
        }

        [Resolved(canBeNull: true)]
        private SpecialConfigManager specialConfig { get; set; }

        [Resolved]
        private Bindable<RulesetInfo> ruleset { get; set; }

        [BackgroundDependencyLoader(true)]
        private void load(OsuGame osuGame, GameHost host)
        {
            updateScheduler = host.UpdateThread.Scheduler;
            HoverInterceptor interceptor;

            Children = new Drawable[]
            {
                background = new ToolbarBackground(),
                layout = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                },
                interceptor = new HoverInterceptor
                {
                    RelativeSizeAxes = Axes.Both
                }
            };

            leftButtons = createEdgeGroup(out leftFlow);
            rightButtons = createEdgeGroup(out rightFlow);
            rulesetContainer = new Container { Name = "Toolbar centre" };
            centerFlow = new FillFlowContainer();
            layout.Children = new Drawable[]
            {
                leftButtons,
                rulesetContainer,
                rightButtons,
                hiddenWidgets,
            };

            ((IBindable<bool>)background.ShowGradient).BindTo(interceptor.ReceivedHover);

            if (osuGame != null)
                OverlayActivationMode.BindTo(osuGame.OverlayActivationMode);
        }

        private Container createEdgeGroup(out FillFlowContainer flow)
        {
            flow = new FillFlowContainer();
            return new Container
            {
                Children = new Drawable[]
                {
                    new Box
                    {
                        Colour = background.UsesGlass ? Color4.Transparent : background.BackgroundColour,
                        RelativeSizeAxes = Axes.Both,
                    },
                },
            };
        }

        private void registerBuiltIn(string id, string name, ToolbarGroup group, Func<Drawable> create)
            => WidgetLayout.Register(new ToolbarWidgetDefinition($"builtin:{id}", name, group, _ => create()));

        /// <summary>Registers a widget on the update thread. The returned handle can be disposed from any thread.</summary>
        public IDisposable RegisterWidget(ToolbarWidgetDefinition definition)
        {
            WidgetLayout.Register(definition);
            return new WidgetRegistration(this, definition.Id);
        }

        private void unregisterWidget(string id)
        {
            if (disposed)
                return;

            if (!ThreadSafety.IsUpdateThread && updateScheduler != null)
            {
                // A plugin can be disposed after the game loop exits. In that case the
                // toolbar's disposal releases its children without running this callback.
                updateScheduler.Add(() => unregisterWidget(id));
                return;
            }

            WidgetLayout.Remove(id);
        }

        private sealed class WidgetRegistration : IDisposable
        {
            private Toolbar owner;
            private readonly string id;

            public WidgetRegistration(Toolbar owner, string id)
            {
                this.owner = owner;
                this.id = id;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref owner, null)?.unregisterWidget(id);
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (specialConfig != null)
            {
                LayoutPreferences = new ToolbarLayoutPreferences(WidgetLayout, specialConfig);
                placementBindable = specialConfig.GetBindable<ToolbarPosition>(SpecialSetting.ToolbarPosition);
                invertBindable = specialConfig.GetBindable<bool>(SpecialSetting.InvertToolbar);
                placement = placementBindable.Value;
                inverted = invertBindable.Value;

                placementBindable.BindValueChanged(p =>
                {
                    placement = p.NewValue;
                    applyLayout();
                });

                invertBindable.BindValueChanged(i =>
                {
                    inverted = i.NewValue;
                    applyLayout();
                });
            }

            WidgetLayout.Changed += rebuildWidgets;
            applyLayout();
        }

        /// <summary>
        /// Reconfigures the toolbar layout to match the current <see cref="placement"/> and inversion state.
        /// </summary>
        private void applyLayout()
        {
            bool vertical = isVertical;
            bool bottom = placement == ToolbarPosition.Bottom;
            bool right = placement == ToolbarPosition.Right;

            // The toolbar itself.
            if (vertical)
            {
                RelativeSizeAxes = Axes.Y;
                Size = new Vector2(HEIGHT, 1);
                Anchor = right ? Anchor.TopRight : Anchor.TopLeft;
                Origin = right ? Anchor.TopRight : Anchor.TopLeft;
            }
            else
            {
                RelativeSizeAxes = Axes.X;
                Size = new Vector2(1, HEIGHT);
                Anchor = bottom ? Anchor.BottomLeft : Anchor.TopLeft;
                Origin = bottom ? Anchor.BottomLeft : Anchor.TopLeft;
            }

            if (State.Value == Visibility.Visible)
            {
                Position = Vector2.Zero;
            }
            else
            {
                Position = placement switch
                {
                    ToolbarPosition.Bottom => new Vector2(0, HEIGHT),
                    ToolbarPosition.Left => new Vector2(-HEIGHT, 0),
                    ToolbarPosition.Right => new Vector2(HEIGHT, 0),
                    _ => new Vector2(0, -HEIGHT),
                };
            }

            // Button groups. Each group stays in its own drawable; inversion changes which edge each group is docked
            // to and reverses the button order within each group (the framework does not support relocating
            // already-loaded drawables between containers).
            leftButtons.AutoSizeAxes = Axes.None;
            leftButtons.Anchor = leftButtons.Origin = Anchor.TopLeft;

            rightButtons.AutoSizeAxes = Axes.None;
            rightButtons.Anchor = rightButtons.Origin = Anchor.TopLeft;

            leftFlow.AutoSizeAxes = Axes.None;
            leftFlow.Direction = vertical ? FillDirection.Vertical : FillDirection.Horizontal;
            leftFlow.Anchor = leftFlow.Origin = Anchor.TopLeft;
            leftFlow.RelativeSizeAxes = vertical ? Axes.X : Axes.Y;
            setRelativeSizeToFill(leftFlow, vertical);
            leftFlow.AutoSizeAxes = vertical ? Axes.Y : Axes.X;

            rightFlow.AutoSizeAxes = Axes.None;
            rightFlow.Direction = vertical ? FillDirection.Vertical : FillDirection.Horizontal;
            rightFlow.Anchor = rightFlow.Origin = Anchor.TopLeft;
            rightFlow.RelativeSizeAxes = vertical ? Axes.X : Axes.Y;
            setRelativeSizeToFill(rightFlow, vertical);
            rightFlow.AutoSizeAxes = vertical ? Axes.Y : Axes.X;

            background.SetPlacement(placement);
            applyRulesetContainer(vertical);
            updateRulesetGradient(vertical);
            rebuildWidgets();

            if (State.Value == Visibility.Visible)
                PopIn();
        }

        private void rebuildWidgets()
        {
            var definitions = WidgetLayout.Definitions.ToDictionary(definition => definition.Id);
            var context = new ToolbarLayoutContext(placement, isVertical ? ToolbarOrientation.Vertical : ToolbarOrientation.Horizontal, inverted);
            leftFlow.Clear(false);
            centerFlow.Clear(false);
            hiddenWidgets.Clear(false);
            rightFlow.Clear(false);

            foreach (string id in widgets.Keys.Where(id => !definitions.ContainsKey(id)).ToArray())
            {
                var removedWidget = widgets[id];
                widgets.Remove(id);
                try
                {
                    removedWidget.Dispose();
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, $"Failed to dispose toolbar widget '{id}'.");
                }
            }

            var items = WidgetLayout.Items;
            foreach (var item in inverted ? items.Reverse() : items)
            {
                if (!item.Visible && !item.Id.StartsWith("builtin:", StringComparison.Ordinal))
                    continue;

                var definition = definitions[item.Id];
                if (!widgets.TryGetValue(item.Id, out Drawable drawable))
                    widgets.Add(item.Id, drawable = definition.Create(context));

                switch (drawable)
                {
                    case ToolbarButton button:
                        button.SetPlacement(placement);
                        break;
                    case ToolbarClock toolbarClock:
                        toolbarClock.SetPlacement(placement);
                        break;
                    case ToolbarRulesetSelector selector:
                        selector.SetPlacement(placement);
                        selector.SetInverted(inverted);
                        break;
                }

                try
                {
                    definition.UpdateLayout?.Invoke(drawable, context);
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, $"Failed to update toolbar widget '{item.Id}'.");
                }
                if (!item.Visible)
                {
                    hiddenWidgets.Add(drawable);
                    continue;
                }

                (item.Group switch
                {
                    ToolbarGroup.Start => leftFlow,
                    ToolbarGroup.End => rightFlow,
                    _ => centerFlow
                }).Add(drawable);
            }
        }

        private static void setRelativeSizeToFill(Drawable drawable, bool vertical)
        {
            // Changing RelativeSizeAxes preserves the previous absolute size. Reset the relative axis to fill the parent.
            if (vertical)
                drawable.Width = 1;
            else
                drawable.Height = 1;
        }

        private void updateGroupPositions()
        {
            if (leftScroll == null)
                return;

            float length = isVertical ? DrawHeight : DrawWidth;
            float startLength = isVertical ? leftFlow.DrawHeight : leftFlow.DrawWidth;
            float endLength = isVertical ? rightFlow.DrawHeight : rightFlow.DrawWidth;
            float scale = startLength + endLength > length ? length / (startLength + endLength) : 1;
            startLength *= scale;
            endLength *= scale;

            setGroupBounds(leftButtons, inverted ? length - startLength : 0, startLength);
            setGroupBounds(rightButtons, inverted ? 0 : length - endLength, endLength);
            float centerLength = Math.Max(0, length - startLength - endLength);
            setGroupBounds(rulesetContainer, inverted ? endLength : startLength, centerLength);

            alignFlow(leftFlow, ToolbarGroup.Start, startLength);
            alignFlow(centerFlow, ToolbarGroup.Center, centerLength);
            alignFlow(rightFlow, ToolbarGroup.End, endLength);

            updateEdgeOverflow(leftScroll, ToolbarGroup.Start, scale < 1);
            updateEdgeOverflow(rightScroll, ToolbarGroup.End, scale < 1);
        }

        private void updateEdgeOverflow(OsuScrollContainer scroll, ToolbarGroup group, bool overflowing)
        {
            if (scroll.Masking == overflowing)
                return;

            scroll.Masking = overflowing;
            var alignment = WidgetLayout.GetAlignment(group);
            if (overflowing && alignment == ToolbarGroupAlignment.End)
                scroll.ScrollToEnd(animated: false);
            else
                scroll.ScrollToStart(animated: false);
        }

        private void alignFlow(FillFlowContainer flow, ToolbarGroup group, float length)
        {
            float spare = Math.Max(0, length - (isVertical ? flow.DrawHeight : flow.DrawWidth));
            float offset = WidgetLayout.GetAlignment(group) switch
            {
                ToolbarGroupAlignment.Center => spare / 2,
                ToolbarGroupAlignment.End => spare,
                _ => 0
            };

            flow.Position = isVertical ? new Vector2(0, offset) : new Vector2(offset, 0);
        }

        private void setGroupBounds(Container group, float offset, float length)
        {
            group.Position = isVertical ? new Vector2(0, offset) : new Vector2(offset, 0);
            group.Size = isVertical ? new Vector2(DrawWidth, length) : new Vector2(length, DrawHeight);
        }

        private OsuScrollContainer replaceEdgeScroll(Container group, OsuScrollContainer scroll, FillFlowContainer flow, bool vertical)
        {
            if (scroll != null)
            {
                scroll.Remove(flow, false);
                group.Remove(scroll, true);
            }

            var replacement = new OsuScrollContainer(vertical ? Direction.Vertical : Direction.Horizontal)
            {
                RelativeSizeAxes = Axes.Both,
                ScrollbarVisible = false,
                Masking = false,
                Child = flow,
            };

            group.Add(replacement);
            return replacement;
        }

        private void applyRulesetContainer(bool vertical)
        {
            // The scroll container's direction cannot be changed at runtime, so it (along with the selector) is rebuilt on orientation changes.
            if (rulesetBuilt && rulesetVertical == vertical)
                return;

            leftScroll = replaceEdgeScroll(leftButtons, leftScroll, leftFlow, vertical);
            rightScroll = replaceEdgeScroll(rightButtons, rightScroll, rightFlow, vertical);
            centerScroll?.Remove(centerFlow, false);
            rulesetContainer.Clear(true);
            centerFlow.AutoSizeAxes = Axes.None;
            centerFlow.Direction = vertical ? FillDirection.Vertical : FillDirection.Horizontal;
            centerFlow.RelativeSizeAxes = vertical ? Axes.X : Axes.Y;
            setRelativeSizeToFill(centerFlow, vertical);
            centerFlow.AutoSizeAxes = vertical ? Axes.Y : Axes.X;

            centerScroll = new OsuScrollContainer(vertical ? Direction.Vertical : Direction.Horizontal)
            {
                ScrollbarVisible = false,
                RelativeSizeAxes = Axes.Both,
                Masking = false,
                Child = centerFlow,
            };

            rulesetContainer.Add(centerScroll);
            rulesetContainer.Add(rulesetGradient = new Box
            {
                Width = vertical ? 1 : 50,
                Height = vertical ? 50 : 1,
                RelativeSizeAxes = vertical ? Axes.X : Axes.Y,
            });

            rulesetBuilt = true;
            rulesetVertical = vertical;

            updateRulesetGradient(vertical);
        }

        /// <summary>
        /// Positions the ruleset selector's overflow fade against the side where content continues.
        /// </summary>
        private void updateRulesetGradient(bool vertical)
        {
            if (rulesetGradient == null)
                return;

            Color4 fadeColour = background.BackgroundColour.Opacity(background.UsesGlass ? 0.6f : 1f);

            rulesetGradient.Colour = vertical
                ? (inverted
                    ? ColourInfo.GradientVertical(fadeColour, fadeColour.Opacity(0))
                    : ColourInfo.GradientVertical(fadeColour.Opacity(0), fadeColour))
                : (inverted
                    ? ColourInfo.GradientHorizontal(fadeColour, fadeColour.Opacity(0))
                    : ColourInfo.GradientHorizontal(fadeColour.Opacity(0), fadeColour));

            rulesetGradient.Anchor = vertical ? (inverted ? Anchor.TopLeft : Anchor.BottomLeft) : (inverted ? Anchor.TopLeft : Anchor.TopRight);
            rulesetGradient.Origin = rulesetGradient.Anchor;
        }

        private bool isVertical => placement is ToolbarPosition.Left or ToolbarPosition.Right;

        public partial class ToolbarBackground : Container
        {
            public Bindable<bool> ShowGradient { get; } = new BindableBool();

            public Color4 BackgroundColour { get; } = new OverlayColourProvider(OverlayColourScheme.Blue).Background6;

            public bool UsesGlass => ThemeManager.GlassActive;

            private readonly Box gradientBackground;

            public ToolbarBackground()
            {
                RelativeSizeAxes = Axes.Both;
                Children = new Drawable[]
                {
                    new GlassBackdrop
                    {
                        TintColour = BackgroundColour.Opacity(ThemeManager.Current.GetSurfaceAlpha("toolbar", 0.72f)),
                        BlurSigma = Math.Max(2.5f, ThemeManager.Current.GlassBlur / 4f),
                        FrameBufferScale = 0.5f,
                    },
                    gradientBackground = new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Anchor = Anchor.BottomLeft,
                        Alpha = 0,
                        Height = 80,
                        Colour = ColourInfo.GradientVertical(
                            OsuColour.Gray(0f).Opacity(0.7f), OsuColour.Gray(0).Opacity(0)),
                    },
                };
            }

            /// <summary>
            /// Positions the hover gradient against the correct edge for the given toolbar placement.
            /// </summary>
            public void SetPlacement(ToolbarPosition placement)
            {
                switch (placement)
                {
                    case ToolbarPosition.Bottom:
                        gradientBackground.RelativeSizeAxes = Axes.X;
                        gradientBackground.Size = new Vector2(1, 80);
                        gradientBackground.Anchor = Anchor.TopLeft;
                        gradientBackground.Origin = Anchor.TopLeft;
                        gradientBackground.Colour = ColourInfo.GradientVertical(OsuColour.Gray(0).Opacity(0), OsuColour.Gray(0f).Opacity(0.7f));
                        break;

                    case ToolbarPosition.Left:
                        gradientBackground.RelativeSizeAxes = Axes.Y;
                        gradientBackground.Size = new Vector2(80, 1);
                        gradientBackground.Anchor = Anchor.TopRight;
                        gradientBackground.Origin = Anchor.TopRight;
                        gradientBackground.Colour = ColourInfo.GradientHorizontal(OsuColour.Gray(0f).Opacity(0.7f), OsuColour.Gray(0).Opacity(0));
                        break;

                    case ToolbarPosition.Right:
                        gradientBackground.RelativeSizeAxes = Axes.Y;
                        gradientBackground.Size = new Vector2(80, 1);
                        gradientBackground.Anchor = Anchor.TopLeft;
                        gradientBackground.Origin = Anchor.TopLeft;
                        gradientBackground.Colour = ColourInfo.GradientHorizontal(OsuColour.Gray(0).Opacity(0), OsuColour.Gray(0f).Opacity(0.7f));
                        break;

                    default:
                        gradientBackground.RelativeSizeAxes = Axes.X;
                        gradientBackground.Size = new Vector2(1, 80);
                        gradientBackground.Anchor = Anchor.BottomLeft;
                        gradientBackground.Origin = Anchor.BottomLeft;
                        gradientBackground.Colour = ColourInfo.GradientVertical(OsuColour.Gray(0f).Opacity(0.7f), OsuColour.Gray(0).Opacity(0));
                        break;
                }
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                ShowGradient.BindValueChanged(_ => updateState(), true);
            }

            private void updateState()
            {
                if (ShowGradient.Value)
                    gradientBackground.FadeIn(2500, Easing.OutQuint);
                else
                    gradientBackground.FadeOut(200, Easing.OutQuint);
            }
        }

        /// <summary>
        /// Whenever the mouse cursor is within the bounds of the toolbar, we want the background gradient to show, for toolbar button descriptions to be legible.
        /// Unfortunately we also need to ensure that the toolbar buttons handle hover, to prevent the possibility of multiple descriptions being shown
        /// due to hover events passing through multiple buttons.
        /// This drawable is a workaround, that when placed front-most in the toolbar, allows to see whether hover events have been propagated through it without handling them.
        /// </summary>
        private partial class HoverInterceptor : Drawable
        {
            public IBindable<bool> ReceivedHover => receivedHover;
            private readonly Bindable<bool> receivedHover = new BindableBool();

            protected override bool OnHover(HoverEvent e)
            {
                receivedHover.Value = true;
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                receivedHover.Value = false;
                base.OnHoverLost(e);
            }
        }

        /// <summary>
        /// Whether the current screen hides the toolbar (the legacy song select does).
        /// </summary>
        public bool SuppressedByScreen
        {
            get => suppressedByScreen;
            set
            {
                if (suppressedByScreen == value)
                    return;

                suppressedByScreen = value;

                if (value)
                    Hide();
                else
                    Show();
            }
        }

        protected override void UpdateState(ValueChangedEvent<Visibility> state)
        {
            bool blockShow = hiddenByUser || suppressedByScreen || OverlayActivationMode.Value == OverlayActivation.Disabled;

            if (state.NewValue == Visibility.Visible && blockShow)
            {
                State.Value = Visibility.Hidden;
                return;
            }

            base.UpdateState(state);
        }

        protected override void PopIn()
        {
            switch (placement)
            {
                case ToolbarPosition.Bottom:
                case ToolbarPosition.Top:
                    this.MoveToY(0, transition_time, Easing.OutQuint);
                    break;

                case ToolbarPosition.Left:
                case ToolbarPosition.Right:
                    this.MoveToX(0, transition_time, Easing.OutQuint);
                    break;
            }

            this.FadeIn(transition_time / 4, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            userButton?.StateContainer?.Hide();

            switch (placement)
            {
                case ToolbarPosition.Bottom:
                    this.MoveToY(DrawSize.Y, transition_time, Easing.OutQuint);
                    break;

                case ToolbarPosition.Top:
                    this.MoveToY(-DrawSize.Y, transition_time, Easing.OutQuint);
                    break;

                case ToolbarPosition.Left:
                    this.MoveToX(-DrawSize.X, transition_time, Easing.OutQuint);
                    break;

                case ToolbarPosition.Right:
                    this.MoveToX(DrawSize.X, transition_time, Easing.OutQuint);
                    break;
            }

            this.FadeOut(transition_time, Easing.InQuint);
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (OverlayActivationMode.Value == OverlayActivation.Disabled)
                return false;

            foreach (var button in hiddenWidgets.Children.OfType<ToolbarButton>())
            {
                if (button.OnPressed(e))
                    return true;
            }

            switch (e.Action)
            {
                case GlobalAction.ToggleToolbar when !suppressedByScreen:
                    hiddenByUser = State.Value == Visibility.Visible; // set before toggling to allow the operation to always succeed.
                    ToggleVisibility();
                    return true;
            }

            return false;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                disposed = true;
                WidgetLayout.Changed -= rebuildWidgets;
                foreach (var widget in widgets.Values.Where(widget => widget.Parent == null))
                    widget.Dispose();
            }

            base.Dispose(isDisposing);
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }
    }
}
