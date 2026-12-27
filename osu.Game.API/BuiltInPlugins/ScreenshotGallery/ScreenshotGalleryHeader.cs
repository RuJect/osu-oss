// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays;

namespace osu.Game.API.BuiltInPlugins.ScreenshotGallery
{
    internal partial class ScreenshotGalleryHeader : OverlayHeader
    {
        protected override OverlayTitle CreateTitle() => new GalleryTitle();

        private partial class GalleryTitle : OverlayTitle
        {
            public GalleryTitle()
            {
                Title = "Screenshots";
                Description = "Browse screenshots saved on this device";
                Icon = FontAwesome.Solid.Images;
            }
        }
    }
}
