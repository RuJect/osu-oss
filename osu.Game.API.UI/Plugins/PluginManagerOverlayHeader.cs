// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays;

namespace osu.Game.API.UI.Plugins
{
    /// <summary>Standard osu! fullscreen overlay header for the plugin manager.</summary>
    public partial class PluginManagerOverlayHeader : OverlayHeader
    {
        protected override OverlayTitle CreateTitle() => new PluginManagerTitle();

        private partial class PluginManagerTitle : OverlayTitle
        {
            public PluginManagerTitle()
            {
                Title = "Plugins";
                Description = "Manage installed plugins";
                Icon = FontAwesome.Solid.Plug;
            }
        }
    }
}
