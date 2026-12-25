// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.API.BuiltInPlugins.ScreenshotGallery
{
    internal partial class ScreenshotGalleryOverlay : FullscreenOverlay<ScreenshotGalleryHeader>
    {
        private const int page_size = 12;
        private const int thumbnail_dimension = 384;
        private const int preview_dimension = 2560;
        private const double refresh_interval = 3000;

        private ScreenshotManager screenshotManager = null!;
        private Container body = null!;
        private OsuScrollContainer scroll = null!;
        private FillFlowContainer<OsuClickableContainer> cards = null!;
        private Container preview = null!;
        private Container imageArea = null!;
        private TruncatingSpriteText previewLabel = null!;
        private OsuSpriteText summary = null!;
        private RoundedButton previous = null!;
        private RoundedButton next = null!;
        private RoundedButton back = null!;
        private ScreenshotEntry[] entries = Array.Empty<ScreenshotEntry>();
        private ScreenshotEntry? selected;
        private ScheduledDelegate? refreshSchedule;
        private int page;

        private int pageCount => Math.Max(1, (entries.Length + page_size - 1) / page_size);

        public ScreenshotGalleryOverlay()
            : base(OverlayColourScheme.Purple)
        {
        }

        protected override ScreenshotGalleryHeader CreateHeader() => new ScreenshotGalleryHeader();

        [BackgroundDependencyLoader]
        private void load(ScreenshotManager screenshotManager)
        {
            this.screenshotManager = screenshotManager;

            Header.Depth = float.MinValue;
            Content.Children = new Drawable[]
            {
                Header,
                body = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 32,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Children = new Drawable[]
                            {
                                back = createButton("Back", closePreview),
                                previous = createButton("Previous", () => changePage(-1)),
                                next = createButton("Next", () => changePage(1)),
                                createButton("Refresh", () => refresh(true)),
                            },
                        },
                        summary = new OsuSpriteText
                        {
                            Y = 40,
                            Font = OsuFont.GetFont(size: 15),
                            Colour = ColourProvider.Content1,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Top = 65 },
                            Children = new Drawable[]
                            {
                                scroll = new OsuScrollContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Child = cards = new FillFlowContainer<OsuClickableContainer>
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Full,
                                        Spacing = new Vector2(8),
                                        Padding = new MarginPadding { Right = 15, Bottom = 10 },
                                    },
                                },
                                preview = new Container
                                {
                                    Name = "Screenshot preview",
                                    RelativeSizeAxes = Axes.Both,
                                    Alpha = 0,
                                    Children = new Drawable[]
                                    {
                                        previewLabel = new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Font = OsuFont.GetFont(size: 16),
                                            Colour = ColourProvider.Content1,
                                        },
                                        imageArea = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding { Top = 24 },
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            body.Padding = new MarginPadding
            {
                Top = Header.DrawHeight + 12,
                Horizontal = HORIZONTAL_PADDING,
                Bottom = 12,
            };
        }

        protected override void PopIn()
        {
            base.PopIn();
            closePreview();
            page = 0;
            refresh(true);
            refreshSchedule?.Cancel();
            refreshSchedule = Scheduler.AddDelayed(() => refresh(false), refresh_interval, true);
        }

        protected override void PopOut()
        {
            refreshSchedule?.Cancel();
            refreshSchedule = null;
            base.PopOut();
        }

        protected override void PopOutComplete()
        {
            base.PopOutComplete();
            if (State.Value == Visibility.Hidden)
            {
                closePreview();
                cards.Clear();
                entries = Array.Empty<ScreenshotEntry>();
            }
        }

        private void refresh(bool force)
        {
            if (!screenshotManager.IsLoaded)
                return;

            ScreenshotEntry[] updated;
            try
            {
                string directory = screenshotManager.ScreenshotStorage.GetFullPath(string.Empty);
                updated = Directory.Exists(directory) ? ScreenshotCatalog.Read(directory) : Array.Empty<ScreenshotEntry>();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                summary.Text = "Could not read the screenshots folder.";
                return;
            }

            if (!force && entries.SequenceEqual(updated))
            {
                updateSummary();
                return;
            }

            entries = updated;
            page = Math.Min(page, pageCount - 1);
            if (selected != null && !entries.Contains(selected))
                closePreview();

            populatePage();
        }

        private void changePage(int delta)
        {
            int target = Math.Clamp(page + delta, 0, pageCount - 1);
            if (target == page)
                return;

            closePreview();
            page = target;
            populatePage();
        }

        private void populatePage()
        {
            updateSummary();
            previous.Enabled.Value = page > 0;
            next.Enabled.Value = page + 1 < pageCount;
            back.Enabled.Value = selected != null;
            cards.Clear();
            scroll.ScrollToStart(false);

            foreach (ScreenshotEntry entry in entries.Skip(page * page_size).Take(page_size))
            {
                cards.Add(new OsuClickableContainer
                {
                    Size = new Vector2(190, 132),
                    TooltipText = entry.Name,
                    Action = () => openPreview(entry),
                    Masking = true,
                    CornerRadius = 6,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = ColourProvider.Background3,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Top = 4, Left = 4, Right = 4, Bottom = 24 },
                            Child = createImage(entry, thumbnail_dimension),
                        },
                        new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Margin = new MarginPadding { Horizontal = 5, Bottom = 5 },
                            Text = entry.Name,
                            Font = OsuFont.GetFont(size: 12),
                        },
                    },
                });
            }
        }

        private void updateSummary() => summary.Text = entries.Length == 0
            ? "No screenshots saved yet."
            : $"{entries.Length} screenshots    •    Page {page + 1} of {pageCount}";

        private void openPreview(ScreenshotEntry entry)
        {
            selected = entry;
            previewLabel.Text = entry.Name;
            imageArea.Child = createImage(entry, preview_dimension);
            scroll.Hide();
            preview.Show();
            back.Enabled.Value = true;
        }

        private void closePreview()
        {
            selected = null;
            imageArea.Clear();
            preview.Hide();
            scroll.Show();
            back.Enabled.Value = false;
        }

        private static Drawable createImage(ScreenshotEntry entry, int dimension) => new DelayedLoadWrapper(() => new ScreenshotGalleryImage(entry, dimension)
        {
            RelativeSizeAxes = Axes.Both,
        }, 0)
        {
            RelativeSizeAxes = Axes.Both,
        };

        private static RoundedButton createButton(string text, Action action) => new RoundedButton
        {
            Text = text,
            Size = new Vector2(80, 32),
            Action = action,
        };
    }
}
