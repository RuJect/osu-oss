// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace osu.Game.Architecture.Tests
{
    internal static class ProjectReferenceGuard
    {
        public const string RULE = "ARCH-PROJECT-REFERENCES";
        public const string API_RULESET_RULE = "ARCH-API-RULESET-DEPENDENCY";
        public const string API_RULESET_EDGE = "osu.Game.API/osu.Game.API.csproj -> osu.Game.Rulesets.Osu/osu.Game.Rulesets.Osu.csproj";
        public const string API_RULESET_TASK = "TASK-03-02";

        public static IReadOnlyList<ArchitectureViolation> Check(string root, string baselinePath, string temporaryExceptionsPath)
        {
            var violations = new List<ArchitectureViolation>();
            IReadOnlyList<string> actualEdges = ScanEdges(root);
            var actualSet = new HashSet<string>(actualEdges, StringComparer.Ordinal);

            ArchitectureAllowlist baseline = ArchitectureAllowlist.Load(root, baselinePath, RULE, violations);
            ArchitectureAllowlist temporary = ArchitectureAllowlist.Load(root, temporaryExceptionsPath, API_RULESET_RULE, violations);

            foreach (string edge in actualEdges)
            {
                if (baseline.Contains(edge) || temporary.Contains(edge))
                    continue;

                string[] parts = edge.Split(" -> ", 2, StringSplitOptions.None);
                violations.Add(new ArchitectureViolation(RULE, parts[0],
                    $"project reference to '{parts[1]}' is not allowlisted in {ArchitecturePaths.GetRelativePath(root, baselinePath)}. "
                    + "Update the allowlist only with an explicit roadmap task reference if the dependency is intentional."));
            }

            foreach (ArchitectureAllowlistEntry entry in baseline.Entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!actualSet.Contains(entry.Key))
                {
                    violations.Add(new ArchitectureViolation(RULE, $"{ArchitecturePaths.GetRelativePath(root, baselinePath)}:{entry.LineNumber}",
                        $"allowlist entry '{entry.Key}' is stale because the project reference no longer exists. Remove the entry."));
                }
            }

            foreach (ArchitectureAllowlistEntry entry in temporary.Entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!actualSet.Contains(entry.Key))
                {
                    violations.Add(new ArchitectureViolation(API_RULESET_RULE, $"{ArchitecturePaths.GetRelativePath(root, temporaryExceptionsPath)}:{entry.LineNumber}",
                        $"temporary exception '{entry.Key}' is stale because the project reference no longer exists. Remove the entry."));
                }
            }

            ArchitectureAllowlistEntry? exception = null;
            bool apiRulesetReferenced = actualSet.Contains(API_RULESET_EDGE);

            if (apiRulesetReferenced)
                temporary.TryGet(API_RULESET_EDGE, out exception);

            if (apiRulesetReferenced && exception == null)
            {
                violations.Add(new ArchitectureViolation(API_RULESET_RULE, "osu.Game.API/osu.Game.API.csproj",
                    "runtime API must not reference osu.Game.Rulesets.Osu; remove the dependency (TASK-03-02) or add a temporary TASK-03-02 exception."));
            }
            else if (exception != null)
            {
                if (exception.Task != API_RULESET_TASK)
                {
                    violations.Add(new ArchitectureViolation(API_RULESET_RULE, $"{ArchitecturePaths.GetRelativePath(root, temporaryExceptionsPath)}:{exception.LineNumber}",
                        $"temporary exception for '{API_RULESET_EDGE}' must reference {API_RULESET_TASK}."));
                }

                if (baseline.Contains(API_RULESET_EDGE))
                {
                    violations.Add(new ArchitectureViolation(API_RULESET_RULE, "osu.Game.API/osu.Game.API.csproj",
                        $"the API -> Rulesets.Osu edge must be listed only in the temporary exceptions allowlist, not duplicated in {ArchitecturePaths.GetRelativePath(root, baselinePath)}."));
                }
            }

            return violations;
        }

        public static IReadOnlyList<string> ScanEdges(string root)
        {
            var edges = new SortedSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> projectFiles = ArchitecturePaths.FindFiles(root, ".", "*.csproj");

            foreach (string projectFile in projectFiles)
            {
                string sourceProject = ArchitecturePaths.GetRelativePath(root, projectFile);
                XDocument document;

                try
                {
                    document = XDocument.Load(projectFile);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException($"Could not parse project file '{sourceProject}': {e.Message}", e);
                }

                foreach (XElement reference in document.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
                {
                    string? include = reference.Attribute("Include")?.Value;

                    if (string.IsNullOrWhiteSpace(include))
                        continue;

                    string normalizedInclude = include.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                    string targetPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(projectFile)!, normalizedInclude));
                    string targetProject = ArchitecturePaths.GetRelativePath(root, targetPath);
                    edges.Add($"{sourceProject} -> {targetProject}");
                }
            }

            return edges.ToArray();
        }
    }
}
