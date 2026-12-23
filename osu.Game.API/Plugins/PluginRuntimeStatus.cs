// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.API.Plugins
{
    /// <summary>The user-facing runtime state of a discovered plugin.</summary>
    public enum PluginRuntimeStatus
    {
        /// <summary>The plugin is disabled and not loaded.</summary>
        Disabled,

        /// <summary>The plugin is enabled and a runtime load is queued or in progress.</summary>
        Pending,

        /// <summary>The plugin is enabled and currently running.</summary>
        Loaded,

        /// <summary>The saved state cannot be applied until the game is restarted.</summary>
        RestartRequired,

        /// <summary>The plugin is enabled but failed to load.</summary>
        Error,

        /// <summary>Waiting for active gameplay or background mod use to finish.</summary>
        Unloading,
    }
}
