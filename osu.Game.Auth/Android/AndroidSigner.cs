// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Connections.Client;
using osu.Framework.IO.Network;
using osu.Framework.Logging;
using osu.Game.Auth.Signing;
using osu.Game.Online;
using osu.Game.Online.API;

namespace osu.Game.Auth.Android
{
    /// <summary>
    /// Local signing which reproduces the canonical Android client:
    /// <c>buildHash = MD5(version + "-" + OS)</c>, an 82-character token and
    /// HMAC-SHA1 with the canonical key and version byte <c>"01"</c>.
    /// </summary>
    /// <remarks>
    /// The canonical key is used for token signing.
    /// </remarks>
    internal sealed class AndroidSigner : AuthSigner
    {
        private const string token_version = "01";
        private const string os_name = "android";

        private readonly byte[] key =
        {
            94, 167, 131, 195, 214, 103, 169, 218,
            195, 153, 172, 53, 222, 45, 0, 254
        };

        private readonly Logger logger = Logger.GetLogger("auth");

        private readonly Regex soloScoresRegex = new(@"/solo/scores(/\d+)?$", RegexOptions.Compiled);
        private readonly Regex roomScoresRegex = new(@"/playlist/\d+/scores(/\d+)?$", RegexOptions.Compiled);
        private readonly Regex registrationRegex = new(@"/users$", RegexOptions.Compiled);

        private readonly string buildHash;

        public AndroidSigner(string gameVersion)
        {
            buildHash = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{gameVersion}-{os_name}")));

            // Android cannot read its own assembly from the APK, so OsuGameBase falls back to
            // MD5($"{Version}-{RuntimeInfo.OS}") with the enum spelling ("Android"). Reproduce
            // that value so the multipart `version_hash` matches a real Android client.
            string versionHash = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{gameVersion}-Android")));
            Environment.SetEnvironmentVariable("OSU_AUTH_VERSION_HASH", versionHash);

            APIRequest.Sign = sign;
            HubClientConnector.Sign = signHub;

            logger.Add($"Canonical Android-style signing enabled (version={gameVersion}, "
                       + $"buildHash={buildHash}, versionHash={versionHash}, tokenVersion={token_version}).");
        }

        private void sign(WebRequest request)
        {
            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put)
                && (soloScoresRegex.IsMatch(request.Url)
                    || roomScoresRegex.IsMatch(request.Url)
                    || registrationRegex.IsMatch(request.Url)))
            {
                request.AddHeader("x-token", CreateToken(DateTimeOffset.UtcNow));
            }
        }

        private void signHub(HttpConnectionOptions options)
        {
            string token = CreateToken(DateTimeOffset.UtcNow);
            options.Headers["OsuVersionHash"] = token;
            options.Headers["X-Osu-Version-Hash"] = token;
        }

        internal string CreateToken(DateTimeOffset time)
        {
            byte[] timeBytes = BitConverter.GetBytes((int)time.ToUnixTimeSeconds());

            if (!BitConverter.IsLittleEndian)
                Array.Reverse(timeBytes);

            string timeHex = Convert.ToHexString(timeBytes);
            string mac = Convert.ToHexString(HMACSHA1.HashData(key, Encoding.UTF8.GetBytes(buildHash + timeHex)));

            return buildHash + timeHex + mac + token_version;
        }
    }
}
