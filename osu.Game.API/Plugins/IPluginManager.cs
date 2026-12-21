// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Read/write access to the discovered plugins for user-interface consumers.
    /// All members must be used on the update thread.
    /// </summary>
    public interface IPluginManager
    {
        /// <summary>Every discovered plugin, including disabled ones and the built-in system plugin.</summary>
        IReadOnlyList<PluginInfo> Plugins { get; }

        /// <summary>Whether background discovery has finished and every discovered plugin has been activated.</summary>
        bool IsDiscoveryComplete { get; }

        /// <summary>Raised on the update thread when the plugin list or a plugin's state changes.</summary>
        event Action? PluginsChanged;

        /// <summary>Saves a new enabled state and applies it if the plugin supports runtime changes.</summary>
        PluginToggleResult SetEnabled(string id, bool enabled);

        /// <summary>Reloads a plugin at runtime when it supports both unloading and loading.</summary>
        PluginToggleResult Reload(string id);

        Drawable? CreateSettings(string id);
    }
}
