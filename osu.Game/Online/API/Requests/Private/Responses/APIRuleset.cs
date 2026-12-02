// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Private.Responses
{
    [Serializable]
    public class APIRuleset
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("readable")]
        public string ReadableName { get; set; } = string.Empty;

        [JsonProperty("is_official")]
        public bool IsOfficial { get; set; }

        [JsonProperty("is_custom_ruleset")]
        public bool IsCustomRuleset { get; set; }
    }

    [Serializable]
    public class APIRulesetVersion
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("readable")]
        public string ReadableName { get; set; } = string.Empty;

        [JsonProperty("latest_version")]
        public string LatestVersion { get; set; } = string.Empty;

        [JsonProperty("versions")]
        public Dictionary<string, string> Versions { get; set; } = new Dictionary<string, string>();

        [JsonProperty("download_url")]
        public string? DownloadUrl { get; set; }
    }
}
