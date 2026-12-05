// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.UI;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// A playfield which does not display the composite hit objects.
    /// </summary>
    /// <remarks>
    /// The composite beatmap exists only so that the stock score and health processors can compute combined
    /// results. Each layer renders its own hit objects through its own playfield.
    /// </remarks>
    internal partial class BlenderPlayfield : Playfield
    {
        public override void Add(HitObject hitObject)
        {
        }

        public override void PostProcess()
        {
        }
    }
}
