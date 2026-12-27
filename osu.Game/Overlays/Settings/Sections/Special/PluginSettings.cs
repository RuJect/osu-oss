// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.IO;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class PluginSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Plugins";

        private OsuGame? game;
        private SettingsButtonV2? managerButton;

        [BackgroundDependencyLoader]
        private void load(OsuGame? game, Storage storage)
        {
            this.game = game;

            if (game?.IntegrityModeActive == true)
            {
                Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = SettingsPanel.CONTENT_PADDING,
                    Child = new SettingsNote
                    {
                        RelativeSizeAxes = Axes.X,
                        Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                        Current = { Value = new SettingsNote.Data("Plugins are unavailable in Integrity Mode.", SettingsNote.Type.Informational) },
                    },
                });

                return;
            }

            AddRange(new Drawable[]
            {
                managerButton = new SettingsButtonV2
                {
                    Text = "Open plugin manager",
                    TooltipText = "View installed plugins and enable or disable them.",
                    Action = () => game?.TogglePluginManager?.Invoke(),
                },
                new SettingsButtonV2
                {
                    Text = "Open plugins folder",
                    TooltipText = "Open the folder where plugins are installed.",
                    CanBeShown = { Value = RuntimeInfo.IsDesktop },
                    Action = () => SpecialStorage.GetRoot(storage).PresentFileExternally(SpecialStorage.PLUGINS_FOLDER),
                },
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (game == null || managerButton == null)
                return;

            game.OnLoadComplete += _ => updateManagerAvailability();
            updateManagerAvailability();
        }

        private void updateManagerAvailability()
        {
            if (managerButton != null)
                managerButton.Enabled.Value = game?.TogglePluginManager != null;
        }
    }
}
