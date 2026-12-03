// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Rendering.Vertices;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.Visualisation;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Timing;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Draws weighted copies of the cursor behind the active cursor, approximating Danser's motion blur.
    /// </summary>
    /// <remarks>
    /// This is a real-time approximation: samples are recorded from mouse input and interpolated to the
    /// configured motion blur window. A full Danser-style sub-frame renderer is intentionally out of scope.
    /// </remarks>
    [DrawVisualiserHidden]
    public partial class CursorGhosting : CompositeDrawable, IRequireHighFrequencyMousePosition
    {
        private const int max_history = 1024;
        private const int max_ghosts = 512;
        private const double max_interpolation_gap = 50;

        private readonly Func<Drawable>? createCursorVisual;
        private readonly GhostSample[] history = new GhostSample[max_history];

        private CursorGhostingSettings settings = null!;
        private ISkinSource? skinSource;
        private CursorTrailSnapshot? snapshot;

        private int historyHead;
        private int historyCount;
        private bool hasLastSample;
        private double lastSampleTime = double.NegativeInfinity;
        private Vector2 lastSamplePosition;

        private Vector2[] ghostPositions = Array.Empty<Vector2>();
        private float[] weights = Array.Empty<float>();
        private int ghostCount;
        private float ghostOpacity;

        private int cachedFrames = -1;
        private MotionBlurBlendFunction cachedBlendFunction;
        private float cachedGaussMultiplier;

        private Vector2 cursorScale = Vector2.One;
        private Vector2 newPartScale = Vector2.One;
        private float partRotation;
        private float partInnerRotation;

        public float PartInnerRotation
        {
            set
            {
                partInnerRotation = value;
                snapshot?.SetInnerRotation(value);
            }
        }

        private bool active = true;

        public CursorGhosting(Func<Drawable>? createCursorVisual = null)
        {
            this.createCursorVisual = createCursorVisual;

            Clock = new FramedClock();
            RelativeSizeAxes = Axes.Both;
            Blending = BlendingParameters.Additive;
        }

        /// <summary>
        /// Whether the ghost layer is allowed to draw. Used by the menu cursor to require the skin cursor.
        /// </summary>
        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        public Vector2 CursorScale
        {
            get => cursorScale;
            set
            {
                if (cursorScale == value)
                    return;

                cursorScale = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        public Vector2 NewPartScale
        {
            get => newPartScale;
            set
            {
                if (newPartScale == value)
                    return;

                newPartScale = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        public float PartRotation
        {
            get => partRotation;
            set
            {
                if (partRotation == value)
                    return;

                partRotation = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        public override bool IsPresent => true;

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => true;

        internal int GhostCount => ghostCount;

        internal float GhostOpacity => ghostOpacity;

        [BackgroundDependencyLoader]
        private void load(CursorGhostingSettings settings, ISkinSource? skinSource = null)
        {
            this.settings = settings;
            this.skinSource = skinSource;

            settings.SettingsChanged += onSettingsChanged;

            if (skinSource != null)
                skinSource.SourceChanged += onSkinChanged;

            updateSnapshotState();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (settings != null)
                settings.SettingsChanged -= onSettingsChanged;

            if (skinSource != null)
                skinSource.SourceChanged -= onSkinChanged;

            base.Dispose(isDisposing);
        }

        private void createSnapshot()
        {
            if (createCursorVisual == null || IsDisposed)
                return;

            if (snapshot != null)
            {
                RemoveInternal(snapshot, true);
                snapshot = null;
            }

            snapshot = new CursorTrailSnapshot(createCursorVisual()) { Depth = 1 };
            snapshot.SetInnerRotation(partInnerRotation);
            AddInternal(snapshot);

            Invalidate(Invalidation.DrawNode);
        }

        private void onSkinChanged()
        {
            if (settings.Enabled.Value)
                Schedule(createSnapshot);
        }

        private void onSettingsChanged()
        {
            cachedFrames = -1;
            updateSnapshotState();
            Invalidate(Invalidation.DrawNode);
        }

        private void updateSnapshotState()
        {
            if (settings.Enabled.Value)
            {
                if (snapshot == null)
                    createSnapshot();
            }
            else if (snapshot != null)
            {
                RemoveInternal(snapshot, true);
                snapshot = null;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// Clears the recorded movement, preventing smears across pauses or screen transitions.
        /// </summary>
        public void Reset()
        {
            clearHistory();
            ghostCount = 0;
            Invalidate(Invalidation.DrawNode);
        }

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            if (settings != null)
                addSample(Time.Current, e.MousePosition);

            return base.OnMouseMove(e);
        }

        protected override void Update()
        {
            base.Update();

            if (settings == null)
                return;

            double now = Time.Current;
            double window = settings.Window * 1000;

            if (window <= 0)
            {
                clearHistory();
                ghostCount = 0;
                Invalidate(Invalidation.DrawNode);
                return;
            }

            if (hasLastSample && (now < lastSampleTime || now - lastSampleTime > Math.Max(500, window * 4)))
                clearHistory();

            if (!settings.Enabled.Value || !active)
            {
                ghostCount = 0;
                Invalidate(Invalidation.DrawNode);
                return;
            }

            int frames = Math.Clamp(settings.BlendFrames.Value, 2, max_ghosts);

            ensurePositionCapacity(frames);
            updateWeights(frames);

            ghostCount = frames;
            float maxSpreadSquared = 0;

            for (int i = 0; i < frames; i++)
            {
                double sampleTime = now + MotionBlurWeights.GetSampleTimeOffset(i, frames, settings.ReferenceFps.Value,
                    settings.Oversample.Value) * 1000;

                if (!tryGetPositionAt(sampleTime, out Vector2 position))
                {
                    ghostCount = i;
                    break;
                }

                ghostPositions[i] = position;
                maxSpreadSquared = Math.Max(maxSpreadSquared, Vector2.DistanceSquared(position, lastSamplePosition));
            }

            // Suppress the layer when the cursor is effectively stationary. Without this the weighted
            // copies would stack underneath the crisp cursor and create a constant halo.
            float spread = MathF.Sqrt(maxSpreadSquared);
            float movement = Math.Clamp((spread - 0.5f) / 6f, 0, 1);

            ghostOpacity = settings.Opacity.Value * movement;

            if (ghostOpacity <= 0)
                ghostCount = 0;

            Invalidate(Invalidation.DrawNode);
        }

        private void addSample(double time, Vector2 position)
        {
            if (historyCount > 0)
            {
                int lastIndex = (historyHead + max_history - 1) % max_history;
                GhostSample last = history[lastIndex];

                if (time < last.Time || time - last.Time > Math.Max(500, settings.Window * 1000 * 4))
                    clearHistory();
                else if (Vector2.DistanceSquared(last.Position, position) < 0.0001f)
                {
                    return;
                }
            }

            history[historyHead] = new GhostSample(time, position);
            historyHead = (historyHead + 1) % max_history;

            if (historyCount < max_history)
                historyCount++;

            hasLastSample = true;
            lastSampleTime = time;
            lastSamplePosition = position;
        }

        private void clearHistory()
        {
            historyHead = 0;
            historyCount = 0;
            hasLastSample = false;
            lastSampleTime = double.NegativeInfinity;
        }

        private bool tryGetPositionAt(double time, out Vector2 position)
        {
            if (historyCount == 0)
            {
                position = default;
                return false;
            }

            int oldestIndex = (historyHead + max_history - historyCount) % max_history;
            GhostSample previous = history[oldestIndex];

            if (time <= previous.Time)
            {
                position = previous.Position;
                return true;
            }

            for (int i = 1; i < historyCount; i++)
            {
                GhostSample current = history[(oldestIndex + i) % max_history];

                if (time > current.Time)
                {
                    previous = current;
                    continue;
                }

                double span = current.Time - previous.Time;

                if (span <= 0)
                {
                    position = current.Position;
                    return true;
                }

                if (span > max_interpolation_gap)
                {
                    position = time - previous.Time < current.Time - time ? previous.Position : current.Position;
                    return true;
                }

                position = Vector2.Lerp(previous.Position, current.Position, (float)((time - previous.Time) / span));
                return true;
            }

            position = previous.Position;
            return true;
        }

        private void ensurePositionCapacity(int frames)
        {
            if (ghostPositions.Length < frames)
                ghostPositions = new Vector2[frames];
        }

        private void updateWeights(int frames)
        {
            if (cachedFrames == frames
                && cachedBlendFunction == settings.BlendFunction.Value
                && cachedGaussMultiplier == settings.GaussMultiplier.Value)
            {
                return;
            }

            weights = MotionBlurWeights.Calculate(frames, settings.BlendFunction.Value, settings.GaussMultiplier.Value);

            cachedFrames = frames;
            cachedBlendFunction = settings.BlendFunction.Value;
            cachedGaussMultiplier = settings.GaussMultiplier.Value;
        }

        protected override DrawNode CreateDrawNode() => new GhostingDrawNode(this);

        private readonly struct GhostSample
        {
            public readonly double Time;
            public readonly Vector2 Position;

            public GhostSample(double time, Vector2 position)
            {
                Time = time;
                Position = position;
            }
        }

        private class GhostingDrawNode : CompositeDrawableDrawNode
        {
            private readonly CursorGhosting source;

            private CursorTrailSnapshot? snapshot;
            private Vector2[] positions = Array.Empty<Vector2>();
            private float[] weights = Array.Empty<float>();
            private int count;
            private float opacity;
            private Vector2 cursorScale;
            private Vector2 newPartScale;
            private float rotation;

            private IVertexBatch<TexturedVertex2D>? vertexBatch;

            public GhostingDrawNode(CursorGhosting source)
                : base(source)
            {
                this.source = source;
            }

            public override void ApplyState()
            {
                base.ApplyState();

                snapshot = source.snapshot;
                count = source.ghostCount;
                opacity = source.ghostOpacity;
                cursorScale = source.cursorScale;
                newPartScale = source.newPartScale;
                rotation = source.partRotation;

                if (positions.Length < count)
                    positions = new Vector2[count];

                Array.Copy(source.ghostPositions, positions, count);

                if (weights.Length < count)
                    weights = new float[count];

                Array.Copy(source.weights, weights, count);
            }

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);
                drawGhosts(renderer);
            }

            private void drawGhosts(IRenderer renderer)
            {
                if (count == 0 || opacity <= 0 || snapshot == null)
                    return;

                Texture? texture = snapshot.RenderedTexture;

                if (texture == null)
                    return;

                IVertexBatch<TexturedVertex2D> batch =
                    vertexBatch ??= renderer.CreateQuadBatch<TexturedVertex2D>(max_ghosts, 1);

                renderer.SetBlend(BlendingParameters.Additive);

                Shader.Bind();
                texture.Bind();

                RectangleF textureRect = texture.GetTextureRect();
                Vector2 partSize = snapshot.Size;

                float sin = MathF.Sin(float.DegreesToRadians(rotation));
                float cos = MathF.Cos(float.DegreesToRadians(rotation));

                Color4 drawColour = DrawColourInfo.Colour.TopLeft.Linear;

                renderer.PushLocalMatrix(DrawInfo.Matrix);

                for (int i = 0; i < count; i++)
                {
                    float alpha = weights[i] * opacity * drawColour.A;

                    if (alpha <= 0)
                        continue;

                    addQuad(renderer, batch, positions[i], partSize, textureRect,
                        new Color4(drawColour.R, drawColour.G, drawColour.B, alpha), sin, cos);
                }

                renderer.PopLocalMatrix();

                batch.Draw();
                Shader.Unbind();
            }

            private void addQuad(IRenderer renderer, IVertexBatch<TexturedVertex2D> batch, Vector2 position,
                                 Vector2 partSize, RectangleF textureRect, Color4 colour, float sin, float cos)
            {
                Vector2 halfSize = partSize * newPartScale * cursorScale * 0.5f;

                Vector2 topLeft = rotateAround(position + new Vector2(-halfSize.X, -halfSize.Y), position, sin, cos);
                Vector2 topRight = rotateAround(position + new Vector2(halfSize.X, -halfSize.Y), position, sin, cos);
                Vector2 bottomLeft = rotateAround(position + new Vector2(-halfSize.X, halfSize.Y), position, sin, cos);
                Vector2 bottomRight = rotateAround(position + new Vector2(halfSize.X, halfSize.Y), position, sin, cos);

                Vector4 textureRectangle = new Vector4(0, 0, 1, 1);

                batch.Add(new TexturedVertex2D(renderer)
                {
                    Position = bottomLeft,
                    TexturePosition = textureRect.BottomLeft,
                    TextureRect = textureRectangle,
                    Colour = colour,
                });

                batch.Add(new TexturedVertex2D(renderer)
                {
                    Position = bottomRight,
                    TexturePosition = textureRect.BottomRight,
                    TextureRect = textureRectangle,
                    Colour = colour,
                });

                batch.Add(new TexturedVertex2D(renderer)
                {
                    Position = topRight,
                    TexturePosition = textureRect.TopRight,
                    TextureRect = textureRectangle,
                    Colour = colour,
                });

                batch.Add(new TexturedVertex2D(renderer)
                {
                    Position = topLeft,
                    TexturePosition = textureRect.TopLeft,
                    TextureRect = textureRectangle,
                    Colour = colour,
                });
            }

            private static Vector2 rotateAround(Vector2 input, Vector2 origin, float sin, float cos)
            {
                float xTranslated = input.X - origin.X;
                float yTranslated = input.Y - origin.Y;

                return new Vector2(xTranslated * cos - yTranslated * sin, xTranslated * sin + yTranslated * cos) +
                       origin;
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                vertexBatch?.Dispose();
            }
        }
    }
}
