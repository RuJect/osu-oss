// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Overlays.Mods;

namespace osu.Game.Rulesets
{
    /// <summary>
    /// Implemented by rulesets which provide a custom mod select overlay.
    /// </summary>
    public interface IProvideModSelectOverlay
    {
        /// <summary>
        /// Creates the mod select overlay for this ruleset.
        /// </summary>
        /// <param name="rulesets">The available rulesets, for overlays which allow selecting mods from multiple rulesets.</param>
        ModSelectOverlay CreateModSelectOverlay(IRulesetStore rulesets);
    }
}
