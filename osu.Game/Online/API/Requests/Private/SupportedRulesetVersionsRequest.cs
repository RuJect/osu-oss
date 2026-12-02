// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online.API.Requests.Private.Responses;

namespace osu.Game.Online.API.Requests.Private
{
    /// <summary>
    /// Retrieves version and assembly hash information for the custom rulesets registered on a
    /// g0v0-compatible server.
    /// </summary>
    public class SupportedRulesetVersionsRequest : PrivateAPIRequest<SupportedRulesetVersionsResponse>
    {
        protected override string Target => @"gamemodes/versions";
    }
}
