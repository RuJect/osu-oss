// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.API.Plugins;

namespace osu.Game.API.UI.Plugins
{
    /// <summary>
    /// Composition root for the plugin manager user interface. Constructed from
    /// <c>osu.Desktop/Program.cs</c> around <c>host.Run(game)</c>; wires the
    /// <see cref="PluginManagerOverlay"/> into the game once the plugin runtime has initialised.
    /// </summary>
    public class PluginManagerBootstrap : IDisposable
    {
        private readonly OsuGame game;
        private readonly PluginBootstrap plugins;

        private PluginManagerOverlay? overlay;
        private IDisposable? overlayRegistration;

        public PluginManagerBootstrap(OsuGame game, PluginBootstrap plugins)
        {
            this.game = game;
            this.plugins = plugins;

            if (game.IntegrityModeActive)
                return;

            plugins.Initialised += onInitialised;

            if (plugins.IsInitialised)
                onInitialised();
        }

        private void onInitialised()
        {
            if (game.IntegrityModeActive || overlay != null)
                return;

            overlay = new PluginManagerOverlay(plugins);
            overlayRegistration = game.RegisterExternalOverlay(overlay, singleDisplay: true);
            game.TogglePluginManager = toggle;
        }

        private void toggle() => overlay?.ToggleVisibility();

        public void Dispose()
        {
            plugins.Initialised -= onInitialised;

            if (game.TogglePluginManager == toggle)
                game.TogglePluginManager = null;

            overlayRegistration?.Dispose();
            overlayRegistration = null;
            overlay = null;
        }
    }
}
