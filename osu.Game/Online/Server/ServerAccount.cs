// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using Newtonsoft.Json;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Stored credentials for a single server.
    /// </summary>
    /// <remarks>
    /// The password is stored in plaintext in v1 (the file is written with user-only permissions),
    /// and is only used to automatically retry a password login when the saved OAuth token can no
    /// longer be refreshed.
    /// </remarks>
    public sealed class ServerAccount
    {
        [JsonProperty("serverId")]
        public string ServerId { get; set; } = string.Empty;

        [JsonProperty("username")]
        public string Username { get; set; } = string.Empty;

        [JsonProperty("password")]
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// The serialised OAuth token (see <see cref="API.OAuthToken"/>).
        /// </summary>
        [JsonProperty("token")]
        public string Token { get; set; } = string.Empty;

        /// <summary>
        /// The server-side user ID of the last successful login, if known.
        /// </summary>
        [JsonProperty("userId")]
        public long UserId { get; set; }
    }
}
