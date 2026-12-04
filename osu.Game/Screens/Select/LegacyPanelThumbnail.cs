// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace osu.Game.Screens.Select
{
    public partial class LegacyPanelThumbnail : Container
    {
        [Resolved]
        private BeatmapCarousel? beatmapCarousel { get; set; }

        private ThumbnailSprite? sprite;
        private ThumbnailSprite? pendingSprite;
        private WorkingBeatmap? working;
        private CancellationTokenSource? loadCancellation;
        private double timeSinceUnpool;

        public WorkingBeatmap? Beatmap
        {
            get => working;
            set
            {
                if (working == null && value == null)
                    return;

                if (getBackgroundFileHash(working) == getBackgroundFileHash(value) && (value == null) == (working == null))
                    return;

                working = value;

                cancelPendingLoad();

                sprite?.Expire();
                sprite = null;

                timeSinceUnpool = 0;
            }
        }

        private void cancelPendingLoad()
        {
            loadCancellation?.Cancel();
            loadCancellation?.Dispose();
            loadCancellation = null;

            pendingSprite?.Abandon();
            pendingSprite = null;
        }

        public LegacyPanelThumbnail()
        {
            Masking = true;
        }

        protected override void Dispose(bool isDisposing)
        {
            cancelPendingLoad();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// The full background (lazer's panel background is a pre-cropped strip).
        /// </summary>
        private partial class ThumbnailSprite : Sprite
        {
            private const float target_width = 114 * 2;
            private const float target_height = 85.5f * 2;

            private readonly WorkingBeatmap working;
            private readonly Lock stateLock = new Lock();
            private Texture? ownTexture;
            private bool abandoned;

            public ThumbnailSprite(WorkingBeatmap working)
            {
                this.working = working;
            }

            [BackgroundDependencyLoader]
            private void load(IRenderer renderer, CancellationToken cancellationToken)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                var created = createThumbnail(renderer, cancellationToken);
                Texture? fallback = null;

                if (created == null && !cancellationToken.IsCancellationRequested)
                    fallback = working.GetBackground();

                Texture? activeTexture;

                lock (stateLock)
                {
                    if (abandoned || cancellationToken.IsCancellationRequested)
                    {
                        created?.Dispose();
                        return;
                    }

                    ownTexture = created;
                    Texture = activeTexture = created ?? fallback;
                }

                if (activeTexture != null)
                    FillAspectRatio = activeTexture.Width / (float)activeTexture.Height;
            }

            public void Abandon()
            {
                Texture? toDispose;

                lock (stateLock)
                {
                    abandoned = true;
                    toDispose = ownTexture;
                    ownTexture = null;
                }

                toDispose?.Dispose();
            }

            /// <summary>
            /// A copy of the background shrunk to about the box's size.
            /// </summary>
            private Texture? createThumbnail(IRenderer renderer, CancellationToken cancellationToken)
            {
                string? file = working.Metadata.BackgroundFile;

                if (string.IsNullOrEmpty(file))
                    return null;

                Image<Rgba32>? image = null;

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string? path = working.BeatmapSetInfo.GetPathForFile(file);

                    if (path == null)
                        return null;

                    using var stream = working.GetStream(path);

                    if (stream == null)
                        return null;

                    image = Image.Load<Rgba32>(stream);

                    float scale = Math.Max(target_width / image.Width, target_height / image.Height);

                    if (scale >= 1)
                    {
                        image.Dispose();
                        image = null;
                        return null;
                    }

                    int width = Math.Max(1, (int)Math.Ceiling(image.Width * scale));
                    int height = Math.Max(1, (int)Math.Ceiling(image.Height * scale));

                    while (image.Width / 2 >= width && image.Height / 2 >= height)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var half = new Size(image.Width / 2, image.Height / 2);
                        image.Mutate(i => i.Resize(half));
                    }

                    if (image.Width != width || image.Height != height)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        image.Mutate(i => i.Resize(new Size(width, height)));
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    var upload = new TextureUpload(image);
                    image = null; // TextureUpload now owns `image` and will dispose it.

                    Texture? texture = null;

                    try
                    {
                        texture = renderer.CreateTexture(width, height);
                        texture.SetData(upload);
                        return texture;
                    }
                    catch
                    {
                        texture?.Dispose();
                        upload.Dispose();
                        throw;
                    }
                }
                catch (OperationCanceledException)
                {
                    image?.Dispose();
                    return null;
                }
                catch (Exception e)
                {
                    image?.Dispose();
                    Logger.Error(e, $@"Could not create a song select thumbnail for {working.BeatmapInfo}");
                    return null;
                }
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                Abandon();
            }
        }

        private static string? getBackgroundFileHash(WorkingBeatmap? working)
            => working?.BeatmapSetInfo.GetFile(working.Metadata.BackgroundFile)?.File.Hash;

        protected override void Update()
        {
            base.Update();

            if (loadCancellation != null || working == null)
                return;

            if (beatmapCarousel != null)
            {
                var carouselQuad = beatmapCarousel.ScreenSpaceDrawQuad;
                float delay = Math.Abs(carouselQuad.Centre.Y - ScreenSpaceDrawQuad.Centre.Y) / carouselQuad.Height * 100;

                timeSinceUnpool += Time.Elapsed;

                if (timeSinceUnpool <= delay)
                    return;
            }

            loadCancellation = new CancellationTokenSource();
            var candidate = pendingSprite = new ThumbnailSprite(working)
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                FillMode = FillMode.Fill,
            };

            LoadComponentAsync(candidate, s =>
            {
                if (pendingSprite != s)
                {
                    s.Abandon();
                    s.Dispose();
                    return;
                }

                pendingSprite = null;
                Add(sprite = s);

                sprite.FadeInFromZero(400);
            }, loadCancellation.Token);
        }
    }
}
