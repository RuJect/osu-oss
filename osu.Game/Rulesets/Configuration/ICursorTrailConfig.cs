// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;

namespace osu.Game.Rulesets.Configuration
{
    /// <summary>
    /// Implemented by ruleset config managers which expose a cursor trail setting.
    /// </summary>
    public interface ICursorTrailConfig
    {
        /// <summary>
        /// Whether the gameplay cursor trail is enabled.
        /// </summary>
        IBindable<bool> ShowCursorTrail { get; }
    }
}
