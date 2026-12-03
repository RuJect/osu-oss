// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osuTK;

namespace osu.Game.Rulesets.Osu.UI.Camera
{
    /// <summary>
    /// Pixel projection used by the camera shader, expressed in units of playfield width.
    /// This is deliberately separate from hit testing and replay coordinate conversions.
    /// </summary>
    public static class GameplayCameraProjection
    {
        public static Vector2 Distort(Vector2 point, float strength) =>
            point * (1 + Math.Clamp(strength, 0, 0.5f) * point.LengthSquared);

        public static Vector2 Undistort(Vector2 point, float strength)
        {
            strength = Math.Clamp(strength, 0, 0.5f);
            float radius = point.Length;
            if (radius < 1e-6f)
                return Vector2.Zero;

            float sourceRadius = radius;

            for (int i = 0; i < 10; i++)
            {
                sourceRadius -= (sourceRadius * (1 + strength * sourceRadius * sourceRadius) - radius) /
                                (1 + 3 * strength * sourceRadius * sourceRadius);
            }

            return point * (sourceRadius / radius);
        }

        public static Vector2 Project(Vector2 point, Vector2 follow, Vector2 tilt)
        {
            float sx = MathF.Sin(tilt.X);
            float cx = MathF.Cos(tilt.X);
            float sy = MathF.Sin(tilt.Y);
            float cy = MathF.Cos(tilt.Y);
            float x = cy * point.X + sy * sx * point.Y;
            float y = cx * point.Y;
            float z = -sy * point.X + cy * sx * point.Y;
            return new Vector2(x, y) * (2 / (2 + z)) + follow;
        }

        public static Vector2 Unproject(Vector2 point, Vector2 follow, Vector2 tilt)
        {
            Vector2 q = point - follow;
            float sx = MathF.Sin(tilt.X);
            float cx = MathF.Cos(tilt.X);
            float sy = MathF.Sin(tilt.Y);
            float cy = MathF.Cos(tilt.Y);
            float a = cy + q.X * sy / 2;
            float b = sy * sx - q.X * cy * sx / 2;
            float c = q.Y * sy / 2;
            float d = cx - q.Y * cy * sx / 2;
            float det = a * d - b * c;
            return new Vector2((q.X * d - b * q.Y) / det, (a * q.Y - c * q.X) / det);
        }
    }
}
