// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osuTK;

namespace osu.Game.Rulesets.Osu.UI.Camera
{
    /// <summary>
    /// Transforms only rendered pixels. The source drawable stays in its original input hierarchy.
    /// The field and cursor passes share one controller and one screen-space capture rectangle.
    /// </summary>
    public partial class GameplayCameraPass : BufferedContainer, ITexturedShaderDrawable
    {
        private readonly GameplayCameraController camera;
        private readonly IShader shader;
        private readonly BufferedDrawNodeSharedData buffers = new BufferedDrawNodeSharedData();
        private bool cameraWasEnabled;
        internal GameplayCameraController Camera => camera;

        IShader ITexturedShaderDrawable.TextureShader => shader;

        public GameplayCameraPass(GameplayCameraController camera, IShader shader, Drawable proxy)
        {
            this.camera = camera;
            this.shader = shader;
            RelativeSizeAxes = Axes.Both;
            Child = proxy;
        }

        public override bool HandlePositionalInput => false;
        public override bool HandleNonPositionalInput => false;

        protected override Quad ComputeScreenSpaceDrawQuad()
        {
            Drawable root = this;
            while (root.Parent != null)
                root = root.Parent;
            RectangleF bounds = root == this
                ? base.ComputeScreenSpaceDrawQuad().AABBFloat
                : root.ScreenSpaceDrawQuad.AABBFloat;
            // Capture off-screen sprites too: follow can reveal pixels beyond the original viewport.
            float padding = camera.FieldWidth * 0.25f;
            RectangleF capture = bounds.Inflate(new Vector2(padding));

            foreach (Vector2 corner in new[] { bounds.TopLeft, bounds.TopRight, bounds.BottomLeft, bounds.BottomRight })
            {
                Vector2 source = camera.Centre +
                                 GameplayCameraProjection.Unproject((corner - camera.Centre) / camera.FieldWidth,
                                     camera.Follow, camera.Tilt) * camera.FieldWidth;

                if (float.IsFinite(source.X) && float.IsFinite(source.Y))
                {
                    float left = Math.Min(capture.Left, source.X - 2);
                    float top = Math.Min(capture.Top, source.Y - 2);
                    float right = Math.Max(capture.Right, source.X + 2);
                    float bottom = Math.Max(capture.Bottom, source.Y + 2);
                    capture = new RectangleF(left, top, right - left, bottom - top);
                }
            }

            return capture;
        }

        protected override void Update()
        {
            base.Update();

            // Camera parameters are read by the draw node, so it needs refreshing only while the camera is active.
            // A single extra invalidation on disable swaps the draw node back to the flat child.
            bool enabled = camera.Enabled;

            if (enabled || cameraWasEnabled)
                Invalidate(Invalidation.DrawNode | Invalidation.DrawInfo);

            cameraWasEnabled = enabled;
        }

        protected override DrawNode CreateDrawNode() => new PassDrawNode(this, buffers);

        protected override void Dispose(bool isDisposing)
        {
            buffers.Dispose();
            base.Dispose(isDisposing);
        }

        private class PassDrawNode : DrawNode, ICompositeDrawNode
        {
            private readonly GameplayCameraPass source;
            private readonly CompositeDrawableDrawNode flat;
            private readonly CameraDrawNode buffered;
            private bool enabled;

            public PassDrawNode(GameplayCameraPass source, BufferedDrawNodeSharedData buffers)
                : base(source)
            {
                this.source = source;
                flat = new CompositeDrawableDrawNode(source);
                buffered = new CameraDrawNode(source, flat, buffers);
            }

            public List<DrawNode>? Children { get => flat.Children; set => flat.Children = value; }
            public bool AddChildDrawNodes => true;

            public override void ApplyState()
            {
                base.ApplyState();
                enabled = source.camera.Enabled;
                buffered.ApplyState();
            }

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);
                // No framebuffer allocations or passes when every camera effect is disabled.
                DrawOther(enabled ? buffered : flat, renderer);
            }

            protected override void Dispose(bool isDisposing)
            {
                buffered.Dispose();
                base.Dispose(isDisposing);
            }
        }

        private class CameraDrawNode : BufferedDrawNode
        {
            private readonly GameplayCameraPass source;
            private Parameters parameters;
            private IUniformBuffer<Parameters>? uniforms;

            public CameraDrawNode(GameplayCameraPass source, DrawNode child, BufferedDrawNodeSharedData buffers)
                : base(source, child, buffers)
            {
                this.source = source;
            }

            public override void ApplyState()
            {
                base.ApplyState();
                parameters = new Parameters
                {
                    Capture = new Vector4(DrawRectangle.X, DrawRectangle.Y, DrawRectangle.Width, DrawRectangle.Height),
                    View = new Vector4(source.camera.Centre.X, source.camera.Centre.Y, source.camera.FieldWidth,
                        source.camera.Fisheye),
                    Camera = new Vector4(source.camera.Follow.X, source.camera.Follow.Y, source.camera.Tilt.X,
                        source.camera.Tilt.Y),
                };
            }

            protected override void BindUniformResources(IShader shader, IRenderer renderer)
            {
                base.BindUniformResources(shader, renderer);
                uniforms ??= renderer.CreateUniformBuffer<Parameters>();
                uniforms.Data = parameters;
                shader.BindUniformBlock("m_CameraParameters", uniforms);
            }

            protected override void Dispose(bool isDisposing)
            {
                uniforms?.Dispose();
                base.Dispose(isDisposing);
            }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private record struct Parameters
            {
                public UniformVector4 Capture;
                public UniformVector4 View;
                public UniformVector4 Camera;
            }
        }
    }
}
