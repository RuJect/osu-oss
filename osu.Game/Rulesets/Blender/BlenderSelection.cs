// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Mods;
using osu.Framework.Bindables;

namespace osu.Game.Rulesets.Blender
{
    internal sealed class BlenderSelection
    {
        public static readonly RulesetInfo ToolbarEntry = new RulesetInfo { Name = "osu!blender", ShortName = "blender", OnlineID = -1 };

        public readonly BindableBool Active = new BindableBool();

        public readonly Bindable<RulesetInfo?>[] Slots = Enumerable.Range(0, BlenderLayer.MAX_LAYERS)
                                                                    .Select(_ => new Bindable<RulesetInfo?>())
                                                                    .ToArray();

        private readonly Dictionary<(string Ruleset, string Acronym), Mod> mods = new Dictionary<(string, string), Mod>();
        private readonly HashSet<(string Ruleset, string Acronym)> selectedMods = new HashSet<(string, string)>();

        public BlenderSelection()
        {
            Active.BindValueChanged(change =>
            {
                if (!change.NewValue)
                {
                    mods.Clear();
                    selectedMods.Clear();

                    foreach (var slot in Slots)
                        slot.Value = null;
                }
            });
        }

        public IReadOnlyList<BlenderModCatalog.Group> RefreshCatalog()
        {
            var rulesets = Slots.Select(slot => slot.Value).OfType<RulesetInfo>().ToArray();
            var selectedAcronyms = selectedMods.Select(key => key.Acronym).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var active = rulesets.Select(ruleset => ruleset.ShortName).ToHashSet();

            foreach (var key in mods.Keys.Where(key => !active.Contains(key.Ruleset)).ToArray())
            {
                mods.Remove(key);
                selectedMods.Remove(key);
            }

            var groups = BlenderModCatalog.Create(rulesets.Select(ruleset => ruleset.CreateInstance()))
                                    .Select(group => new BlenderModCatalog.Group(group.Acronym, group.Members.Select(member =>
                                    {
                                        var key = (member.Ruleset.ShortName, member.Mod.Acronym);
                                        mods.TryAdd(key, member.Mod);
                                        return new BlenderModCatalog.Member(member.Ruleset, mods[key]);
                                    }).ToArray())).ToArray();

            foreach (var group in groups)
                SetSelected(group, group.UnavailableReason == null && selectedAcronyms.Contains(group.Acronym));

            return groups;
        }

        public bool IsSelected(BlenderModCatalog.Member member) => selectedMods.Contains((member.Ruleset.ShortName, member.Mod.Acronym));

        public void SetSelected(BlenderModCatalog.Group group, bool selected)
        {
            foreach (var member in group.Members)
            {
                var key = (member.Ruleset.ShortName, member.Mod.Acronym);
                if (selected)
                    selectedMods.Add(key);
                else
                    selectedMods.Remove(key);
            }
        }

        public BlenderLayer[] Snapshot() => Slots.Select(slot => slot.Value).OfType<RulesetInfo>()
                                                 .Select(ruleset => new BlenderLayer(ruleset, selectedMods.Where(key => key.Ruleset == ruleset.ShortName)
                                                     .Select(key => mods[key].DeepClone()).ToArray())).ToArray();
    }
}
