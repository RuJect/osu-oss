// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Input;
using osu.Framework.Input.Events;

namespace osu.Game.Rulesets.Blender
{
    internal partial class BlenderInputManager : PassThroughInputManager
    {
        protected override bool Handle(UIEvent e)
        {
            base.Handle(e);

            // Each layer receives the source event and applies its own input bindings.
            return false;
        }
    }
}
