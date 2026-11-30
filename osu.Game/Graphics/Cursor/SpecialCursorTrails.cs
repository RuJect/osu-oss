// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using osuTK;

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
