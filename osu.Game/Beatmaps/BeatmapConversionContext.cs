// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Threading;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Beatmaps
{
    /// <summary>The active mod set and cancellation token for a single playable beatmap conversion.</summary>
    public sealed class BeatmapConversionContext
    {
        public IReadOnlyList<Mod> Mods { get; }
        public CancellationToken CancellationToken { get; }

        internal BeatmapConversionContext(IReadOnlyList<Mod> mods, CancellationToken cancellationToken)
        {
            Mods = mods;
            CancellationToken = cancellationToken;
        }
    }
}
