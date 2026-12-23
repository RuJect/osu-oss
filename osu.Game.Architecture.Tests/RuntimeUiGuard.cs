// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace osu.Game.Architecture.Tests
{
    internal static class RuntimeUiGuard
    {
        public const string RULE = "ARCH-RUNTIME-API-UI";

        public static readonly string[] SOURCE_SCOPE =
        {
            "osu.Game.API",
        };

        private static readonly string[] ui_namespace_prefixes =
        {
            "osu.Framework.Graphics",
            "osu.Framework.Screens",
            "osu.Game.Graphics",
            "osu.Game.Overlays",
            "osu.Game.Screens",
            "osu.Game.Rulesets.UI",
        };

        public static IReadOnlyList<ArchitectureViolation> Check(string root, string baselinePath)
        {
            var violations = new List<ArchitectureViolation>();
            ArchitectureAllowlist allowlist = ArchitectureAllowlist.Load(root, baselinePath, RULE, violations);
            var offendingFiles = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (string file in ArchitecturePaths.ResolveScopeFiles(root, SOURCE_SCOPE))
            {
                string relativePath = ArchitecturePaths.GetRelativePath(root, file);
                string[] lines = File.ReadAllLines(file);
                var namespaces = new HashSet<string>(StringComparer.Ordinal);

                foreach (string line in lines)
                {
                    string? uiNamespace = getUiNamespace(line);

                    if (uiNamespace != null)
                        namespaces.Add(uiNamespace);
                }

                if (namespaces.Count > 0)
                    offendingFiles.Add(relativePath, namespaces.OrderBy(n => n, StringComparer.Ordinal).ToList());
            }

            foreach ((string file, List<string> namespaces) in offendingFiles)
            {
                if (allowlist.Contains(file))
                    continue;

                violations.Add(new ArchitectureViolation(RULE, file,
                    $"runtime API imports UI layer namespace(s) [{string.Join(", ", namespaces)}] that are not allowlisted in "
                    + $"{ArchitecturePaths.GetRelativePath(root, baselinePath)}. Keep runtime API free of UI dependencies or add an explicit roadmap task exception."));
            }

            foreach (ArchitectureAllowlistEntry entry in allowlist.Entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!offendingFiles.ContainsKey(entry.Key))
                {
                    violations.Add(new ArchitectureViolation(RULE, $"{ArchitecturePaths.GetRelativePath(root, baselinePath)}:{entry.LineNumber}",
                        $"allowlist entry '{entry.Key}' is stale because the file no longer imports UI namespaces. Remove the entry."));
                }
            }

            return violations;
        }

        private static string? getUiNamespace(string line)
        {
            string trimmed = line.Trim();

            if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*'))
                return null;

            if (trimmed.StartsWith("global using ", StringComparison.Ordinal))
                trimmed = trimmed["global ".Length..];

            if (!trimmed.StartsWith("using ", StringComparison.Ordinal))
                return null;

            string rest = trimmed["using ".Length..].TrimStart();

            if (rest.StartsWith("static ", StringComparison.Ordinal))
                rest = rest["static ".Length..].TrimStart();

            int semicolon = rest.IndexOf(';');

            if (semicolon >= 0)
                rest = rest[..semicolon];

            int alias = rest.IndexOf('=');

            if (alias >= 0)
                rest = rest[(alias + 1)..];

            rest = rest.Trim();

            foreach (string prefix in ui_namespace_prefixes)
            {
                if (rest == prefix || rest.StartsWith(prefix + ".", StringComparison.Ordinal))
                    return rest;
            }

            return null;
        }
    }
}
