// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Toolbar
{
    internal sealed class ToolbarLayoutPreferences
    {
        private readonly ToolbarLayout layout;
        private readonly SpecialConfigManager config;
        private readonly Dictionary<string, ToolbarWidgetLayout> saved = new Dictionary<string, ToolbarWidgetLayout>(StringComparer.Ordinal);

        public ToolbarLayoutPreferences(ToolbarLayout layout, SpecialConfigManager config)
        {
            this.layout = layout;
            this.config = config;

            try
            {
                var entries = JsonConvert.DeserializeObject<ToolbarWidgetLayout[]>(config.Get<string>(SpecialSetting.ToolbarWidgetLayout));
                foreach (var item in entries ?? Array.Empty<ToolbarWidgetLayout>())
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.Id) && Enum.IsDefined(item.Group) && item.Index >= 0)
                        saved[item.Id] = item;
                }
            }
            catch (JsonException)
            {
                // Invalid preferences leave the default layout in use.
            }

            layout.Apply(saved.Values);
        }

        public void Move(string id, ToolbarGroup group, int index)
        {
            var definitions = layout.Definitions;
            var persistedGroup = definitions.Select(definition => saved.GetValueOrDefault(definition.Id)
                                                                  ?? new ToolbarWidgetLayout(definition.Id, definition.Group, int.MaxValue, true))
                                            .Where(item => item.Group == group && item.Id != id)
                                            .OrderBy(item => item.Index)
                                            .ToList();

            var visibleOrder = layout.GetMove(id, group, index);
            var next = visibleOrder.SkipWhile(item => item.Id != id).Skip(1)
                                   .FirstOrDefault(item => persistedGroup.Exists(peer => peer.Id == item.Id));
            int position = next == null ? persistedGroup.Count : persistedGroup.FindIndex(item => item.Id == next.Id);
            bool visible = !saved.TryGetValue(id, out var previous) || previous.Visible;
            persistedGroup.Insert(position, new ToolbarWidgetLayout(id, group, position, visible));

            for (int i = 0; i < persistedGroup.Count; i++)
            {
                var item = persistedGroup[i];
                saved[item.Id] = item with { Index = i };
            }

            layout.Move(id, group, index);
            save();
        }

        public void SetVisible(string id, bool visible)
        {
            if (!saved.TryGetValue(id, out var previous))
            {
                var definition = layout.Definitions.Single(widget => widget.Id == id);
                previous = new ToolbarWidgetLayout(id, definition.Group, int.MaxValue, true);
            }

            saved[id] = previous with { Visible = visible };
            layout.SetVisible(id, visible);
            save();
        }

        public void Reset()
        {
            saved.Clear();
            layout.Reset(saved.Values);
            save();
        }

        private void save() => config.SetValue(SpecialSetting.ToolbarWidgetLayout, JsonConvert.SerializeObject(saved.Values));
    }
}
