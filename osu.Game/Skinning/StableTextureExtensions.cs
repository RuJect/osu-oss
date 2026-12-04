// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Textures;

namespace osu.Game.Skinning
{
    public static class StableTextureExtensions
    {
        /// <summary>
        /// The default lookup samples transparent padding past the edges instead, which fades stretched textures out
        /// towards their ends.
        /// </summary>
        public static Texture? GetStableTexture(this ISkin skin, string componentName)
        {
            var texture = skin.GetTexture(componentName, WrapMode.ClampToEdge, WrapMode.ClampToEdge);

            if (texture is { Width: 1, Height: 1 })
                return skin.GetTexture(componentName, WrapMode.Repeat, WrapMode.Repeat);

            return texture;
        }
    }
}
