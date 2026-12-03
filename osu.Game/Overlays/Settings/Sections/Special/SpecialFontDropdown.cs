// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Fonts;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    /// <summary>
    /// A font selector which previews each available font using its own typeface.
    /// </summary>
    public partial class SpecialFontDropdown : FormDropdown<string>
    {
        [Resolved(canBeNull: true)]
        private SpecialFontManager? fontManager { get; set; }

        [BackgroundDependencyLoader]
        private void load()
        {
            rebuildItems();

            if (fontManager != null)
                fontManager.FontsChanged += rebuildItems;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Current.BindValueChanged(selection => SetHeaderFont(GetItemFont(selection.NewValue)), true);
        }

        protected override LocalisableString GenerateItemText(string item)
            => fontManager?.GetDisplayName(item) ?? item;

        protected override FontUsage? GetItemFont(string item)
            => fontManager?.GetPreviewFont(item) ?? OsuFont.Default;

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && fontManager != null)
                fontManager.FontsChanged -= rebuildItems;

            base.Dispose(isDisposing);
        }

        private void rebuildItems()
        {
            string? current = Current.Value;

            var items = new List<string> { SpecialFontConfiguration.DEFAULT_FONT };

            if (fontManager != null)
                items.AddRange(fontManager.Fonts.Select(font => font.Id));

            // Keep the configured value selectable even if the font file is currently missing.
            if (!string.IsNullOrEmpty(current) && !items.Contains(current))
                items.Add(current);

            Items = items;
        }
    }
}
