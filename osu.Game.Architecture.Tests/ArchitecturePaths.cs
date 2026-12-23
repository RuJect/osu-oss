// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace osu.Game.Architecture.Tests
{
    internal static class ArchitecturePaths
    {
        private static readonly HashSet<string> excluded_directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".deps",
            ".git",
            "artifacts",
            "bin",
            "obj",
            "Templates",
            "vault",
        };

        public static string FindRepositoryRoot()
        {
            string? directory = AppContext.BaseDirectory;

            while (!string.IsNullOrEmpty(directory))
            {
                if (File.Exists(Path.Combine(directory, "osu.sln")))
                    return directory;

                directory = Directory.GetParent(directory)?.FullName;
            }

            directory = Directory.GetCurrentDirectory();

            while (!string.IsNullOrEmpty(directory))
            {
                if (File.Exists(Path.Combine(directory, "osu.sln")))
                    return directory;

                directory = Directory.GetParent(directory)?.FullName;
            }

            throw new InvalidOperationException("Could not locate the repository root (osu.sln was not found).");
        }

        public static IReadOnlyList<string> FindFiles(string root, string relativeDirectory, string searchPattern)
        {
            string directory = Path.Combine(root, relativeDirectory.Replace('/', Path.DirectorySeparatorChar));

            if (!Directory.Exists(directory))
                return Array.Empty<string>();

            var files = new List<string>();
            collectFiles(directory, searchPattern, files);
            return files;
        }

        public static IReadOnlyList<string> ResolveScopeFiles(string root, IEnumerable<string> scopePaths)
        {
            var files = new HashSet<string>(StringComparer.Ordinal);

            foreach (string scopePath in scopePaths)
            {
                string fullPath = Path.Combine(root, scopePath.Replace('/', Path.DirectorySeparatorChar));

                if (File.Exists(fullPath))
                    files.Add(fullPath);
                else if (Directory.Exists(fullPath))
                {
                    foreach (string file in Directory.EnumerateFiles(fullPath, "*.cs", SearchOption.AllDirectories))
                    {
                        if (!containsExcludedDirectory(Path.GetRelativePath(root, file)))
                            files.Add(file);
                    }
                }
            }

            return files.OrderBy(f => f, StringComparer.Ordinal).ToArray();
        }

        public static string GetRelativePath(string root, string path)
        {
            string relative = Path.GetRelativePath(root, path);
            return relative.Replace('\\', '/');
        }

        private static void collectFiles(string directory, string searchPattern, List<string> files)
        {
            foreach (string entry in Directory.EnumerateDirectories(directory))
            {
                if (excluded_directories.Contains(Path.GetFileName(entry)))
                    continue;

                collectFiles(entry, searchPattern, files);
            }

            files.AddRange(Directory.EnumerateFiles(directory, searchPattern));
        }

        private static bool containsExcludedDirectory(string relativePath)
        {
            return relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                               .Any(excluded_directories.Contains);
        }
    }

    internal sealed record ArchitectureAllowlistEntry(string Key, string Task, string Reason, int LineNumber);

    internal sealed class ArchitectureAllowlist
    {
        private readonly Dictionary<string, ArchitectureAllowlistEntry> entriesByKey;

        private ArchitectureAllowlist(Dictionary<string, ArchitectureAllowlistEntry> entriesByKey)
        {
            this.entriesByKey = entriesByKey;
        }

        public IReadOnlyCollection<ArchitectureAllowlistEntry> Entries => entriesByKey.Values;
        public int Count => entriesByKey.Count;

        public bool Contains(string key) => entriesByKey.ContainsKey(key);

        public bool TryGet(string key, out ArchitectureAllowlistEntry? entry) => entriesByKey.TryGetValue(key, out entry);

        public static ArchitectureAllowlist Load(string root, string path, string rule, List<ArchitectureViolation> violations)
        {
            var entries = new Dictionary<string, ArchitectureAllowlistEntry>(StringComparer.Ordinal);
            string location = ArchitecturePaths.GetRelativePath(root, path);

            if (!File.Exists(path))
            {
                violations.Add(new ArchitectureViolation(rule, location, "allowlist file is missing."));
                return new ArchitectureAllowlist(entries);
            }

            string[] lines = File.ReadAllLines(path);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int lineNumber = i + 1;

                if (line.Length == 0 || line.StartsWith('#'))
                    continue;

                int commentStart = line.IndexOf(" # ", StringComparison.Ordinal);

                if (commentStart < 0)
                {
                    violations.Add(new ArchitectureViolation(rule, $"{location}:{lineNumber}", "allowlist entry must use '<key> # TASK-xx-xx reason' format."));
                    continue;
                }

                string key = line[..commentStart].Trim();
                string comment = line[(commentStart + 3)..].Trim();
                int separator = comment.IndexOf(' ');
                string task = separator < 0 ? comment : comment[..separator];
                string reason = separator < 0 ? string.Empty : comment[(separator + 1)..].Trim();

                if (key.Length == 0)
                {
                    violations.Add(new ArchitectureViolation(rule, $"{location}:{lineNumber}", "allowlist entry key is empty."));
                    continue;
                }

                if (!isTaskReference(task))
                {
                    violations.Add(new ArchitectureViolation(rule, $"{location}:{lineNumber}", $"allowlist entry '{key}' must reference a roadmap task (for example TASK-03-01)."));
                    continue;
                }

                if (reason.Length == 0)
                {
                    violations.Add(new ArchitectureViolation(rule, $"{location}:{lineNumber}", $"allowlist entry '{key}' must include a short reason."));
                    continue;
                }

                if (entries.TryGetValue(key, out ArchitectureAllowlistEntry? existing))
                {
                    violations.Add(new ArchitectureViolation(rule, $"{location}:{lineNumber}",
                        $"allowlist entry '{key}' duplicates line {existing.LineNumber}."));
                    continue;
                }

                entries.Add(key, new ArchitectureAllowlistEntry(key, task, reason, lineNumber));
            }

            return new ArchitectureAllowlist(entries);
        }

        private static bool isTaskReference(string value)
        {
            if (value.Length != 10 || !value.StartsWith("TASK-", StringComparison.Ordinal))
                return false;

            return value[5] is >= '0' and <= '9'
                   && value[6] is >= '0' and <= '9'
                   && value[7] == '-'
                   && value[8] is >= '0' and <= '9'
                   && value[9] is >= '0' and <= '9';
        }
    }
}
