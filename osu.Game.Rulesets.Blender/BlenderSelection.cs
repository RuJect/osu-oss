// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// The layer and mod selection state presented by <see cref="BlenderModOverlay"/>.
    /// </summary>
    internal sealed class BlenderSelection
    {
        public readonly Bindable<RulesetInfo?>[] Slots = Enumerable.Range(0, BlenderConfiguration.MAX_LAYERS)
                                                                    .Select(_ => new Bindable<RulesetInfo?>())
                                                                    .ToArray();

        public readonly BindableFloat[] PlayfieldOpacities = Enumerable.Range(0, BlenderConfiguration.MAX_LAYERS)
                                                                       .Select(_ => new BindableFloat(1) { MinValue = 0, MaxValue = 1, Precision = 0.01f })
                                                                       .ToArray();

        /// <summary>
        /// Assigns a ruleset to a slot, swapping the previous assignment into the other slot if necessary.
        /// </summary>
        public void SetRuleset(int slotIndex, RulesetInfo ruleset)
        {
            var slot = Slots[slotIndex];

            if (slot.Value?.Equals(ruleset) == true)
                return;

            var existing = Slots.FirstOrDefault(other => other.Value?.Equals(ruleset) == true);

            if (existing != null)
                existing.Value = slot.Value;

            slot.Value = ruleset;
        }

        private readonly Dictionary<(string Ruleset, string Acronym), Mod> mods = new Dictionary<(string, string), Mod>();
        private readonly HashSet<(string Ruleset, string Acronym)> selectedMods = new HashSet<(string, string)>();

        /// <summary>
        /// Whether incompatible mod combinations are allowed by the user's settings.
        /// </summary>
        public bool AllowIncompatibleMods { get; set; }

        /// <summary>
        /// Rebuilds the catalog for the currently selected layers while preserving selected mod settings.
        /// </summary>
        public IReadOnlyList<BlenderModCatalog.Group> RefreshCatalog()
        {
            var rulesets = Slots.Select(slot => slot.Value).OfType<RulesetInfo>().ToArray();
            var activeRulesets = rulesets.Select(ruleset => ruleset.ShortName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var key in mods.Keys.Where(key => !activeRulesets.Contains(key.Ruleset)).ToArray())
            {
                mods.Remove(key);
                selectedMods.Remove(key);
            }

            var groups = BlenderModCatalog.Create(rulesets.Select(ruleset => ruleset.CreateInstance()))
                                    .Select(group => group with
                                    {
                                        Members = group.Members.Select(member =>
                                        {
                                            var key = (member.Ruleset.ShortName, member.Mod.Acronym);
                                            mods.TryAdd(key, member.Mod);
                                            return new BlenderModCatalog.Member(member.Ruleset, mods[key]);
                                        }).ToArray(),
                                    }).ToArray();

            foreach (var group in groups)
            {
                if (group.UnavailableReason != null)
                {
                    SetSelected(group, false);
                    continue;
                }

                // Mods shared across layers are selected as a unit, while per-layer automation mods
                // keep their individual selection state.
                if (group.Members.Count > 1 && group.Members.Any(IsSelected))
                    SetSelected(group, true);
            }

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

        /// <summary>
        /// Replaces the selection with the layers and mods described by <paramref name="configuration"/>.
        /// </summary>
        public void Apply(BlenderConfiguration configuration)
        {
            Clear();

            for (int i = 0; i < Math.Min(Slots.Length, configuration.Layers.Count); i++)
            {
                Slots[i].Value = configuration.Layers[i].Ruleset;
                PlayfieldOpacities[i].Value = configuration.Layers[i].PlayfieldOpacity;
            }

            foreach (var layer in configuration.Layers)
            {
                foreach (var mod in layer.Mods)
                {
                    var key = (layer.Ruleset.ShortName, mod.Acronym);
                    mods[key] = mod.DeepClone();
                    selectedMods.Add(key);
                }
            }
        }

        /// <summary>
        /// Removes all selected layers and mods.
        /// </summary>
        public void Clear()
        {
            mods.Clear();
            selectedMods.Clear();

            for (int i = 0; i < Slots.Length; i++)
            {
                Slots[i].Value = null;
                PlayfieldOpacities[i].SetDefault();
            }
        }

        /// <summary>
        /// Creates a configuration snapshot for gameplay.
        /// </summary>
        public BlenderConfiguration Snapshot()
        {
            var layers = new List<BlenderLayer>();

            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].Value is not RulesetInfo ruleset)
                    continue;

                var layerMods = selectedMods.Where(key => key.Ruleset.Equals(ruleset.ShortName, StringComparison.OrdinalIgnoreCase))
                                            .Select(key => mods[key].DeepClone())
                                            .ToArray();
                layers.Add(new BlenderLayer(ruleset, layerMods, PlayfieldOpacities[i].Value));
            }

            return new BlenderConfiguration(layers, AllowIncompatibleMods);
        }
    }
}
