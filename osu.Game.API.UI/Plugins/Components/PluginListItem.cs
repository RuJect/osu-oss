// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.API.UI.Plugins.Components
{
    /// <summary>A selectable plugin row with its status and enable/disable switch.</summary>
    public partial class PluginListItem : OsuClickableContainer
    {
        public readonly PluginInfo Info;

        private readonly OverlayColourProvider colourProvider;
        private readonly Box background;
        private readonly Box accent;
        private readonly SpriteIcon icon;
        private readonly OsuSpriteText name;
        private readonly OsuSpriteText detail;
        private readonly PluginStatusPill statusPill;

        private bool selected;
        private bool hovered;

        public PluginListItem(PluginInfo info, OverlayColourProvider colourProvider, Action<PluginInfo> onSelected, Action<PluginInfo, bool> onToggle)
        {
            Info = info;
            this.colourProvider = colourProvider;

            RelativeSizeAxes = Axes.X;
            Height = 58;
            Action = () => onSelected(info);

            string displayName = string.IsNullOrWhiteSpace(info.Manifest.Name) ? info.Manifest.Id : info.Manifest.Name!;
            string detailText = info.IsBuiltIn ? $"Built-in · v{info.Manifest.Version}" : $"{info.Manifest.Id} · v{info.Manifest.Version}";

            Children = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                    Alpha = 0,
                },
                accent = new Box
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = 3,
                    Colour = colourProvider.Highlight1,
                    Alpha = 0,
                },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Left = 16, Right = 16 },
                    ColumnDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, 26),
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.Absolute, 12),
                        new Dimension(GridSizeMode.Absolute, 56),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            icon = new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(15),
                                Icon = info.Manifest.Icon ?? (info.IsSystem ? FontAwesome.Solid.Cog : FontAwesome.Solid.PuzzlePiece),
                                Colour = colourProvider.Foreground1,
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 2),
                                Children = new Drawable[]
                                {
                                    name = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = displayName,
                                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                        Colour = colourProvider.Foreground1,
                                        Shadow = false,
                                    },
                                    detail = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = detailText,
                                        Font = OsuFont.GetFont(size: 11),
                                        Colour = colourProvider.Foreground1,
                                        Shadow = false,
                                    },
                                },
                            },
                            statusPill = new PluginStatusPill(info.Status)
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                            },
                            new Container(),
                            new SwitchButton
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Current = { Value = info.IsEnabled, Disabled = info.IsSystem || info.Status == PluginRuntimeStatus.Pending },
                            }.With(toggle => toggle.Current.BindValueChanged(e => onToggle(info, e.NewValue))),
                        },
                    },
                },
            };

            updateColour();
        }

        public void SetSelected(bool value)
        {
            selected = value;
            updateColour();
        }

        public void UpdateInfo(PluginInfo info)
        {
            // Rows are rebuilt when the plugin list changes, so this is only a safety net for
            // callers that keep a row alive across refreshes.
            statusPill.SetStatus(info.Status);
        }

        protected override bool OnHover(HoverEvent e)
        {
            hovered = true;
            updateColour();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hovered = false;
            updateColour();
            base.OnHoverLost(e);
        }

        private void updateColour()
        {
            background.FadeTo(selected || hovered ? 1 : 0, 120);
            accent.FadeTo(selected ? 1 : 0, 120);

            icon.FadeColour(selected ? colourProvider.Highlight1 : colourProvider.Foreground1, 120);
            name.FadeColour(selected || hovered ? colourProvider.Content1 : colourProvider.Foreground1, 120);
            detail.FadeColour(selected || hovered ? colourProvider.Content2 : colourProvider.Foreground1, 120);
        }
    }
}
