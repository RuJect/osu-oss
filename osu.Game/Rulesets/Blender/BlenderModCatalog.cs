// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    internal static class BlenderModCatalog
    {
        public static IReadOnlyList<Group> Create(IEnumerable<Ruleset> rulesets) =>
            rulesets.SelectMany(ruleset => ruleset.CreateAllMods()
                                                  .Where(mod => mod.HasImplementation && mod.Type != ModType.System)
                                                  .DistinctBy(mod => mod.Acronym, StringComparer.OrdinalIgnoreCase)
                                                  .Select(mod => new Member(ruleset.RulesetInfo, mod)))
                    .GroupBy(member => member.Mod.Acronym, StringComparer.OrdinalIgnoreCase)
                    .Select(group => new Group(group.Key, group.ToArray()))
                    .ToArray();

        internal sealed record Member(RulesetInfo Ruleset, Mod Mod);

        internal sealed record Group(string Acronym, IReadOnlyList<Member> Members)
        {
            public string Name => Members.Count == 1
                ? $"{Members[0].Mod.Name} ({Members[0].Ruleset.ShortName})"
                : Members[0].Mod.Name;

            public string? UnavailableReason => Members.Select(member => GetUnavailableReason(member.Ruleset, member.Mod))
                                                       .FirstOrDefault(reason => reason != null);
        }

        public static string? GetUnavailableReason(RulesetInfo ruleset, Mod mod) => mod switch
        {
            ModAutoplay and not ModCinema => null,
            ICreateReplayData => $"{mod.Name} ({ruleset.ShortName}) requires a separate replay.",
            ModAdaptiveSpeed or ModTimeRamp => $"{mod.Name} ({ruleset.ShortName}) changes speed during gameplay.",
            IApplicableToPlayer and not IApplicableToBlenderLayer => $"{mod.Name} ({ruleset.ShortName}) requires a standalone player.",
            _ => null,
        };
    }
}
