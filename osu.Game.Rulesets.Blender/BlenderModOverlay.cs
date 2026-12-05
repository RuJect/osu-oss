// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Mod select overlay for choosing the ruleset layers in a Blender mix.
    /// </summary>
    internal partial class BlenderModOverlay : UserModSelectOverlay
    {
        private readonly BlenderSelection selection = new BlenderSelection();
        private readonly SlotMod[] slots;
        private GroupMod[] groups = Array.Empty<GroupMod>();

        internal BlenderSelection Selection => selection;

        private Bindable<bool>? allowIncompatibleMods;

        private bool rebuilding;
        private bool applyingConfiguration;

        [Resolved(canBeNull: true)]
        private SpecialConfigManager? specialConfig { get; set; }

        protected override bool UseGlobalModCatalog => false;

        public BlenderModOverlay(IRulesetStore rulesets)
        {
            var available = rulesets.AvailableRulesets
                                    .OfType<RulesetInfo>()
                                    .Where(ruleset => !ruleset.ShortName.Equals(BlenderRuleset.SHORT_NAME, StringComparison.OrdinalIgnoreCase))
                                    .ToArray();

            slots = selection.Slots.Select((slot, index) => new SlotMod(index, selection, available)).ToArray();

            foreach (var slot in slots)
            {
                slot.Ruleset.BindValueChanged(_ =>
                {
                    if (!applyingConfiguration)
                        Scheduler.AddOnce(rebuild);
                });
            }

            IsValidMod = mod => mod is not GroupMod group || group.Group.UnavailableReason == null;
        }

        public override VisibilityContainer CreateFooterContent() => new BlenderFooterContent(this)
        {
            Beatmap = { BindTarget = Beatmap },
            ActiveMods = { BindTarget = ActiveMods },
            Ruleset = { BindTarget = Ruleset },
        };

        protected override void LoadComplete()
        {
            allowIncompatibleMods = specialConfig?.GetBindable<bool>(SpecialSetting.AllowIncompatibleMods);
            selection.AllowIncompatibleMods = allowIncompatibleMods?.Value == true;

            if (SelectedMods.Value.OfType<BlenderMixMod>().FirstOrDefault()?.Configuration is { HasLayers: true } configuration)
                selection.Apply(configuration);

            rebuild();
            base.LoadComplete();

            SelectedMods.BindValueChanged(onSelectedModsChanged, true);
            allowIncompatibleMods?.BindValueChanged(onAllowIncompatibleModsChanged);
        }

        private void onAllowIncompatibleModsChanged(ValueChangedEvent<bool> change)
        {
            selection.AllowIncompatibleMods = change.NewValue;

            if (change.NewValue)
                return;

            // Turning the option off restores stock compatibility rules, so drop any selection that is no longer valid.
            Scheduler.AddOnce(() =>
            {
                var activeGroups = groups.Where(group => group.Group.UnavailableReason == null && group.Group.Members.All(selection.IsSelected)).ToList();

                for (int i = activeGroups.Count - 1; i >= 0 && !isValid(); i--)
                    selection.SetSelected(activeGroups[i].Group, false);

                rebuild();
            });
        }

        protected override bool MatchMod(Mod left, Mod right)
        {
            if (left.GetType() != right.GetType() || left.Type != right.Type || !left.Acronym.Equals(right.Acronym, StringComparison.OrdinalIgnoreCase))
                return false;

            if (left is GroupMod leftGroup && right is GroupMod rightGroup)
            {
                return leftGroup.Group.Members.Select(member => member.Ruleset.ShortName)
                                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                                .SequenceEqual(rightGroup.Group.Members.Select(member => member.Ruleset.ShortName)
                                                                       .OrderBy(name => name, StringComparer.OrdinalIgnoreCase),
                                                      StringComparer.OrdinalIgnoreCase);
            }

            return true;
        }

        protected override Mod CreateLocalMod(Mod mod) => mod;

        protected override bool CanConfigureMod(Mod mod) => mod is SlotMod
                                                            || mod is GroupMod group && group.Group.Members.Any(member => member.Mod.GetSettingsSourceProperties().Any());

        protected override IReadOnlyList<Mod> ComputeNewModsFromSelection(IReadOnlyList<Mod> oldSelection, IReadOnlyList<Mod> newSelection)
        {
            var activeSlots = slots.Where(slot => newSelection.Contains(slot)).ToArray();
            var activeGroups = groups.Where(group => newSelection.Contains(group) && group.Group.UnavailableReason == null).ToList();

            foreach (var slot in slots)
                slot.SetActive(activeSlots.Contains(slot));

            foreach (var group in groups)
                selection.SetSelected(group.Group, activeGroups.Contains(group));

            // Newly selected mods take priority over incompatible existing mods.
            var addedGroups = activeGroups.Where(group => !oldSelection.Contains(group)).ToList();

            for (int i = addedGroups.Count - 1; i >= 0 && !isValid(); i--)
            {
                activeGroups.Remove(addedGroups[i]);
                selection.SetSelected(addedGroups[i].Group, false);
            }

            // A setting may have changed in a way that made the existing selection invalid.
            // Drop groups until the mix can be played rather than failing at gameplay start.
            for (int i = activeGroups.Count - 1; i >= 0 && !isValid(); i--)
            {
                var group = activeGroups[i];
                activeGroups.RemoveAt(i);
                selection.SetSelected(group.Group, false);
            }

            return slots.Where(slot => slot.IsActive).Cast<Mod>().Concat(activeGroups).ToArray();
        }

        private bool isValid()
        {
            try
            {
                selection.Snapshot().Validate();
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private bool isOwnSelection(IReadOnlyList<Mod> mods) => mods.Any(mod => slots.Contains(mod) || groups.Contains(mod));

        private void onSelectedModsChanged(ValueChangedEvent<IReadOnlyList<Mod>> change)
        {
            if (rebuilding || isOwnSelection(change.NewValue))
                return;

            if (change.NewValue.OfType<BlenderMixMod>().FirstOrDefault()?.Configuration is { HasLayers: true } configuration)
            {
                applyingConfiguration = true;

                try
                {
                    selection.Apply(configuration);
                }
                finally
                {
                    applyingConfiguration = false;
                }

                rebuild();
            }
            else if (change.NewValue.Count == 0)
            {
                applyingConfiguration = true;

                try
                {
                    selection.Clear();
                }
                finally
                {
                    applyingConfiguration = false;
                }

                rebuild();
            }
        }

        private void rebuild()
        {
            FlushPendingModSelections();

            groups = selection.RefreshCatalog().Select(group => new GroupMod(selection, group)).ToArray();

            var available = slots.Cast<Mod>().Concat(groups);
            SetLocalModCatalog(available.GroupBy(mod => mod.Type)
                                        .ToDictionary(group => group.Key, group => (IReadOnlyList<Mod>)group.ToArray()));

            var selected = slots.Where(slot => slot.IsActive)
                                .Cast<Mod>()
                                .Concat(groups.Where(group => group.Group.UnavailableReason == null && group.Group.Members.All(selection.IsSelected)))
                                .ToArray();

            rebuilding = true;

            try
            {
                SelectedMods.Value = selected;
            }
            finally
            {
                rebuilding = false;
            }
        }

        private partial class BlenderFooterContent : ModSelectFooterContent
        {
            public BlenderFooterContent(BlenderModOverlay overlay)
                : base(overlay)
            {
            }
        }

        private sealed class SlotMod : BlenderPseudoMod, IModSettingsControls
        {
            private readonly int index;
            private readonly RulesetInfo[] available;

            public readonly Bindable<RulesetInfo?> Ruleset;

            public bool IsActive => Ruleset.Value != null;

            public override string Name => $"Ruleset #{index + 1}";
            public override string Acronym => $"R{index + 1}";
            public override LocalisableString Description => "Choose which ruleset this slot adds to the mix.";
            public override ModType Type => ModType.Conversion;
            public override bool RequiresConfiguration => true;
            public override bool HasImplementation => true;

            public SlotMod(int index, BlenderSelection selection, RulesetInfo[] available)
                : base(selection)
            {
                this.index = index;
                this.available = available;
                Ruleset = selection.Slots[index].GetBoundCopy();
            }

            public void SetActive(bool active)
            {
                if (!active)
                {
                    Ruleset.Value = null;
                    return;
                }

                if (IsActive)
                    return;

                Ruleset.Value = available.FirstOrDefault(ruleset => Selection.Slots.Where((_, slotIndex) => slotIndex != index)
                                                                                    .All(slot => slot.Value?.Equals(ruleset) != true));
            }

            public IEnumerable<Drawable> CreateControls()
            {
                var setting = new SettingsDropdown<RulesetInfo>
                {
                    LabelText = Name,
                    Items = available.Where(ruleset => Selection.Slots.Where((_, slotIndex) => slotIndex != index)
                                                                      .All(slot => slot.Value?.Equals(ruleset) != true)),
                };

                if (Ruleset.Value != null)
                    setting.Current.Value = Ruleset.Value;

                setting.Current.BindValueChanged(change =>
                {
                    if (change.NewValue != null)
                        Ruleset.Value = change.NewValue;
                });

                yield return setting;
            }
        }

        private sealed class GroupMod : BlenderPseudoMod, IModSettingsControls
        {
            public readonly BlenderModCatalog.Group Group;

            private Mod first => Group.Members[0].Mod;

            public GroupMod(BlenderSelection selection, BlenderModCatalog.Group group)
                : base(selection)
            {
                Group = group;
            }

            public override string Name => Group.Name;
            public override string Acronym => Group.Acronym;
            public override LocalisableString Description => Group.UnavailableReason is string reason ? reason : first.Description;
            public override IconUsage? Icon => first.Icon;
            public override ModType Type => first.Type;
            public override bool HasImplementation => true;

            public IEnumerable<Drawable> CreateControls()
            {
                foreach (var member in Group.Members)
                {
                    var controls = member.Mod.CreateSettingsControls().ToArray();

                    if (controls.Length == 0)
                        continue;

                    if (Group.Members.Count > 1)
                        yield return new OsuSpriteText { Text = member.Ruleset.Name };

                    foreach (var control in controls)
                        yield return control;
                }
            }
        }
    }
}
