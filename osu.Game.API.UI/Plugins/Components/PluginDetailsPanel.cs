// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.API.UI.Plugins.Components
{
    /// <summary>Details and actions for the plugin selected in <see cref="PluginListPanel"/>.</summary>
    public partial class PluginDetailsPanel : CompositeDrawable
    {
        private readonly Action<PluginInfo> openFolder;
        private readonly Action<PluginInfo> openLog;
        private readonly Action<PluginInfo> reload;
        private readonly Func<string, Drawable?> createSettings;

        internal bool ShowScriptingDetails { get; set; } = true;

        private readonly Box background;
        private readonly OsuScrollContainer scroll;
        private readonly FillFlowContainer flow;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public PluginDetailsPanel(Action<PluginInfo> openFolder, Action<PluginInfo> openLog, Action<PluginInfo> reload, Func<string, Drawable?> createSettings)
        {
            this.openFolder = openFolder;
            this.openLog = openLog;
            this.reload = reload;
            this.createSettings = createSettings;

            RelativeSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 10;

            InternalChildren = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                },
                scroll = new OsuScrollContainer(Direction.Vertical)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = flow = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 12),
                        Padding = new MarginPadding(24),
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            background.Colour = colourProvider.Background4;
        }

        public void SetPlugin(PluginInfo? info)
        {
            Schedule(() =>
            {
                flow.Clear();

                if (info == null)
                {
                    flow.Add(new OsuSpriteText
                    {
                        Text = "Select a plugin to see its details.",
                        Font = OsuFont.GetFont(size: 14),
                        Colour = colourProvider.Foreground1,
                    });

                    return;
                }

                string displayName = string.IsNullOrWhiteSpace(info.Manifest.Name) ? info.Manifest.Id : info.Manifest.Name!;

                flow.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(26),
                            Icon = info.Manifest.Icon ?? (info.IsSystem ? FontAwesome.Solid.Cog : FontAwesome.Solid.PuzzlePiece),
                            Colour = colourProvider.Highlight1,
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = displayName,
                                    Font = OsuFont.GetFont(size: 22, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                    Shadow = false,
                                },
                                new OsuSpriteText
                                {
                                    Text = $"{info.Manifest.Id} · v{info.Manifest.Version}",
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colourProvider.Foreground1,
                                    Shadow = false,
                                },
                            },
                        },
                    },
                });

                if (!string.IsNullOrWhiteSpace(info.Manifest.Description))
                {
                    flow.Add(new OsuTextFlowContainer(t =>
                    {
                        t.Font = OsuFont.GetFont(size: 13);
                        t.Colour = colourProvider.Foreground1;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Text = info.Manifest.Description!,
                    });
                }

                if (!string.IsNullOrWhiteSpace(info.Manifest.Author))
                {
                    flow.Add(new OsuSpriteText
                    {
                        Text = $"by {info.Manifest.Author}",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                        Shadow = false,
                    });
                }

                if (!string.IsNullOrWhiteSpace(info.Manifest.Homepage))
                {
                    flow.Add(new OsuSpriteText
                    {
                        Text = info.Manifest.Homepage!,
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Highlight1,
                        Shadow = false,
                    });
                }

                flow.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                new PluginStatusPill(info.Status),
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = statusMessage(info),
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colourProvider.Foreground1,
                                    Shadow = false,
                                },
                            },
                        },
                    },
                });

                flow.Add(createPermissions(info));
                flow.Add(createActions(info));

                if (info.Status == PluginRuntimeStatus.Loaded && createSettings(info.Manifest.Id) is Drawable settings)
                    flow.Add(settings);

                if (info.IsSystem)
                {
                    if (ShowScriptingDetails)
                    {
                        flow.Add(new OsuSpriteText
                        {
                            Text = "Built-in plugin managed by the scripting settings.",
                            Font = OsuFont.GetFont(size: 11),
                            Colour = colourProvider.Foreground1,
                            Shadow = false,
                        });
                    }
                }
                else if (!info.Manifest.CanUnloadAtRuntime || !info.Manifest.CanLoadAtRuntime)
                {
                    flow.Add(new OsuSpriteText
                    {
                        Text = "This plugin requires a restart to apply some changes.",
                        Font = OsuFont.GetFont(size: 11),
                        Colour = colourProvider.Foreground1,
                        Shadow = false,
                    });
                }
            });
        }

        private Drawable createPermissions(PluginInfo info)
        {
            var chips = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
            };

            chips.Add(new OsuSpriteText
            {
                Text = "Permissions",
                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                Colour = colourProvider.Content1,
                Shadow = false,
            });

            var permissions = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
            };

            var manifestPermissions = info.Manifest.Permissions;

            if (manifestPermissions.Trusted)
                permissions.Add(new PermissionChip("Trusted", colours.Orange1));
            if (manifestPermissions.CanUseBus)
                permissions.Add(new PermissionChip("Events", colours.Blue1));
            if (manifestPermissions.CanUseData)
                permissions.Add(new PermissionChip("Data", colours.Green1));
            if (manifestPermissions.CanUseJs && ShowScriptingDetails)
                permissions.Add(new PermissionChip("JavaScript", colours.Purple1));
            if (manifestPermissions.CanUseHarmony)
                permissions.Add(new PermissionChip("Harmony", colours.Pink1));
            if (manifestPermissions.CanUseMods)
                permissions.Add(new PermissionChip("Mods", colours.Yellow));
            if (manifestPermissions.CanUseToolbar)
                permissions.Add(new PermissionChip("Toolbar", colours.Sky));
            if (manifestPermissions.CanUseHud)
                permissions.Add(new PermissionChip("HUD", colours.Lime1));
            if (manifestPermissions.CanUseResultsActions)
                permissions.Add(new PermissionChip("Results Actions", colours.SeaFoam));
            if (manifestPermissions.CanUseInput)
                permissions.Add(new PermissionChip("Input", colours.Red1));
            if (manifestPermissions.CanUseCursorTrails)
                permissions.Add(new PermissionChip("Cursor Trails", colours.Violet));
            if (manifestPermissions.CanUseMusic)
                permissions.Add(new PermissionChip("Music", colours.Pink0));
            if (manifestPermissions.CanUseConfig)
                permissions.Add(new PermissionChip("Config", colours.Green0));
            if (manifestPermissions.CanUseNotifications)
                permissions.Add(new PermissionChip("Notifications", colours.Orange0));
            if (manifestPermissions.CanUseServers)
                permissions.Add(new PermissionChip("Servers", colours.Blue0));
            if (manifestPermissions.CanUseServices)
                permissions.Add(new PermissionChip("Services", colours.Purple0));

            if (permissions.Count == 0)
                permissions.Add(new PermissionChip("None", colours.Gray9));

            chips.Add(permissions);
            return chips;
        }

        private Drawable createActions(PluginInfo info)
        {
            var actions = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
            };

            if (RuntimeInfo.IsDesktop)
            {
                actions.Add(new PluginActionButton(FontAwesome.Solid.FolderOpen, "Open folder")
                {
                    Width = 132,
                    Enabled = { Value = !info.IsSystem },
                    Action = () => openFolder(info),
                });

                actions.Add(new PluginActionButton(FontAwesome.Solid.FileAlt, "Open log")
                {
                    Width = 112,
                    Enabled = { Value = !info.IsSystem },
                    Action = () => openLog(info),
                });
            }

            bool canReload = !info.IsSystem && info.IsEnabled && info.Manifest.CanLoadAtRuntime && info.Manifest.CanUnloadAtRuntime;

            actions.Add(new PluginActionButton(FontAwesome.Solid.Sync, "Reload")
            {
                Width = 104,
                Enabled = { Value = canReload },
                TooltipText = canReload ? "Reload this plugin" : "Restart required",
                Action = () => reload(info),
            });

            return actions;
        }

        private static string statusMessage(PluginInfo info) => info.Status switch
        {
            PluginRuntimeStatus.Loaded => "Running.",
            PluginRuntimeStatus.Disabled => "Disabled.",
            PluginRuntimeStatus.Unloading => "Waiting for active gameplay or difficulty calculation to finish.",
            PluginRuntimeStatus.Pending => "Loading…",
            PluginRuntimeStatus.RestartRequired => "Restart osu! to apply this change.",
            _ => "Failed to load. Open the plugin log for details.",
        };

        private partial class PermissionChip : CompositeDrawable
        {
            public PermissionChip(string text, Colour4 colour)
            {
                AutoSizeAxes = Axes.Both;
                Masking = true;
                CornerRadius = 4;

                InternalChildren = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colour.Opacity(0.18f),
                    },
                    new OsuSpriteText
                    {
                        Text = text,
                        Font = OsuFont.GetFont(size: 11),
                        Colour = colour,
                        Shadow = false,
                        Margin = new MarginPadding { Horizontal = 7, Vertical = 3 },
                    },
                };
            }
        }
    }
}
