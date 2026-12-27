// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Plugins;
using osu.Game.API.BuiltInPlugins.KeyOverlay;
using osu.Game.API.BuiltInPlugins.GameplayMods;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.API.BuiltInPlugins.ScreenshotGallery;

namespace osu.Game.API.BuiltInPlugins
{
    /// <summary>Registers plugins shipped in the client assembly.</summary>
    internal static class BuiltInPluginRegistry
    {
        public static IReadOnlyList<PluginRegistration> Create() => new[]
        {
            Register<GameplayModsPlugin>(new PluginManifest
            {
                Id = "gameplay_mods",
                Name = "Gameplay Mods",
                Description = "Adds local gameplay modifiers, including BPM Limiter.",
                Version = "1.0.0",
                ApiVersion = PluginApi.VERSION,
                EnabledByDefault = true,
                CanUnloadAtRuntime = true,
                Permissions = new PluginManifest.PluginPermissions { Mods = true },
            }),
            Register<HighlightReelPlugin>(new PluginManifest
            {
                Id = "highlight_reel",
                Name = "Highlight Reel",
                Icon = FontAwesome.Solid.Film,
                Description = "Watch highlights from your plays and other replays.",
                Version = "1.0.0",
                ApiVersion = PluginApi.VERSION,
                EnabledByDefault = true,
                CanUnloadAtRuntime = true,
                Permissions = new PluginManifest.PluginPermissions
                {
                    Bus = true,
                    ResultsActions = true,
                    Config = true,
                    Services = true,
                },
            }),
            Register<ScreenshotGalleryPlugin>(new PluginManifest
            {
                Id = "screenshot_gallery",
                Name = "Screenshot Gallery",
                Icon = FontAwesome.Solid.Images,
                Description = "Browse screenshots saved on this device.",
                Version = "1.0.0",
                ApiVersion = PluginApi.VERSION,
                EnabledByDefault = true,
                CanUnloadAtRuntime = true,
                Permissions = new PluginManifest.PluginPermissions
                {
                    Toolbar = true,
                    Services = true,
                },
            }),
            Register<KeyOverlayPlugin>(new PluginManifest
            {
                Id = "key_overlay",
                Name = "Key Overlay",
                Icon = FontAwesome.Solid.Keyboard,
                Description = "Displays local keyboard and mouse button events in a vertical overlay.",
                Version = "1.0.0",
                ApiVersion = PluginApi.VERSION,
                EnabledByDefault = true,
                CanUnloadAtRuntime = true,
                Permissions = new PluginManifest.PluginPermissions
                {
                    Hud = true,
                    Input = true,
                    Config = true,
                    Services = true,
                },
            }),
        };

        internal static PluginRegistration Register<T>(PluginManifest manifest)
            where T : PluginBase, new()
            => new PluginRegistration(manifest, PluginOrigin.BuiltIn, () => new PluginLoadResult(manifest, new T(), null));
    }
}
