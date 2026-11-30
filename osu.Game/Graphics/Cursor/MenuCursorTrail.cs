// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// A cursor trail for the menu cursor, mirroring the osu! gameplay cursor trail.
    /// </summary>
    internal partial class MenuCursorTrail : Container
    {
        private CursorTrail? currentTrail;

        public Vector2 CursorScale
        {
            set
            {
                if (currentTrail != null)
                    currentTrail.CursorScale = value;
            }
        }

        public Vector2 NewPartScale
        {
            set
            {
                if (currentTrail != null)
                    currentTrail.NewPartScale = value;
            }
        }

        public float PartRotation
        {
            set
            {
                if (currentTrail != null)
                    currentTrail.PartRotation = value;
            }
        }

        private ISkinSource? skinSource;

        [BackgroundDependencyLoader]
        private void load(ISkinSource? skinSource = null)
        {
            RelativeSizeAxes = Axes.Both;

            this.skinSource = skinSource;

            if (skinSource != null)
                skinSource.SourceChanged += onSkinSourceChanged;

            buildTrail();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skinSource != null)
                skinSource.SourceChanged -= onSkinSourceChanged;

            base.Dispose(isDisposing);
        }

        private void onSkinSourceChanged() => Schedule(buildTrail);

        private void buildTrail()
        {
            if (currentTrail != null)
            {
                Remove(currentTrail, true);
                currentTrail = null;
            }

            currentTrail = createTrail();
            Add(currentTrail);
        }

        private CursorTrail createTrail()
        {
            if (skinSource?.AllSources.Any(s => s is ArgonSkin) == true)
                return new ArgonMenuCursorTrail();

            ISkin? legacySkin = skinSource?.FindProvider(s => s.GetTexture(@"cursortrail") != null);

            if (legacySkin != null)
                return new LegacyMenuCursorTrail(legacySkin);

            return new DefaultMenuCursorTrail();
        }

        private partial class DefaultMenuCursorTrail : CursorTrail
        {
            [BackgroundDependencyLoader]
            private void load(TextureStore textures)
            {
                Texture = textures.Get(@"Cursor/cursortrail");
                Scale = new Vector2(1 / Texture.ScaleAdjust);
            }
        }

        private partial class ArgonMenuCursorTrail : CursorTrail
        {
            protected override float IntervalMultiplier => 0.4f;

            protected override float FadeExponent => 4;

            [BackgroundDependencyLoader]
            private void load(TextureStore textures)
            {
                Texture = textures.Get(@"Cursor/cursortrail");
                Scale = new Vector2(0.8f / Texture.ScaleAdjust);

                Blending = BlendingParameters.Additive;

                Alpha = 0.8f;
            }
        }

        private partial class LegacyMenuCursorTrail : CursorTrail
        {
            private readonly ISkin skin;
            private const double disjoint_trail_time_separation = 1000 / 60.0;

            public bool DisjointTrail { get; private set; }
            private double lastTrailTime;

            private IBindable<float> cursorSize = null!;

            private Vector2? currentPosition;

            public LegacyMenuCursorTrail(ISkin skin)
            {
                this.skin = skin;
            }

            [BackgroundDependencyLoader]
            private void load(OsuConfigManager config, ISkinSource skinSource)
            {
                cursorSize = config.GetBindable<float>(OsuSetting.GameplayCursorSize).GetBoundCopy();
                AllowPartRotation = skin.GetConfig<LegacyCursorSkinConfiguration, bool>(LegacyCursorSkinConfiguration.CursorTrailRotate)?.Value ?? true;

                Texture = skin.GetTexture(@"cursortrail");

                // Cursor and cursor trail components are sourced from potentially different skin sources.
                // Stable always chooses cursor trail disjoint behaviour based on the cursor texture lookup source, so we need to fetch where that occurred.
                // See https://github.com/peppy/osu-stable-reference/blob/3ea48705eb67172c430371dcfc8a16a002ed0d3d/osu!/Graphics/Skinning/SkinManager.cs#L269
                var cursorProvider = skinSource.FindProvider(s => s.GetTexture(@"cursor") != null);
                DisjointTrail = cursorProvider?.GetTexture(@"cursormiddle") == null;

                if (DisjointTrail)
                {
                    bool centre = skin.GetConfig<LegacyCursorSkinConfiguration, bool>(LegacyCursorSkinConfiguration.CursorCentre)?.Value ?? true;

                    TrailOrigin = centre ? Anchor.Centre : Anchor.TopLeft;
                    Blending = BlendingParameters.Inherit;
                }
                else
                {
                    Blending = BlendingParameters.Additive;
                }

                Texture?.ScaleAdjust *= LegacySkin.STABLE_MAGIC_SCALE_FACTOR;
            }

            protected override double FadeDuration => DisjointTrail ? 150 : 500;
            protected override float FadeExponent => 1;

            protected override bool InterpolateMovements => !DisjointTrail;

            protected override float IntervalMultiplier => 1 / Math.Max(cursorSize.Value, 1);
            protected override bool AvoidDrawingNearCursor => !DisjointTrail;

            protected override void Update()
            {
                base.Update();

                if (!DisjointTrail || !currentPosition.HasValue)
                    return;

                if (Time.Current - lastTrailTime >= disjoint_trail_time_separation)
                {
                    lastTrailTime = Time.Current;
                    AddTrail(currentPosition.Value);
                }
            }

            protected override bool OnMouseMove(MouseMoveEvent e)
            {
                if (!DisjointTrail)
                    return base.OnMouseMove(e);

                currentPosition = e.ScreenSpaceMousePosition;

                // Intentionally block the base call as we're adding the trails ourselves.
                return false;
            }
        }
    }
}
