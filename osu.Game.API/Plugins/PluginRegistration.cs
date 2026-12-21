// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.API.Plugins
{
    /// <summary>A discovered plugin and the factory used to create its entry points for each activation.</summary>
    internal sealed record PluginRegistration(PluginManifest Manifest, PluginOrigin Origin, Func<PluginLoadResult?> CreateLoadResult);
}
