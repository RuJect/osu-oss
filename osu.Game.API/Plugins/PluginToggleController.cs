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
            if (settings.IsEnabled(manifest.Id) == enabled)
                return PluginToggleResult.AlreadyInState;

            settings.SetEnabled(manifest.Id, enabled);

            LoadedPlugin? loaded = host.GetLoaded(manifest.Id);

            if (enabled)
            {
                if (loaded != null)
                    return PluginToggleResult.Applied;

                if (!manifest.CanLoadAtRuntime)
                    return PluginToggleResult.RestartRequired;

                requestLoad(manifest);
                return PluginToggleResult.Pending;
            }

            if (loaded == null)
                return PluginToggleResult.Applied;

            if (!manifest.CanUnloadAtRuntime)
                return PluginToggleResult.RestartRequired;

            host.Unload(loaded);
            return PluginToggleResult.Applied;
        }
    }
}
