// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Input.Bindings;
using Realms;

namespace osu.Game.Overlays.Settings.Sections.Input
{
    public partial class GlobalKeyBindingsSubsection : KeyBindingsSubsection
    {
        protected override LocalisableString Header { get; }

        private readonly GlobalActionCategory category;

        [Resolved(canBeNull: true)]
        private SpecialConfigManager? specialConfig { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; } = null!;

        private Bindable<bool>? scriptingEnabled;

        public GlobalKeyBindingsSubsection(LocalisableString header, GlobalActionCategory category)
        {
            Header = header;
            this.category = category;
            Defaults = GlobalActionContainer.GetDefaultBindingsFor(category);
        }

        protected override void LoadComplete()
        {
            if (specialConfig != null)
            {
                scriptingEnabled = specialConfig.GetBindable<bool>(SpecialConfigManager.ScriptingEnabledSetting);
                scriptingEnabled.ValueChanged += onScriptingEnabledChanged;
            }

            base.LoadComplete();
        }

        private void onScriptingEnabledChanged(ValueChangedEvent<bool> _) => RefreshBindings();

        protected override bool IsActionAvailable(int action)
        {
            if (action == (int)GlobalAction.ToggleScriptingConsole)
                return game?.IntegrityModeActive != true && scriptingEnabled?.Value != false;

            return true;
        }

        protected override IEnumerable<RealmKeyBinding> GetKeyBindings(Realm realm)
        {
            var bindings = realm.All<RealmKeyBinding>()
                                .Where(b => b.RulesetName == null && b.Variant == null)
                                .AsEnumerable().Detach();

            var actionsInSection = GlobalActionContainer.GetGlobalActionsFor(category)
                                                        .Where(action => IsActionAvailable((int)action))
                                                        .Cast<int>()
                                                        .ToHashSet();
            return bindings.Where(kb => actionsInSection.Contains(kb.ActionInt));
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && scriptingEnabled != null)
                scriptingEnabled.ValueChanged -= onScriptingEnabledChanged;

            base.Dispose(isDisposing);
        }
    }
}
