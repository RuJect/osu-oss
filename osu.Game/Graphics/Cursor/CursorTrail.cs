// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Rendering.Vertices;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.Visualisation;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Timing;
using osuTK;
using osuTK.Graphics;
using osuTK.Graphics.ES30;

namespace osu.Game.Graphics.Cursor
{
    [DrawVisualiserHidden]
    public partial class CursorTrail : Drawable, IRequireHighFrequencyMousePosition
    {
        private const int max_sprites = 2048;
        private const float ribbon_gap = 0.2f;

        /// <summary>
        /// An exponentiating factor to ease the trail fade.
        /// </summary>
        protected virtual float FadeExponent => 1.7f;

        /// <summary>
        /// The scale used on creation of a new trail part.
        /// </summary>
        public Vector2 NewPartScale { get; set; } = Vector2.One;

        /// <summary>
        /// The rotation (in degrees) to apply to trail parts when <see cref="AllowPartRotation"/> is <c>true</c>.
        /// </summary>
        public float PartRotation { get; set; }

        /// <summary>
        /// Whether to rotate trail parts based on the value of <see cref="PartRotation"/>.
        /// </summary>
        protected bool AllowPartRotation { get; set; }

        /// <summary>
        /// An optional override for <see cref="AllowPartRotation"/>.
        /// </summary>
        public bool? AllowPartRotationOverride { get; set; }

        /// <summary>
        /// A multiplier applied to the trail opacity.
        /// </summary>
        public float Opacity
        {
            get => opacity;
            set
            {
                value = Math.Clamp(value, 0, 1);

                if (opacity == value)
                    return;

                opacity = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private float opacity = 1;

        /// <summary>
        /// A multiplier applied to the scale of newly created trail parts.
        /// </summary>
        public float PartScaleMultiplier
        {
            get => partScaleMultiplier;
            set
            {
                value = Math.Max(0, value);

                if (partScaleMultiplier == value)
                    return;

                partScaleMultiplier = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private float partScaleMultiplier = 1;

        /// <summary>
        /// A multiplier applied to <see cref="FadeDuration"/>.
        /// </summary>
        public float FadeDurationMultiplier
        {
            get => fadeDurationMultiplier;
            set
            {
                value = Math.Max(0.01f, value);

                if (fadeDurationMultiplier == value)
                    return;

                fadeDurationMultiplier = value;
                clearHistory();
            }
        }

        private float fadeDurationMultiplier = 1;

        /// <summary>
        /// A multiplier applied to <see cref="FadeExponent"/>.
        /// </summary>
        public float FadeExponentMultiplier
        {
            get => fadeExponentMultiplier;
            set
            {
                value = Math.Max(0.01f, value);

                if (fadeExponentMultiplier == value)
                    return;

                fadeExponentMultiplier = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private float fadeExponentMultiplier = 1;

        /// <summary>
        /// A multiplier applied to the trail's part density. Higher values result in more parts.
        /// </summary>
        public float DensityMultiplier
        {
            get => densityMultiplier;
            set
            {
                value = Math.Clamp(value, 0.01f, 100);

                if (densityMultiplier == value)
                    return;

                densityMultiplier = value;
                clearHistory();
            }
        }

        private float densityMultiplier = 1;

        /// <summary>
        /// An optional override for <see cref="InterpolateMovements"/>.
        /// </summary>
        public bool? InterpolateMovementsOverride { get; set; }

        /// <summary>
        /// An optional override for <see cref="AvoidDrawingNearCursor"/>.
        /// </summary>
        public bool? AvoidDrawingNearCursorOverride { get; set; }

        /// <summary>
        /// The first colour of a trail that fades from <see cref="GradientStart"/> to <see cref="GradientEnd"/>.
        /// When both values are set, the trail is coloured along its length rather than per part.
        /// </summary>
        public Colour4? GradientStart
        {
            get => gradientStart;
            set
            {
                if (gradientStart == value)
                    return;

                gradientStart = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// The second colour of a trail that fades from <see cref="GradientStart"/> to <see cref="GradientEnd"/>.
        /// </summary>
        public Colour4? GradientEnd
        {
            get => gradientEnd;
            set
            {
                if (gradientEnd == value)
                    return;

                gradientEnd = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private Colour4? gradientStart;
        private Colour4? gradientEnd;

        /// <summary>
        /// An optional override for the trail part origin.
        /// </summary>
        public Anchor? TrailOriginOverride { get; set; }

        /// <summary>
        /// An optional override for the trail blending mode, applied after the effect has loaded.
        /// </summary>
        public BlendingParameters? BlendingOverride { get; set; }

        /// <summary>
        /// Whether colours provided by <see cref="GetPartColour"/> should be used.
        /// When <c>false</c>, appearance overrides take precedence.
        /// </summary>
        public bool UseEffectColours { get; set; } = true;

        /// <summary>
        /// Returns a scale multiplier for a part at the given normalised age (0 is newest, 1 is oldest).
        /// </summary>
        public virtual float GetPartScale(float age) => 1;

        /// <summary>
        /// Returns an opacity multiplier for a part at the given normalised age (0 is newest, 1 is oldest).
        /// </summary>
        public virtual float GetPartAlpha(float age) => 1;

        /// <summary>
        /// Returns a colour override for a part at the given normalised age (0 is newest, 1 is oldest).
        /// </summary>
        public virtual Colour4? GetPartColour(float age) => null;

        private Vector2 cursorScale = Vector2.One;

        public Vector2 CursorScale
        {
            get => cursorScale;
            set
            {
                cursorScale = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// The trail part texture origin.
        /// </summary>
        protected Anchor TrailOrigin
        {
            get => trailOrigin;
            set
            {
                trailOrigin = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private readonly TrailPart[] parts = new TrailPart[max_sprites];
        private Anchor trailOrigin = Anchor.Centre;
        private int currentIndex;
        private long partsEmitted;
        private IShader shader;
        private double timeOffset;
        private float time;

        public CursorTrail()
        {
            // as we are currently very dependent on having a running clock, let's make our own clock for the time being.
            Clock = new FramedClock();

            RelativeSizeAxes = Axes.Both;

            clearHistory();
        }

        private void clearHistory()
        {
            // An invalid slot must not participate in particle or ribbon rendering.
            Array.Fill(parts, new TrailPart { InvalidationID = -1 });
            currentIndex = 0;
            partsEmitted = 0;
            time = 0;
            timeOffset = Time.Current;

            lastPosition = null;
            resampler = new InputResampler();
            lastEmissionTime = double.NegativeInfinity;
            lastRibbonInputTime = double.NegativeInfinity;
            trailDistance = 0;
            ribbonStroke = 0;

            Invalidate(Invalidation.DrawNode);
        }

        [BackgroundDependencyLoader]
        private void load(IRenderer renderer, ShaderManager shaders)
        {
            texture ??= renderer.WhitePixel;
            shader = shaders.Load(@"CursorTrail", FragmentShaderDescriptor.TEXTURE);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (BlendingOverride.HasValue)
                Blending = BlendingOverride.Value;

            resetTime();
        }

        internal CursorTrailSnapshot Snapshot { get; set; }

        private Texture texture;

        public Texture Texture
        {
            get => texture;
            set
            {
                if (texture == value)
                    return;

                texture = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// The amount of time to fade the cursor trail pieces.
        /// </summary>
        protected virtual double FadeDuration => 300;

        public override bool IsPresent => true;

        protected override void Update()
        {
            base.Update();

            Invalidate(Invalidation.DrawNode);

            const int fade_clock_reset_threshold = 1000000;

            time = (float)((Time.Current - timeOffset) / (FadeDuration * FadeDurationMultiplier));
            if (time > fade_clock_reset_threshold)
                resetTime();
        }

        private void resetTime()
        {
            for (int i = 0; i < parts.Length; ++i)
            {
                parts[i].Time -= time;

                if (parts[i].InvalidationID != -1)
                    ++parts[i].InvalidationID;
            }

            time = 0;
            timeOffset = Time.Current;
        }

        /// <summary>
        /// Whether to interpolate mouse movements and add trail pieces at intermediate points.
        /// </summary>
        protected virtual bool InterpolateMovements => true;

        protected virtual float IntervalMultiplier => 1.0f;
        protected virtual bool AvoidDrawingNearCursor => false;

        protected virtual double EmissionInterval => 0;
        protected virtual float RibbonWidth => 0;
        protected virtual Colour4? GetRibbonColour(float age, float distance) => GetPartColour(age);

        private double lastEmissionTime = double.NegativeInfinity;
        private float trailDistance;
        private int ribbonStroke;
        private Vector2? lastPosition;
        private double lastRibbonInputTime = double.NegativeInfinity;
        private InputResampler resampler = new InputResampler();

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => true;

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            AddTrail(e.ScreenSpaceMousePosition);
            return base.OnMouseMove(e);
        }

        protected void AddTrail(Vector2 position)
        {
            position = ToLocalSpace(position);

            if (EmissionInterval > 0)
            {
                if (position != lastPosition && Time.Current - lastEmissionTime >= EmissionInterval / DensityMultiplier)
                {
                    lastEmissionTime = Time.Current;
                    lastPosition = position;
                    addPart(position);
                }

                return;
            }

            if (RibbonWidth > 0)
            {
                if (Time.Current - lastRibbonInputTime > ribbon_gap * FadeDuration * FadeDurationMultiplier)
                {
                    ribbonStroke++;
                    lastPosition = null;
                    resampler = new InputResampler();
                }

                lastRibbonInputTime = Time.Current;
            }

            bool interpolateMovements = InterpolateMovementsOverride ?? InterpolateMovements;
            bool avoidDrawingNearCursor = AvoidDrawingNearCursorOverride ?? AvoidDrawingNearCursor;

            if (interpolateMovements)
            {
                if (!lastPosition.HasValue)
                {
                    lastPosition = position;
                    resampler.AddPosition(position);

                    if (RibbonWidth > 0 && !avoidDrawingNearCursor)
                        addPart(position);
                    return;
                }

                foreach (Vector2 pos2 in resampler.AddPosition(position))
                {
                    Trace.Assert(lastPosition.HasValue);

                    Vector2 pos1 = lastPosition.Value;
                    Vector2 diff = pos2 - pos1;
                    float distance = diff.Length;
                    Vector2 direction = diff / distance;

                    float interval = (RibbonWidth > 0 ? RibbonWidth : Snapshot?.CursorWidth ?? Texture.DisplayWidth) * CursorScale.X / 2.5f * IntervalMultiplier / DensityMultiplier;
                    float stopAt = distance - (avoidDrawingNearCursor ? interval : 0);

                    for (float d = interval; d < stopAt; d += interval)
                    {
                        lastPosition = pos1 + direction * d;
                        addPart(lastPosition.Value);
                    }
                }
            }
            else
            {
                lastPosition = position;
                addPart(lastPosition.Value);
            }
        }

        private void addPart(Vector2 localSpacePosition)
        {
            ref TrailPart previous = ref parts[(currentIndex + max_sprites - 1) % max_sprites];
            if (previous.InvalidationID >= 0 && previous.Stroke == ribbonStroke)
                trailDistance += Vector2.Distance(previous.Position, localSpacePosition);

            parts[currentIndex].Distance = trailDistance;
            parts[currentIndex].Sequence = partsEmitted++;
            parts[currentIndex].Stroke = ribbonStroke;

            parts[currentIndex].Position = localSpacePosition;
            parts[currentIndex].Time = time + 1;
            parts[currentIndex].Scale = NewPartScale;
            ++parts[currentIndex].InvalidationID;

            currentIndex = (currentIndex + 1) % max_sprites;
        }

        protected override DrawNode CreateDrawNode() => new TrailDrawNode(this);

        private struct TrailPart
        {
            public Vector2 Position;
            public float Time;
            public float Distance;
            public double Sequence;
            public int Stroke;
            public Vector2 Scale;
            public long InvalidationID;
        }

        internal static (Color4 Left, Color4 Right) SampleRibbonEdge(ColourInfo colours, float distance, float halfPeriod)
        {
            float u = 1 - MathF.Abs(distance / halfPeriod % 2 - 1);
            return (
                lerp(colours.TopLeft.Linear, colours.TopRight.Linear, u),
                lerp(colours.BottomLeft.Linear, colours.BottomRight.Linear, u));
        }

        internal static float AlongTrailProgress(float distanceFromHead, float length, double samplesFromHead, double sampleSpan)
            => Math.Clamp(length > 0 ? distanceFromHead / length : sampleSpan > 0 ? (float)(samplesFromHead / sampleSpan) : 0, 0, 1);

        private static Colour4 lerp(Colour4 start, Colour4 end, float t)
            => new Colour4(
                start.R + (end.R - start.R) * t,
                start.G + (end.G - start.G) * t,
                start.B + (end.B - start.B) * t,
                start.A + (end.A - start.A) * t);

        private class TrailDrawNode : DrawNode
        {
            protected new CursorTrail Source => (CursorTrail)base.Source;

            private IShader shader;
            private Texture texture;
            private CursorTrailSnapshot snapshot;
            private Vector2 snapshotSize;

            private float time;
            private float fadeExponent;
            private float angle;
            private Vector2 cursorScale;
            private float opacity;
            private float partScaleMultiplier;
            private Colour4? gradientStart;
            private Colour4? gradientEnd;

            private readonly TrailPart[] parts = new TrailPart[max_sprites];
            private Vector2 originPosition;
            private int nextPart;
            private float gradientHeadDistance;
            private float gradientLength;
            private double gradientHeadSequence;
            private double gradientSequenceSpan;

            private IVertexBatch<TexturedTrailVertex> vertexBatch;

            public TrailDrawNode(CursorTrail source)
                : base(source)
            {
            }

            public override void ApplyState()
            {
                base.ApplyState();

                shader = Source.shader;
                texture = Source.texture;
                snapshot = Source.Snapshot;
                snapshotSize = snapshot?.Size ?? Vector2.Zero;
                time = Source.time;
                fadeExponent = Source.FadeExponent * Source.FadeExponentMultiplier;
                angle = (Source.AllowPartRotationOverride ?? Source.AllowPartRotation) ? float.DegreesToRadians(Source.PartRotation) : 0;
                cursorScale = Source.cursorScale;
                opacity = Source.Opacity;
                partScaleMultiplier = Source.PartScaleMultiplier;
                gradientStart = Source.GradientStart?.ToLinear();
                gradientEnd = Source.GradientEnd?.ToLinear();

                Vector2 originPosition = Vector2.Zero;

                if (Source.TrailOriginOverride.HasValue)
                {
                    if (Source.TrailOriginOverride.Value.HasFlag(Anchor.x1))
                        originPosition.X = 0.5f;
                    else if (Source.TrailOriginOverride.Value.HasFlag(Anchor.x2))
                        originPosition.X = 1f;

                    if (Source.TrailOriginOverride.Value.HasFlag(Anchor.y1))
                        originPosition.Y = 0.5f;
                    else if (Source.TrailOriginOverride.Value.HasFlag(Anchor.y2))
                        originPosition.Y = 1f;
                }
                else
                {
                    if (Source.TrailOrigin.HasFlag(Anchor.x1))
                        originPosition.X = 0.5f;
                    else if (Source.TrailOrigin.HasFlag(Anchor.x2))
                        originPosition.X = 1f;

                    if (Source.TrailOrigin.HasFlag(Anchor.y1))
                        originPosition.Y = 0.5f;
                    else if (Source.TrailOrigin.HasFlag(Anchor.y2))
                        originPosition.Y = 1f;
                }

                this.originPosition = originPosition;

                nextPart = Source.currentIndex;
                Source.parts.CopyTo(parts, 0);
            }

            private IUniformBuffer<CursorTrailParameters> cursorTrailParameters;

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);

                Texture partTexture = snapshot == null ? texture : snapshot.RenderedTexture;
                if (partTexture == null)
                    return;

                Vector2 partSize = snapshot == null ? partTexture.DisplaySize : snapshotSize;

                vertexBatch ??= renderer.CreateQuadBatch<TexturedTrailVertex>(max_sprites, 1);

                cursorTrailParameters ??= renderer.CreateUniformBuffer<CursorTrailParameters>();
                cursorTrailParameters.Data = cursorTrailParameters.Data with
                {
                    FadeClock = time,
                    FadeExponent = fadeExponent
                };

                shader.Bind();
                shader.BindUniformBlock("m_CursorTrailParameters", cursorTrailParameters);

                partTexture.Bind();

                RectangleF textureRect = partTexture.GetTextureRect();

                renderer.PushLocalMatrix(DrawInfo.Matrix);

                float sin = MathF.Sin(angle);
                float cos = MathF.Cos(angle);

                if (gradientStart.HasValue && gradientEnd.HasValue)
                    measureGradient();

                if (Source.RibbonWidth > 0)
                    drawRibbon(textureRect.Centre);
                else
                    drawParticles(partSize, textureRect, sin, cos);

                renderer.PopLocalMatrix();

                vertexBatch.Draw();
                shader.Unbind();
            }

            private void drawParticles(Vector2 partSize, RectangleF textureRect, float sin, float cos)
            {
                foreach (var part in parts)
                {
                    if (part.InvalidationID == -1)
                        continue;

                    float partAge = time - part.Time;

                    if (partAge >= 0)
                        continue;

                    float age = Math.Clamp((partAge + 1) / 2, 0, 1);

                    Vector2 partScale = part.Scale * partScaleMultiplier * Source.GetPartScale(age);
                    float partOpacity = opacity * Source.GetPartAlpha(age);

                    Colour4? gradientColour = alongTrailColour(part) ?? (Source.UseEffectColours ? Source.GetPartColour(age)?.ToLinear() : null);

                    addVertex(
                        new Vector2(
                            part.Position.X - partSize.X * originPosition.X * partScale.X * cursorScale.X,
                            part.Position.Y + partSize.Y * (1 - originPosition.Y) * partScale.Y * cursorScale.Y),
                        part.Position, textureRect.BottomLeft, DrawColourInfo.Colour.BottomLeft.Linear, part.Time, gradientColour, partOpacity, sin, cos);

                    addVertex(
                        new Vector2(
                            part.Position.X + partSize.X * (1 - originPosition.X) * partScale.X * cursorScale.X,
                            part.Position.Y + partSize.Y * (1 - originPosition.Y) * partScale.Y * cursorScale.Y),
                        part.Position, textureRect.BottomRight, DrawColourInfo.Colour.BottomRight.Linear, part.Time, gradientColour, partOpacity, sin, cos);

                    addVertex(
                        new Vector2(
                            part.Position.X + partSize.X * (1 - originPosition.X) * partScale.X * cursorScale.X,
                            part.Position.Y - partSize.Y * originPosition.Y * partScale.Y * cursorScale.Y),
                        part.Position, textureRect.TopRight, DrawColourInfo.Colour.TopRight.Linear, part.Time, gradientColour, partOpacity, sin, cos);

                    addVertex(
                        new Vector2(
                            part.Position.X - partSize.X * originPosition.X * partScale.X * cursorScale.X,
                            part.Position.Y - partSize.Y * originPosition.Y * partScale.Y * cursorScale.Y),
                        part.Position, textureRect.TopLeft, DrawColourInfo.Colour.TopLeft.Linear, part.Time, gradientColour, partOpacity, sin, cos);
                }
            }

            private void drawRibbon(Vector2 uv)
            {
                Vector2? previousNormal = null;

                for (int i = 0; i < max_sprites - 1; i++)
                {
                    TrailPart start = parts[(nextPart + i) % max_sprites];
                    TrailPart end = parts[(nextPart + i + 1) % max_sprites];
                    Vector2 delta = end.Position - start.Position;

                    // Break the ribbon after a pause instead of bridging it on the next mouse move.
                    if (time >= end.Time || !connects(start, end))
                    {
                        previousNormal = null;
                        continue;
                    }

                    Vector2 normal = new Vector2(-delta.Y, delta.X) / delta.Length;
                    drawRibbonSegment(start, end, previousNormal ?? normal, normal, uv);
                    previousNormal = normal;
                }
            }

            private void measureGradient()
            {
                TrailPart head = default;
                TrailPart tail = default;
                TrailPart brightTail = default;
                int visibleCount = 0;
                int brightCount = 0;
                float minimumRemainingTime = MathF.Pow(0.1f, 1 / fadeExponent);

                for (int offset = 1; offset <= max_sprites; offset++)
                {
                    TrailPart part = parts[(nextPart + max_sprites - offset) % max_sprites];

                    if (part.InvalidationID < 0 || part.Time <= time)
                        break;

                    if (Source.RibbonWidth > 0 && !hasVisibleRibbonSegment(offset, part))
                        continue;

                    if (visibleCount++ == 0)
                        head = part;

                    tail = part;
                    if (part.Time - time >= minimumRemainingTime)
                    {
                        brightTail = part;
                        brightCount++;
                    }
                }

                if (brightCount >= 2)
                    tail = brightTail;

                gradientHeadDistance = head.Distance;
                gradientLength = head.Distance - tail.Distance;
                gradientHeadSequence = head.Sequence;
                gradientSequenceSpan = head.Sequence - tail.Sequence;
            }

            private bool hasVisibleRibbonSegment(int offset, TrailPart part)
            {
                int index = (nextPart + max_sprites - offset) % max_sprites;

                if (offset > 1 && connects(part, parts[(index + 1) % max_sprites]))
                    return true;

                return offset < max_sprites && connects(parts[(index + max_sprites - 1) % max_sprites], part);
            }

            private static bool connects(TrailPart start, TrailPart end)
                => start.InvalidationID >= 0 && end.InvalidationID >= 0 && start.Stroke == end.Stroke
                   && Vector2.DistanceSquared(start.Position, end.Position) > 0.0001f;

            private Colour4? alongTrailColour(TrailPart part)
            {
                if (!gradientStart.HasValue || !gradientEnd.HasValue)
                    return null;

                float amount = AlongTrailProgress(gradientHeadDistance - part.Distance, gradientLength,
                    gradientHeadSequence - part.Sequence, gradientSequenceSpan);
                return lerp(gradientStart.Value, gradientEnd.Value, amount);
            }

            private void drawRibbonSegment(TrailPart start, TrailPart end, Vector2 startNormal, Vector2 endNormal, Vector2 uv)
            {
                float period = Math.Max(1, 48 * cursorScale.X * partScaleMultiplier);
                var colour = DrawColourInfo.Colour;
                bool variesAlongRibbon = !gradientStart.HasValue
                                         && (!colour.TopLeft.Equals(colour.TopRight) || !colour.BottomLeft.Equals(colour.BottomRight));
                float distance = end.Distance - start.Distance;
                float boundary = (MathF.Floor(start.Distance / period) + 1) * period;

                if (variesAlongRibbon && distance > 0)
                {
                    TrailPart previous = start;
                    Vector2 previousNormal = startNormal;

                    // Bound subdivision even for discontinuous input or extreme scale overrides.
                    for (int i = 0; i < 16 && boundary < end.Distance; i++, boundary += period)
                    {
                        float t = (boundary - start.Distance) / distance;
                        var middle = new TrailPart
                        {
                            Position = Vector2.Lerp(start.Position, end.Position, t),
                            Scale = Vector2.Lerp(start.Scale, end.Scale, t),
                            Time = start.Time + (end.Time - start.Time) * t,
                            Distance = boundary,
                            Sequence = start.Sequence + (end.Sequence - start.Sequence) * t
                        };
                        Vector2 middleNormal = Vector2.Lerp(startNormal, endNormal, t);
                        addRibbonEdge(previous, previousNormal, uv, period, reverse: false);
                        addRibbonEdge(middle, middleNormal, uv, period, reverse: true);
                        previous = middle;
                        previousNormal = middleNormal;
                    }

                    start = previous;
                    startNormal = previousNormal;
                }

                addRibbonEdge(start, startNormal, uv, period, reverse: false);
                addRibbonEdge(end, endNormal, uv, period, reverse: true);
            }

            private void addRibbonEdge(TrailPart part, Vector2 normal, Vector2 uv, float period, bool reverse)
            {
                float age = Math.Clamp((time - part.Time + 1) / 2, 0, 1);
                float scale = Source.RibbonWidth * 0.5f * partScaleMultiplier * part.Scale.X * cursorScale.X * Source.GetPartScale(age);
                Vector2 offset = normal * scale;
                Colour4? tint = alongTrailColour(part) ?? (Source.UseEffectColours ? Source.GetRibbonColour(age, part.Distance)?.ToLinear() : null);
                float alpha = opacity * Source.GetPartAlpha(age);
                var (left, right) = SampleRibbonEdge(DrawColourInfo.Colour, part.Distance, period);

                if (reverse)
                {
                    addVertex(part.Position - offset, part.Position, uv, left, part.Time, tint, alpha, 0, 1);
                    addVertex(part.Position + offset, part.Position, uv, right, part.Time, tint, alpha, 0, 1);
                }
                else
                {
                    addVertex(part.Position + offset, part.Position, uv, right, part.Time, tint, alpha, 0, 1);
                    addVertex(part.Position - offset, part.Position, uv, left, part.Time, tint, alpha, 0, 1);
                }
            }

            private void addVertex(Vector2 position, Vector2 origin, Vector2 texturePosition, Color4 drawColour, float partTime, Colour4? gradientColour, float partOpacity,
                                   float sin, float cos)
            {
                if (gradientColour.HasValue)
                    drawColour = gradientColour.Value * (Colour4)drawColour;

                vertexBatch.Add(new TexturedTrailVertex
                {
                    Position = rotateAround(position, origin, sin, cos),
                    TexturePosition = texturePosition,
                    TextureRect = new Vector4(0, 0, 1, 1),
                    Colour = multiplyOpacity(drawColour, partOpacity),
                    Time = partTime
                });
            }

            private Color4 multiplyOpacity(Color4 colour, float opacity)
            {
                if (opacity >= 1)
                    return colour;

                float rgb = DrawColourInfo.Blending.Source == BlendingType.SrcAlpha ? 1 : opacity;
                return new Color4(colour.R * rgb, colour.G * rgb, colour.B * rgb, colour.A * opacity);
            }

            private static Vector2 rotateAround(Vector2 input, Vector2 origin, float sin, float cos)
            {
                float xTranslated = input.X - origin.X;
                float yTranslated = input.Y - origin.Y;

                return new Vector2(xTranslated * cos - yTranslated * sin, xTranslated * sin + yTranslated * cos) + origin;
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                vertexBatch?.Dispose();
                cursorTrailParameters?.Dispose();
            }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private record struct CursorTrailParameters
            {
                public UniformFloat FadeClock;
                public UniformFloat FadeExponent;
                private readonly UniformPadding8 pad1;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TexturedTrailVertex : IEquatable<TexturedTrailVertex>, IVertex
        {
            [VertexMember(2, VertexAttribPointerType.Float)]
            public Vector2 Position;

            [VertexMember(4, VertexAttribPointerType.Float)]
            public Color4 Colour;

            [VertexMember(2, VertexAttribPointerType.Float)]
            public Vector2 TexturePosition;

            [VertexMember(4, VertexAttribPointerType.Float)]
            public Vector4 TextureRect;

            [VertexMember(1, VertexAttribPointerType.Float)]
            public float Time;

            public bool Equals(TexturedTrailVertex other)
            {
                return Position.Equals(other.Position)
                       && TexturePosition.Equals(other.TexturePosition)
                       && Colour.Equals(other.Colour)
                       && Time.Equals(other.Time);
            }
        }
    }
}
