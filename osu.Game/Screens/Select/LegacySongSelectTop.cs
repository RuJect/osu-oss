// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Top panel of song select for the legacy UI. It draws the
    /// skin's "songselect-top" texture with the beatmap info block on top (left) and the
    /// Group / Sort dropdowns, the grouping tabs and the search (right). Everything uses
    /// </summary>
    public partial class LegacySongSelectTop : CompositeDrawable
    {
        // colores de highlight de stable (SongSelection.cs:634/623).
        private static readonly Color4 group_colour = new Color4(146 / 255f, 195 / 255f, 230 / 255f, 1f);
        private static readonly Color4 sort_colour = new Color4(174 / 255f, 210 / 255f, 139 / 255f, 1f);

        private const float dropdown_width = 193;

        private const float panel_height = 155;

        // Logical width of the legacy UI's space (the DrawSizePreservingFillContainer's TargetDrawSize.X).
        private const float top_extension_x = 1365;

        /// <summary>
        /// The song select's filter control driven by these legacy controls (the search query).
        /// Group / Sort go through config so they stay in sync with the (hidden) modern dropdowns.
        /// </summary>
        public FilterControl FilterControl { get; init; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        // Only the interactive controls take input; decorative parts (the songselect-top texture,
        // the beatmap info, the Group / Sort labels) let it through so the carousel can be drag-scrolled
        // wherever it shows behind the panel.
        private Drawable groupDropdown = null!;
        private Drawable sortDropdown = null!;
        private Drawable groupTabs = null!;
        private Drawable searchBox = null!;
        private Sprite searchBackground = null!;

        private LegacyTopDecoration decoration = null!;
        private LegacyBeatmapInfoPanel infoPanel = null!;
        private Container proxyHome = null!;
        private Drawable[]? frontProxies;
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

        private const float search_background_idle_y = 46 * 1.6f;
        private const float search_background_active_y = 54 * 1.6f;
        private const float search_background_idle_alpha = 0.4f;
        private const float search_background_active_alpha = 0.95f;

        private ISkinSource skin = null!;
        private SkinManager skins = null!;

        // These are fields (not locals) so the config.GetBindable copies outlive load().
        // The framework binds with weak references, so a local copy is garbage-collected as soon as
        // load() finishes, silently disconnecting the tabs / dropdowns from config (a click sets the
        // local Current but never reaches config, so nothing regroups). A strong reference keeps it alive.
        private Bindable<GroupMode> groupBindable = null!;
        private Bindable<SortMode> sortBindable = null!;
        private IBindable<string> searchQuery = null!;

        // The songselect-top texture layers (the default plus the skin's own). They are rebuilt on
        // skin change so the panel updates immediately instead of showing the old skin's top until you leave.
        private readonly List<Drawable> topLayers = new List<Drawable>();

        [BackgroundDependencyLoader]
        private void load(ISkinSource skinSource, SkinManager skinManager)
        {
            skin = skinSource;
            skins = skinManager;

            RelativeSizeAxes = Axes.Both;

            groupBindable = config.GetBindable<GroupMode>(OsuSetting.SongSelectGroupMode);
            sortBindable = config.GetBindable<SortMode>(OsuSetting.SongSelectSortingMode);

            InternalChildren = new[]
            {
                // The skin's skinnable "mode button" decoration (selection-mode + mode-*-small), placed
                // between the songselect-top (behind, added by rebuildTopLayers) and the beatmap info /
                // Group / Sort / Rankings (in front). order: labels > skinnable top > default.
                decoration = new LegacyTopDecoration { Depth = 2 },
                infoPanel = new LegacyBeatmapInfoPanel
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    // A few px of left padding so the status badge and text do not touch the edge.
                    Position = new Vector2(5, 0),
                },
                // the dropdowns sit high and the tabs fit just below.
                label(@"Group", group_colour, x: -481),
                groupDropdown = new LegacyStableDropdown<GroupMode>
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    // In front so the open menu stays above the tabs and the search below.
                    Depth = -1,
                    Position = new Vector2(-284, 28),
                    AccentColour = group_colour,
                    Width = dropdown_width,
                    Items = Enum.GetValues<GroupMode>(),
                    Current = { BindTarget = groupBindable },
                },
                // label Sort + dropdown (stable: x = WidthScaled-130).
                label(@"Sort", sort_colour, x: -212),
                sortDropdown = new LegacyStableDropdown<SortMode>
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Depth = -1,
                    Position = new Vector2(-15, 28),
                    AccentColour = sort_colour,
                    Width = dropdown_width,
                    Items = Enum.GetValues<SortMode>(),
                    Current = { BindTarget = sortBindable },
                },
                // but they stay clickable (the decoration is a sprite without input, so clicks pass through).
                groupTabs = new LegacyGroupTabs
                {
                    Anchor = Anchor.TopRight,
                    Position = new Vector2(-55 * 1.6f + 1.5f, 41 * 1.6f),
                    Depth = 2.5f,
                    Current = { BindTarget = groupBindable },
                },
                searchBackground = new Sprite
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.Centre,
                    Position = new Vector2(-14 * 1.6f, search_background_idle_y),
                    Colour = Color4.Black,
                    Alpha = search_background_idle_alpha,
                    Depth = 5,
                },
                // Search field (top right, just below the panel's outline).
                searchBox = new LegacySearchBox
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(-220, 54) * 1.6f,
                    Current = { BindTarget = FilterControl.SearchQuery },
                },
                proxyHome = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Depth = -10,
                },
            };

            rebuildTopLayers();

            frontProxies = new[]
            {
                createProxy(decoration, ScreenFrontLayer.Depths.SELECTION_MODE),
                createProxy(groupDropdown, ScreenFrontLayer.Depths.TOP_CONTROLS),
                createProxy(sortDropdown, ScreenFrontLayer.Depths.TOP_CONTROLS),
                createProxy(infoPanel.StatsLine, ScreenFrontLayer.Depths.TOP_CONTROLS),
            };
            proxyHome.AddRange(frontProxies);

            searchBackground.Texture = skins.DefaultClassicSkin.GetStableTexture(@"menu-button-background");

            static Drawable createProxy(Drawable original, float depth)
            {
                var proxy = original.CreateProxy();
                proxy.Depth = depth;
                return proxy;
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Rebuild the songselect-top layers when the skin changes, so a live change updates the
            // panel immediately (the decoration refreshes itself through its own SourceChanged handler).
            skin.SourceChanged += onSkinChanged;

            searchQuery = FilterControl.SearchQuery.GetBoundCopy();
            searchQuery.BindValueChanged(q =>
            {
                bool searching = !string.IsNullOrEmpty(q.NewValue);

                searchBackground.FadeTo(searching ? search_background_active_alpha : search_background_idle_alpha, searching ? 300 : 200);
                searchBackground.MoveToY(searching ? search_background_active_y : search_background_idle_y, 200, Easing.Out);
            }, true);
            searchBackground.FinishTransforms();
        }

        private void onSkinChanged() => Scheduler.AddOnce(rebuildTopLayers);

        /// <summary>
        ///   (back) the bundled classic "default" top, always; its opaque panel on the left backs
        ///          the beatmap info so it reads even where the skin's own top is transparent.
        ///   (middle) the skin's own songselect-top, only if it has one (many skins don't).
        /// </summary>
        private void rebuildTopLayers()
        {
            if (topLayers.Count > 0)
            {
                foreach (var layer in topLayers)
                    RemoveInternal(layer, true);

                topLayers.Clear();
            }

            var bundledTop = skins.DefaultClassicSkin.GetStableTexture(@"songselect-top");
            var skinTop = skins.CurrentSkin.Value.GetStableTexture(@"songselect-top");

            topLayers.Add(topLayer(bundledTop, depth: 4));

            if (skinTop != null && skins.CurrentSkin.Value != skins.DefaultClassicSkin)
                topLayers.Add(topLayer(skinTop, depth: 3));

            AddRangeInternal(topLayers);
        }

        private void updateFrontLayer()
        {
            if (frontLayer == null || frontProxies == null)
                return;

            foreach (var proxy in frontProxies)
                frontLayer.Hold(proxy, holdInFrontLayer, proxyHome);
        }

        protected override void Update()
        {
            base.Update();
            updateFrontLayer();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (frontProxies != null && frontLayer != null)
            {
                foreach (var proxy in frontProxies)
                    frontLayer.Release(proxy);
            }

            if (skin.IsNotNull())
                skin.SourceChanged -= onSkinChanged;

            base.Dispose(isDisposing);
        }

        /// <summary>
        /// A songselect-top texture layer at its natural size (pinned to the top), cropped
        /// Higher <paramref name="depth"/> = further back, so the default backing stays behind the skin's own.
        /// </summary>
        private Drawable topLayer(Texture? tex, float depth)
        {
            // No texture (not even the bundled classic one): a dark fallback gradient so the beatmap info
            // and controls still read over any background.
            if (tex == null)
            {
                return new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 1,
                    Height = panel_height,
                    Masking = true,
                    MaskingSmoothness = 0,
                    Depth = depth,
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientVertical(new Color4(0f, 0f, 0f, 0.78f), new Color4(0f, 0f, 0f, 0f)),
                    },
                };
            }

            var artwork = new Sprite { Texture = tex };
            Drawable[] sprites = tex.DisplayWidth < top_extension_x + 1
                ? new Drawable[] { artwork }
                : new Drawable[]
                {
                    artwork,
                    new Sprite
                    {
                        Texture = tex.Crop(new RectangleF(top_extension_x, 0, 1, tex.DisplayHeight)),
                        RelativeSizeAxes = Axes.X,
                        Width = 1,
                        X = top_extension_x,
                        Height = tex.DisplayHeight,
                    },
                };

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Width = 1,
                Height = panel_height,
                Masking = true,
                MaskingSmoothness = 0,
                Depth = depth,
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Children = sprites,
            };
        }

        // This overlay is full-screen, but only the interactive controls should take input.
        // Everything else (including the decorative songselect-top texture / beatmap info) lets it through
        // so the carousel can be drag-scrolled wherever it shows behind the panel.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
            => groupDropdown.ReceivePositionalInputAt(screenSpacePos)
               || sortDropdown.ReceivePositionalInputAt(screenSpacePos)
               || groupTabs.ReceivePositionalInputAt(screenSpacePos)
               || searchBox.ReceivePositionalInputAt(screenSpacePos);

        private static Drawable label(LocalisableString text, Color4 colour, float x) => new StrokedLegacyText
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.BottomRight,
            // like the tabs, so the skin's mode-button graphic stays on top.
            Position = new Vector2(x, 56),
            Depth = 2.6f,
            Text = text,
            Font = LegacyFonts.Get(34, FontWeight.Light),
            // Tinted text with thin dark outline (replacing the soft drop shadow).
            Colour = colour,
        };
    }
}
