// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Game.Skinning;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Creates cursor trails for both gameplay and menus, resolving the auto ("skin") effect.
    /// </summary>
    public class CursorTrailFactory
    {
        private readonly CursorTrailEffectRegistry registry;
        private readonly CursorTrailSettings settings;
        private readonly ISkinSource? skinSource;

        public CursorTrailFactory(CursorTrailEffectRegistry registry, CursorTrailSettings settings, ISkinSource? skinSource)
        {
            this.registry = registry;
            this.settings = settings;
            this.skinSource = skinSource;
        }

        /// <summary>
        /// Creates the trail selected by the current settings.
        /// </summary>
        public CursorTrail Create() => createEffect(settings.EffectId.Value).CreateTrail();

        /// <summary>
        /// Creates the stock trail which would be used without any customisation, based on the active skin.
        /// </summary>
        public CursorTrail CreateStock() => createEffect(CursorTrailEffectRegistry.SKIN).CreateTrail();

        private CursorTrailEffect createEffect(string effectId)
        {
            CursorTrailEffect effect = registry.GetOrDefault(effectId);

            if (!string.Equals(effect.Id, CursorTrailEffectRegistry.SKIN, StringComparison.OrdinalIgnoreCase))
                return effect;

            if (skinSource?.AllSources.Any(s => s is ArgonSkin) == true)
                return registry.GetOrDefault(CursorTrailEffectRegistry.ARGON);

            if (skinSource?.FindProvider(s => s.GetTexture(@"cursortrail") != null) != null)
                return registry.GetOrDefault(CursorTrailEffectRegistry.CLASSIC);

            return registry.GetOrDefault(CursorTrailEffectRegistry.SKIN);
        }
    }
}
