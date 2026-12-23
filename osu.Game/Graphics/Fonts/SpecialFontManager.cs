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
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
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

        private const float default_font_scale = 100;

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

        private static readonly ConcurrentDictionary<string, BitmapFont>? framework_font_cache;

        static SpecialFontManager()
        {
            try
            {
                FieldInfo? cacheField = typeof(GlyphStore).GetField("font_cache", BindingFlags.NonPublic | BindingFlags.Static);
                framework_font_cache = cacheField?.GetValue(null) as ConcurrentDictionary<string, BitmapFont>;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not access the framework font cache; text-based .fnt files may fail to load.");
            }
        }

        private readonly Storage storage;
        private readonly FontStore fontStore;
        private readonly IRenderer renderer;
        private readonly ResourceStore<byte[]> resourceStore;
        private readonly Storage? builtInStorage;
        private readonly ResourceStore<byte[]>? builtInResources;
        private readonly object sync = new object();
        private readonly HashSet<string> failedBuiltIns = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, RegisteredFont> registeredFonts = new Dictionary<string, RegisteredFont>(StringComparer.Ordinal);
        private readonly Dictionary<string, SpecialFontInfo> fonts = new Dictionary<string, SpecialFontInfo>(StringComparer.Ordinal);

        /// <summary>
        /// Invoked after the available font list has changed.
        /// </summary>
        public event Action? FontsChanged;

        /// <summary>
        /// The currently available fonts, sorted by display name. Call Get to resolve a built-in face before rendering.
        /// </summary>
        public IReadOnlyList<SpecialFontInfo> Fonts { get; private set; } = Array.Empty<SpecialFontInfo>();

        public SpecialFontManager(Storage storage, FontStore fontStore, IRenderer renderer, bool includeBuiltInFonts = false)
        {
            this.storage = storage;
            this.fontStore = fontStore;
            this.renderer = renderer;
            resourceStore = new ResourceStore<byte[]>(new StorageBackedResourceStore(storage));

            if (includeBuiltInFonts)
            {
                builtInStorage = storage.GetStorageForDirectory("builtin-cache");
                builtInResources = new ResourceStore<byte[]>(new StorageBackedResourceStore(builtInStorage));
            }
        }

        /// <summary>
        /// Rescans the font folder, registering any newly discovered fonts.
        /// </summary>
        public void Refresh()
        {
            lock (sync)
            {
                fonts.Clear();
                failedBuiltIns.Clear();

                try
                {
                    foreach (string file in storage.GetFiles(string.Empty, "*")
                                                       .Where(f => string.Equals(Path.GetExtension(f), FONT_EXTENSION, StringComparison.OrdinalIgnoreCase)))
                    {
                        try
                        {
                            if (tryRegister(storage, resourceStore, file, out SpecialFontInfo? info) && info != null)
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

                if (builtInStorage != null)
                {
                    foreach (var entry in BuiltInFontCatalog.Entries)
                    {
                        fonts[entry.Id] = registeredFonts.TryGetValue(entry.Id, out var registration)
                            ? registration.Info
                            : new SpecialFontInfo(entry.Id, string.Empty, entry.Name, string.Empty, 0);
                    }
                }

                foreach (string removedId in registeredFonts.Keys.Where(id => !fonts.ContainsKey(id)).ToArray())
                    removeRegistration(removedId);

                Fonts = fonts.Values.OrderBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            }

            FontsChanged?.Invoke();
        }

        /// <summary>
        /// Whether <paramref name="id"/> refers to the default font or an available custom font.
        /// </summary>
        public bool IsAvailable(string? id)
        {
            lock (sync)
                return id == SpecialFontConfiguration.DEFAULT_FONT || (id != null && fonts.ContainsKey(id));
        }

        public SpecialFontInfo? Get(string? id)
        {
            lock (sync)
            {
                if (id == null || !fonts.TryGetValue(id, out var info))
                    return null;

                if (info.PageCount > 0)
                    return info;

                if (builtInStorage == null || builtInResources == null || failedBuiltIns.Contains(id))
                    return null;

                var entry = BuiltInFontCatalog.Entries.FirstOrDefault(e => e.Id == id);
                if (entry == null)
                    return null;

                try
                {
                    using var input = entry.Open();
                    string file = VectorFontRasterizer.Import(input, entry.Slug, builtInStorage);
                    if (tryRegister(builtInStorage, builtInResources, file, out var resolved, entry.Id, entry.Name) && resolved != null)
                    {
                        fonts[id] = resolved;
                        Fonts = fonts.Values.OrderBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
                        return resolved;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, $"Failed to load built-in font '{entry.Name}'.");
                }

                // Avoid repeating a failed conversion on every text drawable. Refresh allows retry.
                failedBuiltIns.Add(id);
                return null;
            }
        }

        public string GetDisplayName(string? id)
        {
            if (string.IsNullOrEmpty(id) || id == SpecialFontConfiguration.DEFAULT_FONT)
                return SpecialFontConfiguration.DEFAULT_FONT;

            lock (sync)
                return fonts.TryGetValue(id, out SpecialFontInfo? info) ? info.DisplayName : id;
        }

        /// <summary>
        /// Returns a font usage which renders <paramref name="id"/> using its own typeface.
        /// </summary>
        public FontUsage GetPreviewFont(string? id)
        {
            return Get(id) is { } info ? OsuFont.Default.With(family: info.RenderFamily) : OsuFont.Default;
        }

        private bool tryRegister(Storage storage, ResourceStore<byte[]> resources, string file, out SpecialFontInfo? info, string? builtInId = null, string? builtInName = null)
        {
            info = null;

            string baseName = Path.GetFileNameWithoutExtension(file);
            if (string.IsNullOrEmpty(baseName))
                return false;

            string id = builtInId ?? createId(baseName);

            // Multiple files can resolve to the same family name (for example differently-cased extensions).
            // Register the family only once.
            if (builtInId == null && fonts.ContainsKey(id))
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
            string definitionHash;

            using (Stream? stream = storage.GetStream(file))
            {
                if (stream == null)
                    return false;

                definitionHash = stream.ComputeMD5Hash();
                stream.Position = 0;
                font = BitmapFont.FromStream(stream, false);
            }

            int pageCount = font.Pages.Count;
            if (pageCount <= 0)
            {
                Logger.Log($"Skipping custom font '{file}': no texture pages defined.", LoggingTarget.Runtime, LogLevel.Error);
                return false;
            }

            int pageNumberWidth = (pageCount - 1).ToString(CultureInfo.InvariantCulture).Length;

            var revision = new StringBuilder(definitionHash);

            foreach (int page in font.Pages.Keys.OrderBy(p => p))
            {
                string canonicalPage = $"{baseName}_{page.ToString(CultureInfo.InvariantCulture).PadLeft(pageNumberWidth, '0')}.png";

                if (!storage.Exists(canonicalPage))
                {
                    string? sourcePage = findPageSource(storage, font, page, file, baseName, pageNumberWidth);

                    if (sourcePage == null)
                    {
                        Logger.Log($"Skipping custom font '{file}': texture page {page} is missing.", LoggingTarget.Runtime, LogLevel.Error);
                        return false;
                    }

                    using Stream? input = storage.GetStream(sourcePage);
                    if (input == null)
                        return false;

                    using Stream output = storage.CreateFileSafely(canonicalPage);
                    input.CopyTo(output);
                }

                using Stream? atlasPage = storage.GetStream(canonicalPage);
                if (atlasPage == null)
                    return false;

                revision.Append(atlasPage.ComputeMD5Hash());
            }

            // The public ID stays stable for saved settings. The renderer caches glyph lookups
            // by family, so replacing either the metrics or the atlas needs a new lookup key.
            string renderFamily = $"{id}-r{revision.ToString().ComputeMD5Hash()}";

            if (registeredFonts.TryGetValue(id, out var previous) && previous.Info.RenderFamily == renderFamily)
            {
                info = previous.Info;
                return true;
            }

            // The framework parses .fnt as binary. Prime its cache so text/XML definitions also work.
            if (framework_font_cache != null)
                framework_font_cache[definitionHash] = font;

            // Match the optical proportions of the stock interface without resampling the atlas.
            var metrics = getInterfaceMetrics(font);
            var scaledStore = new FontStore(renderer, null, metrics.Scale);
            fontStore.AddStore(scaledStore);

            try
            {
                registerAliases(resources, scaledStore, baseName, renderFamily, metrics.VerticalOffset);
            }
            catch
            {
                fontStore.RemoveStore(scaledStore);
                scaledStore.Dispose();
                throw;
            }

            removeRegistration(id);
            string displayName = builtInName ?? (string.IsNullOrWhiteSpace(font.Info?.Face) ? baseName : font.Info.Face.Trim());
            info = new SpecialFontInfo(id, renderFamily, displayName, file, pageCount);
            registeredFonts.Add(id, new RegisteredFont(info, scaledStore));
            Logger.Log($"Loaded custom font '{displayName}' ({file}).", LoggingTarget.Runtime, LogLevel.Debug);
            return true;
        }

        private static string? findPageSource(Storage storage, BitmapFont font, int page, string fontFile, string baseName, int pageNumberWidth)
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

        // Torus-Regular has a 56px capital H and an 84px baseline in its 100px line box.
        // Match that cap height, then constrain the entire atlas to the line box.
        // Partial fonts without a representative capital keep their authored metrics.
        private static (float Scale, float VerticalOffset) getInterfaceMetrics(BitmapFont font)
        {
            float lineHeight = font.Common.LineHeight > 0 ? font.Common.LineHeight : default_font_scale;

            if (!font.Characters.TryGetValue('H', out var capital) || capital.Height <= 0 || capital.Width <= 0)
                return (lineHeight, 0);

            var visible = font.Characters.Values.Where(g => g.Width > 0 && g.Height > 0).ToArray();
            float top = visible.Min(g => g.YOffset);
            float bottom = visible.Max(g => g.YOffset + g.Height);

            const float target_cap_height = 0.56f;
            const float target_baseline = 0.84f;

            // Limit enlargement of decorative faces with unusually short capitals.
            float scale = Math.Max(Math.Max(lineHeight * 0.8f, capital.Height / target_cap_height), bottom - top);
            float offset = Math.Clamp(target_baseline * scale - font.Common.Base, -top, Math.Max(-top, scale - bottom));
            return (scale, offset);
        }

        private static void registerAliases(ResourceStore<byte[]> resources, FontStore store, string assetName, string id, float verticalOffset)
        {
            addAlias(resources, store, assetName, id, verticalOffset);

            foreach (string weight in weights)
            {
                addAlias(resources, store, assetName, $"{id}-{weight}", verticalOffset);
                addAlias(resources, store, assetName, $"{id}-{weight}Italic", verticalOffset);
            }

            addAlias(resources, store, assetName, $"{id}-Italic", verticalOffset);
        }

        private static void addAlias(ResourceStore<byte[]> resources, FontStore store, string assetName, string alias, float verticalOffset)
        {
            var glyphs = new AliasedGlyphStore(resources, assetName, alias, verticalOffset);
            store.AddTextureSource(glyphs);

            // The framework queues loads on registration. An early lookup would cache a miss.
            glyphs.LoadFontAsync().GetAwaiter().GetResult();
        }

        private void removeRegistration(string id)
        {
            if (!registeredFonts.Remove(id, out var registration))
                return;

            fontStore.RemoveStore(registration.Store);
            registration.Store.Dispose();
        }

        private record RegisteredFont(SpecialFontInfo Info, FontStore Store);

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
