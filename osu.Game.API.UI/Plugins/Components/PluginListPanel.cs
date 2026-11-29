// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.API.UI.Plugins.Components
{
    /// <summary>Lists discovered plugins and reports the selected one.</summary>
    public partial class PluginListPanel : CompositeDrawable
    {
        private const float header_height = 44;

        private readonly FillFlowContainer list;
        private readonly OsuSpriteText title;
        private readonly OsuSpriteText countText;
        private readonly Box background;
        private readonly Box divider;
        private readonly Dictionary<string, PluginListItem> items = new Dictionary<string, PluginListItem>(StringComparer.OrdinalIgnoreCase);

        private string? selectedId;

        public event Action<PluginInfo>? PluginSelected;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public PluginListPanel()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Top = header_height },
                    Child = new OsuScrollContainer(Direction.Vertical)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = list = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Top = 6, Bottom = 6 },
                        },
                    },
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = header_height,
                    Children = new Drawable[]
                    {
                        title = new OsuSpriteText
                        {
                            Text = "Installed",
                            Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold),
                            Position = new Vector2(16, 0),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                        countText = new OsuSpriteText
                        {
                            Font = OsuFont.GetFont(size: 12),
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Position = new Vector2(-16, 0),
                        },
                    },
                },
                divider = new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Y = header_height,
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            background.Colour = colourProvider.Background4;
            divider.Colour = colourProvider.Background6;
            title.Colour = colourProvider.Content1;
            countText.Colour = colourProvider.Content2;
        }

        public void SetPlugins(IReadOnlyList<PluginInfo> plugins, string? selected)
        {
            Schedule(() =>
            {
                selectedId = selected;

                list.Clear();
                items.Clear();

                foreach (PluginInfo plugin in plugins)
                {
                    var item = new PluginListItem(plugin, colourProvider, onSelected, onToggled)
                    {
                        // Keep the selection stable when the list is rebuilt after a state change.
                        // Selection is applied below once all rows exist.
                    };

                    item.SetSelected(plugin.Manifest.Id == selectedId);
                    items[plugin.Manifest.Id] = item;
                    list.Add(item);
                }

                if (plugins.Count == 1 && plugins[0].IsSystem)
                {
                    list.Add(new OsuSpriteText
                    {
                        Text = "No external plugins installed.",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Foreground1,
                        Margin = new MarginPadding { Horizontal = 18, Top = 10 },
                        Shadow = false,
                    });
                }

                countText.Text = plugins.Count == 1 ? "1 plugin" : $"{plugins.Count} plugins";
            });
        }

        private void onSelected(PluginInfo info)
        {
            selectedId = info.Manifest.Id;

            foreach (PluginListItem item in items.Values)
                item.SetSelected(item.Info.Manifest.Id == selectedId);

            PluginSelected?.Invoke(info);
        }

        private void onToggled(PluginInfo info, bool enabled) => PluginToggled?.Invoke(info, enabled);

        public event Action<PluginInfo, bool>? PluginToggled;
    }
}
