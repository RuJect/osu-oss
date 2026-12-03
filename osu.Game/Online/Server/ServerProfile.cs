// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using Newtonsoft.Json;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// A user-supplied server definition loaded from <c>osu-oss/servers/servers.json</c>.
    /// </summary>
    /// <remarks>
    /// Only fields which differ from the defaults need to be supplied. In particular, a profile
    /// may provide just <see cref="Id"/>, <see cref="Name"/> and <see cref="APIUrl"/> (or
    /// <see cref="WebsiteUrl"/>) and the remaining endpoints are derived from that base URL.
    /// </remarks>
    public sealed class ServerProfile
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("description")]
        public string? Description { get; set; }

        [JsonProperty("websiteUrl")]
        public string? WebsiteUrl { get; set; }

        [JsonProperty("apiUrl")]
        public string? APIUrl { get; set; }

        /// <summary>
        /// Overrides the API route segment used for regular requests. Defaults to <c>v2</c>.
        /// </summary>
        [JsonProperty("apiRequestRoute")]
        public string? APIRequestRoute { get; set; }

        [JsonProperty("clientId")]
        public string? ClientId { get; set; }

        [JsonProperty("clientSecret")]
        public string? ClientSecret { get; set; }

        [JsonProperty("spectatorUrl")]
        public string? SpectatorUrl { get; set; }

        [JsonProperty("multiplayerUrl")]
        public string? MultiplayerUrl { get; set; }

        [JsonProperty("metadataUrl")]
        public string? MetadataUrl { get; set; }

        [JsonProperty("beatmapSubmissionServiceUrl")]
        public string? BeatmapSubmissionServiceUrl { get; set; }

        [JsonProperty("livenessProbeUrl")]
        public string? LivenessProbeUrl { get; set; }

        /// <summary>
        /// Additional host names (and their subdomains) which may serve online assets for this
        /// server. The server's own website, API and beatmap submission hosts are trusted
        /// automatically; use this for CDN or asset hosts on other domains.
        /// </summary>
        [JsonProperty("trustedHosts")]
        public string[]? TrustedHosts { get; set; }

        /// <summary>
        /// The client version hash reported to the server. Leave unset to report the hash of the
        /// running game assembly. g0v0-compatible servers use this value to accept score
        /// submissions, and self-hosted instances may require the hash of a specific official
        /// build.
        /// </summary>
        [JsonProperty("clientVersionHash")]
        public string? ClientVersionHash { get; set; }

        /// <summary>
        /// Whether this server requires the official osu! Bancho auth signing.
        /// Defaults to <c>false</c>.
        /// </summary>
        [JsonProperty("requiresOfficialAuth")]
        public bool RequiresOfficialAuth { get; set; }

        /// <summary>
        /// Whether the server exposes the <c>/api/private</c> route.
        /// </summary>
        [JsonProperty("supportsPrivateApi")]
        public bool SupportsPrivateApi { get; set; }

        /// <summary>
        /// Whether the server can describe its custom rulesets through the private API.
        /// </summary>
        [JsonProperty("supportsCustomRulesetMetadata")]
        public bool SupportsCustomRulesetMetadata { get; set; }

        /// <summary>
        /// Whether the server requires the client to start in Integrity Mode, disabling plugins
        /// and the JavaScript runtime for the whole session.
        /// </summary>
        [JsonProperty("requiresIntegrityMode", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool RequiresIntegrityMode { get; set; }
    }
}
