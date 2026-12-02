// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online.API;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Provides the custom rulesets a server knows about.
    /// </summary>
    /// <remarks>
    /// This only describes rulesets; it does not download or load ruleset assemblies.
    /// </remarks>
    public interface IServerRulesetProvider
    {
        /// <summary>
        /// Fetches the rulesets advertised by the server.
        /// </summary>
        /// <param name="api">The API provider used to perform the request.</param>
        /// <returns>The catalog, or <c>null</c> if the server could not be queried.</returns>
        ServerRulesetCatalog? GetRulesets(IAPIProvider api);

        /// <summary>
        /// Fetches version and assembly hash information for the server's custom rulesets.
        /// </summary>
        /// <param name="api">The API provider used to perform the request.</param>
        /// <returns>The catalog, or <c>null</c> if the server could not be queried.</returns>
        ServerRulesetCatalog? GetRulesetVersions(IAPIProvider api);
    }
}
