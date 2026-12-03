// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Holds the configuration and metadata for a specific online server.
    /// Extends <see cref="EndpointConfiguration"/> so it can be passed directly to existing
    /// clients (e.g. <see cref="osu.Game.Online.API.APIAccess"/>, <see cref="Online.Spectator.OnlineSpectatorClient"/>)
    /// without requiring changes to their constructors.
    /// </summary>
    public class ServerConfiguration : EndpointConfiguration
    {
        /// <summary>
        /// Creates a new <see cref="ServerConfiguration"/> by copying all endpoint properties
        /// from the supplied <paramref name="endpoints"/>.
        /// </summary>
        public ServerConfiguration(EndpointConfiguration endpoints)
        {
            APIClientSecret = endpoints.APIClientSecret;
            APIClientID = endpoints.APIClientID;
            WebsiteUrl = endpoints.WebsiteUrl;
            APIUrl = endpoints.APIUrl;
            APIRequestRoute = endpoints.APIRequestRoute;
            BeatmapSubmissionServiceUrl = endpoints.BeatmapSubmissionServiceUrl;
            SpectatorUrl = endpoints.SpectatorUrl;
            MultiplayerUrl = endpoints.MultiplayerUrl;
            MetadataUrl = endpoints.MetadataUrl;
            LivenessProbeUrl = endpoints.LivenessProbeUrl;
        }

        /// <summary>
        /// Creates a new <see cref="ServerConfiguration"/> with default values.
        /// </summary>
        public ServerConfiguration()
        {
        }

        /// <summary>
        /// The unique identifier of the server (e.g. <c>"bancho"</c>, <c>"dev"</c>).
        /// </summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        /// The display name of the server.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// A short description of the server, shown in the settings UI.
        /// </summary>
        public string Description { get; init; } = string.Empty;

        /// <summary>
        /// The capabilities of the server.
        /// </summary>
        public ServerCapabilities Capabilities { get; init; } = ServerCapabilities.Default;

        /// <summary>
        /// Additional host names (and their subdomains) which may serve online assets for this
        /// server, beyond the standard <c>ppy.sh</c> domain. For example, g0v0 serves backgrounds
        /// from <c>lazer-data.g0v0.top</c>, so <c>g0v0.top</c> is trusted.
        /// </summary>
        public IReadOnlyList<string> TrustedAssetHosts { get; init; } = System.Array.Empty<string>();

        /// <summary>
        /// The client version hash reported to this server. When empty, the hash of the running
        /// game assembly is used.
        /// </summary>
        /// <remarks>
        /// g0v0-compatible servers verify this value when accepting score submissions. The
        /// official instance only accepts the hashes of official builds, so its profile reports
        /// the hash of the corresponding official client instead of the local assembly hash.
        /// The same value is sent in the <c>X-Osu-Version-Hash</c> hub header.
        /// </remarks>
        public string ClientVersionHash { get; init; } = string.Empty;
    }
}