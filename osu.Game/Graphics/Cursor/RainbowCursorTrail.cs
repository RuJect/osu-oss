// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// A continuous ribbon with colour bands spaced by travel distance.
    /// </summary>
    public partial class RainbowCursorTrail : CursorTrail
    {
        protected override float RibbonWidth => 12;
        protected override float FadeExponent => 0.8f;

        protected override Colour4? GetRibbonColour(float age, float distance)
            => Colour4.FromHSV(distance / 180 % 1, 0.9f, 1);
    }
}
