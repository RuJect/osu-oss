// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Hosts a <see cref="CursorTrail"/> and rebuilds it when the skin, selected effect or relevant settings change.
    /// Shared by gameplay and menu cursors.
    /// </summary>
    public partial class CursorTrailContainer : Container
    {
        private CursorTrail? currentTrail;
        private CursorTrailSnapshot? snapshot;
        private TrailMotionBlurContainer? trailMotionBlur;

        /// <summary>
        /// Creates the unscaled cursor visual used by the Cursor effect.
        /// </summary>
        public Func<Drawable>? CreateCursorVisual { get; init; }

        private CursorTrailSettings settings = null!;
        private CursorTrailEffectRegistry registry = null!;
        private CursorTrailFactory factory = null!;
        private TrailMotionBlurSettings trailBlurSettings = null!;
        private ISkinSource? skinSource;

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

        public Vector2 CursorScale
        {
            set
            {
                if (cursorScale == value)
                    return;

                cursorScale = value;

                if (currentTrail != null)
                    currentTrail.CursorScale = value;
            }
        }

        public Vector2 NewPartScale
        {
            set
            {
                if (newPartScale == value)
                    return;

                newPartScale = value;

                if (currentTrail != null)
                    currentTrail.NewPartScale = value;
            }
        }

        public float PartRotation
        {
            set
            {
                if (partRotation == value)
                    return;

                partRotation = value;

                if (currentTrail != null)
                    currentTrail.PartRotation = value;
            }
        }

        [BackgroundDependencyLoader]
        private void load(CursorTrailEffectRegistry registry, CursorTrailSettings settings,
                          TrailMotionBlurSettings trailBlurSettings, ISkinSource? skinSource = null)
        {
            RelativeSizeAxes = Axes.Both;

            this.registry = registry;
            this.settings = settings;
            this.trailBlurSettings = trailBlurSettings;
            this.skinSource = skinSource;

            factory = new CursorTrailFactory(registry, settings, skinSource);

            if (skinSource != null)
                skinSource.SourceChanged += onSkinChanged;

            registry.EffectsChanged += onEffectsChanged;

            settings.EffectId.ValueChanged += onEffectChanged;
            settings.Enabled.ValueChanged += onEnabledChanged;
            settings.BlendMode.ValueChanged += onBlendModeChanged;
            settings.AppearanceChanged += applySettings;

            trailBlurSettings.Enabled.ValueChanged += onTrailBlurEnabledChanged;

            rebuild();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skinSource != null)
                skinSource.SourceChanged -= onSkinChanged;

            if (registry != null)
                registry.EffectsChanged -= onEffectsChanged;

            if (settings != null)
            {
                settings.EffectId.ValueChanged -= onEffectChanged;
                settings.Enabled.ValueChanged -= onEnabledChanged;
                settings.BlendMode.ValueChanged -= onBlendModeChanged;
                settings.AppearanceChanged -= applySettings;
            }

            if (trailBlurSettings != null)
                trailBlurSettings.Enabled.ValueChanged -= onTrailBlurEnabledChanged;

            currentTrail = null;

            base.Dispose(isDisposing);
        }

        /// <summary>
        /// Clears the trail blur history, preventing smears across pauses or screen transitions.
        /// </summary>
        public void Reset() => trailMotionBlur?.Reset();

        private void onSkinChanged() => Schedule(rebuild);

        private void onEffectsChanged() => Schedule(rebuild);

        private void onEffectChanged(ValueChangedEvent<string> _) => rebuild();

        private void onEnabledChanged(ValueChangedEvent<bool> _) => rebuild();

        private void onBlendModeChanged(ValueChangedEvent<CursorTrailBlendMode> _) => rebuild();

        private void onTrailBlurEnabledChanged(ValueChangedEvent<bool> _) => rebuild();

        private void rebuild()
        {
            if (IsDisposed)
                return;

            CursorTrail trail = settings.Enabled.Value ? factory.Create() : factory.CreateStock();

            trail.CursorScale = cursorScale;
            trail.NewPartScale = newPartScale;
            trail.PartRotation = partRotation;

            if (settings.Enabled.Value)
                settings.ApplyTo(trail);

            if (trailMotionBlur != null)
            {
                Remove(trailMotionBlur, true);
                trailMotionBlur = null;
            }
            else if (currentTrail != null)
            {
                Remove(currentTrail, true);
            }

            if (snapshot != null)
            {
                Remove(snapshot, true);
                snapshot = null;
            }

            if (trail is CursorAssetCursorTrail && CreateCursorVisual != null)
            {
                Add(snapshot = new CursorTrailSnapshot(CreateCursorVisual()) { Depth = 1 });
                snapshot.SetInnerRotation(partInnerRotation);
                trail.Snapshot = snapshot;
            }

            currentTrail = trail;

            if (trailBlurSettings.Enabled.Value)
                Add(trailMotionBlur = new TrailMotionBlurContainer { Child = trail });
            else
                Add(trail);
        }

        private void applySettings()
        {
            if (settings.Enabled.Value && currentTrail != null)
                settings.ApplyTo(currentTrail);
        }
    }
}
