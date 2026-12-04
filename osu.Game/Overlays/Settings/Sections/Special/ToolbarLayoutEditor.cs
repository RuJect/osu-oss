// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Toolbar;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    internal partial class ToolbarLayoutEditor : SettingsSubsection
    {
        private readonly Toolbar.Toolbar toolbar;

        protected override LocalisableString Header => "Toolbar layout";

        public ToolbarLayoutEditor(Toolbar.Toolbar toolbar)
        {
            this.toolbar = toolbar;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            toolbar.WidgetLayout.Changed += scheduleRefresh;
            refresh();
        }

        private void scheduleRefresh() => Scheduler.AddOnce(refresh);

        private void refresh()
        {
            var preferences = toolbar.LayoutPreferences;
            if (preferences == null)
                return;

            Clear();
            Add(new SettingsButtonV2 { Text = "Reset toolbar layout", Action = preferences.Reset });

            var layout = toolbar.WidgetLayout;
            var definitions = layout.Definitions.ToDictionary(definition => definition.Id);

            foreach (var group in layout.Items.GroupBy(item => item.Group))
            {
                int index = 0;
                foreach (var item in group)
                {
                    int position = index++;
                    string name = definitions[item.Id].Name;
                    var visible = new Bindable<bool>(item.Visible);
                    var destination = new Bindable<ToolbarGroup>(item.Group);
                    visible.BindValueChanged(change => preferences.SetVisible(item.Id, change.NewValue));
                    destination.BindValueChanged(change => preferences.Move(item.Id, change.NewValue, int.MaxValue));

                    Add(new SettingsItemV2(new FormCheckBox { Caption = name, Current = visible }));
                    Add(new SettingsItemV2(new FormEnumDropdown<ToolbarGroup> { Caption = $"{name} group", Current = destination }));
                    if (position > 0)
                        Add(new SettingsButtonV2 { Text = $"Move {name} up", Action = () => preferences.Move(item.Id, item.Group, position - 1) });
                    if (position + 1 < group.Count())
                        Add(new SettingsButtonV2 { Text = $"Move {name} down", Action = () => preferences.Move(item.Id, item.Group, position + 1) });
                }
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            toolbar.WidgetLayout.Changed -= scheduleRefresh;
            base.Dispose(isDisposing);
        }
    }
}
