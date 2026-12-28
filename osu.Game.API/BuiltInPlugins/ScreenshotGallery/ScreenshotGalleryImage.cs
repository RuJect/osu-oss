// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.API.BuiltInPlugins.ScreenshotGallery
{
    internal partial class ScreenshotGalleryImage : CompositeDrawable
    {
        private const long max_source_pixels = 64_000_000;

        private readonly ScreenshotEntry entry;
        private readonly int maxDimension;

        private Texture? texture;

        public ScreenshotGalleryImage(ScreenshotEntry entry, int maxDimension)
        {
            this.entry = entry;
            this.maxDimension = maxDimension;
        }

        [BackgroundDependencyLoader]
        private void load(IRenderer renderer, CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!ScreenshotCatalog.IsRegularFile(entry.FullPath))
                    throw new IOException("Screenshot is no longer a regular file.");

                using var stream = File.OpenRead(entry.FullPath);
                var info = Image.Identify(stream);

                if ((long)info.Width * info.Height > max_source_pixels)
                    throw new InvalidDataException("Screenshot exceeds the image size limit.");

                int bound = Math.Max(1, Math.Min(maxDimension, renderer.MaxTextureSize));
                double scale = Math.Min(1, (double)bound / Math.Max(info.Width, info.Height));

                stream.Position = 0;
                var image = Image.Load<Rgba32>(new DecoderOptions
                {
                    MaxFrames = 1,
                    TargetSize = new Size(Math.Max(1, (int)Math.Round(info.Width * scale)), Math.Max(1, (int)Math.Round(info.Height * scale))),
                }, stream);

                var upload = new TextureUpload(image);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    texture = renderer.CreateTexture(image.Width, image.Height);
                    texture.SetData(upload);
                }
                catch
                {
                    upload.Dispose();
                    texture?.Dispose();
                    texture = null;
                    throw;
                }

                InternalChild = new Sprite
                {
                    Name = "Screenshot image",
                    RelativeSizeAxes = Axes.Both,
                    // Must be assigned before Texture, which defaults Size to the texture dimensions when zero.
                    Size = osuTK.Vector2.One,
                    FillMode = FillMode.Fit,
                    FillAspectRatio = texture.Width / (float)texture.Height,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Texture = texture,
                };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ImageFormatException or InvalidDataException)
            {
                InternalChild = new TruncatingSpriteText
                {
                    Text = "Image unavailable",
                    Font = OsuFont.GetFont(size: 12),
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                };
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            texture?.Dispose();
        }
    }
}
