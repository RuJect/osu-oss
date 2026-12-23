// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace osu.Game.Architecture.Tests
{
    internal static class StaticRegistryGuard
    {
        public const string RULE = "ARCH-STATIC-REGISTRY";

        public static readonly string[] SOURCE_SCOPE =
        {
            "osu.Game.API",
            "osu.Game.API.UI",
            "osu.Game.Auth",
            "osu.Game/Configuration/SettingSourceAttribute.cs",
            "osu.Game/Graphics/Cursor",
            "osu.Game/Graphics/Fonts",
            "osu.Game/IO/SpecialStorage.cs",
            "osu.Game/Online/Server",
            "osu.Game/Overlays/OsuOssFirstSetup",
            "osu.Game/Overlays/Settings/Sections/Special",
            "osu.Game/Overlays/Toolbar",
            "osu.Game/OsuGame.cs",
            "osu.Game/OsuGameBase.cs",
            "osu.Game/Rulesets/Mods/ModSkinTextureResolver.cs",
            "osu.Game/Rulesets/Mods/PluginModRegistry.cs",
            "osu.Game/Screens/Ranking/ResultsActionRegistry.cs",
            "osu.Game/Theming",
        };

        private static readonly Regex collection_declaration_pattern = new Regex(
            @"\bstatic\s+[^;=(){}]*?\b(?<type>Dictionary|List|HashSet|ConcurrentDictionary|ConcurrentBag|ConcurrentQueue|SortedDictionary|SortedSet|SortedList|LinkedList|Queue|Stack|ObservableCollection)\s*<[^;{}]*?>\s*\??\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*(?:=|;|\{|=>)",
            RegexOptions.Compiled);

        private static readonly Regex event_declaration_pattern = new Regex(
            @"\bstatic\s+[^;=(){}]*?\bevent\s+[^;=(){}]+?\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*(?:;|=|\{|=>)",
            RegexOptions.Compiled);

        public static IReadOnlyList<ArchitectureViolation> Check(string root, string baselinePath)
        {
            var violations = new List<ArchitectureViolation>();
            ArchitectureAllowlist allowlist = ArchitectureAllowlist.Load(root, baselinePath, RULE, violations);
            var declarations = new SortedDictionary<string, StaticRegistryDeclaration>(StringComparer.Ordinal);

            foreach (string file in ArchitecturePaths.ResolveScopeFiles(root, SOURCE_SCOPE))
            {
                string relativePath = ArchitecturePaths.GetRelativePath(root, file);
                string[] lines = File.ReadAllLines(file);

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();

                    if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith('*'))
                        continue;

                    Match collectionMatch = collection_declaration_pattern.Match(line);

                    if (collectionMatch.Success)
                    {
                        string name = collectionMatch.Groups["name"].Value;
                        string kind = collectionMatch.Groups["type"].Value;
                        string key = $"{relativePath} :: {name}";
                        declarations[key] = new StaticRegistryDeclaration(relativePath, i + 1, name, kind, key);
                        continue;
                    }

                    Match eventMatch = event_declaration_pattern.Match(line);

                    if (eventMatch.Success)
                    {
                        string name = eventMatch.Groups["name"].Value;
                        string key = $"{relativePath} :: {name}";
                        declarations[key] = new StaticRegistryDeclaration(relativePath, i + 1, name, "event", key);
                    }
                }
            }

            foreach (StaticRegistryDeclaration declaration in declarations.Values)
            {
                if (allowlist.Contains(declaration.Key))
                    continue;

                violations.Add(new ArchitectureViolation(RULE, $"{declaration.File}:{declaration.Line}",
                    $"new static mutable registry '{declaration.Name}' ({declaration.Kind}) is not allowlisted in "
                    + $"{ArchitecturePaths.GetRelativePath(root, baselinePath)}. Prefer an instance-scoped service, or add an explicit roadmap task exception."));
            }

            foreach (ArchitectureAllowlistEntry entry in allowlist.Entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!declarations.ContainsKey(entry.Key))
                {
                    violations.Add(new ArchitectureViolation(RULE, $"{ArchitecturePaths.GetRelativePath(root, baselinePath)}:{entry.LineNumber}",
                        $"allowlist entry '{entry.Key}' is stale because the static registry no longer exists. Remove the entry."));
                }
            }

            return violations;
        }

        private sealed record StaticRegistryDeclaration(string File, int Line, string Name, string Kind, string Key);
    }
}
