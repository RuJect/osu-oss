// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online.API.Requests.Private.Responses;

namespace osu.Game.Online.API.Requests.Private
{
    /// <summary>
    /// Retrieves the rulesets registered on a g0v0-compatible server.
    /// </summary>
    public class SupportedRulesetsRequest : PrivateAPIRequest<SupportedRulesetsResponse>
    {
        protected override string Target => @"gamemodes";
    }
}
