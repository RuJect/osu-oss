// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.API.Plugins
{
    /// <summary>The outcome of changing a plugin's enabled state.</summary>
    public enum PluginToggleResult
    {
        /// <summary>The change was saved and applied immediately.</summary>
        Applied,

        /// <summary>The change was saved and a runtime load has been queued.</summary>
        Pending,

        /// <summary>The plugin was already in the requested state.</summary>
        AlreadyInState,

        /// <summary>The change was saved, but requires a restart to take effect.</summary>
        RestartRequired,

        /// <summary>The plugin was not found in the discovered plugin catalog.</summary>
        NotFound,
    }
}
