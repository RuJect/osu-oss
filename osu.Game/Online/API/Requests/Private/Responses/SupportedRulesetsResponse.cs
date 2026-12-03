// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Private.Responses
{
    [Serializable]
    public class SupportedRulesetsResponse
    {
        [JsonProperty("gamemodes")]
        public APIRuleset[] Rulesets { get; set; } = Array.Empty<APIRuleset>();

        [JsonProperty("total")]
        public int TotalCount { get; set; }

        [JsonProperty("enable_rx")]
        public bool SupportsRelax { get; set; }

        [JsonProperty("enable_ap")]
        public bool SupportsAutopilot { get; set; }
    }

    [Serializable]
    public class SupportedRulesetVersionsResponse
    {
        [JsonProperty("gamemodes")]
        public APIRulesetVersion[] Rulesets { get; set; } = Array.Empty<APIRulesetVersion>();

        [JsonProperty("total")]
        public int TotalCount { get; set; }
    }
}
