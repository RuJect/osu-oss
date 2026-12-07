// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens;
using osu.Game.Screens.Menu;
using osuTK;

namespace osu.Game.Overlays.OsuOssFirstSetup
{
    /// <summary>
    /// Asks the user how requests should be signed. Shown once, after the upstream first-run
    /// setup has been completed, because the chosen mode is applied before the game host starts.
    /// </summary>
    public partial class OsuOssFirstSetupOverlay : ShearedOverlayContainer
    {
        private const float corner_radius = 10;
        private const float content_padding = 20;

        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        [Resolved]
        private OsuConfigManager localConfig { get; set; } = null!;

        [Resolved]
        private IPerformFromScreenRunner performer { get; set; } = null!;

        [Resolved]
        private INotificationOverlay notificationOverlay { get; set; } = null!;

        private readonly Bindable<bool> showFirstRunSetup = new Bindable<bool>();

        private bool selectionMade;

        public OsuOssFirstSetupOverlay()
            : base(OverlayColourScheme.Purple)
        {
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Header.Title = OsuOssFirstSetupStrings.Header;
            Header.Description = OsuOssFirstSetupStrings.Description;

            MainAreaContent.Child = new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 40, Vertical = 10 },
                    Child = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 20),
                        Children = new Drawable[]
                        {
                            createWarning(colours),
                            createOptions(),
                        }
                    }
                }
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            localConfig.BindWith(OsuSetting.ShowFirstRunSetup, showFirstRunSetup);
            showFirstRunSetup.BindValueChanged(_ => showIfNeeded(), true);
        }

        public override void Show()
        {
            performer.PerformFromScreen(_ => base.Show(), new[] { typeof(MainMenu) });
        }

        public override VisibilityContainer CreateFooterContent() => new OsuOssFirstSetupFooter(selectOff);

        private void showIfNeeded()
        {
            if (!OsuOssFirstSetupPolicy.ShouldShow(showFirstRunSetup.Value, specialConfig.Get<bool>(SpecialSetting.OsuOssFirstSetupCompleted)))
                return;

            Show();
        }

        private void selectOff() => select(AuthMode.Off);

        private void select(AuthMode mode)
        {
            if (selectionMade)
                return;

            selectionMade = true;

            specialConfig.SetValue(SpecialSetting.AuthMode, mode);
            specialConfig.SetValue(SpecialSetting.OsuOssFirstSetupCompleted, true);

            Hide();

            if (mode != AuthMode.Off)
                notificationOverlay.Post(new SimpleNotification { Text = OsuOssFirstSetupStrings.RestartRequired });
        }

        private Drawable createWarning(OsuColour colours)
        {
            var text = new OsuTextFlowContainer(t =>
            {
                t.Font = OsuFont.Default.With(size: 16);
                t.Colour = ColourProvider.Content1;
            })
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            };

            text.AddParagraph(OsuOssFirstSetupStrings.WarningIntro);
            text.AddParagraph(OsuOssFirstSetupStrings.WarningUnofficial, t =>
            {
                t.Font = t.Font.With(weight: FontWeight.Bold);
                t.Colour = colours.RedLight;
            });
            text.AddParagraph(OsuOssFirstSetupStrings.WarningTos, t =>
            {
                t.Font = t.Font.With(weight: FontWeight.Bold);
                t.Colour = colours.RedLight;
            });
            text.AddParagraph(OsuOssFirstSetupStrings.WarningQuestion);

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = corner_radius,
                EdgeEffect = createShadow(),
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourProvider.Background4,
                    },
                    new Box
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.Y,
                        Width = 4,
                        Colour = colours.Red2.Opacity(0.75f),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding
                        {
                            Vertical = content_padding,
                            Left = content_padding + 4,
                            Right = content_padding,
                        },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                        },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new SpriteIcon
                                {
                                    Icon = FontAwesome.Solid.ExclamationTriangle,
                                    Size = new Vector2(22),
                                    Margin = new MarginPadding { Right = 16, Top = 2 },
                                    Colour = colours.RedLight,
                                },
                                text,
                            }
                        }
                    }
                }
            };
        }

        private Drawable createOptions()
        {
            Drawable android = createCard(
                FontAwesome.Brands.Android,
                OsuOssFirstSetupStrings.AndroidSpoofingTitle,
                OsuOssFirstSetupStrings.AndroidSpoofingDescription,
                OsuOssFirstSetupStrings.AndroidSpoofingButton,
                AuthMode.Android);

            // The redirect signer relies on desktop-only native provisioning.
            if (!RuntimeInfo.IsDesktop)
                return android;

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 2),
                    new Dimension(),
                },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        createCard(
                            FontAwesome.Solid.FileDownload,
                            OsuOssFirstSetupStrings.ProprietaryBlobsTitle,
                            OsuOssFirstSetupStrings.ProprietaryBlobsDescription,
                            OsuOssFirstSetupStrings.ProprietaryBlobsButton,
                            AuthMode.Redirect),
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Margin = new MarginPadding { Vertical = 8, Horizontal = 1 },
                            Colour = ColourProvider.Background3,
                        },
                        android,
                    }
                }
            };
        }

        private Drawable createCard(IconUsage icon, LocalisableString title, LocalisableString description, LocalisableString buttonText, AuthMode mode)
            => new AuthModeCard(icon, title, description, buttonText, mode, select, ColourProvider);

        private static EdgeEffectParameters createShadow() => new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Offset = new Vector2(0, 1),
            Radius = 3,
            Colour = Colour4.Black.Opacity(0.2f),
        };

        /// <summary>
        /// A selectable authentication method. The button and the surrounding card both select it.
        /// </summary>
        private partial class AuthModeCard : OsuClickableContainer
        {
            private readonly IconUsage icon;
            private readonly LocalisableString title;
            private readonly LocalisableString description;
            private readonly LocalisableString buttonText;
            private readonly AuthMode mode;
            private readonly Action<AuthMode> select;
            private readonly OverlayColourProvider colourProvider;

            private Box background = null!;

            public AuthModeCard(IconUsage icon, LocalisableString title, LocalisableString description, LocalisableString buttonText, AuthMode mode,
                                Action<AuthMode> select, OverlayColourProvider colourProvider)
                : base(HoverSampleSet.Button)
            {
                this.icon = icon;
                this.title = title;
                this.description = description;
                this.buttonText = buttonText;
                this.mode = mode;
                this.select = select;
                this.colourProvider = colourProvider;

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Action = () => this.select(mode);
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Masking = true;
                CornerRadius = corner_radius;
                EdgeEffect = createShadow();

                AddRange(new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background4,
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding(content_padding),
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 14),
                        Children = new Drawable[]
                        {
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(GridSizeMode.AutoSize),
                                    new Dimension(),
                                },
                                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        new SpriteIcon
                                        {
                                            Icon = icon,
                                            Size = new Vector2(20),
                                            Margin = new MarginPadding { Right = 12 },
                                            Colour = colourProvider.Highlight1,
                                        },
                                        new OsuSpriteText
                                        {
                                            Text = title,
                                            Font = OsuFont.TorusAlternate.With(size: 20),
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                        },
                                    }
                                }
                            },
                            new OsuTextFlowContainer(t =>
                            {
                                t.Font = OsuFont.Default.With(size: 14);
                                t.Colour = colourProvider.Content2;
                            })
                            {
                                Text = description,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                            },
                            new RoundedButton
                            {
                                Text = buttonText,
                                RelativeSizeAxes = Axes.X,
                                BackgroundColour = colourProvider.Colour3,
                                Action = () => this.select(mode),
                            },
                        }
                    }
                });
            }

            protected override bool OnHover(HoverEvent e)
            {
                background.FadeColour(colourProvider.Background3, 200, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                background.FadeColour(colourProvider.Background4, 200, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }

        private partial class OsuOssFirstSetupFooter : VisibilityContainer
        {
            private readonly Action action;

            public OsuOssFirstSetupFooter(Action action)
            {
                this.action = action;
            }

            [BackgroundDependencyLoader]
            private void load(OverlayColourProvider colourProvider)
            {
                RelativeSizeAxes = Axes.Both;
                Padding = new MarginPadding { Right = OsuGame.SCREEN_EDGE_MARGIN };

                InternalChild = new ShearedButton
                {
                    RelativeSizeAxes = Axes.X,
                    Text = OsuOssFirstSetupStrings.KeepDisabled,
                    DarkerColour = colourProvider.Colour3,
                    LighterColour = colourProvider.Colour2,
                    Action = action,
                };
            }

            protected override void PopIn() => this.FadeIn();

            protected override void PopOut() => this.Delay(400).FadeOut();
        }
    }
}
