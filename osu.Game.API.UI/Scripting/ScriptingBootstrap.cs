// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;

namespace osu.Game.API.UI.Scripting
{
    /// <summary>
    /// Composition root for the scripting subsystem's user interface. Wires the
    /// <see cref="ScriptingConsoleOverlay"/> into the game once the runtime has initialised.
    /// </summary>
    public class ScriptingBootstrap : IDisposable
    {
        private static readonly Logger logger = Logger.GetLogger("scripts");

        private readonly ScriptingLoader? loader;
        private readonly OsuGame game;
        private readonly PluginBootstrap pluginBootstrap;

        private ScriptingConsoleOverlay? overlay;
        private IDisposable? overlayRegistration;
        private IBindable<bool>? scriptingEnabled;
        private ScriptManager? manager;

        public ScriptManager? Manager => manager;

        /// <summary>
        /// Constructed around the same <see cref="PluginBootstrap"/> that owns the system plugin. The
        /// two may be constructed in either order; the loader observes the bootstrap's lifecycle events.
        /// </summary>
        public ScriptingBootstrap(OsuGame game, PluginBootstrap pluginBootstrap)
        {
            this.game = game;
            this.pluginBootstrap = pluginBootstrap;

            if (pluginBootstrap.IntegrityModeActive)
                return;

            loader = new ScriptingLoader(pluginBootstrap);
            loader.Initialised += onInitialised;

            if (loader.Manager != null)
                onInitialised(loader.Manager);
        }

        private void onInitialised(ScriptManager scriptManager)
        {
            if (game.IntegrityModeActive)
                return;

            manager = scriptManager;

            var enabled = pluginBootstrap.ScriptingEnabledBindable;

            if (!ReferenceEquals(scriptingEnabled, enabled))
            {
                if (scriptingEnabled != null)
                    scriptingEnabled.ValueChanged -= onScriptingEnabledChanged;
                scriptingEnabled = enabled;
                if (scriptingEnabled != null)
                {
                    scriptingEnabled.ValueChanged += onScriptingEnabledChanged;
                    updateOverlay();
                }
            }
            else
                updateOverlay();
        }

        private void onScriptingEnabledChanged(ValueChangedEvent<bool> _) => updateOverlay();

        private void updateOverlay()
        {
            if (game.IntegrityModeActive || manager == null || !pluginBootstrap.IsScriptingEnabled)
            {
                removeOverlay();
                return;
            }

            if (overlay != null)
                return;

            overlay = new ScriptingConsoleOverlay(manager);
            overlayRegistration = game.RegisterExternalOverlay(overlay, singleDisplay: OperatingSystem.IsAndroid());
            game.ToggleScriptingConsole = toggle;
        }

        private void removeOverlay()
        {
            if (overlayRegistration == null && overlay == null && game.ToggleScriptingConsole == null)
                return;

            if (game.ToggleScriptingConsole == toggle)
                game.ToggleScriptingConsole = null;

            IDisposable? registration = overlayRegistration;
            overlayRegistration = null;
            overlay = null;

            if (registration == null)
                return;

            try
            {
                registration.Dispose();
            }
            catch (Exception e)
            {
                logger.Add($"failed to remove scripting console: {e.Message}", LogLevel.Error);
            }
        }

        private void toggle() => overlay?.ToggleVisibility();

        public void Dispose()
        {
            loader?.Initialised -= onInitialised;
            if (scriptingEnabled != null)
                scriptingEnabled.ValueChanged -= onScriptingEnabledChanged;
            scriptingEnabled = null;

            try
            {
                removeOverlay();
            }
            finally
            {
                manager = null;
                loader?.Dispose();
            }
        }
    }
}
