// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    internal partial class BlenderModOverlay : UserModSelectOverlay
    {
        private readonly BlenderSelection selection = new BlenderSelection();
        private readonly IReadOnlyList<RulesetInfo> availableRulesets;
        private readonly BlenderSlotMod[] slots;
        private BlenderGroupMod[] groups = Array.Empty<BlenderGroupMod>();
        private bool updatingCatalog;

        internal BlenderSelection Selection => selection;

        [Resolved(canBeNull: true)]
        private SpecialConfigManager? specialConfig { get; set; }

        protected override bool UseGlobalModCatalog => false;

        public BlenderModOverlay(IRulesetStore rulesets)
        {
            availableRulesets = rulesets.AvailableRulesets.OfType<RulesetInfo>()
                                        .Where(ruleset => ruleset.ShortName != BlenderRuleset.SHORT_NAME).ToArray();
            slots = BlenderModProvider.CreateSlots(availableRulesets);

            foreach (var slot in slots)
            {
                slot.ControlsFactory = () => createSlotControls(slot);
                slot.Opacity.BindTo(selection.PlayfieldOpacities[slot.Index]);

                selection.Slots[slot.Index].BindValueChanged(change =>
                {
                    slot.RulesetName.Value = change.NewValue?.ShortName ?? string.Empty;
                    if (!updatingCatalog && IsLoaded)
                        Scheduler.AddOnce(rebuild);
                });
            }

            IsValidMod = mod => mod is not BlenderGroupMod group || group.HasImplementation;
        }

        public override VisibilityContainer CreateFooterContent() => new BlenderFooterContent(this)
        {
            Beatmap = { BindTarget = Beatmap },
            ActiveMods = { BindTarget = ActiveMods },
            Ruleset = { BindTarget = Ruleset },
        };

        protected override void LoadComplete()
        {
            var compatibility = specialConfig?.GetBindable<bool>(SpecialSetting.AllowIncompatibleMods);
            selection.AllowIncompatibleMods = compatibility?.Value == true;
            refreshCatalog();
            base.LoadComplete();

            compatibility?.BindValueChanged(change =>
            {
                selection.AllowIncompatibleMods = change.NewValue;
                if (!change.NewValue)
                    Scheduler.AddOnce(rebuild);
            });
        }

        protected override bool MatchMod(Mod left, Mod right) => left.GetType() == right.GetType() && left.SerializationAcronym == right.SerializationAcronym;

        protected override Mod CreateLocalMod(Mod mod) => mod;

        protected override bool CanConfigureMod(Mod mod) => mod is BlenderSlotMod || mod.SettingsMap.Count > 0;

        protected override void PrepareModCatalog(IReadOnlyList<Mod> selected)
        {
            if (updatingCatalog || selected.Any(mod => slots.Any(slot => ReferenceEquals(slot, mod)) || groups.Any(group => ReferenceEquals(group, mod))))
                return;

            updatingCatalog = true;
            try
            {
                selection.Apply(BlenderModProvider.Describe(selected));
                foreach (var slot in slots)
                    selection.Slots[slot.Index].Value = null;

                foreach (var slot in selected.OfType<BlenderSlotMod>())
                {
                    selection.Slots[slot.Index].Value = slot.Ruleset;
                    if (AllowExactInput.Value)
                        slots[slot.Index].CopyFrom(slot);
                    else
                        selection.PlayfieldOpacities[slot.Index].Value = slot.Opacity.Value;
                }

                refreshCatalog();
            }
            finally
            {
                updatingCatalog = false;
            }
        }

        protected override IReadOnlyList<Mod> ComputeNewModsFromSelection(IReadOnlyList<Mod> oldSelection, IReadOnlyList<Mod> newSelection)
        {
            foreach (var slot in slots)
            {
                if (!newSelection.Contains(slot))
                {
                    selection.Slots[slot.Index].Value = null;
                    slot.Opacity.SetDefault();
                }
                else if (slot.Ruleset == null)
                {
                    selection.Slots[slot.Index].Value = availableRulesets.FirstOrDefault(ruleset =>
                        selection.Slots.All(other => other.Value?.Equals(ruleset) != true));
                }
            }

            var activeGroups = base.ComputeNewModsFromSelection(
                                      oldSelection.Where(mod => mod is BlenderGroupMod).ToArray(),
                                      newSelection.Where(mod => mod is BlenderGroupMod && mod.HasImplementation).ToArray())
                                   .OfType<BlenderGroupMod>().ToList();

            foreach (var group in groups)
                selection.SetSelected(group.Group, activeGroups.Contains(group));

            pruneInvalidGroups(activeGroups);
            return slots.Where(slot => slot.Ruleset != null).Cast<Mod>().Concat(activeGroups).ToArray();
        }

        private void pruneInvalidGroups(List<BlenderGroupMod> active)
        {
            while (active.Count > 0)
            {
                try
                {
                    selection.Snapshot().Validate();
                    return;
                }
                catch (InvalidOperationException)
                {
                    var removed = active[^1];
                    active.RemoveAt(active.Count - 1);
                    selection.SetSelected(removed.Group, false);
                }
            }
        }

        private void refreshCatalog()
        {
            groups = selection.RefreshCatalog().Select(group => new BlenderGroupMod(group)).ToArray();
            SetLocalModCatalog(slots.Cast<Mod>().Concat(groups)
                                    .GroupBy(mod => mod.Type)
                                    .ToDictionary(group => group.Key, group => (IReadOnlyList<Mod>)group.ToArray()));
        }

        private void rebuild()
        {
            FlushPendingModSelections();
            updatingCatalog = true;
            try
            {
                refreshCatalog();
                var active = groups.Where(group => group.HasImplementation && group.Group.Members.All(selection.IsSelected)).ToList();
                pruneInvalidGroups(active);
                SelectedMods.Value = slots.Where(slot => slot.Ruleset != null).Cast<Mod>().Concat(active).ToArray();
            }
            finally
            {
                updatingCatalog = false;
            }
        }

        private IEnumerable<Drawable> createSlotControls(BlenderSlotMod slot)
        {
            var setting = new SettingsDropdown<RulesetInfo> { LabelText = slot.Name, Items = availableRulesets };
            if (slot.Ruleset != null)
                setting.Current.Value = slot.Ruleset;

            setting.Current.BindValueChanged(change =>
            {
                if (change.NewValue != null)
                    selection.SetRuleset(slot.Index, change.NewValue);
            });

            yield return setting;
            yield return new SettingsPercentageSlider<float> { LabelText = "Playfield opacity", Current = slot.Opacity };
        }

        private partial class BlenderFooterContent : ModSelectFooterContent
        {
            public BlenderFooterContent(BlenderModOverlay overlay)
                : base(overlay)
            {
            }
        }
    }
}
