// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Rulesets.Mods;
using Realms;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class RulesetModPresetDropdown : FormDropdown<string>
    {
        private readonly string ruleset;
        private readonly Dictionary<string, string> names = new Dictionary<string, string>();
        private IDisposable? subscription;
        private Bindable<string> defaults = null!;
        private bool updating;

        public RulesetModPresetDropdown(string ruleset)
        {
            this.ruleset = ruleset;
            Current.Default = string.Empty;
        }

        [Resolved]
        private SpecialConfigManager config { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load(RealmAccess realm)
        {
            defaults = config.GetBindable<string>(SpecialSetting.DefaultModPresets);
            defaults.BindValueChanged(_ => updateSelection());
            subscription = realm.RegisterForNotifications(r => r.All<ModPreset>()
                .Filter($"{nameof(ModPreset.Ruleset)}.{nameof(Rulesets.RulesetInfo.ShortName)} == $0 && {nameof(ModPreset.DeletePending)} == false", ruleset)
                .OrderBy(p => p.Name), (presets, _) =>
            {
                updating = true;
                names.Clear();
                names.Add(string.Empty, "None");
                foreach (var preset in presets)
                    names.Add(preset.ID.ToString(), preset.Name);
                Items = names.Keys.ToArray();
                updating = false;
                updateSelection();
            });
            Current.BindValueChanged(value =>
            {
                if (!updating)
                    config.SetRulesetDefault(SpecialSetting.DefaultModPresets, ruleset, value.NewValue ?? string.Empty);
            });
        }

        private void updateSelection()
        {
            updating = true;
            string value = config.GetRulesetDefault(SpecialSetting.DefaultModPresets, ruleset);
            Current.Value = names.ContainsKey(value) ? value : string.Empty;
            updating = false;
        }

        protected override LocalisableString GenerateItemText(string item) => names.GetValueOrDefault(item, item);

        protected override void Dispose(bool isDisposing)
        {
            subscription?.Dispose();
            base.Dispose(isDisposing);
        }
    }
}
