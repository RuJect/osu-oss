// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Localisation;
using osu.Game.Database;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osuTK;
using Realms;

namespace osu.Game.Overlays.Settings.Sections.Input
{
    public abstract partial class KeyBindingsSubsection : SettingsSubsection
    {
        private readonly List<KeyBindingRow> rows = new List<KeyBindingRow>();
        private ResetButton resetButton = null!;

        /// <summary>
        /// After a successful binding, automatically select the next binding row to make quickly
        /// binding a large set of keys easier on the user.
        /// </summary>
        protected virtual bool AutoAdvanceTarget => false;

        protected IEnumerable<KeyBinding> Defaults { get; init; } = Array.Empty<KeyBinding>();

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        protected KeyBindingsSubsection()
        {
            FlowContent.Spacing = new Vector2(0, 3);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            RefreshBindings();
        }

        /// <summary>
        /// Whether the binding row for <paramref name="action"/> should be displayed.
        /// </summary>
        protected virtual bool IsActionAvailable(int action) => true;

        protected void RefreshBindings()
        {
            var bindings = getAllBindings();

            FlowContent.Clear();
            rows.Clear();

            foreach (var defaultGroup in Defaults.GroupBy(d => d.Action))
            {
                int intKey = (int)defaultGroup.Key;

                if (!IsActionAvailable(intKey))
                    continue;

                var row = CreateKeyBindingRow(defaultGroup.Key, defaultGroup)
                    .With(row =>
                    {
                        row.BindingUpdated = onBindingUpdated;
                        row.GetAllSectionBindings = getAllBindings;
                    });

                row.KeyBindings.AddRange(bindings.Where(b => b.ActionInt.Equals(intKey)));

                rows.Add(row);
                FlowContent.Add(row);

                row.IsDefault.BindValueChanged(_ => updateDefaultButtonState());
            }

            FlowContent.Add(resetButton = new ResetButton
            {
                Action = () =>
                {
                    realm.Write(r =>
                    {
                        // can't use `RestoreDefaults()` for each key binding row here as it might trigger binding conflicts along the way.
                        foreach (var row in rows)
                        {
                            foreach (var (currentBinding, defaultBinding) in row.KeyBindings.Zip(row.Defaults))
                                r.Find<RealmKeyBinding>(currentBinding.ID)!.KeyCombinationString = defaultBinding.ToString();
                        }
                    });
                    reloadAllBindings();
                }
            });

            updateDefaultButtonState();
        }

        private void updateDefaultButtonState()
        {
            if (resetButton == null)
                return;

            resetButton.Enabled.Value = !rows.All(r => r.IsDefault.Value);
        }

        protected abstract IEnumerable<RealmKeyBinding> GetKeyBindings(Realm realm);

        private List<RealmKeyBinding> getAllBindings() => realm.Run(r =>
        {
            r.Refresh();
            return GetKeyBindings(r).Detach();
        });

        protected virtual KeyBindingRow CreateKeyBindingRow(object action, IEnumerable<KeyBinding> defaults)
            => new KeyBindingRow(action)
            {
                AllowMainMouseButtons = false,
                Defaults = defaults.Select(d => d.KeyCombination),
            };

        private void reloadAllBindings()
        {
            var bindings = getAllBindings();

            foreach (var row in rows)
            {
                row.KeyBindings.Clear();
                row.KeyBindings.AddRange(bindings.Where(b => b.ActionInt.Equals((int)row.Action)));
            }
        }

        private void onBindingUpdated(KeyBindingRow sender, KeyBindingRow.KeyBindingUpdatedEventArgs args)
        {
            if (args.BindingConflictResolved)
                reloadAllBindings();

            if (AutoAdvanceTarget && args.CanAdvanceToNextBinding)
            {
                int index = rows.IndexOf(sender);
                KeyBindingRow? next = index >= 0 && index + 1 < rows.Count ? rows[index + 1] : null;

                if (next != null)
                    GetContainingFocusManager()?.ChangeFocus(next);
            }
        }
    }

    public partial class ResetButton : DangerousSettingsButtonV2
    {
        [BackgroundDependencyLoader]
        private void load()
        {
            Text = InputSettingsStrings.ResetSectionButton;
            RelativeSizeAxes = Axes.X;
            Anchor = Anchor.TopCentre;
            Origin = Anchor.TopCentre;
            Margin = new MarginPadding { Top = 5 };
            Height = 40;

            Content.CornerRadius = 5;
        }

        // Empty FilterTerms so that the ResetButton is visible only when the whole subsection is visible.
        public override IEnumerable<LocalisableString> FilterTerms => Enumerable.Empty<LocalisableString>();
    }
}
