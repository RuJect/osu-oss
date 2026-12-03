// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// A description of a ruleset advertised by a server.
    /// </summary>
    public sealed class ServerRulesetDescriptor
    {
        public int Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public string ReadableName { get; init; } = string.Empty;

        public bool IsOfficial { get; init; }

        public bool IsCustomRuleset { get; init; }

        /// <summary>
        /// The latest version known to the server, if it reports version information.
        /// </summary>
        public string? LatestVersion { get; init; }

        /// <summary>
        /// A link to the latest ruleset release, if the server provides one.
        /// </summary>
        public string? DownloadUrl { get; init; }

        /// <summary>
        /// Mapping of ruleset version to the MD5 hash of its assembly.
        /// </summary>
        public IReadOnlyDictionary<string, string> Versions { get; init; } = new Dictionary<string, string>();
    }

    /// <summary>
    /// A server's ruleset catalog.
    /// </summary>
    public sealed class ServerRulesetCatalog
    {
        public ServerRulesetCatalog(IEnumerable<ServerRulesetDescriptor> rulesets, bool supportsRelax = false, bool supportsAutopilot = false)
        {
            Rulesets = rulesets.ToArray();
            SupportsRelax = supportsRelax;
            SupportsAutopilot = supportsAutopilot;
        }

        public IReadOnlyList<ServerRulesetDescriptor> Rulesets { get; }

        public bool SupportsRelax { get; }

        public bool SupportsAutopilot { get; }
    }
}
