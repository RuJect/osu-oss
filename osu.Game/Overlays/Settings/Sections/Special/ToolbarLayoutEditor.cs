// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Toolbar;
using osuTK;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    internal partial class ToolbarLayoutEditor : SettingsSubsection
    {
        private readonly Toolbar.Toolbar toolbar;
        private readonly Dictionary<string, WidgetRow> rows = new Dictionary<string, WidgetRow>(StringComparer.Ordinal);
        private readonly Dictionary<ToolbarGroup, OsuSpriteText> headers = new Dictionary<ToolbarGroup, OsuSpriteText>();

        protected override LocalisableString Header => "Toolbar layout";

        public ToolbarLayoutEditor(Toolbar.Toolbar toolbar)
        {
            this.toolbar = toolbar;

            foreach (var group in Enum.GetValues<ToolbarGroup>())
            {
                var heading = new OsuSpriteText
                {
                    Text = group.ToString(),
                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                    Margin = new MarginPadding { Top = 8, Left = 6 },
                };
                headers.Add(group, heading);
                Add(heading);
            }

            var reset = new SettingsButtonV2
            {
                Text = "Reset toolbar layout",
                Action = () => toolbar.LayoutPreferences?.Reset(),
            };
            Add(reset);
            FlowContent.SetLayoutPosition(reset, float.MaxValue);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            toolbar.WidgetLayout.Changed += scheduleRefresh;
            refresh();
        }

        private void scheduleRefresh() => Scheduler.AddOnce(refresh);

        private void refresh()
        {
            var preferences = toolbar.LayoutPreferences;
            if (preferences == null)
                return;

            var layout = toolbar.WidgetLayout;
            var definitions = layout.Definitions.ToDictionary(definition => definition.Id);

            foreach (string id in rows.Keys.Where(id => !definitions.ContainsKey(id)).ToArray())
            {
                Remove(rows[id], true);
                rows.Remove(id);
            }

            var groups = layout.Items.ToLookup(item => item.Group);
            int layoutPosition = 0;
            foreach (var (group, heading) in headers)
            {
                FlowContent.SetLayoutPosition(heading, layoutPosition++);
                var items = groups[group].ToArray();

                for (int i = 0; i < items.Length; i++)
                {
                    var item = items[i];
                    if (!rows.TryGetValue(item.Id, out var row))
                    {
                        row = new WidgetRow(definitions[item.Id], preferences);
                        rows.Add(item.Id, row);
                        Add(row);
                    }

                    row.UpdateItem(item, i, items.Length);
                    FlowContent.SetLayoutPosition(row, layoutPosition++);
                }
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            toolbar.WidgetLayout.Changed -= scheduleRefresh;
            base.Dispose(isDisposing);
        }

        internal sealed partial class WidgetRow : CompositeDrawable
        {
            private const float row_height = 30;
            private const float group_width = 92;

            private readonly TruncatingSpriteText name;
            private readonly IconButton visibility;
            private readonly IconButton up;
            private readonly IconButton down;
            private readonly OsuDropdown<ToolbarGroup> destination;
            private ToolbarWidgetLayout item = null!;
            private int index;
            private bool updating;

            public string WidgetId { get; }

            public WidgetRow(ToolbarWidgetDefinition definition, ToolbarLayoutPreferences preferences)
            {
                WidgetId = definition.Id;
                RelativeSizeAxes = Axes.X;
                Height = row_height;

                InternalChildren = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 6, Right = group_width + row_height * 3 + 6 },
                        Child = name = new TruncatingSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            RelativeSizeAxes = Axes.X,
                            Text = definition.Name,
                        },
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        AutoSizeAxes = Axes.X,
                        Height = row_height,
                        Direction = FillDirection.Horizontal,
                        Children = new Drawable[]
                        {
                            visibility = createButton(FontAwesome.Solid.Eye, "Hide widget", () => preferences.SetVisible(WidgetId, !item.Visible)),
                            up = createButton(FontAwesome.Solid.ChevronUp, "Move up", () => preferences.Move(WidgetId, item.Group, index - 1)),
                            down = createButton(FontAwesome.Solid.ChevronDown, "Move down", () => preferences.Move(WidgetId, item.Group, index + 1)),
                            destination = new GroupDropdown
                            {
                                Width = group_width,
                                ExpandedChanged = expanded => (Parent as Container<Drawable>)?.ChangeChildDepth(this, expanded ? -1 : 0),
                                Items = Enum.GetValues<ToolbarGroup>(),
                            },
                        },
                    },
                };

                destination.Current.BindValueChanged(change =>
                {
                    if (!updating)
                        preferences.Move(WidgetId, change.NewValue, int.MaxValue);
                });
            }

            public void UpdateItem(ToolbarWidgetLayout layout, int position, int count)
            {
                item = layout;
                index = position;

                updating = true;
                destination.Current.Value = layout.Group;
                updating = false;

                visibility.Icon = layout.Visible ? FontAwesome.Solid.Eye : FontAwesome.Solid.EyeSlash;
                visibility.TooltipText = layout.Visible ? "Hide widget" : "Show widget";
                name.Alpha = layout.Visible ? 1 : 0.55f;
                up.Enabled.Value = position > 0;
                down.Enabled.Value = position + 1 < count;
            }

            private static IconButton createButton(IconUsage icon, LocalisableString tooltip, Action action) => new IconButton
            {
                Size = new Vector2(row_height),
                Icon = icon,
                TooltipText = tooltip,
                Action = action,
            };

            private sealed partial class GroupDropdown : OsuDropdown<ToolbarGroup>
            {
                public Action<bool>? ExpandedChanged { get; init; }

                protected override DropdownHeader CreateHeader() => new CompactHeader();

                protected override void LoadComplete()
                {
                    base.LoadComplete();
                    Menu.StateChanged += state => ExpandedChanged?.Invoke(state == MenuState.Open);
                }

                private sealed partial class CompactHeader : OsuDropdownHeader
                {
                    public CompactHeader()
                    {
                        Height = row_height;
                        Margin = default;
                        Foreground.Padding = new MarginPadding { Horizontal = 6, Vertical = 5 };
                    }
                }
            }
        }
    }
}
