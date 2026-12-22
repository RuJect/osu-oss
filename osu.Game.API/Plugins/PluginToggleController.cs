// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Applies plugin enabled-state changes, respecting each plugin's runtime load/unload capabilities.
    /// Must be used on the update thread.
    /// </summary>
    internal sealed class PluginToggleController
    {
        private readonly PluginHost host;
        private readonly PluginSettingsStore settings;
        private readonly Action<PluginManifest> requestLoad;

        public PluginToggleController(PluginHost host, PluginSettingsStore settings, Action<PluginManifest> requestLoad)
        {
            this.host = host;
            this.settings = settings;
            this.requestLoad = requestLoad;
        }

        public PluginToggleResult SetEnabled(PluginManifest manifest, bool enabled)
        {
            if (settings.IsEnabled(manifest) == enabled)
                return PluginToggleResult.AlreadyInState;

            settings.SetEnabled(manifest.Id, enabled);

            LoadedPlugin? loaded = host.GetLoaded(manifest.Id);

            if (enabled)
            {
                if (loaded is { State: PluginState.Running })
                {
                    loaded.Context.Mods.Scope.Reactivate();
                    return PluginToggleResult.Applied;
                }

                if (!manifest.CanLoadAtRuntime)
                    return PluginToggleResult.RestartRequired;

                if (loaded != null)
                    host.Unload(loaded, () => requestLoadIfEnabled(manifest));
                else
                    requestLoad(manifest);
                return PluginToggleResult.Pending;
            }

            if (loaded == null)
                return PluginToggleResult.Applied;

            // A failed instance can always be cleaned up, even if the plugin does not normally
            // support being unloaded at runtime.
            if (loaded.State == PluginState.Error)
            {
                host.Unload(loaded);
                return PluginToggleResult.Applied;
            }

            if (!manifest.CanUnloadAtRuntime)
            {
                loaded.Context.Mods.Scope.Deactivate();
                return PluginToggleResult.RestartRequired;
            }

            host.Unload(loaded);
            return PluginToggleResult.Applied;
        }

        private void requestLoadIfEnabled(PluginManifest manifest)
        {
            if (settings.IsEnabled(manifest))
                requestLoad(manifest);
        }

        public PluginToggleResult Reload(PluginManifest manifest)
        {
            if (!settings.IsEnabled(manifest))
                return PluginToggleResult.AlreadyInState;

            LoadedPlugin? loaded = host.GetLoaded(manifest.Id);

            if (loaded != null && !manifest.CanUnloadAtRuntime)
                return PluginToggleResult.RestartRequired;

            if (!manifest.CanLoadAtRuntime)
                return PluginToggleResult.RestartRequired;

            if (loaded != null)
                host.Unload(loaded, () => requestLoadIfEnabled(manifest));
            else
                requestLoad(manifest);
            return PluginToggleResult.Pending;
        }
    }
}
