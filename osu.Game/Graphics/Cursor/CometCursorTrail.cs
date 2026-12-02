// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// A bright head with a long, shrinking tail.
    /// </summary>
    public partial class CometCursorTrail : CursorTrail
    {
        protected override double FadeDuration => 450;
        protected override float FadeExponent => 1.5f;
        protected override float RibbonWidth => 28;

        public override float GetPartScale(float age) => 0.025f + 0.975f * MathF.Pow(1 - age, 3);
        public override float GetPartAlpha(float age) => 1 - 0.65f * age;

        public override Colour4? GetPartColour(float age) => lerp(new Colour4(1, 0.9f, 0.6f, 1), new Colour4(1, 0.15f, 0, 0.25f), age);

        private static Colour4 lerp(Colour4 start, Colour4 end, float t)
            => new Colour4(
                start.R + (end.R - start.R) * t,
                start.G + (end.G - start.G) * t,
                start.B + (end.B - start.B) * t,
                start.A + (end.A - start.A) * t);
    }
}
