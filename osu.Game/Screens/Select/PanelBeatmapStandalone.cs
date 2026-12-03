// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    public partial class PanelBeatmapStandalone : Panel
    {
        public const float HEIGHT = CarouselItem.DEFAULT_HEIGHT * 1.6f;
        public const float LEGACY_HEIGHT = LegacyBeatmapPanelContent.HEIGHT;
        public const float LEGACY_WIDTH = LegacyBeatmapPanelContent.WIDTH;

        // BeatmapTreeItem's background colours: a collapsed set is orange once played (pink while new), the expanded set's difficulties are blue,
        // and the selected difficulty is white.
        private static readonly Color4 legacy_colour_played = new Color4(233, 104, 0, 240);
        private static readonly Color4 legacy_colour_unplayed = new Color4(235, 73, 153, 240);
        private static readonly Color4 legacy_colour_expanded = new Color4(0, 150, 236, 240);
        private static readonly Color4 legacy_colour_selected = new Color4(255, 255, 255, 220);

        // the thumbnail is dimmed and additive until its set is expanded.
        private static readonly Color4 legacy_thumbnail_inactive = new Color4(50, 50, 50, 255);

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private ISongSelect? songSelect { get; set; }

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        private IBindable<StarDifficulty>? starDifficultyBindable;
        private CancellationTokenSource? starDifficultyCancellationSource;

        private PanelSetBackground beatmapBackground = null!;
        private ScheduledDelegate? scheduledBackgroundRetrieval;

        private OsuSpriteText titleText = null!;
        private OsuSpriteText artistText = null!;
        private PanelUpdateBeatmapButton updateButton = null!;
        private BeatmapSetOnlineStatusPill statusPill = null!;

        private ConstrainedIconContainer difficultyIcon = null!;
        private StarRatingDisplay starRatingDisplay = null!;
        private SpreadDisplay spreadDisplay = null!;
        private PanelLocalRankDisplay localRank = null!;
        private OsuSpriteText keyCountText = null!;
        private OsuSpriteText difficultyText = null!;
        private OsuSpriteText authorText = null!;
        private FillFlowContainer mainFill = null!;

        private Box backgroundBorder = null!;

        private Container modernContent = null!;
        private LegacyBeatmapPanelContent legacyContent = null!;
        private Sprite legacyBackground => legacyContent.Background;
        private LegacyPanelThumbnail legacyThumbnail => legacyContent.Thumbnail;
        private ScoreRank? legacyDisplayedRank;
        private bool legacyRankValid;
        private double legacyStarCount;

        // the background colour faded to, and whether the thumbnail shows its set expanded.
        private Color4 legacyBackgroundColour;
        private bool? legacyThumbnailExpanded;

        private bool legacyJustBound;

        protected override int? RepresentedBeatmapSetId => Item == null ? null : beatmap.BeatmapSet?.OnlineID;

        private BeatmapInfo beatmap => ((GroupedBeatmap)Item!.Model).Beatmap;

        public PanelBeatmapStandalone()
        {
            PanelXOffset = 20;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Height = HEIGHT;

            Icon = difficultyIcon = new ConstrainedIconContainer
            {
                Size = new Vector2(12),
                Margin = new MarginPadding { Left = 4f, Right = 3f },
                Colour = colourProvider.Background5,
            };

            Background = backgroundBorder = new Box
            {
                RelativeSizeAxes = Axes.Both,
            };

            Content.Children = new Drawable[]
            {
                legacyContent = new LegacyBeatmapPanelContent
                {
                    Alpha = 0,
                },
                modernContent = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                beatmapBackground = new PanelSetBackground(),
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Spacing = new Vector2(5),
                    Margin = new MarginPadding { Left = 6.5f },
                    Direction = FillDirection.Horizontal,
                    Children = new Drawable[]
                    {
                        localRank = new PanelLocalRankDisplay
                        {
                            Scale = new Vector2(0.8f),
                            Origin = Anchor.CentreLeft,
                            Anchor = Anchor.CentreLeft,
                        },
                        mainFill = new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Bottom = 4.8f },
                            AutoSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                titleText = new OsuSpriteText
                                {
                                    Font = OsuFont.Style.Heading2.With(typeface: Typeface.TorusAlternate, weight: FontWeight.Bold),
                                },
                                artistText = new OsuSpriteText
                                {
                                    Font = OsuFont.Style.Caption1.With(weight: FontWeight.SemiBold),
                                    Padding = new MarginPadding { Top = -2 },
                                },
                                new FillFlowContainer
                                {
                                    Direction = FillDirection.Horizontal,
                                    AutoSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Top = 2, Bottom = 2 },
                                    Children = new Drawable[]
                                    {
                                        statusPill = new BeatmapSetOnlineStatusPill
                                        {
                                            Animated = false,
                                            Origin = Anchor.BottomLeft,
                                            Anchor = Anchor.BottomLeft,
                                            TextSize = OsuFont.Style.Caption2.Size,
                                            Margin = new MarginPadding { Right = 4f },
                                        },
                                        updateButton = new PanelUpdateBeatmapButton
                                        {
                                            Scale = new Vector2(0.8f),
                                            Anchor = Anchor.BottomLeft,
                                            Origin = Anchor.BottomLeft,
                                            Margin = new MarginPadding { Right = 4f, Bottom = -1f },
                                        },
                                        keyCountText = new OsuSpriteText
                                        {
                                            Font = OsuFont.Style.Body.With(weight: FontWeight.SemiBold),
                                            Anchor = Anchor.BottomLeft,
                                            Origin = Anchor.BottomLeft,
                                            Alpha = 0,
                                        },
                                        difficultyText = new OsuSpriteText
                                        {
                                            Font = OsuFont.Style.Body.With(weight: FontWeight.SemiBold),
                                            Anchor = Anchor.BottomLeft,
                                            Origin = Anchor.BottomLeft,
                                            Margin = new MarginPadding { Right = 3f },
                                        },
                                        authorText = new OsuSpriteText
                                        {
                                            Colour = colourProvider.Content2,
                                            Font = OsuFont.Style.Caption1.With(weight: FontWeight.SemiBold),
                                            Anchor = Anchor.BottomLeft,
                                            Origin = Anchor.BottomLeft
                                        }
                                    }
                                },
                                new FillFlowContainer
                                {
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(3),
                                    AutoSizeAxes = Axes.Both,
                                    Children = new Drawable[]
                                    {
                                        starRatingDisplay = new StarRatingDisplay(default, StarRatingDisplaySize.Small, animated: true)
                                        {
                                            Origin = Anchor.CentreLeft,
                                            Anchor = Anchor.CentreLeft,
                                            Scale = new Vector2(0.875f),
                                        },
                                        spreadDisplay = new SpreadDisplay
                                        {
                                            Origin = Anchor.CentreLeft,
                                            Anchor = Anchor.CentreLeft,
                                            Selected = { BindTarget = Selected },
                                        }
                                    },
                                }
                            }
                        }
                    }
                }
                    },
                }
            };
        }

        private void updateLegacyRank()
        {
            var rank = localRank.Rank;

            if (legacyRankValid && rank == legacyDisplayedRank)
                return;

            legacyRankValid = true;
            legacyDisplayedRank = rank;

            legacyContent.SetRank(rank?.ToString());

            updateLegacyEntryState();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ruleset.BindValueChanged(_ => updateKeyCount());
            mods.BindValueChanged(_ => updateKeyCount(), true);

            Selected.BindValueChanged(s =>
            {
                // while legacy song select collapses sets, the carousel expands the selected set's difficulties itself.
                if (!LegacySetsCollapsed)
                    Expanded.Value = s.NewValue;
                updateLegacyEntryState();
            }, true);

            Expanded.BindValueChanged(_ => updateLegacyEntryState());

            legacyContent.SkinRefreshed += updateLegacyBackground;
            updateLegacyBackground();
        }

        protected override void PrepareForUse()
        {
            base.PrepareForUse();

            var beatmapSet = beatmap.BeatmapSet!;

            legacyJustBound = true;
            legacyContent.ResetStars();
            legacyThumbnailExpanded = null;
            legacyRankValid = false;

            updateLegacyBackground();

            scheduledBackgroundRetrieval?.Cancel();
            scheduledBackgroundRetrieval = Scheduler.AddDelayed(b =>
            {
                var working = beatmaps.GetWorkingBeatmap(b);
                beatmapBackground.Beatmap = working;
                legacyThumbnail.Beatmap = working;
            }, beatmap, 50);

            titleText.Text = new RomanisableString(beatmapSet.Metadata.TitleUnicode, beatmapSet.Metadata.Title);
            artistText.Text = new RomanisableString(beatmapSet.Metadata.ArtistUnicode, beatmapSet.Metadata.Artist);
            legacyContent.Title.Text = new RomanisableString(beatmapSet.Metadata.TitleUnicode, beatmapSet.Metadata.Title);
            legacyContent.Artist.Text = new RomanisableString(beatmapSet.Metadata.ArtistUnicode, beatmapSet.Metadata.Artist) + $" // {beatmap.Metadata.Author.Username}";
            legacyContent.DifficultyText.Text = beatmap.DifficultyName;
            updateButton.BeatmapSet = beatmapSet;
            statusPill.Status = beatmap.Status;

            difficultyIcon.Icon = beatmap.Ruleset.CreateInstance().CreateIcon();
            difficultyIcon.Show();

            localRank.Beatmap = beatmap;
            difficultyText.Text = beatmap.DifficultyName;
            authorText.Text = BeatmapsetsStrings.ShowDetailsMappedBy(beatmap.Metadata.Author.Username);

            computeStarRating();
            spreadDisplay.Beatmap.Value = beatmap;
            updateKeyCount();
        }

        protected override void FreeAfterUse()
        {
            base.FreeAfterUse();

            scheduledBackgroundRetrieval?.Cancel();
            scheduledBackgroundRetrieval = null;
            beatmapBackground.Beatmap = null;
            legacyThumbnail.Beatmap = null;
            updateButton.BeatmapSet = null;
            localRank.Beatmap = null;
            starDifficultyBindable = null;
            spreadDisplay.Beatmap.Value = null;

            starDifficultyCancellationSource?.Cancel();
        }

        private void computeStarRating()
        {
            starDifficultyCancellationSource?.Cancel();
            starDifficultyCancellationSource = new CancellationTokenSource();

            if (Item == null)
                return;

            starDifficultyBindable = difficultyCache.GetBindableDifficulty(beatmap, starDifficultyCancellationSource.Token, SongSelect.DIFFICULTY_CALCULATION_DEBOUNCE);
            starDifficultyBindable.BindValueChanged(starDifficulty =>
            {
                starRatingDisplay.Current.Value = starDifficulty.NewValue;
                spreadDisplay.StarDifficulty.Value = starDifficulty.NewValue;
                legacyStarCount = starDifficulty.NewValue.Stars;
                updateLegacyEntryState();
            }, true);
        }

        protected override void Update()
        {
            base.Update();

            if (Item?.IsVisible != true)
            {
                starDifficultyCancellationSource?.Cancel();
                starDifficultyCancellationSource = null;
            }

            // Dirty hack to make sure we don't take up spacing in parent fill flow when not displaying a rank.
            // I can't find a better way to do this.
            mainFill.Margin = new MarginPadding { Left = 1 / starRatingDisplay.Scale.X * (localRank.HasRank ? 0 : -3) };

            var diffColour = starRatingDisplay.DisplayedDifficultyColour;

            AccentColour = diffColour;
            spreadDisplay.Current.Colour = diffColour;

            backgroundBorder.Colour = diffColour;
            difficultyIcon.Colour = starRatingDisplay.DisplayedDifficultyTextColour;

            if (IsLegacySongSelectAppearance)
            {
                backgroundBorder.Alpha = 0;
                updateLegacyRank();
            }
            else
                backgroundBorder.Alpha = 1;

            legacyJustBound = false;
        }

        private void updateKeyCount()
        {
            if (Item == null)
                return;

            var rulesetInstance = ruleset.Value.CreateInstance();

            if (rulesetInstance.GameplayVariants.Count() > 1)
            {
                int variant = rulesetInstance.GetVariantForBeatmap(beatmap, mods.Value);
                var variantName = rulesetInstance.GetVariantName(variant);

                keyCountText.Alpha = 1;
                keyCountText.Text = LocalisableString.Interpolate($"[{variantName}] ");

                legacyContent.DifficultyText.Text = LocalisableString.Interpolate($"{beatmap.DifficultyName} ({variantName})");
            }
            else
            {
                keyCountText.Alpha = 0;
                legacyContent.DifficultyText.Text = beatmap.DifficultyName;
            }
        }

        protected override void OnLegacyAppearanceChanged(bool legacy)
        {
            // Renderer ownership is atomic, including when a pooled row is first presented.
            // Entrance animations belong to the panel, not to two overlapping presentations.
            legacyContent.FadeTo(legacy ? 1 : 0);
            modernContent.FadeTo(legacy ? 0 : 1);
            beatmapBackground.FadeTo(legacy ? 0 : 1);
            backgroundBorder.FadeTo(legacy ? 0 : 1);

            if (legacy)
                updateLegacyEntryState();
        }

        /// <summary>
        /// The skin's textures and colours were read again: the rank is looked up again and the state redrawn in the skin's colours.
        /// </summary>
        private void updateLegacyBackground()
        {
            legacyRankValid = false;
            updateLegacyEntryState();
        }

        protected override void OnLegacyHovered()
        {
            if (Item == null)
                return;

            const float amount = 0.3f * 0.5f;
            var c = legacyBackgroundColour;

            legacyBackground.FlashColour(new Color4(
                Math.Min(1, c.R * (1 + 0.5f * amount) + amount),
                Math.Min(1, c.G * (1 + 0.5f * amount) + amount),
                Math.Min(1, c.B * (1 + 0.5f * amount) + amount),
                c.A), 1000);
        }

        private void updateLegacyEntryState()
        {
            if (legacyContent == null || Item == null)
                return;

            // Tree item states (BeatmapTreeItem.UpdateSprites): the selected difficulty (active), the other difficulties of the
            // expanded set, a single difficulty that shows its details (when sets are not collapsed), and a collapsed set.
            bool active = Selected.Value;
            bool expanded = active || Expanded.Value;
            bool showDetails = expanded || !LegacySetsCollapsed;

            bool instant = legacyJustBound && !expanded;
            double duration = instant ? 0 : 300;

            // the text moves right to make room for the rank while the item shows its details (UpdateHorizontalLayout).
            float textShift = showDetails && legacyContent.Rank.Texture != null ? LegacyBeatmapPanelContent.RANK_TEXT_SHIFT : 0;
            legacyContent.Metadata.X = legacyContent.Difficulty.X = textShift;

            Color4 activeText = legacyContent.ActiveText;
            Color4 inactiveText = legacyContent.InactiveText;
            Color4 textColour = active ? activeText : inactiveText;
            Color4 metadataColour = active ? activeText : expanded ? new Color4(inactiveText.R, inactiveText.G, inactiveText.B, 50f / 255) : inactiveText;
            legacyContent.Title.Colour = legacyContent.Artist.Colour = metadataColour;
            legacyContent.DifficultyText.Colour = textColour;

            legacyContent.Details.FadeTo(showDetails ? 1 : 0, duration);

            // the thumbnail fades in afresh over a second when its set expands, and dims back to additive grey when it collapses.
            if (legacyThumbnailExpanded != expanded)
            {
                if (expanded && legacyThumbnailExpanded != null && !instant)
                    legacyThumbnail.FadeInFromZero(1000);

                legacyThumbnailExpanded = expanded;
                legacyThumbnail.Blending = expanded ? BlendingParameters.Inherit : BlendingParameters.Additive;
                legacyThumbnail.FadeColour(expanded ? Color4.White : legacy_thumbnail_inactive, duration);
            }

            legacyContent.SetStarColour(textColour);
            legacyContent.UpdateStars(legacyStarCount, showDetails, instant);

            legacyBackgroundColour = active ? legacy_colour_selected
                : expanded ? legacy_colour_expanded
                : beatmap.LastPlayed != null ? legacy_colour_played : legacy_colour_unplayed;

            // the item picked with the keyboard (but not yet selected) is lightened (BeatmapTreeManager.UpdateKeyHoverColour, ColourHelper.Lighten).
            bool keyboardHovered = KeyboardSelected.Value && !active;

            if (keyboardHovered)
            {
                var c = legacyBackgroundColour;
                legacyBackgroundColour = new Color4(Math.Min(1, c.R * 1.4f), Math.Min(1, c.G * 1.4f), Math.Min(1, c.B * 1.4f), c.A);
            }

            legacyBackground?.FadeColour(legacyBackgroundColour, keyboardHovered && !instant ? 50 : duration);
        }

        protected override void OnLegacyKeyboardSelectedChanged() => updateLegacyEntryState();

        protected override void Dispose(bool isDisposing)
        {
            scheduledBackgroundRetrieval?.Cancel();
            scheduledBackgroundRetrieval = null;

            starDifficultyCancellationSource?.Cancel();
            starDifficultyCancellationSource?.Dispose();
            starDifficultyCancellationSource = null;

            base.Dispose(isDisposing);
        }

        protected override void OnLegacyRightClick()
        {
            if (Item == null)
                return;

            if (!Selected.Value && (Item.Model is not GroupedBeatmap gb || Carousel?.CurrentGroupedBeatmap?.Equals(gb) != true))
                Carousel?.Activate(Item);

            (songSelect as SongSelect)?.OpenLegacyBeatmapOptions(Carousel?.CurrentBeatmap ?? beatmap);
        }

        public override MenuItem[] ContextMenuItems
        {
            get
            {
                if (Item == null)
                    return Array.Empty<MenuItem>();

                List<MenuItem> items = new List<MenuItem>();

                if (songSelect != null)
                    items.AddRange(songSelect.GetForwardActions(beatmap));

                return items.ToArray();
            }
        }
    }
}
