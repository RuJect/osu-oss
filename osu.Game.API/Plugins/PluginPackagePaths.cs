// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Validates that plugin package paths stay inside their package directory and do not traverse
    /// symbolic links or junctions.
    /// </summary>
    internal static class PluginPackagePaths
    {
        public static bool TryValidateDirectory(string path, out string? error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(path))
            {
                error = "plugin directory is missing";
                return false;
            }

            string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

            if (isLink(fullPath))
            {
                error = $"plugin directory '{path}' must not be a symbolic link";
                return false;
            }

            return true;
        }

        public static bool TryValidateFilePath(string root, string path, out string fullPath, out string? error)
        {
            fullPath = string.Empty;
            error = null;

            if (string.IsNullOrWhiteSpace(root))
            {
                error = "plugin directory is missing";
                return false;
            }

            string fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            fullPath = Path.GetFullPath(path);

            string relative = Path.GetRelativePath(fullRoot, fullPath);
            if (relative == "."
                || relative == ".."
                || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal)
                || Path.IsPathRooted(relative))
            {
                error = $"path '{path}' escapes plugin directory";
                return false;
            }

            if (isLink(fullRoot))
            {
                error = $"plugin directory '{root}' must not be a symbolic link";
                return false;
            }

            string current = fullRoot;

            foreach (string segment in relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, segment);

                if (isLink(current))
                {
                    error = $"path '{path}' must not traverse a symbolic link";
                    return false;
                }
            }

            return true;
        }

        private static bool isLink(string path)
        {
            try
            {
                bool isDirectory = Directory.Exists(path);

                if (!isDirectory && !File.Exists(path))
                    return false;

                FileSystemInfo info = isDirectory ? new DirectoryInfo(path) : new FileInfo(path);
                return info.LinkTarget != null || (info.Attributes & FileAttributes.ReparsePoint) != 0;
            }
            catch (IOException)
            {
                // A path that cannot be inspected is treated as unsafe.
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }
    }
}
