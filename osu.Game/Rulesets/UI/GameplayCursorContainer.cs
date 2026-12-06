// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osuTK;

namespace osu.Game.Rulesets.UI
{
    public partial class GameplayCursorContainer : CursorContainer
    {
        /// <summary>
        /// Because Show/Hide are executed by a parent, <see cref="VisibilityContainer.State"/> is updated immediately even if the cursor
        /// is in a non-updating state (via <see cref="FrameStabilityContainer"/> limitations).
        ///
        /// This holds the true visibility value.
        /// </summary>
        public Visibility LastFrameState;

        /// <summary>
        /// The logical cursor position in screen space, before any visual camera effects.
        /// Return null for cursors that only suppress the global cursor.
        /// </summary>
        public virtual Vector2? CameraTarget => ActiveCursor?.ScreenSpaceDrawQuad.Centre;

        /// <summary>
        /// Discards transient visuals when gameplay jumps to another point in time.
        /// </summary>
        public virtual void ResetEffects()
        {
        }

        protected override void Update()
        {
            base.Update();
            LastFrameState = State.Value;
        }
    }
}
