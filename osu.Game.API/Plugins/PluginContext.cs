// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Platform;
using osu.Game.API.Services;
using osu.Game.Graphics.Cursor;
using osu.Game.Screens.Ranking;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Per-plugin services handed to a plugin on load. Game-level capabilities live in the scoped
    /// <see cref="Services"/> bundle; per-plugin capabilities (event gate, scheduler, logger, manifest)
    /// are owned by this context.
    /// </summary>
    public class PluginContext : IDisposable
    {
        /// <summary>The immutable service bundle scoped to this plugin.</summary>
        public ApiServices Services { get; }

        /// <summary>Permission-gated access to the shared event bus.</summary>
        public PluginEventService Events { get; }

        /// <summary>The plugin's own scheduler, advanced by the host on the update thread.</summary>
        public SchedulerService Scheduler { get; }

        public PluginLogger Logger { get; }

        public PluginManifest Manifest { get; }

        /// <summary>Registration of local gameplay mods, gated by the "mods" permission.</summary>
        public PluginModService Mods { get; }

        /// <summary>Storage for this plugin's persistent data, or <c>null</c> without the "data" permission.</summary>
        public StorageService? Data => Services.Data;

        /// <summary>Read-only access to this plugin's resources directory.</summary>
        public ResourceStore? Resources => Services.Resources;

        /// <summary>
        /// Registration of custom cursor trail effects, scoped to this plugin's lifetime, or <c>null</c>
        /// without the "cursorTrails" permission.
        /// </summary>
        public CursorTrailService? CursorTrails => Services.CursorTrails;

        /// <summary>Toolbar widget registration, or <c>null</c> without the "toolbar" permission.</summary>
        public ToolbarWidgetService? Toolbar { get; }

        /// <summary>Root input observation, with detached subscriptions without the "input" permission.</summary>
        public RootInputService Input { get; }

        /// <summary>Game-wide HUD registration, with detached registrations without the "hud" permission.</summary>
        public PluginHudService Hud { get; }

        public PluginSettingsService Settings { get; } = new PluginSettingsService();

        /// <summary>Results action registration, with detached registrations without the "resultsActions" permission.</summary>
        public ResultsActionService ResultsActions { get; }

        /// <summary>This plugin's configuration, or <c>null</c> if it has not created one.</summary>
        public IPluginConfig? Config => config;

        internal PluginManifest.PluginPermissions Permissions { get; }

        private readonly Storage? configStorage;
        private IPluginConfig? config;
        private bool disposed;

        public PluginContext(ApiServices services, PluginEventService events, SchedulerService scheduler,
                             PluginLogger logger, PluginManifest manifest, Storage? configStorage = null)
            : this(services, events, scheduler, logger, manifest, null, configStorage)
        {
        }

        internal PluginContext(ApiServices services, PluginEventService events, SchedulerService scheduler,
                               PluginLogger logger, PluginManifest manifest, ToolbarWidgetService? toolbar, Storage? configStorage = null)
        {
            Services = services;
            Permissions = services.Permissions.Clone();
            Input = new RootInputService(services.InputProvider, logger, Permissions);
            Hud = new PluginHudService(services.RawGame, logger, Permissions);
            Events = events;
            Scheduler = scheduler;
            Logger = logger;
            ResultsActions = new ResultsActionService(services.RawGame?.ResultsActions ?? new ResultsActionRegistry(), manifest.Id, logger, Permissions);
            Manifest = manifest;
            Mods = new PluginModService(manifest, Permissions);

            if (toolbar != null)
                Toolbar = Permissions.CanUseToolbar ? toolbar : null;
            else if (Permissions.CanUseToolbar && services.RawGame?.Toolbar is { } gameToolbar)
                Toolbar = new ToolbarWidgetService(gameToolbar, manifest.Id, Permissions);

            this.configStorage = configStorage;
        }

        /// <summary>
        /// Creates this plugin's configuration for <typeparamref name="TSetting"/>. Only one configuration
        /// contract may be created per plugin.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The plugin lacks the "config" permission, a different setting type was already configured, or no config
        /// storage is available.
        /// </exception>
        public PluginConfigManager<TSetting> CreateConfig<TSetting>(Action<PluginConfigManager<TSetting>>? configureDefaults = null)
            where TSetting : struct, Enum
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!Permissions.CanUseConfig)
                throw new InvalidOperationException("plugin does not have the 'config' permission");

            if (config != null)
            {
                if (config is PluginConfigManager<TSetting> existing)
                    return existing;

                throw new InvalidOperationException("only one config contract per plugin");
            }

            Storage storage = configStorage ?? throw new InvalidOperationException("plugin config storage is not available");
            var manager = new PluginConfigManager<TSetting>(storage, Logger, configureDefaults);
            config = manager;
            return manager;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            dispose(Mods.Scope);
            dispose(Input);
            dispose(Hud);
            dispose(Settings);
            dispose(ResultsActions);
            dispose(config);
            dispose(CursorTrails);
            dispose(Toolbar);
            dispose(Events);
            Scheduler.Clear();
        }

        private void dispose(IDisposable? resource)
        {
            try
            {
                resource?.Dispose();
            }
            catch (Exception e)
            {
                Logger.Error($"failed to dispose {resource?.GetType().Name}: {e.Message}");
            }
        }
    }
}
