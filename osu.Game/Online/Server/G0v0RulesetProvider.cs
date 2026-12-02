// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Private;
using osu.Game.Online.API.Requests.Private.Responses;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Ruleset provider for g0v0-compatible servers, using the <c>/api/private</c> endpoints.
    /// </summary>
    public sealed class G0v0RulesetProvider : IServerRulesetProvider
    {
        public ServerRulesetCatalog? GetRulesets(IAPIProvider api)
        {
            var request = new SupportedRulesetsRequest();
            api.Perform(request);

            if (request.CompletionState != APIRequestCompletionState.Completed || request.Response == null)
                return null;

            SupportedRulesetsResponse response = request.Response;

            return new ServerRulesetCatalog(
                response.Rulesets.Select(r => new ServerRulesetDescriptor
                {
                    Id = r.Id,
                    Name = r.Name,
                    ReadableName = r.ReadableName,
                    IsOfficial = r.IsOfficial,
                    IsCustomRuleset = r.IsCustomRuleset,
                }),
                response.SupportsRelax,
                response.SupportsAutopilot);
        }

        public ServerRulesetCatalog? GetRulesetVersions(IAPIProvider api)
        {
            var request = new SupportedRulesetVersionsRequest();
            api.Perform(request);

            if (request.CompletionState != APIRequestCompletionState.Completed || request.Response == null)
                return null;

            SupportedRulesetVersionsResponse response = request.Response;

            return new ServerRulesetCatalog(
                response.Rulesets.Select(r => new ServerRulesetDescriptor
                {
                    Id = r.Id,
                    Name = r.Name,
                    ReadableName = r.ReadableName,
                    IsCustomRuleset = true,
                    LatestVersion = r.LatestVersion,
                    DownloadUrl = r.DownloadUrl,
                    Versions = r.Versions,
                }));
        }
    }
}
