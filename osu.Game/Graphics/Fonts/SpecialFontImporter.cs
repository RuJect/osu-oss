// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Game.Database;
using SharpFNT;

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// Imports user-dropped BMFont files and rasterizes TrueType/OpenType files into the custom font folder.
    /// </summary>
    public sealed class SpecialFontImporter : ICanAcceptFiles
    {
        private readonly Storage storage;
        private readonly SpecialFontManager fonts;
        private readonly Scheduler scheduler;

        private static readonly string[] supported_extensions = { SpecialFontManager.FONT_EXTENSION, ".ttf", ".otf" };

        public IEnumerable<string> HandledExtensions => supported_extensions;

        public SpecialFontImporter(Storage storage, SpecialFontManager fonts, Scheduler scheduler)
        {
            this.storage = storage;
            this.fonts = fonts;
            this.scheduler = scheduler;
        }

        public Task Import(params string[] paths)
        {
            foreach (string path in paths)
            {
                if (Directory.Exists(path))
                {
                    try
                    {
                        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                        {
                            importFile(file);
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, $"Failed to enumerate dropped font folder '{path}'.");
                    }
                }
                else
                    importFile(path);
            }

            scheduler.AddOnce(fonts.Refresh);
            return Task.CompletedTask;
        }

        public Task Import(ImportTask[] tasks, ImportParameters parameters = default) => Import(tasks.Select(task => task.Path).ToArray());

        /// <summary>
        /// Converts vector fonts copied directly to the custom font directory. The caller refreshes
        /// the font list after conversion; already imported unchanged files reuse their atlas.
        /// </summary>
        internal void ImportInstalledVectorFonts()
        {
            try
            {
                foreach (string file in storage.GetFiles(string.Empty, "*"))
                {
                    string extension = Path.GetExtension(file);
                    if (string.Equals(extension, ".ttf", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(extension, ".otf", StringComparison.OrdinalIgnoreCase))
                        importFile(storage.GetFullPath(file));
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to enumerate installed vector fonts.");
            }
        }

        private void importFile(string path)
        {
            string extension = Path.GetExtension(path);
            if (!supported_extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) || !File.Exists(path))
                return;

            try
            {
                if (!string.Equals(extension, SpecialFontManager.FONT_EXTENSION, StringComparison.OrdinalIgnoreCase))
                {
                    VectorFontRasterizer.Import(path, storage);
                    return;
                }

                BitmapFont font = BitmapFont.FromFile(path);

                int pageCount = font.Pages.Count;

                if (pageCount <= 0)
                {
                    Logger.Log($"Skipping dropped font '{path}': no texture pages defined.", LoggingTarget.Runtime, LogLevel.Error);
                    return;
                }

                string sourceDirectory = Path.GetDirectoryName(path) ?? string.Empty;
                string fileName = Path.GetFileName(path);
                string baseName = Path.GetFileNameWithoutExtension(fileName);
                int pageNumberWidth = (pageCount - 1).ToString().Length;

                var pages = new List<(string Source, string Destination)>(pageCount);

                foreach (int page in font.Pages.Keys.OrderBy(p => p))
                {
                    string canonicalPage = $"{baseName}_{page.ToString().PadLeft(pageNumberWidth, '0')}.png";
                    string? sourcePage = findPageSource(sourceDirectory, font, page, fileName, baseName, pageNumberWidth);

                    if (sourcePage == null)
                    {
                        Logger.Log($"Skipping dropped font '{fileName}': texture page {page} is missing.", LoggingTarget.Runtime, LogLevel.Error);
                        return;
                    }

                    pages.Add((sourcePage, canonicalPage));
                }

                copyFile(path, Path.GetFileNameWithoutExtension(fileName) + SpecialFontManager.FONT_EXTENSION);

                foreach (var (source, destination) in pages)
                    copyFile(source, destination);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, $"Failed to import font '{path}'.");
            }
        }

        private void copyFile(string sourcePath, string destinationName)
        {
            string destinationPath = storage.GetFullPath(destinationName, true);

            if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destinationPath), StringComparison.Ordinal))
                return;

            File.Copy(sourcePath, destinationPath, true);
        }

        private static string? findPageSource(string sourceDirectory, BitmapFont font, int page, string fontFile, string baseName, int pageNumberWidth)
        {
            string number = page.ToString();
            string padded = number.PadLeft(pageNumberWidth, '0');

            var candidates = new List<string>();

            if (font.Pages.TryGetValue(page, out string? declared) && !string.IsNullOrWhiteSpace(declared))
            {
                string normalised = declared.Replace('\\', '/');
                candidates.Add(normalised);
                candidates.Add(Path.GetFileName(normalised));
            }

            candidates.Add($"{baseName}_{padded}.png");
            candidates.Add($"{baseName}_{number}.png");
            candidates.Add($"{fontFile}_{padded}.png");
            candidates.Add($"{fontFile}_{number}.png");

            if (page == 0)
                candidates.Add($"{baseName}.png");

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                string relative = candidate.Replace('\\', '/').TrimStart('/');

                if (relative.Split('/').Any(part => part == ".."))
                    continue;

                string fullPath = Path.Combine(sourceDirectory, relative);

                if (File.Exists(fullPath))
                    return fullPath;
            }

            return null;
        }
    }
}
