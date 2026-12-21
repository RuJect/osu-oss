// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.API.Plugins
{
    /// <summary>A snapshot of a discovered plugin and its current state, suitable for display.</summary>
    public sealed record PluginInfo(
        PluginManifest Manifest,
        bool IsEnabled,
        bool IsLoaded,
        PluginOrigin Origin,
        PluginRuntimeStatus Status,
        PluginToggleResult? LastToggleResult)
    {
        public bool IsBuiltIn => Origin == PluginOrigin.BuiltIn;

        public bool IsSystem => IsBuiltIn && Manifest.Id == PluginManifest.SYSTEM_ID;
    }
}
