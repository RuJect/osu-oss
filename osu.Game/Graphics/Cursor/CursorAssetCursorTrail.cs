// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics.Textures;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// A trail built from the skin's cursor assets.
    /// </summary>
    public partial class CursorAssetCursorTrail : CursorTrail
    {
        [BackgroundDependencyLoader]
        private void load(TextureStore textures)
        {
            Texture = textures.Get(@"Cursor/cursortrail");
            AllowPartRotation = true;
        }
    }
}
