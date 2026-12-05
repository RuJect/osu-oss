// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Game.Online.Server;

namespace osu.Game.API.Server
{
    /// <summary>
    /// Maintains the registry of all servers available at runtime.
    /// Servers are registered dynamically (e.g. by plugins or scripts) and are never
    /// persisted to the user's configuration file. Only the selected server's <see cref="IServer.Id"/>
    /// is persisted.
    /// </summary>
    public class ServerRegistry : IServerRegistry
    {
        private static readonly Logger logger = Logger.GetLogger("servers");

        private readonly Dictionary<string, IServer> servers = new Dictionary<string, IServer>(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> reservedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Endpoint hosts used by built-in servers. The server host is reserved regardless of the
        /// id it is registered under, so a plugin cannot disguise a built-in server as a custom one.
        /// </summary>
        private readonly HashSet<string> reservedEndpointHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Fired whenever the set of available servers changes.
        /// </summary>
        public event Action? ServersChanged;

        /// <summary>
        /// A bindable list of all currently registered servers, sorted by display name.
        /// </summary>
        public IBindableList<IServer> AvailableServers => availableServers;

        private readonly BindableList<IServer> availableServers = new BindableList<IServer>();

        public string DefaultServerId { get; private set; } = string.Empty;

        public IReadOnlyCollection<string> ReservedServerIds => reservedIds.ToArray();

        /// <summary>
        /// Creates a registry pre-populated with the built-in servers (<see cref="BanchoServer"/>,
        /// <see cref="DevServer"/> and <see cref="G0v0Server"/>).
        /// </summary>
        /// <param name="profileStore">
        /// When supplied, user-defined profiles from <c>servers/servers.json</c> are registered as well.
        /// Callers are responsible for scoping the store to the <c>osu-oss/servers</c> directory.
        /// </param>
        public static ServerRegistry CreateDefault(IServerProfileStore? profileStore = null)
        {
            var registry = new ServerRegistry();
            registry.registerBuiltIn(new BanchoServer());
            registry.registerBuiltIn(new DevServer());
            registry.registerBuiltIn(new G0v0Server());

            if (profileStore != null)
                registry.loadProfiles(profileStore);

            return registry;
        }

        private void loadProfiles(IServerProfileStore store)
        {
            foreach (ServerProfile profile in store.Load())
            {
                if (string.IsNullOrWhiteSpace(profile.Id))
                    continue;

                try
                {
                    Register(ServerFactory.Create(profile));
                }
                catch (Exception e)
                {
                    logger.Add($"Ignoring server profile \"{profile.Id}\": {e.Message}", LogLevel.Important);
                }
            }
        }

        /// <summary>
        /// Registers a server. If a server with the same <see cref="IServer.Id"/> already exists, it is replaced.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The id or one of the endpoint hosts is reserved by a built-in server.
        /// </exception>
        public void Register(IServer server)
        {
            ArgumentNullException.ThrowIfNull(server);

            if (string.IsNullOrEmpty(server.Id))
                throw new ArgumentException("Server must have a non-empty Id.", nameof(server));

            if (reservedIds.Contains(server.Id))
                throw new InvalidOperationException($"Server id \"{server.Id}\" is reserved by a built-in server.");

            foreach (string host in getEndpointHosts(server.Endpoints))
            {
                if (isReservedEndpointHost(host))
                    throw new InvalidOperationException($"Server \"{server.Id}\" uses endpoint host \"{host}\", which is reserved by a built-in server.");
            }

            setServer(server);
        }

        /// <summary>
        /// Removes a server by its <see cref="IServer.Id"/>. Built-in servers cannot be removed.
        /// </summary>
        public void Unregister(string serverId)
        {
            if (string.IsNullOrEmpty(serverId))
                return;

            if (reservedIds.Contains(serverId))
            {
                logger.Add($"Ignoring request to unregister built-in server \"{serverId}\".", LogLevel.Important);
                return;
            }

            if (servers.Remove(serverId))
            {
                syncBindableList();
                ServersChanged?.Invoke();
            }
        }

        /// <summary>
        /// Returns the server with the given <paramref name="serverId"/>, or <c>null</c> if not found.
        /// </summary>
        public IServer? GetServer(string serverId)
        {
            if (string.IsNullOrEmpty(serverId))
                return null;

            servers.TryGetValue(serverId, out var server);
            return server;
        }

        private void registerBuiltIn(IServer server)
        {
            ArgumentNullException.ThrowIfNull(server);

            if (string.IsNullOrEmpty(server.Id))
                throw new ArgumentException("Server must have a non-empty Id.", nameof(server));

            if (string.IsNullOrEmpty(DefaultServerId))
                DefaultServerId = server.Id;

            reservedIds.Add(server.Id);

            foreach (string host in getEndpointHosts(server.Endpoints))
                reservedEndpointHosts.Add(host);

            setServer(server);
        }

        private void setServer(IServer server)
        {
            servers[server.Id] = server;

            syncBindableList();
            ServersChanged?.Invoke();
        }

        private bool isReservedEndpointHost(string host)
        {
            foreach (string reservedHost in reservedEndpointHosts)
            {
                if (host.Equals(reservedHost, StringComparison.OrdinalIgnoreCase)
                    || host.EndsWith($".{reservedHost}", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static IEnumerable<string> getEndpointHosts(ServerConfiguration endpoints)
        {
            string?[] urls =
            {
                endpoints.WebsiteUrl,
                endpoints.APIUrl,
                endpoints.SpectatorUrl,
                endpoints.MultiplayerUrl,
                endpoints.MetadataUrl,
                endpoints.BeatmapSubmissionServiceUrl,
                endpoints.LivenessProbeUrl,
            };

            foreach (string? url in urls)
            {
                if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
                    yield return uri.IdnHost.TrimEnd('.');
            }

            if (endpoints.TrustedAssetHosts == null)
                yield break;

            foreach (string host in endpoints.TrustedAssetHosts)
            {
                if (!string.IsNullOrWhiteSpace(host))
                    yield return host.TrimEnd('.');
            }
        }

        private void syncBindableList()
        {
            availableServers.Clear();
            foreach (var server in servers.Values.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
                availableServers.Add(server);
        }
    }
}
