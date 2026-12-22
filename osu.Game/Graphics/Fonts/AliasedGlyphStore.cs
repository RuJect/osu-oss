// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// A glyph store which serves a single font asset under an arbitrary family/weight alias.
    /// </summary>
    /// <remarks>
    /// <see cref="GlyphStore"/> derives the public <see cref="GlyphStore.FontName"/> from the asset name
    /// (which also determines texture page file names). This wrapper keeps the asset name pointing at the
    /// user-supplied files while exposing a unique alias which is matched by <see cref="FontStore"/>.
    /// </remarks>
    internal sealed class AliasedGlyphStore : RawCachingGlyphStore, IGlyphStore, IResourceStore<TextureUpload>
    {
        private readonly string originalName;
        private readonly string alias;
        private readonly float verticalOffset;

        private readonly object loadLock = new object();
        private Task? loadTask;

        public AliasedGlyphStore(ResourceStore<byte[]> store, string assetName, string alias, float verticalOffset = 0)
            : base(store, assetName)
        {
            originalName = base.FontName;
            this.alias = alias;
            this.verticalOffset = verticalOffset;
        }

        string IGlyphStore.FontName => alias;

        float? IGlyphStore.Baseline => base.Baseline + verticalOffset;

        CharacterGlyph? IGlyphStore.Get(char character)
        {
            var glyph = base.Get(character);

            if (glyph == null || verticalOffset == 0)
                return glyph;

            // Shift the baseline and the glyph together so descenders and bearings retain
            // their position relative to the baseline.
            return new CharacterGlyph(character, glyph.XOffset, glyph.YOffset + verticalOffset, glyph.XAdvance, glyph.Baseline + verticalOffset, this);
        }

        /// <remarks>
        /// <see cref="GlyphStore.LoadFontAsync"/> is not safe to call concurrently: it uses a non-atomic
        /// <c>fontLoadTask ??= ...</c> and completing the font twice throws. <see cref="FontStore"/> queues
        /// loads in the background as soon as a store is added, and <see cref="SpecialFontManager"/> also waits
        /// for loads to finish, so both paths must share a single task.
        /// </remarks>
        public new Task LoadFontAsync()
        {
            lock (loadLock)
                return loadTask ??= base.LoadFontAsync();
        }

        Task IGlyphStore.LoadFontAsync() => LoadFontAsync();

        private string mapName(string name)
        {
            string prefix = alias + "/";

            if (name.StartsWith(prefix, StringComparison.Ordinal))
                return string.Concat(originalName, "/", name.AsSpan(prefix.Length));

            return name;
        }

        private bool isEmptyGlyph(string name)
        {
            if (Font == null)
                return false;

            char character = name[^1];
            return Font.Characters.TryGetValue(character, out var glyph) && (glyph.Width == 0 || glyph.Height == 0);
        }

        private static TextureUpload createTransparentTexture()
            => new TextureUpload(new Image<Rgba32>(SixLabors.ImageSharp.Configuration.Default, 1, 1));

        TextureUpload IResourceStore<TextureUpload>.Get(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null!;

            if (isEmptyGlyph(name))
                return createTransparentTexture();

            return base.Get(mapName(name));
        }

        Task<TextureUpload> IResourceStore<TextureUpload>.GetAsync(string name, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(name))
                return Task.FromResult<TextureUpload>(null!);

            if (isEmptyGlyph(name))
                return Task.FromResult(createTransparentTexture());

            return base.GetAsync(mapName(name), cancellationToken);
        }

        IEnumerable<string> IResourceStore<TextureUpload>.GetAvailableResources()
        {
            string prefix = originalName + "/";

            return base.GetAvailableResources().Select(resource => resource.StartsWith(prefix, StringComparison.Ordinal)
                ? string.Concat(alias, "/", resource.AsSpan(prefix.Length))
                : resource);
        }
    }
}
