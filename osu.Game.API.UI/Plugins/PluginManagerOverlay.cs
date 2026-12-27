// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.API.Plugins;
using osu.Game.API.UI.Plugins.Components;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.IO;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osuTK;

namespace osu.Game.API.UI.Plugins
{
    /// <summary>The plugin manager overlay: a plugin list, details and enable/disable controls.</summary>
    public partial class PluginManagerOverlay : FullscreenOverlay<PluginManagerOverlayHeader>
    {
        private const float list_width = 360;
        private const float column_spacing = 12;

        private readonly IPluginManager manager;
        private readonly HashSet<string> reportedErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private PluginListPanel listPanel = null!;
        private PluginDetailsPanel detailsPanel = null!;
        private OsuSpriteText summary = null!;
        private Container body = null!;
        private Container loading = null!;
        private LoadingSpinner spinner = null!;

        private Storage storage = null!;
        private INotificationOverlay? notifications;
        private OsuColour colours = null!;
        private IBindable<bool>? scriptingEnabled;
        private bool integrityMode;

        private string? selectedId;

        private bool scriptingAvailable => !integrityMode && scriptingEnabled?.Value != false;

        public PluginManagerOverlay(IPluginManager manager)
            : base(OverlayColourScheme.Plum)
        {
            this.manager = manager;
        }

        protected override PluginManagerOverlayHeader CreateHeader() => new PluginManagerOverlayHeader();

        [BackgroundDependencyLoader]
        private void load(Storage storage, INotificationOverlay? notifications, OsuColour colours, OsuGame? game, SpecialConfigManager? specialConfig)
        {
            this.storage = storage;
            this.notifications = notifications;
            this.colours = colours;
            integrityMode = game?.IntegrityModeActive == true;
            scriptingEnabled = specialConfig?.GetBindable<bool>(SpecialConfigManager.ScriptingEnabledSetting);

            if (scriptingEnabled != null)
                scriptingEnabled.ValueChanged += onScriptingEnabledChanged;

            var openFolderButton = new PluginActionButton(FontAwesome.Solid.FolderOpen, "Open plugins folder")
            {
                Width = 174,
                Alpha = RuntimeInfo.IsDesktop ? 1 : 0,
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                DarkerColour = ColourProvider.Colour3,
                LighterColour = ColourProvider.Colour2,
                Action = () => SpecialStorage.GetRoot(storage).PresentFileExternally(SpecialStorage.PLUGINS_FOLDER),
            };

            var topBar = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 44,
                Children = new Drawable[]
                {
                    summary = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = ColourProvider.Content2,
                        Shadow = false,
                    },
                    openFolderButton,
                },
            };

            var columns = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 56 },
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = list_width,
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Child = listPanel = new PluginListPanel(),
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = list_width + column_spacing },
                        Child = detailsPanel = new PluginDetailsPanel(openFolder, openLog, reload, manager.CreateSettings),
                    },
                },
            };

            loading = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 12),
                        Children = new Drawable[]
                        {
                            spinner = new LoadingSpinner(),
                            new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = "Scanning plugins…",
                                Font = OsuFont.GetFont(size: 13),
                                Colour = ColourProvider.Foreground1,
                                Shadow = false,
                            },
                        },
                    },
                },
            };

            body = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    topBar,
                    columns,
                    loading,
                },
            };

            Header.Depth = float.MinValue;
            Content.Children = new Drawable[] { Header, body };

            listPanel.PluginSelected += onSelected;
            listPanel.PluginToggled += onToggled;
            manager.PluginsChanged += refresh;

            spinner.Show();
            refresh();
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            body.Padding = new MarginPadding
            {
                Top = Header.DrawHeight,
                Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING,
                Bottom = 20,
            };
        }

        public override void Show()
        {
            base.Show();
            refresh();
        }

        private void refresh()
        {
            Schedule(() =>
            {
                bool complete = manager.IsDiscoveryComplete;

                if (complete)
                {
                    body.Show();
                    loading.Hide();
                }
                else
                {
                    body.Hide();
                    loading.Show();
                }

                if (!complete)
                    return;

                bool showScripting = scriptingAvailable;

                PluginInfo[] plugins = manager.Plugins
                                              .Where(p => showScripting || !p.IsSystem)
                                              .OrderByDescending(p => p.IsSystem)
                                              .ThenByDescending(p => p.IsBuiltIn)
                                              .ThenBy(p => string.IsNullOrWhiteSpace(p.Manifest.Name) ? p.Manifest.Id : p.Manifest.Name, StringComparer.OrdinalIgnoreCase)
                                              .ToArray();

                summary.Text = $"{plugins.Length} plugin{(plugins.Length == 1 ? string.Empty : "s")} · {plugins.Count(p => p.Status == PluginRuntimeStatus.Loaded)} loaded";

                // Don't auto-open a plugin's details; in particular the built-in system plugin should
                // never be presented as if the user selected it.
                if (selectedId != null && plugins.All(p => p.Manifest.Id != selectedId))
                    selectedId = null;

                listPanel.SetPlugins(plugins, selectedId);
                detailsPanel.ShowScriptingDetails = showScripting;
                detailsPanel.SetPlugin(plugins.FirstOrDefault(p => p.Manifest.Id == selectedId));

                reportErrors(plugins);
            });
        }

        private void onScriptingEnabledChanged(ValueChangedEvent<bool> _) => refresh();

        private void reportErrors(IEnumerable<PluginInfo> plugins)
        {
            foreach (PluginInfo plugin in plugins)
            {
                string id = plugin.Manifest.Id;

                if (plugin.Status != PluginRuntimeStatus.Error)
                {
                    reportedErrors.Remove(id);
                    continue;
                }

                if (!reportedErrors.Add(id))
                    continue;

                notify($"{displayName(plugin)} failed to load. Open the plugin log for details.", FontAwesome.Solid.ExclamationTriangle, colours.Red1);
            }
        }

        private void onSelected(PluginInfo info)
        {
            selectedId = info.Manifest.Id;
            detailsPanel.SetPlugin(info);
        }

        private void onToggled(PluginInfo info, bool enabled)
        {
            if (info.IsSystem)
                return;

            handleResult(info, manager.SetEnabled(info.Manifest.Id, enabled));
        }

        private void reload(PluginInfo info)
        {
            if (info.IsSystem)
                return;

            handleResult(info, manager.Reload(info.Manifest.Id));
        }

        private void handleResult(PluginInfo info, PluginToggleResult result)
        {
            switch (result)
            {
                case PluginToggleResult.RestartRequired:
                    notify($"{displayName(info)}: restart osu! to apply this change.", FontAwesome.Solid.Sync, colours.Orange1);
                    break;

                case PluginToggleResult.NotFound:
                    notify($"{displayName(info)} is no longer available.", FontAwesome.Solid.ExclamationTriangle, colours.Red1);
                    break;
            }
        }

        private void openFolder(PluginInfo info)
        {
            if (info.IsSystem)
                return;

            SpecialStorage.GetPlugins(storage).PresentFileExternally(info.Manifest.Id);
        }

        private void openLog(PluginInfo info)
        {
            if (info.IsSystem)
                return;

            Storage logs = SpecialStorage.GetPluginLogs(storage, info.Manifest.Id);

            if (!logs.Exists("plugin.log"))
            {
                notify($"No log file exists for {displayName(info)} yet.", FontAwesome.Solid.FileAlt, colours.Blue1);
                return;
            }

            logs.PresentFileExternally("plugin.log");
        }

        private void notify(string text, IconUsage icon, Colour4 colour)
        {
            notifications?.Post(new SimpleNotification
            {
                Text = text,
                Icon = icon,
                IconColour = colour,
                IsImportant = false,
                Transient = true,
            });
        }

        private static string displayName(PluginInfo info)
            => string.IsNullOrWhiteSpace(info.Manifest.Name) ? info.Manifest.Id : info.Manifest.Name!;

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                manager.PluginsChanged -= refresh;
                if (scriptingEnabled != null)
                    scriptingEnabled.ValueChanged -= onScriptingEnabledChanged;
                listPanel.PluginSelected -= onSelected;
                listPanel.PluginToggled -= onToggled;
            }

            base.Dispose(isDisposing);
        }
    }
}
