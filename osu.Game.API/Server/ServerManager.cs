// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Game.Configuration;
using osu.Game.Online.Server;

namespace osu.Game.API.Server
{
    /// <summary>
    /// Manages the currently active server, bridging the runtime <see cref="IServerRegistry"/>
    /// with the user's persisted <see cref="SpecialSetting.SelectedServerId"/> preference.
    /// </summary>
    public class ServerManager : IServerManager
    {
        private const string DEFAULT_SERVER_ID = "bancho";

        private static readonly Logger logger = Logger.GetLogger("servers");

        private readonly IServerRegistry registry;
        private readonly SpecialConfigManager config;
        private readonly bool integrityModeActive;

        /// <summary>
        /// The currently active server. When this changes, the game's online clients
        /// should disconnect from the previous server and reconnect to the new one.
        /// </summary>
        public IBindable<IServer> ActiveServer => activeServer;

        private readonly Bindable<IServer> activeServer;

        /// <summary>
        /// The ID of the currently active server, persisted in the user's configuration.
        /// </summary>
        public IBindable<string> SelectedServerId => selectedServerId;

        private readonly Bindable<string> selectedServerId;

        /// <summary>
        /// Fired when the active server changes as a result of a user preference change
        /// or a registry mutation.
        /// </summary>
        public event Action<IServer>? ActiveServerChanged;

        /// <param name="registry">The registry of available servers.</param>
        /// <param name="config">The config manager holding the persisted server selection.</param>
        /// <param name="integrityModeActive">
        /// Whether this session was started in Integrity Mode. Servers which require Integrity Mode
        /// can only become active at startup, never through a live switch.
        /// </param>
        public ServerManager(IServerRegistry registry, SpecialConfigManager config, bool integrityModeActive = false)
        {
            this.registry = registry;
            this.config = config;
            this.integrityModeActive = integrityModeActive;

            selectedServerId = config.GetBindable<string>(SpecialSetting.SelectedServerId);
            selectedServerId.ValueChanged += onSelectedServerIdChanged;

            activeServer = new Bindable<IServer>(resolveStartupServer());

            registry.ServersChanged += onServersChanged;
        }

        /// <summary>
        /// Attempts to set the active server by its <see cref="IServer.Id"/>.
        /// Updates the persisted config and triggers a server switch if the server is registered
        /// and may be activated without a restart.
        /// </summary>
        public void SelectServer(string serverId)
        {
            if (string.IsNullOrEmpty(serverId))
                throw new ArgumentNullException(nameof(serverId));

            config.SetValue(SpecialSetting.SelectedServerId, serverId);
        }

        /// <summary>
        /// Refreshes the active server after the registry has been mutated (e.g. a plugin was unloaded).
        /// If the currently selected server is no longer registered, falls back to the default.
        /// </summary>
        public void RefreshActiveServer()
        {
            activateIfAllowed(resolveActiveServer());
        }

        private void onSelectedServerIdChanged(ValueChangedEvent<string> e)
        {
            var resolved = registry.GetServer(e.NewValue) ?? registry.GetServer(DEFAULT_SERVER_ID);
            if (resolved == null)
                throw new InvalidOperationException("No servers are registered in the registry.");

            activateIfAllowed(resolved);
        }

        private void onServersChanged()
        {
            // If the selected server was removed from the registry, fall back to the default.
            if (registry.GetServer(selectedServerId.Value) == null)
                config.SetValue(SpecialSetting.SelectedServerId, DEFAULT_SERVER_ID);
            else
                RefreshActiveServer();
        }

        private IServer resolveActiveServer()
        {
            return registry.GetServer(selectedServerId.Value)
                ?? registry.GetServer(DEFAULT_SERVER_ID)
                ?? throw new InvalidOperationException("The default 'bancho' server is not registered.");
        }

        private IServer resolveStartupServer()
        {
            var resolved = resolveActiveServer();

            if (!resolved.Capabilities.RequiresIntegrityMode || integrityModeActive)
                return resolved;

            // This should normally be prevented by ServerBootstrap, which decides Integrity Mode
            // before the game is constructed. Fail closed if the two ever disagree.
            logger.Add($"Selected server \"{resolved.Id}\" requires Integrity Mode, but this session was not started with it. Keeping the default server active until the next restart.", LogLevel.Important);

            return registry.GetServer(DEFAULT_SERVER_ID) ?? resolved;
        }

        private void activateIfAllowed(IServer server)
        {
            // Servers which require Integrity Mode can only be selected at startup, because the
            // plugin/scripting runtimes and proprietary auth module cannot be unloaded at runtime.
            if (server.Capabilities.RequiresIntegrityMode)
            {
                if (!ReferenceEquals(activeServer.Value, server))
                    logger.Add($"Refusing to switch to server \"{server.Id}\" at runtime because it requires Integrity Mode. Restart the game in Integrity Mode to use it.", LogLevel.Important);

                return;
            }

            if (!ReferenceEquals(activeServer.Value, server))
            {
                activeServer.Value = server;
                ActiveServerChanged?.Invoke(server);
            }
        }
    }
}
