// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Online
{
    /// <summary>
    /// Endpoint configuration for a g0v0-compatible server.
    /// </summary>
    /// <remarks>
    /// All service endpoints are derived from a single base URL, matching the layout used by
    /// the official g0v0 instance and self-hosted deployments.
    /// </remarks>
    public class G0v0EndpointConfiguration : EndpointConfiguration
    {
        public const string DEFAULT_BASE_URL = "https://osu.g0v0.top";
        public const string DEFAULT_CLIENT_ID = "5";
        public const string DEFAULT_CLIENT_SECRET = "FGc9GAtyHzeQDshWP5Ah7dega8hJACAJpQtw6OXk";

        public G0v0EndpointConfiguration(string baseUrl = DEFAULT_BASE_URL)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("A base URL is required.", nameof(baseUrl));

            string root = baseUrl.TrimEnd('/');

            WebsiteUrl = APIUrl = root;
            APIClientSecret = DEFAULT_CLIENT_SECRET;
            APIClientID = DEFAULT_CLIENT_ID;
            SpectatorUrl = $@"{root}/signalr/spectator";
            MultiplayerUrl = $@"{root}/signalr/multiplayer";
            MetadataUrl = $@"{root}/signalr/metadata";
            BeatmapSubmissionServiceUrl = $@"{root}/beatmap-submission";
        }
    }
}
