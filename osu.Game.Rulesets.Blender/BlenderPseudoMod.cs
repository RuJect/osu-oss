// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// A selectable mod in <see cref="BlenderModOverlay"/> which publishes the current Blender configuration.
    /// </summary>
    /// <remarks>
    /// Instances of this type are only used by the mod select overlay. Gameplay receives a plain
    /// <see cref="Mods.BlenderMixMod"/> snapshot so that it does not depend on the overlay's lifetime.
    /// </remarks>
    internal abstract class BlenderPseudoMod : Mods.BlenderMixMod
    {
        protected readonly BlenderSelection Selection;

        protected BlenderPseudoMod(BlenderSelection selection)
        {
            Selection = selection;
        }

        public override BlenderConfiguration Configuration => Selection.Snapshot();

        public override Mod DeepClone() => new Mods.BlenderMixMod { Configuration = Configuration };

        public override void ResetSettingsToDefaults()
        {
        }
    }
}
