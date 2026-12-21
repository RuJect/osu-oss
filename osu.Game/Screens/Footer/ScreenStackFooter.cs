// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Skinning;
using osu.Game.Skinning.Select;
using osu.Game.Screens.Ranking;
using osuTK;

namespace osu.Game.Screens.Footer
{
    public partial class ScreenStackFooter : CompositeDrawable
    {
        /// <summary>
        /// Called when logo tracking begins, intended to bring the osu! logo to the frontmost visually.
        /// </summary>
        public Action<bool>? RequestLogoInFront { private get; init; }

        /// <summary>
        /// The back button was pressed.
        /// </summary>
        public Action? BackButtonPressed { private get; init; }

        /// <summary>
        /// The (legacy) back button.
        /// </summary>
        public readonly BackButton BackButton;

        /// <summary>
        /// The footer.
        /// </summary>
        public readonly ScreenFooter Footer;

        /// <summary>
        /// Describes the footer content to be displayed, as requested by the current <see cref="IOsuScreen"/>.
        /// </summary>
        private readonly IBindable<ScreenFooterContent> footerContent = new Bindable<ScreenFooterContent>(ScreenFooterContent.None);

        private readonly ScreenStackTracker screenTracker;

        [Resolved(CanBeNull = true)]
        private ResultsActionRegistry? resultsActions { get; set; }

        // frenzibyte's upstream PRs add the skinnable legacy footer but leave it
        // unmounted. We render it here (ScreenStackFooter is full-screen) inside a
        // DrawSizePreservingFillContainer at the same 1366x768 logical space the PR
        // calibrates its coordinates against, then hand the default footer chrome
        // off to it when a legacy skin is active on an opted-in screen (song select).
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private SpecialConfigManager config { get; set; } = null!;

        [Resolved]
        private IBindable<WorkingBeatmap> beatmap { get; set; } = null!;

        private readonly IBindable<Skin> currentSkin = new Bindable<Skin>();

        private Bindable<bool> footerUseSkin = null!;

        // or this standalone toggle is on.
        private Bindable<bool> legacyFooterStandalone = null!;
        private DrawSizePreservingFillContainer? legacyFooterContainer;
        private LegacyFooter? legacyFooter;
        private bool legacyFooterLoading;
        private int legacyFooterGeneration;

        public ScreenStackFooter(ScreenStack screenStack, ScreenFooter.InputReceptor? inputReceptor = null)
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                BackButton = new BackButton(inputReceptor)
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Action = () => BackButtonPressed?.Invoke(),
                },
                Footer = new ScreenFooter(inputReceptor)
                {
                    RequestLogoInFront = v => RequestLogoInFront?.Invoke(v),
                    BackButtonPressed = () => BackButtonPressed?.Invoke()
                }
            };

            screenTracker = new ScreenStackTracker(screenStack);
            screenTracker.ScreenChanged += onScreenChanged;

            footerContent.BindValueChanged(_ => Scheduler.AddOnce(footerContentChanged));
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            if (resultsActions != null)
                resultsActions.Changed += resultsActionsChanged;

            currentSkin.BindTo(skins.CurrentSkin);
            currentSkin.BindValueChanged(_ => onSkinChanged());

            // Rebuild the legacy footer when the "skin the footer" toggle changes so it
            // applies live (it reads the setting once at construction).
            footerUseSkin = config.GetBindable<bool>(SpecialSetting.LegacyFooterUseSkin);
            footerUseSkin.BindValueChanged(_ => onSkinChanged());

            // The standalone "Legacy footer" toggle only flips whether the footer is mounted, so a plain
            // updateLegacyFooter (lazy-load + fade) is enough - no full skin teardown needed.
            legacyFooterStandalone = config.GetBindable<bool>(SpecialSetting.LegacySongSelectFooter);
            legacyFooterStandalone.BindValueChanged(_ => updateLegacyFooter());

            // When an overlay (mod select etc.) takes/leaves the footer, the legacy
            // chrome must step aside / return.
            Footer.OverlayStateChanged += updateLegacyFooter;

            // the legacy footer hides with the footer (song select's press-and-hold background reveal).
            Footer.State.BindValueChanged(_ => updateLegacyFooter());
        }

        private void onSkinChanged()
        {
            // The legacy footer reads its textures from the skin at load time, so a skin
            // change must drop and rebuild it. The generation bump cancels an in-flight load.
            legacyFooterGeneration++;

            if (legacyFooterContainer != null)
            {
                RemoveInternal(legacyFooterContainer, true);
                legacyFooterContainer = null;
                legacyFooter = null;
            }

            legacyFooterLoading = false;
            updateLegacyFooter();
        }

        private void updateLegacyFooter()
        {
            // toggle is on), and no overlay is active. The gate used to be "a legacy skin is active", which showed the footer
            // regardless of the toggle.
            bool ownsChrome = screenTracker.LeadingScreen is OsuScreen { AllowLegacyFooterSkinning: true }
                              && (footerUseSkin.Value || legacyFooterStandalone.Value);
            bool active = ownsChrome && !Footer.HasActiveOverlay && Footer.State.Value == Visibility.Visible;

            if (active)
                ensureLegacyFooterLoaded();

            legacyFooter?.SetActive(active);
            legacyFooterContainer?.FadeTo(active ? 1 : 0, 120, Easing.OutQuint);

            // Hand the default lazer footer chrome off to the legacy footer (or take it back while a footer-based overlay such as ModSelectOverlay is open).
            Footer.SetDefaultChromeVisible(!ownsChrome || Footer.HasActiveOverlay);
        }

        private void ensureLegacyFooterLoaded()
        {
            if (legacyFooter != null || legacyFooterLoading)
                return;

            legacyFooterLoading = true;
            int generation = legacyFooterGeneration;

            var footer = new LegacyFooter
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                // The legacy footer drives the real song-select actions via the default footer.
                BackAction = () => BackButtonPressed?.Invoke(),
                ModsAction = () =>
                {
                    if (screenTracker.LeadingScreen is Select.SongSelect songSelect)
                        songSelect.ToggleModSelection();
                    else
                        Footer.TriggerFooterButton(0);
                },
                ModsRightClickAction = () =>
                {
                    if (screenTracker.LeadingScreen is Select.SongSelect songSelect)
                        songSelect.ResetAllMods();
                    else
                        Footer.TriggerFooterButton(0);
                },
                RandomAction = () =>
                {
                    if (screenTracker.LeadingScreen is Select.SongSelect songSelect)
                        songSelect.NextRandom();
                    else
                        Footer.TriggerFooterButton(1);
                },
                RandomRightClickAction = () =>
                {
                    if (screenTracker.LeadingScreen is Select.SongSelect songSelect)
                        songSelect.PreviousRandom();
                },
                // as the carousel's context menu).
                OptionsMenuItems = getStableOptionsMenuItems,
                OptionsAction = () =>
                {
                    if (screenTracker.LeadingScreen is Select.SongSelect songSelect)
                        songSelect.ToggleLegacyBeatmapOptions();
                },
            };

            var container = new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1024, 768),
                Alpha = 0,
                Child = footer,
            };

            LoadComponentAsync(container, loaded =>
            {
                if (generation != legacyFooterGeneration)
                {
                    loaded.Dispose();
                    return;
                }

                legacyFooter = footer;
                legacyFooterContainer = loaded;
                legacyFooterLoading = false;
                AddInternal(loaded);
                updateLegacyFooter();
            });
        }

        private osu.Framework.Graphics.UserInterface.MenuItem[] getStableOptionsMenuItems()
        {
            if (screenTracker.LeadingScreen is not Select.ISongSelect songSelect)
                return Array.Empty<osu.Framework.Graphics.UserInterface.MenuItem>();

            var beatmapInfo = beatmap.Value?.BeatmapInfo;

            if (beatmap.IsDefault || beatmapInfo == null)
                return Array.Empty<osu.Framework.Graphics.UserInterface.MenuItem>();

            var items = songSelect.GetForwardActions(beatmapInfo).Cast<osu.Framework.Graphics.UserInterface.MenuItem>().ToList();

            if (beatmapInfo.BeatmapSet != null)
                items.Add(new OsuMenuItem(CommonStrings.DeleteWithConfirmation, MenuItemType.Destructive, () => songSelect.Delete(beatmapInfo.BeatmapSet)));

            return items.ToArray();
        }

        private void onScreenChanged(IScreen lastScreen, IScreen newScreen)
        {
            unbindScreen(lastScreen);
            bindScreen(newScreen);
        }

        private void bindScreen(IScreen screen)
        {
            if (screen is not OsuScreen osuScreen)
            {
                ((Bindable<ScreenFooterContent>)footerContent).Value = ScreenFooterContent.Legacy(showBackButton: true);

                Footer.SetButtons([], [], Direction.Vertical);
                Footer.Hide();
                return;
            }

            footerContent.BindTo(osuScreen.FooterContent);
        }

        private void unbindScreen(IScreen screen)
        {
            if (screen is not OsuScreen osuScreen)
                return;

            footerContent.UnbindFrom(osuScreen.FooterContent);
            // A skinnable footer may have leased the previous screen's bindable. Reset the
            // detached copy before binding to the next screen.
            ((Bindable<ScreenFooterContent>)footerContent).Disabled = false;
        }

        private void resultsActionsChanged()
        {
            if (screenTracker.LeadingScreen is IResultsActionSource and not ResultsScreen)
                Scheduler.AddOnce(footerContentChanged);
        }

        private bool hasResultsActions => screenTracker.LeadingScreen is IResultsActionSource and not ResultsScreen
                                          && resultsActions?.Actions.Count > 0;

        private ScreenFooterContent.FooterMode effectiveMode => footerContent.Value.Mode == ScreenFooterContent.FooterMode.Legacy && hasResultsActions
            ? ScreenFooterContent.FooterMode.Argon
            : footerContent.Value.Mode;

        private void footerContentChanged()
        {
            // Reset whenever footer content changes else this could get stuck in a disabled state.
            Footer.BackButton.Enabled.Value = true;

            switch (effectiveMode)
            {
                case ScreenFooterContent.FooterMode.None:
                    updateLegacyFooter();

                    Footer.SetButtons([], [], Direction.Vertical);
                    Footer.Hide();
                    BackButton.Hide();
                    break;

                case ScreenFooterContent.FooterMode.Legacy:
                    updateLegacyFooter();

                    Footer.SetButtons([], [], Direction.Vertical);
                    Footer.Hide();
                    BackButton.State.Value = footerContent.Value.BackButton ? Visibility.Visible : Visibility.Hidden;
                    break;

                case ScreenFooterContent.FooterMode.Argon:
                    BackButton.State.Value = Visibility.Hidden;
                    Footer.Show();
                    Footer.BackButton.Enabled.Value = footerContent.Value.BackButton;

                    var osuScreen = screenTracker.LeadingScreen as OsuScreen;
                    Debug.Assert(osuScreen != null);

                    bool anyOldButtons = Footer.HasButtons;
                    // the condition below is slightly indirect.
                    // the point is to check if there are any new buttons to show.
                    // checking if the actions to create the buttons are present isn't the same thing - they could return empty enumerables after all.
                    // however, the buttons cannot be reliably constructed at this time because the screen is possibly not loaded yet,
                    // and so buttons created at this time may not be hooked up to screen contents properly.
                    // therefore settle for the next best thing. consumers who set the actions to return empty arrays have only themselves to blame.
                    bool anyNewButtons = footerContent.Value.LeftButtons != null || footerContent.Value.RightButtons != null || hasResultsActions;

                    var direction = anyOldButtons && anyNewButtons ? Direction.Horizontal : Direction.Vertical;

                    if (osuScreen.IsLoaded)
                        updateFooterButtons(osuScreen, direction);
                    else
                    {
                        // ensure the current buttons are immediately disabled on screen change (so they can't be pressed).
                        Footer.SetButtons([], [], direction);

                        osuScreen.OnLoadComplete += _ => updateFooterButtons(osuScreen, direction);
                    }

                    updateLegacyFooter();

                    break;
            }

            void updateFooterButtons(OsuScreen osuScreen, Direction direction)
            {
                // A queued load completion may belong to a screen which has already been left.
                if (!ReferenceEquals(screenTracker.LeadingScreen, osuScreen)
                    || effectiveMode != ScreenFooterContent.FooterMode.Argon)
                    return;

                var leftButtons = footerContent.Value.LeftButtons?.Invoke().ToArray() ?? [];
                var rightButtons = footerContent.Value.RightButtons?.Invoke().ToList() ?? [];
                if (osuScreen is IResultsActionSource source and not ResultsScreen && resultsActions != null)
                    rightButtons.InsertRange(0, resultsActions.Actions.Select(definition => new ResultsActionButton(resultsActions, definition, osuScreen, source)));

                osuScreen.LoadComponentsAgainstScreenDependencies(leftButtons);
                osuScreen.LoadComponentsAgainstScreenDependencies(rightButtons);

                Footer.SetButtons(leftButtons, rightButtons, direction, fitToWidth: hasResultsActions);
                Footer.Show();

                // the footer's pop-in fades the buttons back in, so re-apply the legacy chrome
                // decision after the buttons have been set.
                updateLegacyFooter();
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && resultsActions != null)
                resultsActions.Changed -= resultsActionsChanged;

            base.Dispose(isDisposing);

            Footer.OverlayStateChanged -= updateLegacyFooter;

            screenTracker.Dispose();
        }

        /// <summary>
        /// Recursively represents a single screen stack and any nested subscreen stack.
        /// </summary>
        private class ScreenStackTracker : IDisposable
        {
            /// <summary>
            /// Invoked when the leading screen changes.
            /// </summary>
            /// <remarks>
            /// This differs from <see cref="ScreenStack.ScreenPushed"/> and <see cref="ScreenStack.ScreenExited"/>
            /// because <c>lastScreen</c> and <c>newScreen</c> may be subscreens of the current screen stack.
            /// <br />
            /// As such, no assumptions may be made as to the relation of screens to this entry's <see cref="ScreenStack"/>.
            /// </remarks>
            public event ScreenChangedDelegate? ScreenChanged;

            /// <summary>
            /// The screen stack tracked by this entry.
            /// </summary>
            private readonly ScreenStack stack;

            /// <summary>
            /// An entry corresponding to the subscreen stack of the current screen, if any.
            /// </summary>
            private ScreenStackTracker? subScreenTracker;

            /// <summary>
            /// The screen which should be bound to the screen footer - the most nested subscreen.
            /// </summary>
            public IScreen LeadingScreen => subScreenTracker?.LeadingScreen ?? stack.CurrentScreen;

            public ScreenStackTracker(ScreenStack stack)
            {
                this.stack = stack;

                stack.ScreenPushed += onParentScreenChanged;
                stack.ScreenExited += onParentScreenChanged;
            }

            private void onParentScreenChanged(IScreen lastScreen, IScreen newScreen)
            {
                // The screen which we will be UNBINDING from the screen footer later on.
                IScreen lastLeadingScreen = subScreenTracker?.LeadingScreen ?? lastScreen;

                // Subscreens are attached to a parent screen, so when the parent changes the subscreen must also.
                subScreenTracker?.Dispose();
                subScreenTracker = null;

                // Check if we've switched to a screen that has a subscreen.
                if (newScreen is IHasSubScreenStack newStack)
                {
                    subScreenTracker = new ScreenStackTracker(newStack.SubScreenStack);
                    subScreenTracker.ScreenChanged += onSubScreenScreenChanged;
                }

                ScreenChanged?.Invoke(lastLeadingScreen, LeadingScreen);
            }

            private void onSubScreenScreenChanged(IScreen lastScreen, IScreen newScreen)
            {
                ScreenChanged?.Invoke(lastScreen, newScreen);
            }

            public void Dispose()
            {
                stack.ScreenPushed -= onParentScreenChanged;
                stack.ScreenExited -= onParentScreenChanged;

                if (subScreenTracker != null)
                {
                    subScreenTracker.ScreenChanged -= onSubScreenScreenChanged;
                    subScreenTracker.Dispose();
                }
            }
        }
    }
}
