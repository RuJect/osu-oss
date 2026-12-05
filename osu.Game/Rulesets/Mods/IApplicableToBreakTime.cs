// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>
    /// Interface for mods which need to react to the break state of the gameplay they are applied to.
    /// </summary>
    public interface IApplicableToBreakTime : IApplicableMod
    {
        /// <summary>
        /// Applies the mod to the supplied break state.
        /// </summary>
        /// <param name="isBreakTime">Whether the gameplay context is currently in a break.</param>
        void ApplyToBreakTime(IBindable<bool> isBreakTime);
    }
}
