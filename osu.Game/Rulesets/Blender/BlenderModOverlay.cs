// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    internal partial class BlenderModOverlay : UserModSelectOverlay
    {
        private readonly BlenderSelection selection;
        private readonly SlotMod[] slots;
        private GroupMod[] groups = Array.Empty<GroupMod>();

        protected override bool UseGlobalModCatalog => false;

        public BlenderModOverlay(BlenderSelection selection, IRulesetStore rulesets)
        {
            this.selection = selection;
            var available = rulesets.AvailableRulesets.OfType<RulesetInfo>().ToArray();
            slots = selection.Slots.Select((slot, index) => new SlotMod(index, selection, available)).ToArray();

            foreach (var slot in slots)
                slot.Ruleset.BindValueChanged(_ => Scheduler.AddOnce(rebuild));
        }

        public override VisibilityContainer CreateFooterContent() => new BlenderFooterContent(this)
        {
            Beatmap = { BindTarget = Beatmap },
            ActiveMods = { BindTarget = ActiveMods },
            Ruleset = { BindTarget = Ruleset },
        };

        protected override void LoadComplete()
        {
            rebuild();
            base.LoadComplete();

            SelectedMods.BindValueChanged(change =>
            {
                if (change.NewValue.Count != 0)
                    return;

                foreach (var group in groups)
                    selection.SetSelected(group.Group, false);

                foreach (var slot in slots)
                    slot.SetActive(false);
            });
        }

        protected override bool MatchMod(Mod left, Mod right) => left.GetType() == right.GetType() && left.Acronym.Equals(right.Acronym, StringComparison.OrdinalIgnoreCase);
        protected override Mod CreateLocalMod(Mod mod) => mod;
        protected override bool CanConfigureMod(Mod mod) => mod is SlotMod || mod is GroupMod group && group.Group.Members.Any(member => member.Mod.GetSettingsSourceProperties().Any());

        protected override IReadOnlyList<Mod> ComputeNewModsFromSelection(IReadOnlyList<Mod> oldSelection, IReadOnlyList<Mod> newSelection)
        {
            var result = new List<Mod>();
            foreach (var slot in slots)
            {
                slot.SetActive(newSelection.Any(mod => ReferenceEquals(mod, slot)));
                if (slot.IsActive)
                    result.Add(slot);
            }

            foreach (var group in groups)
            {
                bool active = newSelection.Any(mod => ReferenceEquals(mod, group)) && group.Group.UnavailableReason == null;
                selection.SetSelected(group.Group, active);
                if (active)
                    result.Add(group);
            }

            return result;
        }

        private void rebuild()
        {
            FlushPendingModSelections();
            groups = selection.RefreshCatalog().Select(group => new GroupMod(group)).ToArray();
            var available = slots.Cast<Mod>().Concat(groups);
            SetLocalModCatalog(available.GroupBy(mod => mod.Type)
                                        .ToDictionary(group => group.Key, group => (IReadOnlyList<Mod>)group.ToArray()));
            SelectedMods.Value = slots.Where(slot => slot.IsActive).Cast<Mod>()
                                      .Concat(groups.Where(group => group.Group.UnavailableReason == null && group.Group.Members.All(selection.IsSelected)))
                                      .ToArray();
        }

        private partial class BlenderFooterContent : ModSelectFooterContent
        {
            // The stock preview requires concrete gameplay mods from one ruleset.
            protected override bool ShowModEffects => false;

            public BlenderFooterContent(BlenderModOverlay overlay)
                : base(overlay)
            {
            }
        }

        private sealed class SlotMod : Mod, IModSettingsControls
        {
            private readonly int index;
            private readonly BlenderSelection selection;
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
            {
                this.index = index;
                this.selection = selection;
                this.available = available;
                Ruleset = selection.Slots[index].GetBoundCopy();
            }

            public void SetActive(bool active)
            {
                if (!active)
                    Ruleset.Value = null;
                else if (!IsActive)
                    Ruleset.Value = available.FirstOrDefault(ruleset => selection.Slots.All(slot => slot.Value != ruleset));
            }

            public IEnumerable<Drawable> CreateControls()
            {
                var setting = new SettingsDropdown<RulesetInfo>
                {
                    LabelText = Name,
                    Items = available.Where(ruleset => selection.Slots.Where((_, slotIndex) => slotIndex != index).All(slot => slot.Value != ruleset)),
                };
                var choice = setting.Current;
                choice.Value = Ruleset.Value!;
                choice.BindValueChanged(change => Ruleset.Value = change.NewValue);
                yield return setting;
            }

            public override void ResetSettingsToDefaults()
            {
            }
        }

        private sealed class GroupMod : Mod, IModSettingsControls
        {
            public readonly BlenderModCatalog.Group Group;
            private Mod first => Group.Members[0].Mod;

            public GroupMod(BlenderModCatalog.Group group)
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

            public override void ResetSettingsToDefaults()
            {
            }
        }
    }
}
