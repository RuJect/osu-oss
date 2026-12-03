// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Describes how a server expects clients to authenticate and which optional protocol
    /// extensions it supports.
    /// </summary>
    /// <remarks>
    /// Capabilities are intentionally data-driven so that the game can decide whether to load
    /// proprietary signing at startup without hardcoding server IDs.
    /// </remarks>
    public sealed class ServerCapabilities
    {
        /// <summary>
        /// The capabilities used by servers which do not require the proprietary osu! client auth.
        /// </summary>
        public static ServerCapabilities Default { get; } = new ServerCapabilities();

        /// <summary>
        /// The capabilities used by the official osu! Bancho server.
        /// </summary>
        public static ServerCapabilities OfficialAuth { get; } = new ServerCapabilities
        {
            AuthPolicy = ServerAuthPolicy.Official,
        };

        /// <summary>
        /// The authentication policy expected by the server.
        /// </summary>
        public ServerAuthPolicy AuthPolicy { get; init; } = ServerAuthPolicy.None;

        /// <summary>
        /// Whether the server exposes the <c>/api/private</c> route used by g0v0-compatible servers.
        /// </summary>
        public bool SupportsPrivateAPI { get; init; }

        /// <summary>
        /// Whether the server can describe its custom rulesets through the private API.
        /// </summary>
        public bool SupportsCustomRulesetMetadata { get; init; }

        /// <summary>
        /// Whether the server requires the client to start in Integrity Mode, disabling plugins
        /// and the JavaScript runtime for the whole session.
        /// </summary>
        public bool RequiresIntegrityMode { get; init; }

        /// <summary>
        /// Whether the proprietary osu! auth module must be loaded for this server.
        /// </summary>
        public bool RequiresOfficialAuth => AuthPolicy == ServerAuthPolicy.Official;
    }

    /// <summary>
    /// The authentication policy a server expects.
    /// </summary>
    public enum ServerAuthPolicy
    {
        /// <summary>
        /// Standard OAuth only. This covers dev, g0v0 and custom servers.
        /// </summary>
        None,

        /// <summary>
        /// The official osu! Bancho server, which additionally requires proprietary request signing.
        /// </summary>
        Official,
    }
}
