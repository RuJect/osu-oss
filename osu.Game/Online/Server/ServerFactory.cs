// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.Online.API;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Creates <see cref="IServer"/> instances from user-supplied <see cref="ServerProfile"/> definitions.
    /// </summary>
    public static class ServerFactory
    {
        /// <summary>
        /// Creates a server from a profile. Throws <see cref="ArgumentException"/> if the profile is invalid.
        /// </summary>
        public static IServer Create(ServerProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);

            if (string.IsNullOrWhiteSpace(profile.Id))
                throw new ArgumentException("Server profile is missing an id.", nameof(profile));

            string baseUrl = (profile.APIUrl ?? profile.WebsiteUrl ?? string.Empty).TrimEnd('/');

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? baseUri) || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException($"Server profile \"{profile.Id}\" has an invalid apiUrl/websiteUrl.", nameof(profile));

            string websiteUrl = (profile.WebsiteUrl ?? baseUrl).TrimEnd('/');

            var endpoints = new ServerConfiguration
            {
                Id = profile.Id,
                Name = string.IsNullOrWhiteSpace(profile.Name) ? profile.Id : profile.Name,
                Description = profile.Description ?? string.Empty,
                WebsiteUrl = websiteUrl,
                APIUrl = baseUrl,
                APIRequestRoute = string.IsNullOrWhiteSpace(profile.APIRequestRoute) ? "v2" : profile.APIRequestRoute,
                APIClientID = string.IsNullOrWhiteSpace(profile.ClientId) ? G0v0EndpointConfiguration.DEFAULT_CLIENT_ID : profile.ClientId,
                APIClientSecret = string.IsNullOrWhiteSpace(profile.ClientSecret) ? G0v0EndpointConfiguration.DEFAULT_CLIENT_SECRET : profile.ClientSecret,
                SpectatorUrl = profile.SpectatorUrl ?? $@"{baseUrl}/signalr/spectator",
                MultiplayerUrl = profile.MultiplayerUrl ?? $@"{baseUrl}/signalr/multiplayer",
                MetadataUrl = profile.MetadataUrl ?? $@"{baseUrl}/signalr/metadata",
                BeatmapSubmissionServiceUrl = profile.BeatmapSubmissionServiceUrl ?? $@"{baseUrl}/beatmap-submission",
                LivenessProbeUrl = profile.LivenessProbeUrl,
                TrustedAssetHosts = profile.TrustedHosts ?? Array.Empty<string>(),
                ClientVersionHash = profile.ClientVersionHash ?? string.Empty,
                Capabilities = new ServerCapabilities
                {
                    AuthPolicy = profile.RequiresOfficialAuth ? ServerAuthPolicy.Official : ServerAuthPolicy.None,
                    SupportsPrivateAPI = profile.SupportsPrivateApi,
                    SupportsCustomRulesetMetadata = profile.SupportsCustomRulesetMetadata,
                    RequiresIntegrityMode = profile.RequiresIntegrityMode,
                },
            };

            return new ProfileServer(endpoints, profile.SupportsCustomRulesetMetadata ? new G0v0RulesetProvider() : null);
        }

        private sealed class ProfileServer : IServer
        {
            public ProfileServer(ServerConfiguration endpoints, IServerRulesetProvider? rulesetProvider)
            {
                Endpoints = endpoints;
                RulesetProvider = rulesetProvider;
            }

            public string Id => Endpoints.Id;

            public string Name => Endpoints.Name;

            public ServerConfiguration Endpoints { get; }

            public ServerCapabilities Capabilities => Endpoints.Capabilities;

            public IServerRulesetProvider? RulesetProvider { get; }

            public bool HandleRequest(APIRequest request, IAPIProvider api) => false;

            public override string ToString() => Name;
        }
    }
}
