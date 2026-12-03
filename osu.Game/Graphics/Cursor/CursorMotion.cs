// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    public class CursorMotion
    {
        private Vector2? previous;
        public Vector2 Velocity { get; private set; }
        public float Direction { get; private set; }

        public void Reset()
        {
            previous = null;
            Velocity = Vector2.Zero;
            Direction = 0;
        }

        public void Update(Vector2 position, double seconds, double smoothingMs)
        {
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !double.IsFinite(seconds) ||
                seconds <= 0 || seconds > 0.25)
            {
                Reset();
                return;
            }

            Vector2 speed = previous.HasValue ? (position - previous.Value) / (float)seconds : Vector2.Zero;
            previous = position;

            if (!float.IsFinite(speed.LengthSquared) || speed.LengthSquared > 100_000 * 100_000.0)
            {
                Reset();
                return;
            }

            Velocity += (speed - Velocity) * Smoothing(seconds, smoothingMs);
            if (Velocity.LengthSquared > 1)
                Direction = MathF.Atan2(Velocity.Y, Velocity.X) * 180 / MathF.PI;
        }

        public Vector2 Deformation(float strength, float limit)
        {
            if (!float.IsFinite(strength))
                strength = 0;
            if (!float.IsFinite(limit))
                limit = 1;

            float stretch = Math.Clamp(1 + Velocity.Length / 2000 * Math.Clamp(strength, 0, 2), 1,
                Math.Clamp(limit, 1, 3));
            return new Vector2(stretch, 1 / stretch);
        }

        /// <summary>
        /// Express menu coordinates in osu! pixels using a 384px field occupying 80% of the viewport height.
        /// </summary>
        public static Vector2 MenuPosition(Vector2 position, float viewportHeight)
            => float.IsFinite(viewportHeight) && viewportHeight > 0 ? position * (480 / viewportHeight) : Vector2.Zero;

        public static float Smoothing(double seconds, double milliseconds)
        {
            if (!double.IsFinite(seconds) || seconds <= 0)
                return 0;

            return !double.IsFinite(milliseconds) || milliseconds <= 0 ? 1 : (float)(1 - Math.Exp(-seconds * 1000 / milliseconds));
        }

        public static float SmoothAngle(float current, float target, double seconds, double smoothingMs)
        {
            current = float.IsFinite(current) ? current % 360 : 0;
            target = float.IsFinite(target) ? target % 360 : current;
            float delta = ((target - current + 540) % 360 + 360) % 360 - 180;
            return (current + delta * Smoothing(seconds, smoothingMs)) % 360;
        }
    }
}
