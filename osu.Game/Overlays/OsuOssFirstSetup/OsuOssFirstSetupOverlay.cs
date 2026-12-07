// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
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
        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        [Resolved]
        private OsuConfigManager localConfig { get; set; } = null!;

        [Resolved]
        private IPerformFromScreenRunner performer { get; set; } = null!;

        [Resolved]
        private INotificationOverlay notificationOverlay { get; set; } = null!;

        private readonly Bindable<bool> showFirstRunSetup = new Bindable<bool>();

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
            specialConfig.SetValue(SpecialSetting.AuthMode, mode);
            specialConfig.SetValue(SpecialSetting.OsuOssFirstSetupCompleted, true);

            Hide();

            if (mode != AuthMode.Off)
                notificationOverlay.Post(new SimpleNotification { Text = OsuOssFirstSetupStrings.RestartRequired });
        }

        private Drawable createWarning(OsuColour colours)
        {
            var text = new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 16))
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            };

            text.AddParagraph(OsuOssFirstSetupStrings.WarningIntro);
            text.AddParagraph(OsuOssFirstSetupStrings.WarningUnofficial, t =>
            {
                t.Font = t.Font.With(weight: FontWeight.Bold);
                t.Colour = colours.Red;
            });
            text.AddParagraph(OsuOssFirstSetupStrings.WarningTos, t =>
            {
                t.Font = t.Font.With(weight: FontWeight.Bold);
                t.Colour = colours.Red;
            });
            text.AddParagraph(OsuOssFirstSetupStrings.WarningQuestion);

            return text;
        }

        private Drawable createOptions()
        {
            Drawable android = createCard(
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

        private Drawable createCard(LocalisableString title, LocalisableString description, LocalisableString buttonText, AuthMode mode)
        {
            return new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 10,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourProvider.Background5,
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding(16),
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 12),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = title,
                                Font = OsuFont.TorusAlternate.With(size: 20),
                            },
                            new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 14))
                            {
                                Text = description,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                            },
                            new RoundedButton
                            {
                                Text = buttonText,
                                RelativeSizeAxes = Axes.X,
                                BackgroundColour = ColourProvider.Colour2,
                                Action = () => select(mode),
                            },
                        }
                    }
                }
            };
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
