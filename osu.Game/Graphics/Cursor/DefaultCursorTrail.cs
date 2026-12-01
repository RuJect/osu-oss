// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics.Textures;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// The default cursor trail, using the game's built-in trail texture.
    /// </summary>
    public partial class DefaultCursorTrail : CursorTrail
    {
        [BackgroundDependencyLoader]
        private void load(TextureStore textures)
        {
            Texture = textures.Get(@"Cursor/cursortrail");
            Scale = new Vector2(1 / Texture.ScaleAdjust);
        }
    }
}
