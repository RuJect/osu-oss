// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Screens;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Skinning.Select
{
    public partial class LegacyFooter : CompositeDrawable
    {
        private Container components = null!;
        private Container buttonsContainer = null!;
        private Sprite modeDecoration = null!;

        private Container foreground = null!;
        private Container proxyHome = null!;
        private Drawable? foregroundProxy;
        private Drawable? modeMenuProxy;
        private bool isActive = true;

        [Resolved(CanBeNull = true)]
        private ScreenFrontLayer? frontLayer { get; set; }
        private LegacyModeMenu modeMenu = null!;
        private LogoTrackingContainer logoTrackingContainer = null!;
        private IDisposable? logoTracking;

        private const float buttons_pos_4_3 = 120 * 1.6f;
        private const float buttons_pos_16_9 = 140 * 1.6f;
        private const float footer_bar_height = 96;

        // The footer above hooks this up so the legacy chrome
        // fires the real song select actions. The upstream PR leaves them unconnected.
        public Action? BackAction { get; init; }
        public Action? ModsAction { get; init; }
        public Action? ModsRightClickAction { get; init; }
        public Action? RandomAction { get; init; }
        public Action? RandomRightClickAction { get; init; }
        public Action? OptionsAction { get; init; }

        public Func<MenuItem[]>? OptionsMenuItems { get; init; }

        private OsuMenu optionsMenu = null!;

        public void ShowOptions()
        {
            if (optionsMenu.State == MenuState.Open)
            {
                optionsMenu.Close();
                return;
            }

            var items = OptionsMenuItems?.Invoke();

            if (items == null || items.Length == 0)
                return;

            optionsMenu.Items = items;
            optionsMenu.Open();
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SpecialConfigManager config, SkinManager skins)
        {
            RelativeSizeAxes = Axes.Both;

            const float mods_button_off = 57.6f * 1.6f;
            const float random_button_off = mods_button_off + 48 * 1.6f;
            const float options_button_off = random_button_off + 48 * 1.6f;
            const float user_pos_off = options_button_off + 48 * 2 * 1.6f;

            // Skin vs bundled footer.
            // The "skin the song select footer" toggle. On: uses the active skin's songselect-bottom
            // plus the skin's selection-* glyphs. Off: a clean, even bar
            // with the bundled classic buttons.
            bool useSkin = config.Get<bool>(SpecialSetting.LegacyFooterUseSkin);

            // null = take the current skin's textures so skinned footers show, otherwise the
            // bundled classic ones. The per-texture fallback to classic lives in LegacyFooterButton, and each
            // without selection-*, or with oddly sized ones, still gives a clickable button instead of
            // collapsing or going off screen.
            ISkin? buttonSource = useSkin ? null : skins.DefaultClassicSkin;
            // When skinning we always want a footer background: the skin's songselect-bottom, otherwise
            // the bundled classic one (the default with the blue border). This is the back layer; the user's
            // stats card goes on top, and the skin's cosmetic selection-mode on top of that.
            var bottomTexture = useSkin ? (skin.GetStableTexture(@"songselect-bottom") ?? skins.DefaultClassicSkin.GetStableTexture(@"songselect-bottom")) : null;

            // Some skins put the footer inside a huge "selection-mode" (the same texture as
            // the skinnable-top decoration, whose bottom part is the footer design). That bottom part
            // is drawn as a cosmetic above the stats card (it covers performance / acc / lvl and
            // has a transparent circle for the avatar). Note: use the `skin` lookup directly, because
            // skins.CurrentSkin.Value.GetTexture returns null for legacy skin textures (there is no transformer).
            var modeTexture = useSkin ? skin.GetStableTexture(@"selection-mode") : null;
            bool skinFooterDecoration = modeTexture != null && Math.Max(modeTexture.DisplayWidth, modeTexture.DisplayHeight) > 90;

            bool showCleanBar = bottomTexture == null;

            InternalChildren = new Drawable[]
            {
                // Clean fallback bar, shown when there is no skin footer to draw
                // (neither songselect-bottom nor a selection-mode decoration).
                new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = footer_bar_height,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0.5f), Color4.Black.Opacity(0.85f)),
                    Alpha = showCleanBar ? 1 : 0,
                },
                // Footer background (back layer): the skin's songselect-bottom, otherwise the bundled classic one.
                new Sprite
                {
                    Texture = bottomTexture,
                    RelativeSizeAxes = Axes.X,
                    Width = 1,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Alpha = bottomTexture != null ? 1 : 0,
                },
                foreground = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new LegacyBackButton
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Action = BackAction == null
                                ? null
                                : () =>
                                {
                                    modeMenu.Hide();
                                    BackAction();
                                },
                        },
                        // Only the user's stats card. The buttons moved to their own layer (buttonsContainer),
                        // which comes after the selection-mode decoration so the hover -over glow is not covered.
                        components = new Container
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.Both,
                            X = buttons_pos_16_9,
                            Child = new LegacyFooterUser
                            {
                                Anchor = Anchor.BottomLeft,
                                Origin = Anchor.BottomLeft,
                                X = user_pos_off + 3 * 1.6f,
                                Y = 2 * 1.6f,
                            },
                        },
                        // Front layer: the skin's cosmetic selection-mode, above the stats card
                        // (covering performance / acc / lvl; the transparent circle shows the avatar). Same texture and
                        // X as the decoration above so it lines up; cropped to the footer band so
                        // its top design does not climb above the song select chrome.
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Width = 1,
                            Height = 110,
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Masking = true,
                            Alpha = skinFooterDecoration ? 1 : 0,
                            Child = modeDecoration = new Sprite
                            {
                                Texture = modeTexture,
                                Anchor = Anchor.BottomLeft,
                                Origin = Anchor.BottomLeft,
                                X = buttons_pos_16_9,
                            },
                        },
                        // The footer buttons (mode / mods / random / options), above the selection-mode decoration
                        // so their hover -over glow is not covered. Same X as components, synced in Update().
                        buttonsContainer = new Container
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.Both,
                            X = buttons_pos_16_9,
                            Children = new Drawable[]
                            {
                                optionsMenu = new OsuMenu(Direction.Vertical)
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    Position = new Vector2(options_button_off, -(90 + 6)),
                                    MaxHeight = 420,
                                },
                                new Container
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Children = new LegacyFooterButton[]
                                    {
                                        new LegacyRulesetFooterButton { TextureSource = buttonSource, SuppressBaseGlyph = skinFooterDecoration, Action = () => modeMenu.ToggleVisibility() },
                                        new LegacyFooterButton("mods")
                                        {
                                            X = mods_button_off,
                                            Action = () =>
                                            {
                                                modeMenu.Hide();
                                                ModsAction?.Invoke();
                                            },
                                            RightClickAction = () =>
                                            {
                                                modeMenu.Hide();
                                                ModsRightClickAction?.Invoke();
                                            },
                                            TextureSource = buttonSource,
                                        },
                                        new LegacyFooterButton("random")
                                        {
                                            X = random_button_off,
                                            Action = () =>
                                            {
                                                modeMenu.Hide();
                                                RandomAction?.Invoke();
                                            },
                                            RightClickAction = () =>
                                            {
                                                modeMenu.Hide();
                                                RandomRightClickAction?.Invoke();
                                            },
                                            ShiftClickAction = () =>
                                            {
                                                modeMenu.Hide();
                                                RandomRightClickAction?.Invoke();
                                            },
                                            TextureSource = buttonSource,
                                        },
                                        new LegacyFooterButton("options")
                                        {
                                            X = options_button_off,
                                            Action = () =>
                                            {
                                                modeMenu.Hide();
                                                (OptionsAction ?? ShowOptions).Invoke();
                                            },
                                            TextureSource = buttonSource,
                                        },
                                    },
                                },
                                modeMenu = new LegacyModeMenu
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    Y = (424 - 480) * 1.6f,
                                },
                            },
                        },
                    },
                },
                proxyHome = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Depth = -1,
                },
                (logoTrackingContainer = new LogoTrackingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                }).WithChild(logoTrackingContainer.LogoFacade.With(f =>
                {
                    f.Anchor = Anchor.BottomRight;
                    f.Origin = Anchor.Centre;
                    // The logo moving when switching between a lazer and a legacy skin would look bad.
                    f.Position = new Vector2(-76, -36);
                })),
            };

            foregroundProxy = foreground.CreateProxy();
            foregroundProxy.Depth = ScreenFrontLayer.Depths.FOREGROUND;

            modeMenuProxy = modeMenu.CreateProxy();
            modeMenuProxy.Depth = ScreenFrontLayer.Depths.MODE_MENU;

            proxyHome.AddRange(new[] { foregroundProxy, modeMenuProxy });
        }

        public void SetActive(bool active)
        {
            isActive = active;

            if (!active)
            {
                modeMenu?.Hide();
                optionsMenu?.Close();
            }

            updateFrontLayer();
        }

        private void updateFrontLayer()
        {
            if (frontLayer == null || foregroundProxy == null || modeMenuProxy == null)
                return;

            frontLayer.Hold(foregroundProxy, isActive, proxyHome);
            frontLayer.Hold(modeMenuProxy, isActive, proxyHome);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (foregroundProxy != null)
                frontLayer?.Release(foregroundProxy);
            if (modeMenuProxy != null)
                frontLayer?.Release(modeMenuProxy);

            base.Dispose(isDisposing);
        }

        protected override void Update()
        {
            base.Update();

            updateFrontLayer();

            components.X = ButtonsX(DrawWidth);
            buttonsContainer.X = components.X;
            modeDecoration.X = components.X;
        }

        public static float ButtonsX(float drawWidth) => Precision.DefinitelyBigger(drawWidth, 1024) ? buttons_pos_16_9 : buttons_pos_4_3;

        public void StartTrackingLogo(OsuLogo logo, float duration = 0, Easing easing = Easing.None)
        {
            logoTracking = logoTrackingContainer.StartTracking(logo, duration, easing);
        }

        public void StopTrackingLogo()
        {
            logoTracking?.Dispose();
            logoTracking = null;
        }
    }
}
