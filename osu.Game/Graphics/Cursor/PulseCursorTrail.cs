// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osuTK;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Emits expanding rings while the cursor moves.
    /// </summary>
    public partial class PulseCursorTrail : CursorTrail
    {
        private Texture? ringTexture;

        protected override double EmissionInterval => 85;
        protected override double FadeDuration => 185;
        protected override float FadeExponent => 1.2f;

        public override float GetPartScale(float age) => 0.45f + 0.9f * age;

        [BackgroundDependencyLoader]
        private void load(IRenderer renderer)
        {
            const int size = 48;
            var image = new Image<Rgba32>(size, size);
            float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).Length;
                    float alpha = Math.Clamp(2.5f - MathF.Abs(distance - 19), 0, 1);
                    image[x, y] = new Rgba32(255, 255, 255, (byte)(255 * alpha));
                }
            }

            ringTexture = renderer.CreateTexture(size, size, false, TextureFilteringMode.Linear);
            ringTexture.SetData(new TextureUpload(image));
            Texture = ringTexture;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
                ringTexture?.Dispose();

            base.Dispose(isDisposing);
        }
    }
}
