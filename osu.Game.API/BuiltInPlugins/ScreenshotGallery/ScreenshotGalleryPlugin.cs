// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Development;
using osu.Game.API.Plugins;
using osu.Game.Overlays.Toolbar;

namespace osu.Game.API.BuiltInPlugins.ScreenshotGallery
{
    internal sealed class ScreenshotGalleryPlugin : PluginBase
    {
        private ScreenshotGalleryOverlay? overlay;
        private IDisposable? overlayRegistration;
        private IDisposable? toolbarRegistration;

        public override void Load(PluginContext context)
        {
            if (context.Services.Game is not { } game || context.Toolbar is not { } toolbar)
                throw new InvalidOperationException("Screenshot Gallery requires the game and toolbar services.");

            overlay = new ScreenshotGalleryOverlay();
            overlayRegistration = game.RegisterExternalOverlay(overlay, singleDisplay: true);
            toolbarRegistration = toolbar.RegisterWidget(new ToolbarWidgetDefinition("gallery", "Screenshot Gallery", ToolbarGroup.End,
                _ => new ToolbarOverlayToggleButton { StateContainer = overlay }));
        }

        public override void Unload()
        {
            try
            {
                toolbarRegistration?.Dispose();
            }
            finally
            {
                toolbarRegistration = null;

                try
                {
                    if (overlayRegistration == null)
                        overlay?.Dispose();
                    else if (ThreadSafety.IsUpdateThread)
                        overlay?.Hide();
                }
                finally
                {
                    // The host schedules removal and disposes the overlay on the update thread.
                    overlayRegistration?.Dispose();
                    overlayRegistration = null;
                    overlay = null;
                }
            }
        }
    }
}
