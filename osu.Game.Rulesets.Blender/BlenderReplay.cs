// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Game.Replays;
using osu.Game.Rulesets.Replays;

namespace osu.Game.Rulesets.Blender
{
    internal sealed class BlenderReplay : Replay
    {
        public readonly BlenderConfiguration Configuration;
        public readonly IReadOnlyList<IReadOnlyList<ReplayFrame>> LayerFrames;
        public readonly double EndTime;

        public BlenderReplay(BlenderConfiguration configuration, IReadOnlyList<IReadOnlyList<ReplayFrame>> layerFrames, double endTime)
        {
            Configuration = configuration;
            LayerFrames = layerFrames;
            EndTime = endTime;

            // The outer replay player uses these times for frame stepping and end-of-replay detection.
            Frames = LayerFrames.SelectMany(layer => layer).OrderBy(frame => frame.Time).Append(new ReplayFrame(endTime)).ToList();
        }

        public override Replay DeepClone() => new BlenderReplay(Configuration, LayerFrames, EndTime);
    }
}
