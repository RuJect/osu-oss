// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Game.Input.Handlers;
using osu.Game.Rulesets.UI;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Input manager for the composite Blender ruleset.
    /// </summary>
    /// <remarks>
    /// The composite input manager never consumes events so that every layer receives the original input and
    /// applies its own ruleset bindings.
    /// </remarks>
    internal partial class BlenderInputManager : PassThroughInputManager, IHasReplayHandler, IHasRecordingHandler
    {
        public ReplayInputHandler? ReplayInputHandler { get; set; }

        public ReplayRecorder? Recorder { get; set; }

        protected override bool Handle(UIEvent e)
        {
            base.Handle(e);
            return false;
        }
    }
}
