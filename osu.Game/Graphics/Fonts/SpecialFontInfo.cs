// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// Describes a custom BMFont (<c>.fnt</c> + PNG atlas) discovered in the user's font folder.
    /// </summary>
    public sealed class SpecialFontInfo
    {
        /// <summary>
        /// The stable font ID stored in configuration.
        /// </summary>
        public string Id { get; }

        /// <summary>The renderer family for this version of the font assets. Empty for an unloaded built-in catalog entry.</summary>
        public string RenderFamily { get; }

        /// <summary>
        /// The human-readable name shown in the settings UI.
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// The font definition file name, relative to the font storage root.
        /// </summary>
        public string FileName { get; }

        /// <summary>
        /// The number of texture pages the font requires. Zero for an unloaded built-in catalog entry.
        /// </summary>
        public int PageCount { get; }

        public SpecialFontInfo(string id, string renderFamily, string displayName, string fileName, int pageCount)
        {
            Id = id;
            RenderFamily = renderFamily;
            DisplayName = displayName;
            FileName = fileName;
            PageCount = pageCount;
        }
    }
}
