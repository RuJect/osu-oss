// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Toolbar
{
    public enum ToolbarGroup
    {
        Start,
        Center,
        End
    }

    public enum ToolbarOrientation
    {
        Horizontal,
        Vertical
    }

    public readonly record struct ToolbarLayoutContext(ToolbarPosition Placement, ToolbarOrientation Orientation, bool IsInverted);

    public sealed record ToolbarWidgetDefinition(string Id, string Name, ToolbarGroup Group, Func<ToolbarLayoutContext, Drawable> Create,
                                                 Action<Drawable, ToolbarLayoutContext>? UpdateLayout = null);

    public sealed record ToolbarWidgetLayout(string Id, ToolbarGroup Group, int Index, bool Visible);

    public sealed class ToolbarLayout
    {
        private readonly Dictionary<string, ToolbarWidgetDefinition> definitions = new Dictionary<string, ToolbarWidgetDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, ToolbarWidgetLayout> overrides = new Dictionary<string, ToolbarWidgetLayout>(StringComparer.Ordinal);

        public event Action? Changed;

        public IReadOnlyCollection<ToolbarWidgetDefinition> Definitions => definitions.Values;

        public IReadOnlyList<ToolbarWidgetLayout> Items => definitions.Values
                                                                     .Select((definition, index) => overrides.GetValueOrDefault(definition.Id)
                                                                                                    ?? new ToolbarWidgetLayout(definition.Id, definition.Group, index, true))
                                                                     .OrderBy(item => item.Group)
                                                                     .ThenBy(item => item.Index)
                                                                     .ToArray();

        internal void Register(ToolbarWidgetDefinition definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Name);
            ArgumentNullException.ThrowIfNull(definition.Create);
            if (!Enum.IsDefined(definition.Group))
                throw new ArgumentOutOfRangeException(nameof(definition));

            definitions.Add(definition.Id, definition);
            Changed?.Invoke();
        }

        internal void Remove(string id)
        {
            if (definitions.Remove(id))
                Changed?.Invoke();
        }

        public void SetVisible(string id, bool visible)
            => Apply(new[] { Items.Single(item => item.Id == id) with { Visible = visible } });

        public void Move(string id, ToolbarGroup group, int index) => Apply(GetMove(id, group, index));

        internal IReadOnlyList<ToolbarWidgetLayout> GetMove(string id, ToolbarGroup group, int index)
        {
            if (!Enum.IsDefined(group))
                throw new ArgumentOutOfRangeException(nameof(group));

            var current = Items;
            var moved = current.Single(item => item.Id == id);
            var target = current.Where(item => item.Group == group && item.Id != id).ToList();
            target.Insert(Math.Clamp(index, 0, target.Count), moved with { Group = group });
            return target.Select((item, position) => item with { Index = position }).ToArray();
        }

        internal void Apply(IEnumerable<ToolbarWidgetLayout> changes)
        {
            foreach (var item in changes)
                overrides[item.Id] = item;

            Changed?.Invoke();
        }

        internal void Reset(IEnumerable<ToolbarWidgetLayout> items)
        {
            overrides.Clear();
            Apply(items);
        }
    }
}
