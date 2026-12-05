// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.Server;

namespace osu.Game.API.Server
{
    /// <summary>
    /// The official g0v0 server.
    /// </summary>
    /// <remarks>
    /// g0v0 uses standard OAuth and adds private endpoints for custom ruleset metadata.
    /// The official instance verifies the client assembly hash; see <c>docs/servers.md</c>.
    /// </remarks>
    public class G0v0Server : IServer
    {
        public string Id => "g0v0";

        public string Name => "g0v0 (Official)";

        public ServerConfiguration Endpoints { get; } = new ServerConfiguration(new G0v0EndpointConfiguration())
        {
            Id = "g0v0",
            Name = "g0v0 (Official)",
            Description = "The official g0v0 server.",
            // g0v0 serves seasonal backgrounds and other assets from lazer-data.g0v0.top.
            TrustedAssetHosts = new[] { "g0v0.top" },
            Capabilities = new ServerCapabilities
            {
                AuthPolicy = ServerAuthPolicy.None,
                SupportsPrivateAPI = true,
                SupportsCustomRulesetMetadata = true,
                RequiresIntegrityMode = true,
            },
        };

        public ServerCapabilities Capabilities => Endpoints.Capabilities;

        public IServerRulesetProvider RulesetProvider { get; } = new G0v0RulesetProvider();

        public bool HandleRequest(APIRequest request, IAPIProvider api) => false;

        public override string ToString() => Name;
    }
}
