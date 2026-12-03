// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using osu.Framework.Extensions;
using osu.Framework.Logging;

namespace osu.Game.Rulesets
{
    /// <summary>
    /// Computes and caches the MD5 hashes of custom ruleset assemblies, as used by
    /// g0v0-compatible servers to verify the client's rulesets.
    /// </summary>
    public class RulesetHashCache
    {
        public readonly Dictionary<string, string> RulesetsHashes = new Dictionary<string, string>();

        public RulesetHashCache(RulesetStore store)
        {
            foreach (var rulesetInfo in store.AvailableRulesets)
            {
                if (rulesetInfo.OnlineID >= 0 && rulesetInfo.OnlineID <= 3)
                    continue;

                try
                {
                    Ruleset instance = rulesetInfo.CreateInstance();
                    using var stream = File.OpenRead(instance.GetType().Assembly.Location);
                    RulesetsHashes[instance.ShortName] = stream.ComputeMD5Hash();
                }
                catch (System.Exception e)
                {
                    Logger.Log($"Could not compute hash for ruleset {rulesetInfo.ShortName}: {e.Message}", LoggingTarget.Runtime, LogLevel.Verbose);
                }
            }
        }

        public string? GetHash(string shortName)
        {
            RulesetsHashes.TryGetValue(shortName, out string? hash);
            return hash;
        }

        public string? GetHash(RulesetInfo rulesetInfo) => GetHash(rulesetInfo.ShortName);

        public string? GetHash(Ruleset ruleset) => GetHash(ruleset.ShortName);
    }
}
