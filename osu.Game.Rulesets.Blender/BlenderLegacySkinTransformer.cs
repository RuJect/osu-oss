// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Adds the legacy key counter to the HUD components provided by legacy skins.
    /// </summary>
    /// <remarks>
    /// Legacy skins do not include a key counter display by default. Rulesets which support legacy
    /// skins provide one through their own skin transformer, but <see cref="BlenderRuleset"/> wraps
    /// several rulesets and therefore needs to provide it for the combined HUD.
    /// </remarks>
    public class BlenderLegacySkinTransformer : LegacySkinTransformer
    {
        public BlenderLegacySkinTransformer(ISkin skin)
            : base(skin)
        {
        }

        public override Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
        {
            if (lookup is GlobalSkinnableContainerLookup containerLookup
                && containerLookup.Lookup == GlobalSkinnableContainers.MainHUDComponents
                && containerLookup.Ruleset != null
                && base.GetDrawableComponent(lookup) is Container legacyComponents)
            {
                legacyComponents.Add(new LegacyKeyCounterDisplay
                {
                    // match the position used by the osu! ruleset so the counter does not overlap the hold-to-quit button.
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.TopRight,
                    Position = new Vector2(0, -40) * LegacySkin.STABLE_MAGIC_SCALE_FACTOR,
                });

                return legacyComponents;
            }

            return base.GetDrawableComponent(lookup);
        }
    }
}
