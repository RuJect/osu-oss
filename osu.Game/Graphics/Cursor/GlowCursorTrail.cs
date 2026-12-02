// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Textures;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// A soft, oversized additive trail.
    /// </summary>
    public partial class GlowCursorTrail : CursorTrail
    {
        protected override float FadeExponent => 2;

        public override float GetPartAlpha(float age) => 0.5f + 0.5f * (1 - age);

        [BackgroundDependencyLoader]
        private void load(TextureStore textures)
        {
            Texture = textures.Get(@"Cursor/cursortrail");
            Scale = new Vector2(1.6f / Texture.ScaleAdjust);

            Blending = BlendingParameters.Additive;

            Alpha = 0.5f;
        }
    }
}
