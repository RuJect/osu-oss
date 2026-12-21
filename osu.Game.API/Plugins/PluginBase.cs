// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Base class for C# plugins. Override <see cref="Load"/> and <see cref="Unload"/> to implement plugin logic.
    /// </summary>
    public abstract class PluginBase
    {
        /// <summary>
        /// Invoked once when the plugin is loaded. Use <paramref name="context"/> to reach game services.
        /// </summary>
        public virtual void Load(PluginContext context) { }

        /// <summary>
        /// Invoked once when the plugin is unloaded or fails. Release resources owned by the plugin here.
        /// This method must also handle a partially completed <see cref="Load"/>.
        /// </summary>
        public virtual void Unload() { }

        /// <summary>
        /// Returns the Harmony patch classes this plugin wants applied while it is loaded. Each type must be
        /// annotated with <c>[HarmonyPatch]</c> and its runtime patch methods must be wrapped with
        /// <c>[HarmonyWrapSafe]</c> (on the class or on every prefix/postfix/finalizer).
        /// </summary>
        /// <remarks>
        /// Called after <see cref="Load"/> succeeds and before the plugin is reported as running. Patches are
        /// removed before <see cref="Unload"/> is invoked. Requires the <c>harmony</c> manifest permission.
        /// </remarks>
        public virtual IEnumerable<Type> GetHarmonyPatches() => Array.Empty<Type>();
    }
}
