// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Skinning;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;
using CommonStrings = osu.Game.Localisation.CommonStrings;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Bottom-left ranking panel for the legacy UI: a scope dropdown
    /// ("Local Ranking") plus the beatmap's score list (rank badge / player / score /
    /// accuracy), and "selection-norecords" graphic when there is nothing. It uses the
    /// shared <see cref="LeaderboardManager"/> only while the legacy UI is active, so it does not
    /// fight the modern leaderboard's fetches.
    /// </summary>
    public partial class LegacyLeaderboard : CompositeDrawable
    {
        public readonly Bindable<BeatmapLeaderboardScope> Scope = new Bindable<BeatmapLeaderboardScope>(BeatmapLeaderboardScope.Local);

        internal BeatmapLeaderboardScope? InitialPreferredScope { get; init; }

        internal BeatmapLeaderboardScope PreferredScope => preferredScope;

        /// <summary>
        /// Fired by SongSelect (with carousel.ScrollToSelection). Hovering the leaderboard
        /// returns the carousel to the selected song, as in the normal mode. It only fires over
        /// the leaderboard's actual region (scores / dropdown / PB), not the empty area beside it.
        /// </summary>
        public Action? HoverScrollRequested { get; init; }

        private InputManager inputManager = null!;
        private bool wasLeaderboardHovered;

        // The scope the user wants for beatmaps with an online leaderboard (Global by default when
        private BeatmapLeaderboardScope preferredScope = BeatmapLeaderboardScope.Local;
        private bool updatingScopeProgrammatically;

        // The last criteria we requested: if another component asks the shared
        // LeaderboardManager for something else while we are visible, we reclaim it once.
        private LeaderboardCriteria? lastFetchedCriteria;
        private bool reclaimedForeignFetch;

        [Resolved]
        private SpecialConfigManager config { get; set; } = null!;

        /// <summary>Whether the legacy UI (and therefore this leaderboard) is visible right now.</summary>
        private Bindable<bool> legacyActive = null!;

        [Resolved]
        private LeaderboardManager leaderboardManager { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<WorkingBeatmap> beatmap { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        private readonly IBindable<LeaderboardScores?> scores = new Bindable<LeaderboardScores?>();

        private OsuScrollContainer scoreScroll = null!;
        private Container scoreContainer = null!;
        private Container personalBest = null!;
        private LegacyStableDropdown<BeatmapLeaderboardScope> scopeDropdown = null!;

        private Container proxyHome = null!;
        private Drawable? scopeDropdownProxy;
        private bool holdInFrontLayer = true;

        public bool HoldInFrontLayer
        {
            get => holdInFrontLayer;
            set
            {
                if (holdInFrontLayer == value)
                    return;

                holdInFrontLayer = value;
                updateFrontLayer();
            }
        }

        [Resolved(CanBeNull = true)]
        private ScreenFrontLayer? frontLayer { get; set; }
        private Sprite noRecords = null!;
        private LoadingSpinner loadingSpinner = null!;

        private const float row_step = 52;

        private const float list_width = 410;
        private const int max_rows = 8;

        private const float list_top = 150;

        private static readonly Vector2 no_records_position = new Vector2(118, 170) * 1.6f;
        private const float no_records_slide = 30 * 1.6f;
        private const float scroll_height = max_rows * row_step;

        // The Personal Best sits below the scroll (not part of it), with a small gap.
        private const float pb_top = list_top + scroll_height + 12;

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SkinManager skins)
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                // Score list with drag scrolling. Rows are positioned by hand (Y = i * step)
                // inside the scroll so each does its own slide-in without fighting a flow.
                // Fixed height (max_rows) so the bottom-left area always keeps
                // the input (the carousel does not drag there), and extra scores scroll.
                scoreScroll = new OsuScrollContainer
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(2, list_top),
                    Width = list_width,
                    Height = scroll_height,
                    ScrollbarVisible = false,
                    Child = scoreContainer = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                    },
                },
                loadingSpinner = new LoadingSpinner
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.Centre,
                    Position = new Vector2(2 + list_width / 2, list_top + 180),
                },
                noRecords = new Sprite
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.Centre,
                    Position = no_records_position,
                    Texture = skin.GetStableTexture(@"selection-norecords") ?? skins.DefaultClassicSkin.GetStableTexture(@"selection-norecords"),
                    Alpha = 0,
                },
                // Personal Best section, below the scroll (it does not scroll with the list).
                personalBest = new Container
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(2, pb_top),
                    Width = list_width,
                    AutoSizeAxes = Axes.Y,
                },
                // Drawn last so the dropdown's open menu stays above the scores / "no records".
                scopeDropdown = new LegacyStableDropdown<BeatmapLeaderboardScope>
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(8, 117),
                    Width = 309,
                    AccentColour = new Color4(31 / 255f, 184 / 255f, 255 / 255f, 1f),
                    HoverColour = new Color4(255 / 255f, 102 / 255f, 171 / 255f, 1f),
                    Items = Enum.GetValues<BeatmapLeaderboardScope>(),
                    ItemText = scope => $@"{scope} Ranking",
                    Current = { BindTarget = Scope },
                },
                proxyHome = new Container
                {
                    Depth = -10,
                },
            };

            scopeDropdownProxy = scopeDropdown.CreateProxy();
            scopeDropdownProxy.Depth = ScreenFrontLayer.Depths.TOP_CONTROLS;
            proxyHome.Add(scopeDropdownProxy);
        }

        // Full-screen overlay, but only the leaderboard's content (scores / dropdown)
        // should capture input. The empty right side lets input through so the carousel can be dragged.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
            => scoreScroll.ReceivePositionalInputAt(screenSpacePos)
               || personalBest.ReceivePositionalInputAt(screenSpacePos)
               || scopeDropdown.ReceivePositionalInputAt(screenSpacePos);

        private void updateFrontLayer()
        {
            if (frontLayer == null || scopeDropdownProxy == null)
                return;

            frontLayer.Hold(scopeDropdownProxy, holdInFrontLayer, proxyHome);
        }

        protected override void Update()
        {
            base.Update();

            updateFrontLayer();

            // When the mouse enters the leaderboard's actual region (the same one that captures
            // input), trigger the scroll-to-selection once. The empty area beside it does not
            // count (ReceivePositionalInputAt is false there), so it stays drag-scroll only.
            bool over = HoverScrollRequested != null
                        && ReceivePositionalInputAt(inputManager.CurrentState.Mouse.Position);

            if (over && !wasLeaderboardHovered)
                HoverScrollRequested?.Invoke();

            wasLeaderboardHovered = over;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (scopeDropdownProxy != null)
                frontLayer?.Release(scopeDropdownProxy);

            base.Dispose(isDisposing);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            inputManager = GetContainingInputManager()!;

            legacyActive = config.GetBindable<bool>(SpecialSetting.LegacyFooterUseSkin);

            scores.BindTo(leaderboardManager.Scores);
            scores.BindValueChanged(_ => updateScores());

            // with an online leaderboard; without login it stays Local.
            preferredScope = InitialPreferredScope
                             ?? (!Scope.IsDefault ? Scope.Value : api.IsLoggedIn ? BeatmapLeaderboardScope.Global : BeatmapLeaderboardScope.Local);

            beatmap.BindValueChanged(_ =>
            {
                applyScopeForBeatmap();
                refetch();
            });
            ruleset.BindValueChanged(_ => refetch());
            Scope.BindValueChanged(scope =>
            {
                // Only the user's changes update the preference; forced switches to Local
                // (a beatmap without an online leaderboard) do not overwrite it.
                if (!updatingScopeProgrammatically)
                    preferredScope = scope.NewValue;

                refetch();
            });
            legacyActive.BindValueChanged(active =>
            {
                if (active.NewValue)
                {
                    applyScopeForBeatmap();
                    refetch();
                }
            }, true);

            updateScores();
        }

        // Beatmaps without an online leaderboard (unranked / no online ID): force Local; otherwise
        // return to the user's preferred scope.
        private void applyScopeForBeatmap()
        {
            var target = hasOnlineLeaderboard() ? preferredScope : BeatmapLeaderboardScope.Local;

            if (Scope.Value == target)
                return;

            updatingScopeProgrammatically = true;
            Scope.Value = target;
            updatingScopeProgrammatically = false;
        }

        private bool hasOnlineLeaderboard()
        {
            var info = beatmap.Value?.BeatmapInfo;

            if (info == null || info.OnlineID <= 0)
                return false;

            switch (info.BeatmapSet?.Status ?? info.Status)
            {
                case BeatmapOnlineStatus.Ranked:
                case BeatmapOnlineStatus.Approved:
                case BeatmapOnlineStatus.Qualified:
                case BeatmapOnlineStatus.Loved:
                    return true;

                default:
                    return false;
            }
        }

        private void refetch()
        {
            // Only take over the leaderboard while the legacy UI is visible; otherwise leave it to the
            // modern leaderboard so the fetches do not clash.
            if (!legacyActive.Value)
                return;

            lastFetchedCriteria = new LeaderboardCriteria(beatmap.Value?.BeatmapInfo, ruleset.Value, Scope.Value, null);
            reclaimedForeignFetch = false;
            leaderboardManager.FetchWithCriteria(lastFetchedCriteria);
        }

        private void updateScores()
        {
            if (IsDisposed)
                return;

            // Foreign fetch: another component asked the shared LeaderboardManager for something else
            // while the legacy UI is still active (e.g. a lookup from the modern mode). Those scores are
            // not ours: don't show them, and reclaim our criteria once (no loop:
            // if the other one asks again, it wins).
            if (legacyActive.Value && lastFetchedCriteria != null && leaderboardManager.CurrentCriteria != null
                && !leaderboardManager.CurrentCriteria.Equals(lastFetchedCriteria))
            {
                if (!reclaimedForeignFetch)
                {
                    reclaimedForeignFetch = true;
                    Scheduler.AddOnce(() => leaderboardManager.FetchWithCriteria(lastFetchedCriteria));
                }

                return;
            }

            var result = scores.Value;

            // null == a fetch is in progress: clear, show the spinner and wait for the results.
            if (result == null)
            {
                scoreContainer.Clear();
                personalBest.Clear();
                noRecords.FadeOut(80);
                loadingSpinner.Show();
                return;
            }

            loadingSpinner.Hide();
            scoreContainer.Clear();
            personalBest.Clear();
            scoreScroll.ScrollToStart(false);

            var top = result.TopScores;

            if (top.Count == 0)
            {
                noRecords.ClearTransforms();
                noRecords.MoveTo(no_records_position).MoveToOffset(new Vector2(0, no_records_slide), 400, Easing.Out);
                noRecords.FadeInFromZero(400);
                return;
            }

            noRecords.FadeOut(80);

            var list = top.Take(50).ToList();
            int cascade = 0;

            for (int i = 0; i < list.Count; i++)
            {
                long? diff = i < list.Count - 1 ? list[i].TotalScore - list[i + 1].TotalScore : null;
                addAnimated(scoreContainer, new LegacyScoreRow(list[i], list[i].User.Username, diff) { Y = i * row_step }, cascade++);
            }

            // Personal Best section, below the scroll (positions are relative to personalBest).
            addAnimated(personalBest, new StrokedLegacyText
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopCentre,
                Position = new Vector2(list_width / 2, 0),
                Text = @"Personal Best",
                Font = LegacyFonts.Get(20, FontWeight.Bold),
            }, cascade++);

            if (result.UserScore != null)
            {
                string name = result.UserScore.Position is int pos
                    ? $"#{pos:#,0} of {result.TotalScores:#,0}"
                    : result.UserScore.User.Username;

                addAnimated(personalBest, new LegacyScoreRow(result.UserScore, name, null) { Y = 28 }, cascade);
            }
            else
            {
                // The empty placeholder still gets the same dark box, as if a score were there.
                addAnimated(personalBest, new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 50,
                    Y = 28,
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 4,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(new Color4(0f, 0f, 0f, 0.5f), new Color4(0f, 0f, 0f, 0.12f)),
                            },
                        },
                        new StrokedLegacyText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Text = @"No personal record set",
                            Font = LegacyFonts.Get(20, FontWeight.Light),
                        },
                    },
                }, cascade);
            }
        }

        /// <summary>
        /// Adds an element to <paramref name="target"/> with cascading pop-in: it slides
        /// </summary>
        private void addAnimated(Container target, Drawable d, int cascadeIndex)
        {
            float targetX = d.X;
            target.Add(d);

            d.MoveToX(targetX - 30).FadeOut();
            d.Delay(cascadeIndex * 50).FadeIn(200, Easing.OutQuint).MoveToX(targetX, 400, Easing.OutBack);
        }

        private partial class LegacyScoreRow : OsuClickableContainer, IHasContextMenu, IHasCustomTooltip<ScoreInfo>
        {
            private readonly ScoreInfo score;
            private readonly string displayName;
            private readonly long? scoreDiff;

            private static readonly OverlayColourProvider fallback_colour = new OverlayColourProvider(OverlayColourScheme.Blue);

            [Resolved]
            private ScoreManager scoreManager { get; set; } = null!;

            [Resolved]
            private IAPIProvider api { get; set; } = null!;

            [Resolved(CanBeNull = true)]
            private OverlayColourProvider? colourProvider { get; set; }

            [Resolved(CanBeNull = true)]
            private Bindable<IReadOnlyList<Mod>>? selectedMods { get; set; }

            [Resolved(CanBeNull = true)]
            private ISongSelect? songSelect { get; set; }

            [Resolved(CanBeNull = true)]
            private IDialogOverlay? dialogOverlay { get; set; }

            [Resolved(CanBeNull = true)]
            private OsuGame? game { get; set; }

            private Box hoverHighlight = null!;

            public LegacyScoreRow(ScoreInfo score, string displayName, long? scoreDiff)
            {
                this.score = score;
                this.displayName = displayName;
                this.scoreDiff = scoreDiff;
            }

            [BackgroundDependencyLoader]
            private void load(ISkinSource skin, SkinManager skins)
            {
                RelativeSizeAxes = Axes.X;
                Height = 50;

                if (songSelect?.CanPresentScore == true)
                    Action = () => songSelect.PresentScore(score);

                string modString = string.Join(@",", score.Mods.Select(m => m.Acronym));

                var rightColumn = new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    X = -10,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 1),
                };

                if (modString.Length > 0)
                    rightColumn.Add(shadowed(modString, 14, FontWeight.Bold, Anchor.TopRight));

                rightColumn.Add(shadowed($"{score.Accuracy:0.00%}", 16, FontWeight.Bold, Anchor.TopRight));
                rightColumn.Add(shadowed(scoreDiff is long d ? $"+{d:#,0}" : @"-", 13, FontWeight.Regular, Anchor.TopRight, new Color4(0.82f, 0.86f, 0.9f, 1f)));

                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 4,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(new Color4(0f, 0f, 0f, 0.5f), new Color4(0f, 0f, 0f, 0.12f)),
                            },
                            hoverHighlight = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                                Alpha = 0,
                            },
                        },
                    },
                    // Order: the avatar first (far left), then the grade badge, then the name.
                    new UpdateableAvatar(score.User, isInteractive: false)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 6,
                        Size = new Vector2(44),
                        Masking = true,
                        CornerRadius = 4,
                    },
                    // FillMode only applies with RelativeSizeAxes = Both; on a fixed-size sprite it
                    // is a no-op, and non-square rank badges came out stretched horizontally. So wrap
                    // it in a fixed slot and let the sprite fit inside.
                    new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 56,
                        Size = new Vector2(44),
                        Child = new Sprite
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            RelativeSizeAxes = Axes.Both,
                            FillMode = FillMode.Fit,
                            Texture = skin.GetStableTexture($@"ranking-{score.Rank}-small") ?? skins.DefaultClassicSkin.GetStableTexture($@"ranking-{score.Rank}-small"),
                        },
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 114,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Children = new Drawable[]
                        {
                            shadowed(displayName, 25, FontWeight.Regular, Anchor.TopLeft),
                            shadowed($"Score: {score.TotalScore:#,0} ({score.MaxCombo:#,0}x)", 17, FontWeight.Regular, Anchor.TopLeft),
                        },
                    },
                    rightColumn,
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverHighlight.FadeTo(0.1f, 100, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hoverHighlight.FadeOut(250, Easing.OutQuint);
                base.OnHoverLost(e);
            }

            ITooltip<ScoreInfo> IHasCustomTooltip<ScoreInfo>.GetCustomTooltip() => new BeatmapLeaderboardScore.LeaderboardScoreTooltip(colourProvider ?? fallback_colour);

            ScoreInfo IHasCustomTooltip<ScoreInfo>.TooltipContent => score;

            MenuItem[] IHasContextMenu.ContextMenuItems
            {
                get
                {
                    var items = new List<MenuItem>();

                    // System mods are never copied.
                    var copyableMods = score.Mods.Where(m => m.Type != ModType.System).ToArray();

                    if (copyableMods.Length > 0 && selectedMods is { Disabled: false })
                    {
                        items.Add(new OsuMenuItem(SongSelectStrings.UseTheseMods, MenuItemType.Highlighted, () =>
                        {
                            if (!selectedMods.Disabled)
                                selectedMods.Value = copyableMods.Select(m => m.DeepClone()).ToArray();
                        }));
                    }

                    if (score.OnlineID > 0)
                        items.Add(new OsuMenuItem(CommonStrings.CopyLink, MenuItemType.Standard, () => game?.CopyToClipboard($@"{api.Endpoints.Value.WebsiteUrl}/scores/{score.OnlineID}")));

                    if (score.Files.Count <= 0)
                        return items.ToArray();

                    if (items.Count > 0)
                        items.Add(new OsuMenuItemSpacer());

                    if (songSelect?.CanPresentScore == true)
                        items.Add(new OsuMenuItem(SongSelectStrings.WatchReplay, MenuItemType.Standard, () => songSelect.PresentScore(score, ScorePresentType.Gameplay)));

                    items.Add(new OsuMenuItem(CommonStrings.Export, MenuItemType.Standard, () => scoreManager.Export(score)));
                    items.Add(new OsuMenuItem(WebCommonStrings.ButtonsDelete, MenuItemType.Destructive, () => dialogOverlay?.Push(new LocalScoreDeleteDialog(score))));

                    return items.ToArray();
                }
            }

            private static StrokedLegacyText shadowed(string text, float size, FontWeight weight, Anchor anchor, Color4? colour = null) => new StrokedLegacyText
            {
                Anchor = anchor,
                Origin = anchor,
                Text = text,
                Font = LegacyFonts.Get(size, weight),
                Colour = colour ?? Color4.White,
            };
        }
    }
}
