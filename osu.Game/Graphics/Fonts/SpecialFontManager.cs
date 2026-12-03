// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Graphics;
using SharpFNT;

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// Discovers user-provided BMFont (<c>.fnt</c> + PNG atlas) fonts and registers them with the game's
    /// <see cref="FontStore"/> under unique family names.
    /// </summary>
    public sealed class SpecialFontManager
    {
        public const string FONT_EXTENSION = ".fnt";

        private const string internal_prefix = "osuoss";

        private static readonly string[] weights =
        {
            "Light",
            "Regular",
            "Medium",
            "SemiBold",
            "Bold",
            "Black",
        };

        private static readonly ConcurrentDictionary<string, BitmapFont>? frameworkFontCache;

        static SpecialFontManager()
        {
            try
            {
                FieldInfo? cacheField = typeof(GlyphStore).GetField("font_cache", BindingFlags.NonPublic | BindingFlags.Static);
                frameworkFontCache = cacheField?.GetValue(null) as ConcurrentDictionary<string, BitmapFont>;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not access the framework font cache; text-based .fnt files may fail to load.");
            }
        }

        private readonly Storage storage;
        private readonly FontStore fontStore;
        private readonly ResourceStore<byte[]> resourceStore;
        private readonly List<AliasedGlyphStore> registeredStores = new List<AliasedGlyphStore>();
        private readonly Dictionary<string, SpecialFontInfo> fonts = new Dictionary<string, SpecialFontInfo>(StringComparer.Ordinal);

        /// <summary>
        /// Invoked after the available font list has changed.
        /// </summary>
        public event Action? FontsChanged;

        /// <summary>
        /// The currently available fonts, sorted by display name.
        /// </summary>
        public IReadOnlyList<SpecialFontInfo> Fonts { get; private set; } = Array.Empty<SpecialFontInfo>();

        public SpecialFontManager(Storage storage, FontStore fontStore)
        {
            this.storage = storage;
            this.fontStore = fontStore;
            resourceStore = new ResourceStore<byte[]>(new StorageBackedResourceStore(storage));
        }

        /// <summary>
        /// Rescans the font folder, registering any newly discovered fonts.
        /// </summary>
        public void Refresh()
        {
            foreach (AliasedGlyphStore store in registeredStores)
                fontStore.RemoveTextureStore(store);

            registeredStores.Clear();
            fonts.Clear();

            try
            {
                foreach (string file in storage.GetFiles(string.Empty, "*")
                                                   .Where(f => string.Equals(Path.GetExtension(f), FONT_EXTENSION, StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        if (tryRegister(file, out SpecialFontInfo? info) && info != null)
                            fonts[info.Id] = info;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, $"Failed to load custom font '{file}'.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to enumerate the custom font folder.");
            }

            // Ensure fonts are fully parsed before any text can request glyphs. A glyph lookup performed
            // while the font is still loading is cached as a miss by the framework, which would leave the
            // custom font invisible until the game is restarted.
            foreach (AliasedGlyphStore store in registeredStores)
            {
                try
                {
                    ((IGlyphStore)store).LoadFontAsync().GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, $"Failed to load custom font '{((IGlyphStore)store).FontName}'.");
                }
            }

            Fonts = fonts.Values.OrderBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            FontsChanged?.Invoke();
        }

        /// <summary>
        /// Whether <paramref name="id"/> refers to the default font or an available custom font.
        /// </summary>
        public bool IsAvailable(string? id)
            => id == SpecialFontConfiguration.DEFAULT_FONT || (id != null && fonts.ContainsKey(id));

        public SpecialFontInfo? Get(string? id)
            => id != null && fonts.TryGetValue(id, out SpecialFontInfo? info) ? info : null;

        public string GetDisplayName(string? id)
        {
            if (string.IsNullOrEmpty(id) || id == SpecialFontConfiguration.DEFAULT_FONT)
                return SpecialFontConfiguration.DEFAULT_FONT;

            return fonts.TryGetValue(id, out SpecialFontInfo? info) ? info.DisplayName : id;
        }

        /// <summary>
        /// Returns a font usage which renders <paramref name="id"/> using its own typeface, for use in the font selector.
        /// </summary>
        public FontUsage GetPreviewFont(string? id)
        {
            if (string.IsNullOrEmpty(id) || id == SpecialFontConfiguration.DEFAULT_FONT || !fonts.ContainsKey(id))
                return OsuFont.Default;

            return OsuFont.Default.With(family: id);
        }

        private bool tryRegister(string file, out SpecialFontInfo? info)
        {
            info = null;

            string baseName = Path.GetFileNameWithoutExtension(file);
            if (string.IsNullOrEmpty(baseName))
                return false;

            string id = createId(baseName);

            // Multiple files can resolve to the same family name (for example differently-cased extensions).
            // Register the family only once.
            if (fonts.ContainsKey(id))
                return false;

            string normalisedFile = baseName + FONT_EXTENSION;

            if (!string.Equals(file, normalisedFile, StringComparison.Ordinal))
            {
                if (storage.Exists(normalisedFile))
                    file = normalisedFile;
                else
                {
                    try
                    {
                        storage.Move(file, normalisedFile);
                        file = normalisedFile;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, $"Could not normalise custom font file name '{file}'.");
                        return false;
                    }
                }
            }

            BitmapFont font;

            using (Stream? stream = storage.GetStream(file))
            {
                if (stream == null)
                    return false;

                font = BitmapFont.FromStream(stream, false);
            }

            int pageCount = font.Pages.Count;
            if (pageCount <= 0)
            {
                Logger.Log($"Skipping custom font '{file}': no texture pages defined.", LoggingTarget.Runtime, LogLevel.Error);
                return false;
            }

            int pageNumberWidth = (pageCount - 1).ToString(CultureInfo.InvariantCulture).Length;

            foreach (int page in font.Pages.Keys.OrderBy(p => p))
            {
                string canonicalPage = $"{baseName}_{page.ToString(CultureInfo.InvariantCulture).PadLeft(pageNumberWidth, '0')}.png";

                if (storage.Exists(canonicalPage))
                    continue;

                string? sourcePage = findPageSource(font, page, file, baseName, pageNumberWidth);

                if (sourcePage == null)
                {
                    Logger.Log($"Skipping custom font '{file}': texture page {page} is missing.", LoggingTarget.Runtime, LogLevel.Error);
                    return false;
                }

                using (Stream? input = storage.GetStream(sourcePage))
                {
                    if (input == null)
                    {
                        Logger.Log($"Skipping custom font '{file}': could not read texture page '{sourcePage}'.", LoggingTarget.Runtime, LogLevel.Error);
                        return false;
                    }

                    using (Stream output = storage.CreateFileSafely(canonicalPage))
                        input.CopyTo(output);
                }
            }

            // The framework always tries to parse .fnt assets as binary. Seed its static cache with the
            // parsed font so text/XML formatted files work without reimplementing the glyph store.
            if (frameworkFontCache != null)
            {
                using (Stream? source = storage.GetStream(file))
                {
                    if (source != null)
                        frameworkFontCache[source.ComputeMD5Hash()] = font;
                }
            }

            string displayName = string.IsNullOrWhiteSpace(font.Info?.Face) ? baseName : font.Info.Face.Trim();

            registerAliases(baseName, id);

            info = new SpecialFontInfo(id, displayName, file, pageCount);
            Logger.Log($"Loaded custom font '{displayName}' ({file}).", LoggingTarget.Runtime, LogLevel.Debug);
            return true;
        }

        private string? findPageSource(BitmapFont font, int page, string fontFile, string baseName, int pageNumberWidth)
        {
            string number = page.ToString(CultureInfo.InvariantCulture);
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

                string normalised = candidate.Replace('\\', '/').TrimStart('/');

                if (normalised.Split('/').Any(part => part == ".."))
                    continue;

                if (storage.Exists(normalised))
                    return normalised;
            }

            return null;
        }

        private void registerAliases(string assetName, string id)
        {
            addStore(assetName, id);

            foreach (string weight in weights)
            {
                addStore(assetName, $"{id}-{weight}");
                addStore(assetName, $"{id}-{weight}Italic");
            }

            addStore(assetName, $"{id}-Italic");
        }

        private void addStore(string assetName, string alias)
        {
            var store = new AliasedGlyphStore(resourceStore, assetName, alias);
            fontStore.AddTextureSource(store);
            registeredStores.Add(store);
        }

        private static string createId(string baseName)
        {
            string hash = baseName.ComputeMD5Hash().Substring(0, 8);
            return $"{internal_prefix}-{hash}-{sanitise(baseName)}";
        }

        private static string sanitise(string value)
        {
            var builder = new StringBuilder(value.Length);

            foreach (char c in value)
                builder.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');

            string result = builder.ToString().Trim('_');
            return result.Length == 0 ? "font" : result;
        }
    }
}
