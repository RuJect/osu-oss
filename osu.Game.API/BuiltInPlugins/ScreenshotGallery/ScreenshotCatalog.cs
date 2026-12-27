// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;

namespace osu.Game.API.BuiltInPlugins.ScreenshotGallery
{
    internal static class ScreenshotCatalog
    {
        public static ScreenshotEntry[] Read(string directory)
        {
            return new DirectoryInfo(directory).EnumerateFiles()
                                               .Where(file => isImage(file.Extension) && file.Exists && isRegularFile(file))
                                               .Select(file => new ScreenshotEntry(file.Name, file.FullName, file.LastWriteTimeUtc, file.Length))
                                               .OrderByDescending(entry => entry.LastWriteTimeUtc)
                                               .ThenByDescending(entry => entry.Name, StringComparer.Ordinal)
                                               .ToArray();
        }

        public static bool IsRegularFile(string path) => isRegularFile(new FileInfo(path));

        private static bool isRegularFile(FileInfo file) => file.LinkTarget == null && (file.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0;

        private static bool isImage(string extension) => extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                                                        || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                                                        || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
    }
}
