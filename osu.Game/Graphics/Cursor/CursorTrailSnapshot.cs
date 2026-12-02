// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Renders the cursor shape into a texture without drawing it on screen.
    /// </summary>
    internal partial class CursorTrailSnapshot : BufferedContainer
    {
        private readonly BufferedDrawNodeSharedData buffers = new BufferedDrawNodeSharedData();
        private readonly Drawable visual;
        private long drawVersion;

        public CursorTrailSnapshot(Drawable visual)
            : base(cachedFrameBuffer: true)
        {
            this.visual = visual;
            Size = new Vector2(128);
            CursorWidth = visual.Width;
            Child = visual;
        }

        public float CursorWidth { get; }

        public void SetInnerRotation(float rotation)
        {
            if (visual.Rotation == rotation)
                return;

            visual.Rotation = rotation;
            drawVersion++;
            Invalidate(Invalidation.DrawNode);
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource? skinSource)
        {
            var provider = skinSource?.FindProvider(skin => skin.GetTexture(@"cursor") != null);
            Vector2 cursorSize = provider?.GetTexture(@"cursor")?.DisplaySize ?? Vector2.Zero;
            Vector2 middleSize = provider?.GetTexture(@"cursormiddle")?.DisplaySize ?? Vector2.Zero;

            // Allow space for skins which position their sprites from the top-left origin.
            Size = Vector2.ComponentMax(Size, Vector2.ComponentMax(cursorSize, middleSize) * 2);
        }

        // Only accessed by the draw thread, after the snapshot draw node.
        public Texture? RenderedTexture => buffers.IsInitialised ? buffers.MainBuffer.Texture : null;

        protected override DrawNode CreateDrawNode() => new SnapshotDrawNode(this, buffers);

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            buffers.Dispose();
        }

        private class SnapshotDrawNode : BufferedDrawNode, ICompositeDrawNode
        {
            private readonly CursorTrailSnapshot source;
            private long drawVersion;

            public SnapshotDrawNode(CursorTrailSnapshot source, BufferedDrawNodeSharedData buffers)
                : base(source, new CompositeDrawableDrawNode(source), buffers)
            {
                this.source = source;
            }

            public override void ApplyState()
            {
                base.ApplyState();
                drawVersion = source.drawVersion;
            }

            public List<DrawNode>? Children
            {
                get => ((ICompositeDrawNode)Child).Children;
                set => ((ICompositeDrawNode)Child).Children = value;
            }

            public bool AddChildDrawNodes => RequiresRedraw;

            protected override long GetDrawVersion() => drawVersion;

            protected override void DrawContents(IRenderer renderer)
            {
            }
        }
    }
}
