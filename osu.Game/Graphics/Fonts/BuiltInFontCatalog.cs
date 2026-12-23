// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;

namespace osu.Game.Graphics.Fonts
{
    internal static class BuiltInFontCatalog
    {
        private const string resource_prefix = "osu.Game.Resources.Fonts.BuiltIn.";

        public static IReadOnlyList<Entry> Entries { get; } = new[]
        {
            new Entry("monocraft", "Monocraft", "ttf"),
            new Entry("pixel-operator", "Pixel Operator", "ttf"),
            new Entry("braille-grid-hc", "Braille Grid HC", "otf"),
            new Entry("press-start-2p", "Press Start 2P", "ttf"),
            new Entry("tiny5", "Tiny5", "ttf"),
            new Entry("handjet", "Handjet", "ttf"),
            new Entry("rubik-glitch", "Rubik Glitch", "ttf"),
            new Entry("unbounded", "Unbounded", "ttf"),
            new Entry("comfortaa", "Comfortaa", "ttf"),
            new Entry("cormorant-garamond", "Cormorant Garamond", "ttf"),
        };

        internal record Entry(string Slug, string Name, string Extension)
        {
            public string Id => $"builtin-{Slug}";

            public Stream Open() => typeof(BuiltInFontCatalog).Assembly.GetManifestResourceStream($"{resource_prefix}{Slug}.{Extension}")
                                    ?? throw new InvalidOperationException($"Missing built-in font resource: {Slug}");
        }
    }
}
