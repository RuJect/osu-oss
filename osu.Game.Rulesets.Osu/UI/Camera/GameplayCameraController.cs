// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Graphics.Cursor;
using osuTK;

namespace osu.Game.Rulesets.Osu.UI.Camera
{
    public class GameplayCameraController
    {
        private readonly EffectSpring x = new EffectSpring();
        private readonly EffectSpring y = new EffectSpring();
        private bool wasSpring;
        public Vector2 Position { get; private set; }
        public Vector2 Centre { get; set; }
        public float FieldWidth { get; set; } = 1;
        public Vector2 Follow { get; set; }
        public Vector2 Tilt { get; set; }
        public float Fisheye { get; set; }
        public bool Enabled { get; set; }

        public void Reset()
        {
            x.Reset();
            y.Reset();
            Position = Vector2.Zero;
        }

        public void Update(Vector2 target, double seconds, bool spring, double frequency = 3, double damping = 0.75)
        {
            if (!float.IsFinite(target.X) || !float.IsFinite(target.Y) || !double.IsFinite(seconds) || seconds < 0 ||
                seconds > 0.25)
            {
                Reset();
                return;
            }

            target = Vector2.Clamp(target, -Vector2.One, Vector2.One);

            if (spring != wasSpring)
            {
                x.Reset(Position.X);
                y.Reset(Position.Y);
                wasSpring = spring;
            }

            if (spring)
            {
                x.Update(target.X, seconds, frequency, damping);
                y.Update(target.Y, seconds, frequency, damping);
                Position = new Vector2((float)x.Value, (float)y.Value);
            }
            else
                Position += (target - Position) * CursorMotion.Smoothing(seconds, 120);
        }
    }
}
