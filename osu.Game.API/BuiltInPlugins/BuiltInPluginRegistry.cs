// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.API.Plugins;

namespace osu.Game.API.BuiltInPlugins
{
    /// <summary>Registers plugins shipped in the client assembly.</summary>
    internal static class BuiltInPluginRegistry
    {
        public static IReadOnlyList<PluginRegistration> Create() => Array.Empty<PluginRegistration>();

        internal static PluginRegistration Register<T>(PluginManifest manifest)
            where T : PluginBase, new()
            => new PluginRegistration(manifest, PluginOrigin.BuiltIn, () => new PluginLoadResult(manifest, new T(), null));
    }
}
