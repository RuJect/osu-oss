// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>
    /// Initialises a mod against the break state of its own gameplay layer.
    /// </summary>
    public interface IApplicableToBlenderLayer : IApplicableMod
    {
        void ApplyToLayer(IBindable<bool> isBreakTime);
    }
}
