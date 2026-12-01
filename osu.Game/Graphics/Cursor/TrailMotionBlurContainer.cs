// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Applies a Danser-style temporal blur to the cursor trail by blending the trail layer across recent display frames.
    /// </summary>
    /// <remarks>
    /// Each frame the trail is rendered into a buffer, copied into a ring of buffers, and then composited back with
    /// <see cref="MotionBlurWeights"/>. This is display-frame based rather than Danser's sub-frame oversampling.
    /// </remarks>
    public partial class TrailMotionBlurContainer : BufferedContainer
    {
        private readonly BufferedDrawNodeSharedData mainBuffer = new BufferedDrawNodeSharedData(0, TexturePixelFormat.R8G8B8A8Float, null, false, true);
        private readonly TrailMotionBlurSharedData ring = new TrailMotionBlurSharedData();

        private TrailMotionBlurSettings settings = null!;

        private int frames = MotionBlurWeights.DANSER_BLEND_FRAMES;
        private float opacity = 1;
        private MotionBlurBlendFunction blendFunction = MotionBlurBlendFunction.GaussSymmetric;
        private float gaussMultiplier = MotionBlurWeights.DANSER_GAUSS_MULTIPLIER;
        private TrailMotionBlurBlendMode blendMode = TrailMotionBlurBlendMode.Additive;
        private long resetVersion;

        public TrailMotionBlurContainer()
            : base(cachedFrameBuffer: false)
        {
            RelativeSizeAxes = Axes.Both;
        }

        protected override Quad ComputeScreenSpaceDrawQuad()
        {
            // The trail is hosted inside the gameplay playfield, which is scaled and centred independently of the
            // screen. Trail parts are still drawn anywhere on screen, so the frame buffer has to cover the whole
            // screen instead of being clipped to the playfield's bounds.
            if (Parent == null)
                return base.ComputeScreenSpaceDrawQuad();

            Drawable root = Parent;

            while (root.Parent != null)
                root = root.Parent;

            return root.ScreenSpaceDrawQuad;
        }

        [BackgroundDependencyLoader]
        private void load(TrailMotionBlurSettings settings)
        {
            this.settings = settings;
            settings.SettingsChanged += onSettingsChanged;

            applySettings();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (settings != null)
                settings.SettingsChanged -= onSettingsChanged;

            mainBuffer.Dispose();
            ring.Dispose();

            base.Dispose(isDisposing);
        }

        /// <summary>
        /// Clears the recorded trail history, preventing smears across pauses or screen transitions.
        /// </summary>
        public void Reset()
        {
            resetVersion++;
            Invalidate(Invalidation.DrawNode);
        }

        private void onSettingsChanged() => applySettings();

        private void applySettings()
        {
            frames = Math.Clamp(settings.Frames.Value, 2, TrailMotionBlurSettings.MAX_FRAMES);
            opacity = settings.Opacity.Value;
            blendFunction = settings.BlendFunction.Value;
            gaussMultiplier = settings.GaussMultiplier.Value;
            blendMode = settings.BlendMode.Value;

            Invalidate(Invalidation.DrawNode);
        }

        protected override DrawNode CreateDrawNode() => new TrailMotionBlurDrawNode(this, mainBuffer, ring);

        private class TrailMotionBlurDrawNode : BufferedDrawNode, ICompositeDrawNode
        {
            protected new TrailMotionBlurContainer Source => (TrailMotionBlurContainer)base.Source;

            private readonly TrailMotionBlurSharedData ring;

            private int frames;
            private float opacity;
            private MotionBlurBlendFunction blendFunction;
            private float gaussMultiplier;
            private TrailMotionBlurBlendMode blendMode;
            private long resetVersion;

            public TrailMotionBlurDrawNode(TrailMotionBlurContainer source, BufferedDrawNodeSharedData mainBuffer, TrailMotionBlurSharedData ring)
                : base(source, new CompositeDrawableDrawNode(source), mainBuffer)
            {
                this.ring = ring;
            }

            public override void ApplyState()
            {
                base.ApplyState();

                frames = Source.frames;
                opacity = Source.opacity;
                blendFunction = Source.blendFunction;
                gaussMultiplier = Source.gaussMultiplier;
                blendMode = Source.blendMode;
                resetVersion = Source.resetVersion;
            }

            protected override void PopulateContents(IRenderer renderer)
            {
                base.PopulateContents(renderer);

                ring.Initialise(renderer);
                ring.EnsureCapacity(frames);
                ring.Record(renderer, copyMainBuffer, resetVersion);
            }

            private void copyMainBuffer(IRenderer renderer, IFrameBuffer target)
            {
                using (BindFrameBuffer(target))
                {
                    Vector2 size = target.Size;
                    IShader shader = Source.TextureShader;

                    shader.Bind();

                    renderer.PushOrtho(new RectangleF(0, 0, size.X, size.Y));
                    renderer.SetBlend(BlendingParameters.None);
                    renderer.DrawFrameBuffer(SharedData.MainBuffer, new RectangleF(0, 0, size.X, size.Y), ColourInfo.SingleColour(Color4.White));
                    renderer.PopOrtho();

                    shader.Unbind();
                }
            }

            protected override void DrawContents(IRenderer renderer)
            {
                int count = ring.Filled;

                if (count == 0)
                    return;

                float[] weights = ring.GetWeights(count, blendFunction, gaussMultiplier);
                int capacity = ring.Capacity;
                int oldest = ring.OldestIndex;

                renderer.SetBlend(blendMode == TrailMotionBlurBlendMode.Additive ? BlendingParameters.Additive : BlendingParameters.Mixture);

                for (int i = 0; i < count; i++)
                {
                    float alpha = weights[i] * opacity;

                    if (alpha <= 0)
                        continue;

                    renderer.DrawFrameBuffer(ring.Get((oldest + i) % capacity), DrawRectangle, DrawColourInfo.Colour.MultiplyAlpha(alpha));
                }
            }

            public List<DrawNode>? Children
            {
                get => ((ICompositeDrawNode)Child).Children;
                set => ((ICompositeDrawNode)Child).Children = value;
            }

            public bool AddChildDrawNodes => RequiresRedraw;
        }

        private class TrailMotionBlurSharedData : IDisposable
        {
            private IRenderer? renderer;
            private IFrameBuffer[] buffers = Array.Empty<IFrameBuffer>();
            private int writeIndex;
            private int filled;
            private long lastResetVersion = long.MinValue;

            private float[] weights = Array.Empty<float>();
            private int cachedWeightCount = -1;
            private MotionBlurBlendFunction cachedFunction;
            private float cachedGaussMultiplier;

            private bool isDisposed;

            public int Filled => filled;

            public int Capacity => buffers.Length;

            public int OldestIndex => filled == 0 ? 0 : (writeIndex - filled + buffers.Length) % buffers.Length;

            public void Initialise(IRenderer renderer) => this.renderer = renderer;

            public void EnsureCapacity(int count)
            {
                if (buffers.Length == count)
                    return;

                disposeBuffers();

                buffers = new IFrameBuffer[count];

                for (int i = 0; i < count; i++)
                    buffers[i] = renderer!.CreateFrameBuffer();

                writeIndex = 0;
                filled = 0;
                lastResetVersion = long.MinValue;
            }

            public void Record(IRenderer renderer, Action<IRenderer, IFrameBuffer> copy, long resetVersion)
            {
                if (lastResetVersion != resetVersion)
                {
                    filled = 0;
                    writeIndex = 0;
                    lastResetVersion = resetVersion;
                }

                IFrameBuffer target = buffers[writeIndex];
                copy(renderer, target);

                writeIndex = (writeIndex + 1) % buffers.Length;

                if (filled < buffers.Length)
                    filled++;
            }

            public IFrameBuffer Get(int index) => buffers[index];

            public float[] GetWeights(int count, MotionBlurBlendFunction function, float gauss)
            {
                if (cachedWeightCount != count || cachedFunction != function || cachedGaussMultiplier != gauss)
                {
                    weights = MotionBlurWeights.Calculate(count, function, gauss);
                    cachedWeightCount = count;
                    cachedFunction = function;
                    cachedGaussMultiplier = gauss;
                }

                return weights;
            }

            public void Dispose()
            {
                if (isDisposed)
                    return;

                isDisposed = true;

                if (renderer != null)
                    renderer.ScheduleDisposal(static d => d.disposeBuffers(), this);
                else
                    disposeBuffers();
            }

            private void disposeBuffers()
            {
                foreach (IFrameBuffer buffer in buffers)
                    buffer.Dispose();

                buffers = Array.Empty<IFrameBuffer>();
                writeIndex = 0;
                filled = 0;
            }
        }
    }
}
