// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal partial class HighlightReelOverlay : CompositeDrawable
    {
        [Cached]
        private readonly OverlayColourProvider colours = new OverlayColourProvider(OverlayColourScheme.Plum);

        private readonly IReadOnlyList<HighlightClip> clips;
        private readonly Container panel;
        private readonly Box transition;
        private readonly OsuSpriteText counter;
        private readonly TruncatingSpriteText title;
        private readonly TruncatingSpriteText caption;
        private readonly HighlightProgressBar clipProgress;
        private readonly HighlightProgressBar reelProgress;
        private readonly RoundedButton skipButton;
        private int clipIndex;

        internal float TransitionAlpha => transition.Alpha;

        public HighlightReelOverlay(IReadOnlyList<HighlightClip> clips, bool showFrame, bool showMomentLabels, Action skip, Action exit)
        {
            this.clips = clips;
            RelativeSizeAxes = Axes.Both;
            Depth = float.MinValue;

            AddInternal(transition = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = Color4.Black,
                Alpha = 1,
            });

            if (showFrame)
            {
                AddInternal(new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Name = "Highlight frame",
                    Padding = new MarginPadding(12),
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.X, Height = 2, Colour = colours.Highlight2 },
                        new Box { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, RelativeSizeAxes = Axes.X, Height = 2, Colour = colours.Highlight2 },
                        new Box { RelativeSizeAxes = Axes.Y, Width = 2, Colour = colours.Highlight2 },
                        new Box { Anchor = Anchor.TopRight, Origin = Anchor.TopRight, RelativeSizeAxes = Axes.Y, Width = 2, Colour = colours.Highlight2 },
                    },
                });
            }

            AddInternal(panel = new Container
            {
                Anchor = Anchor.BottomCentre,
                Origin = Anchor.BottomCentre,
                Y = -20,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 8,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = colours.Background5, Alpha = 0.94f, Depth = 2 },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding(12),
                        Spacing = new Vector2(0, 6),
                        Children = new Drawable[]
                        {
                            counter = new OsuSpriteText { Font = OsuFont.Style.Caption1, Colour = colours.Content2 },
                            title = new TruncatingSpriteText
                            {
                                RelativeSizeAxes = Axes.X,
                                Font = OsuFont.Style.Heading1,
                                Colour = colours.Content1,
                            },
                            caption = new TruncatingSpriteText
                            {
                                RelativeSizeAxes = Axes.X,
                                Font = OsuFont.Style.Body,
                                Colour = colours.Content2,
                            },
                            clipProgress = new HighlightProgressBar(colours, 4),
                            reelProgress = new HighlightProgressBar(colours, 2),
                            new FillFlowContainer
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(6, 0),
                                Children = new Drawable[]
                                {
                                    skipButton = new RoundedButton { Text = "Skip clip", Width = 96, Height = 28, Action = skip },
                                    new RoundedButton { Text = "Exit", Width = 72, Height = 28, BackgroundColour = colours.Background2, Action = exit },
                                },
                            },
                        },
                    },
                },
            });

            if (!showMomentLabels)
            {
                title.Hide();
                caption.Hide();
            }

            panel.Add(new TrianglesV2
            {
                RelativeSizeAxes = Axes.Both,
                Depth = 1,
                Alpha = 0.15f,
                Colour = colours.Colour2,
                SpawnRatio = 0.4f,
                Velocity = 0.4f,
            });
        }

        public void ShowClip(int index, HighlightClip clip)
        {
            clipIndex = index;
            counter.Text = $"Highlights  •  Clip {index + 1} of {clips.Count}";
            title.Text = clip.Title;
            caption.Text = clip.Caption;
            skipButton.Text = index + 1 == clips.Count ? "Finish" : "Skip clip";
            SetProgress(0);
        }

        public void ShowFadingOut(double duration)
        {
            transition.ClearTransforms();

            if (duration <= 0)
            {
                transition.Alpha = 1;
                return;
            }

            transition.FadeTo(1, duration, Easing.OutQuint);
        }

        public void RevealClip(double duration)
        {
            transition.ClearTransforms();

            if (duration <= 0)
            {
                transition.Alpha = 0;
                return;
            }

            transition.FadeOut(duration, Easing.OutQuint);
        }

        public void SetProgress(double value)
        {
            clipProgress.Progress = value;
            reelProgress.Progress = (clipIndex + value) / Math.Max(1, clips.Count);
        }

        public void ShowFinishing(double duration)
        {
            SetProgress(1);
            skipButton.Enabled.Value = false;
            ShowFadingOut(duration);
        }

        protected override void Update()
        {
            base.Update();
            panel.Width = Math.Max(1, Math.Min(DrawWidth - 32, 460));
        }
    }

    internal partial class HighlightProgressBar : CompositeDrawable
    {
        private readonly Box fill;

        public HighlightProgressBar(OverlayColourProvider colours, float height)
        {
            RelativeSizeAxes = Axes.X;
            Height = height;
            Masking = true;
            CornerRadius = height / 2;
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colours.Background2 },
                fill = new Box { RelativeSizeAxes = Axes.Both, Width = 0, Colour = colours.Highlight1 },
            };
        }

        public double Progress
        {
            set => fill.Width = (float)Math.Clamp(value, 0, 1);
        }
    }

    internal partial class HighlightReelAnalysisOverlay : CompositeDrawable
    {
        [Cached]
        private readonly OverlayColourProvider colours = new OverlayColourProvider(OverlayColourScheme.Plum);

        private readonly OsuSpriteText progressText;
        private readonly HighlightProgressBar progress;
        private readonly Container panel;

        public HighlightReelAnalysisOverlay(Action cancel)
        {
            RelativeSizeAxes = Axes.Both;
            Depth = float.MinValue;
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colours.Background6 },
                new TrianglesV2 { RelativeSizeAxes = Axes.Both, Colour = colours.Background4, Alpha = 0.4f },
                panel = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    AutoSizeAxes = Axes.Y,
                    Masking = true,
                    CornerRadius = 8,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = colours.Background4 },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding(20),
                            Spacing = new Vector2(0, 12),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText { Text = "Analysing replay", Font = OsuFont.Style.Heading1, Colour = colours.Content1 },
                                progressText = new OsuSpriteText { Font = OsuFont.Style.Body, Colour = colours.Content2 },
                                progress = new HighlightProgressBar(colours, 5),
                                new RoundedButton { Text = "Cancel", RelativeSizeAxes = Axes.X, Height = 36, Action = cancel },
                            },
                        },
                    },
                },
            };
        }

        public void SetProgress(double value)
        {
            value = Math.Clamp(value, 0, 1);
            progressText.Text = $"{value:P0} complete";
            progress.Progress = value;
        }

        protected override void Update()
        {
            base.Update();
            panel.Width = Math.Max(1, Math.Min(DrawWidth - 32, 380));
        }
    }
}
