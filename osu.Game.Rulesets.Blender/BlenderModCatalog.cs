// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Builds the mod groups available to a Blender mix.
    /// </summary>
    /// <remarks>
    /// Mods are grouped by acronym so that one tile can configure the equivalent mod for every layer.
    /// Automation mods are grouped per layer so they can be enabled selectively, e.g. Relax on osu! only.
    /// </remarks>
    internal static class BlenderModCatalog
    {
        public static IReadOnlyList<Group> Create(IEnumerable<Ruleset> rulesets) =>
            GroupMembers(rulesets.SelectMany(ruleset => ruleset.CreateStockMods()
                                                              .Where(mod => mod is not PluginMod && mod.HasImplementation && mod.Type != ModType.System)
                                                              .DistinctBy(mod => mod.Acronym, StringComparer.OrdinalIgnoreCase)
                                                              .Select(mod => new Member(ruleset.RulesetInfo, mod))));

        public static IReadOnlyList<Group> GroupMembers(IEnumerable<Member> members) =>
            members.Select(member => new { Member = member, Key = getGroupKey(member) })
                    .GroupBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(group => new Group(group.First().Member.Mod.Acronym, group.Select(entry => entry.Member).ToArray()) { Key = group.Key })
                    .ToArray();

        private static string getGroupKey(Member member) => member.Mod.Type == ModType.Automation
            ? $"{member.Ruleset.ShortName}:{member.Mod.Acronym}"
            : member.Mod.Acronym;

        internal sealed record Member(RulesetInfo Ruleset, Mod Mod);

        internal sealed record Group(string Acronym, IReadOnlyList<Member> Members)
        {
            public string Key { get; init; } = Acronym;

            public string Name => Members.Count == 1
                ? $"{Members[0].Mod.Name} ({Members[0].Ruleset.Name})"
                : Members[0].Mod.Name;

            public string? UnavailableReason => Members.Select(member => GetUnavailableReason(member.Ruleset, member.Mod))
                                                       .FirstOrDefault(reason => reason != null);
        }

        public static string? GetUnavailableReason(RulesetInfo ruleset, Mod mod) => mod switch
        {
            ModAutoplay and not ModCinema => null,
            ICreateReplayData => $"{mod.Name} ({ruleset.Name}) requires a separate replay.",
            ModAdaptiveSpeed or ModTimeRamp => $"{mod.Name} ({ruleset.Name}) changes speed during gameplay.",
            _ => null,
        };
    }
}
