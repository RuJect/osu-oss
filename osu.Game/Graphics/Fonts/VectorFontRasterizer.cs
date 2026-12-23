// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using osu.Framework.Platform;
using SharpFNT;
using SkiaSharp;

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// Converts one vector font face into the same local bitmap assets used by the BMFont importer.
    /// </summary>
    internal static class VectorFontRasterizer
    {
        private const int max_source_size = 16 * 1024 * 1024;
        private const int line_height = 100;
        private const int atlas_size = 1024;
        private const int max_pages = 8;
        private const int glyph_padding = 1;
        private const int max_glyph_size = 512;

        private static readonly (int First, int Last)[] ranges =
        {
            (0x0020, 0x007e), // ASCII
            (0x00a0, 0x024f), // Latin-1 Supplement and Latin Extended A/B
            (0x0400, 0x052f), // Cyrillic and Cyrillic Supplement
            (0x2000, 0x206f), // General Punctuation
            (0x20a0, 0x20cf), // Currency Symbols
            (0x2116, 0x2116), // Numero sign
        };

        internal static string Import(string path, Storage storage)
        {
            using var stream = File.OpenRead(path);
            return Import(stream, Path.GetFileNameWithoutExtension(path), storage);
        }

        internal static string Import(Stream stream, string name, Storage storage)
        {
            if (stream.Length is < 12 or > max_source_size)
                throw new InvalidDataException("A vector font must be between 12 bytes and 16 MiB.");

            byte[] bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);

            var signature = bytes.AsSpan(0, 4);
            if (!signature.SequenceEqual("\0\u0001\0\0"u8) && !signature.SequenceEqual("OTTO"u8) && !signature.SequenceEqual("true"u8))
                throw new InvalidDataException("Not a TrueType or OpenType font face.");

            string sourceName = sanitiseFileName(name);
            string hash = Convert.ToHexString(SHA256.HashData(bytes).AsSpan(0, 8)).ToLowerInvariant();
            string stem = $"vector-{sourceName}-{hash}";
            string definitionFile = stem + SpecialFontManager.FONT_EXTENSION;

            // The input content determines the names, so another version of the same source cannot
            // replace the textures behind an existing font. Publish the descriptor only after the pages.
            if (hasCompleteAtlas(storage, definitionFile, stem))
                return definitionFile;

            string staging = storage.GetFullPath($".font-import-{Guid.NewGuid():N}");
            Directory.CreateDirectory(staging);

            try
            {
                rasterize(bytes, sourceName, stem, staging);
                foreach (string page in Directory.EnumerateFiles(staging, "*.png"))
                    File.Move(page, storage.GetFullPath(Path.GetFileName(page), true), true);

                File.Move(Path.Combine(staging, definitionFile), storage.GetFullPath(definitionFile, true), true);
            }
            finally
            {
                Directory.Delete(staging, true);
            }

            return definitionFile;
        }

        private static bool hasCompleteAtlas(Storage storage, string definitionFile, string stem)
        {
            if (!storage.Exists(definitionFile))
                return false;

            try
            {
                using var stream = storage.GetStream(definitionFile);
                if (stream == null || stream.Length is < 4 or > 32_768)
                    return false;

                var font = BitmapFont.FromStream(stream, true);
                return font.Common.LineHeight == line_height && font.Pages.Count is > 0 and <= max_pages
                       && Enumerable.Range(0, font.Pages.Count).All(page => storage.Exists($"{stem}_{page}.png"));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void rasterize(byte[] bytes, string sourceName, string fileStem, string staging)
        {
            using var data = SKData.CreateCopy(bytes);
            using var typeface = SKTypeface.FromData(data) ?? throw new InvalidDataException("Invalid vector font.");
            using var font = new SKFont(typeface, line_height)
            {
                Edging = SKFontEdging.Antialias,
                Hinting = SKFontHinting.None,
            };
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            using var page = new SKBitmap(atlas_size, atlas_size, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(page);

            // Preserve each face's ascent/descent ratio, but use the framework's conventional
            // 100 pixels per UI line so metrics and texture scale agree.
            float metricsHeight = font.Metrics.Descent - font.Metrics.Ascent;
            if (!float.IsFinite(metricsHeight) || metricsHeight < 1)
                throw new InvalidDataException("Invalid vector font vertical metrics.");

            font.Size *= line_height / metricsHeight;
            float ascent = -font.Metrics.Ascent;
            if (!float.IsFinite(ascent) || ascent <= 0 || ascent > line_height)
                throw new InvalidDataException("Invalid vector font ascent.");

            int baseline = (int)MathF.Round(ascent);
            int pageIndex = 0;
            int x = 0;
            int y = 0;
            int rowHeight = 0;
            int visibleGlyphs = 0;
            var characters = new List<string>();

            canvas.Clear(SKColors.Transparent);

            foreach (var range in ranges)
            {
                for (int codepoint = range.First; codepoint <= range.Last; codepoint++)
                {
                    if (font.GetGlyph(codepoint) == 0)
                        continue;

                    string character = ((char)codepoint).ToString();
                    float advance = font.MeasureText(character, out SKRect bounds, paint);

                    if (!float.IsFinite(advance) || advance < 0 || advance > max_glyph_size
                        || !isBounded(bounds.Left) || !isBounded(bounds.Top) || !isBounded(bounds.Right) || !isBounded(bounds.Bottom))
                        throw new InvalidDataException("A vector font glyph has invalid or excessive dimensions.");

                    int glyphAdvance = (int)MathF.Round(advance);

                    if (bounds.Width <= 0 || bounds.Height <= 0)
                    {
                        characters.Add(FormattableString.Invariant($"char id={codepoint} x=0 y=0 width=0 height=0 xoffset=0 yoffset=0 xadvance={glyphAdvance} page=0 chnl=15"));
                        continue;
                    }

                    int left = (int)MathF.Floor(bounds.Left) - glyph_padding;
                    int top = (int)MathF.Floor(bounds.Top) - glyph_padding;
                    int width = (int)MathF.Ceiling(bounds.Right) - left + glyph_padding;
                    int height = (int)MathF.Ceiling(bounds.Bottom) - top + glyph_padding;

                    if (width > max_glyph_size || height > max_glyph_size)
                        throw new InvalidDataException("A vector font glyph exceeds the maximum atlas glyph size.");

                    if (x + width > atlas_size)
                    {
                        x = 0;
                        y += rowHeight;
                        rowHeight = 0;
                    }

                    if (y + height > atlas_size)
                    {
                        savePage(pageIndex++);
                        if (pageIndex >= max_pages)
                            throw new InvalidDataException("The vector font requires too many atlas pages.");

                        x = 0;
                        y = 0;
                        rowHeight = 0;
                        canvas.Clear(SKColors.Transparent);
                    }

                    canvas.DrawText(character, x - left, y - top, SKTextAlign.Left, font, paint);

                    characters.Add(FormattableString.Invariant(
                        $"char id={codepoint} x={x} y={y} width={width} height={height} xoffset={left} yoffset={baseline + top} xadvance={glyphAdvance} page={pageIndex} chnl=15"));
                    visibleGlyphs++;
                    x += width;
                    rowHeight = Math.Max(rowHeight, height);
                }
            }

            if (visibleGlyphs == 0)
                throw new InvalidDataException("The vector font does not contain any supported visible glyphs.");

            savePage(pageIndex);
            int pageCount = pageIndex + 1;
            string face = string.Concat(typeface.FamilyName.Where(c => !char.IsControl(c) && c != '"')).Trim();
            if (string.IsNullOrEmpty(face))
                face = sourceName;

            var descriptor = new StringBuilder();
            descriptor.AppendLine(CultureInfo.InvariantCulture,
                $"info face=\"{face}\" size={line_height} bold=0 italic=0 charset=\"\" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=0,0 outline=0");
            descriptor.AppendLine(CultureInfo.InvariantCulture,
                $"common lineHeight={line_height} base={baseline} scaleW={atlas_size} scaleH={atlas_size} pages={pageCount} packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4");

            for (int i = 0; i < pageCount; i++)
                descriptor.AppendLine(CultureInfo.InvariantCulture, $"page id={i} file=\"{pageName(i)}\"");

            descriptor.AppendLine(CultureInfo.InvariantCulture, $"chars count={characters.Count}");
            foreach (string character in characters)
                descriptor.AppendLine(character);

            // Write the binary variant supported directly by the framework glyph loader.
            using var source = new MemoryStream(Encoding.UTF8.GetBytes(descriptor.ToString()));
            BitmapFont bitmapFont = BitmapFont.FromStream(source, false);
            using var output = File.Create(Path.Combine(staging, fileStem + SpecialFontManager.FONT_EXTENSION));
            using var writer = new BinaryWriter(output);
            bitmapFont.WriteBinary(writer);

            string pageName(int index) => FormattableString.Invariant($"{fileStem}_{index}.png");

            void savePage(int index)
            {
                canvas.Flush();
                using var image = SKImage.FromBitmap(page);
                using var png = image.Encode(SKEncodedImageFormat.Png, 100) ?? throw new IOException("Could not encode the font atlas.");
                using var stream = File.Create(Path.Combine(staging, pageName(index)));
                png.SaveTo(stream);
            }
        }

        private static bool isBounded(float value) => float.IsFinite(value) && Math.Abs(value) <= max_glyph_size;

        private static string sanitiseFileName(string name)
        {
            string safe = string.Concat(name.Take(48).Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_')).Trim('_');
            return safe.Length > 0 ? safe : "font";
        }
    }
}
