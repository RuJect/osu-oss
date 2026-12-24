// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Rulesets.Mods;

namespace osu.Game.API.Plugins
{
    /// <summary>Registers local mods scoped to the current plugin activation.</summary>
    public sealed class PluginModService
    {
        private readonly PluginManifest.PluginPermissions permissions;

        internal PluginModRegistry.Scope Scope { get; }

        internal PluginModService(PluginManifest manifest, PluginManifest.PluginPermissions permissions)
        {
            this.permissions = permissions;
            Scope = new PluginModRegistry.Scope(manifest.Id, manifest.Name);
        }

        /// <summary>
        /// Register a mod during <see cref="PluginBase.Load"/>. Increment the replay version for incompatible gameplay changes.
        /// Without the "mods" permission this is a no-op.
        /// </summary>
        public void Register<T>(string modId, string ruleset, int replayVersion) where T : PluginMod, new()
        {
            if (!permissions.CanUseMods)
                return;

            Scope.Register<T>(modId, ruleset, replayVersion);
        }
    }
}
