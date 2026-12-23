// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Text.RegularExpressions;

namespace osu.Game.Auth
{
    internal static class AuthLog
    {
        private const string redacted = "<redacted>";

        private static readonly Regex authorization_header = new Regex(
            @"(?i)\b(?:proxy-)?authorization\s*:\s*[^\r\n]+", RegexOptions.Compiled);

        private static readonly Regex cookie_header = new Regex(
            @"(?i)\b(?:set-)?cookie\s*:\s*[^\r\n]+", RegexOptions.Compiled);

        private static readonly Regex auth_scheme_token = new Regex(
            @"(?i)\b(?:bearer|basic|token)\s+[A-Za-z0-9._~+/=-]+", RegexOptions.Compiled);

        private static readonly Regex query_secret = new Regex(
            @"(?i)([?&](?:access_token|refresh_token|token|id_token|password|secret|client_secret|code|sig|signature|auth|key)=)[^&#\s]+",
            RegexOptions.Compiled);

        private static readonly Regex assignment_secret = new Regex(
            @"(?i)\b(access_token|refresh_token|token|id_token|password|secret|client_secret|signature|sig)\s*([:=])\s*[^\s,;&\]\}\)]+",
            RegexOptions.Compiled);

        private static readonly Regex jwt = new Regex(
            @"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*\b", RegexOptions.Compiled);

        private static readonly Regex windows_path = new Regex(
            @"\b[A-Za-z]:\\(?:[^\s\\]+\\)*[^\s\\]*", RegexOptions.Compiled);

        private static readonly Regex unix_path = new Regex(
            @"(?<![\w:])/(?:home|Users|private|var|etc|opt|usr|root|nix)/[^\s""']*", RegexOptions.Compiled);

        public static string Sanitize(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            string result = authorization_header.Replace(value, $"Authorization: {redacted}");
            result = cookie_header.Replace(result, $"Cookie: {redacted}");
            result = auth_scheme_token.Replace(result, match =>
            {
                int separator = match.Value.IndexOf(' ');
                if (separator < 0)
                    separator = match.Value.IndexOf('\t');
                return separator < 0 ? redacted : match.Value[..separator] + " " + redacted;
            });
            result = query_secret.Replace(result, "$1" + redacted);
            result = assignment_secret.Replace(result, match => $"{match.Groups[1].Value}{match.Groups[2].Value}{redacted}");
            result = jwt.Replace(result, redacted);
            result = windows_path.Replace(result, "<path>");
            result = unix_path.Replace(result, "<path>");
            return result;
        }

        public static string DescribePath(string? path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;

            int separator = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return separator < 0 ? path : path[(separator + 1)..];
        }

        public static string FormatException(Exception exception)
            => $"{exception.GetType().Name}: {Sanitize(exception.Message)}";
    }
}
