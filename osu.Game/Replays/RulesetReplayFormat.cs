// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Scoring;

namespace osu.Game.Replays
{
    /// <summary>
    /// A ruleset-owned replay payload with a signature distinct from standard .osr files.
    /// </summary>
    public abstract class RulesetReplayFormat
    {
        public abstract bool Matches(ReadOnlySpan<byte> prefix);

        public abstract void Write(Score score, Stream stream);

        public abstract Score Read(Stream stream, IRulesetStore rulesets, Func<string, BeatmapInfo?> findBeatmap);
    }
}
