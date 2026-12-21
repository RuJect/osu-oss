// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Holds every cursor trail effect available at runtime, including those registered by plugins.
    /// </summary>
    public class CursorTrailEffectRegistry
    {
        public const string SKIN = "skin";
        public const string CLASSIC = "classic";
        public const string ARGON = "argon";
        public const string PULSE = "pulse";
        public const string CURSOR = "cursor";
        public const string RAINBOW = "rainbow";
        public const string COMET = "comet";
        public const string GLOW = "glow";

        private readonly List<CursorTrailEffect> orderedEffects = new List<CursorTrailEffect>();
        private readonly Dictionary<string, CursorTrailEffect> effects = new Dictionary<string, CursorTrailEffect>(StringComparer.OrdinalIgnoreCase);
        private readonly object syncRoot = new object();

        /// <summary>
        /// Raised when an effect is registered or unregistered.
        /// </summary>
        public event Action? EffectsChanged;

        public CursorTrailEffectRegistry()
        {
            register(new CursorTrailEffect(SKIN, "Skin", () => new DefaultCursorTrail()));
            register(new CursorTrailEffect(CLASSIC, "Classic", () => new LegacyCursorTrail()));
            register(new CursorTrailEffect(ARGON, "Argon", () => new ArgonCursorTrail()));
            register(new CursorTrailEffect(PULSE, "Pulse", () => new PulseCursorTrail()));
            register(new CursorTrailEffect(CURSOR, "Cursor", () => new CursorAssetCursorTrail()));
            register(new CursorTrailEffect(RAINBOW, "Rainbow", () => new RainbowCursorTrail()));
            register(new CursorTrailEffect(COMET, "Comet", () => new CometCursorTrail()));
            register(new CursorTrailEffect(GLOW, "Glow", () => new GlowCursorTrail()));
        }

        /// <summary>
        /// Every registered effect, with built-ins first and custom effects afterwards.
        /// </summary>
        public IReadOnlyList<CursorTrailEffect> All
        {
            get
            {
                lock (syncRoot)
                    return orderedEffects.ToArray();
            }
        }

        /// <summary>
        /// Returns the effect with the given <paramref name="id"/>, or <c>null</c> if it does not exist.
        /// </summary>
        public CursorTrailEffect? Get(string id)
        {
            lock (syncRoot)
                return effects.GetValueOrDefault(id);
        }

        /// <summary>
        /// Returns the effect with the given <paramref name="id"/>, falling back to the skin effect.
        /// </summary>
        public CursorTrailEffect GetOrDefault(string id) => Get(id) ?? Get(SKIN)!;

        /// <summary>
        /// Registers a new effect. The returned disposable removes the registration.
        /// </summary>
        /// <exception cref="InvalidOperationException">An effect with the same id is already registered.</exception>
        public IDisposable Register(CursorTrailEffect effect)
        {
            register(effect);

            try
            {
                EffectsChanged?.Invoke();
            }
            catch
            {
                unregister(effect.Id);
                throw;
            }

            return new Registration(this, effect.Id);
        }

        private void register(CursorTrailEffect effect)
        {
            lock (syncRoot)
            {
                if (effects.ContainsKey(effect.Id))
                    throw new InvalidOperationException($"A cursor trail effect with id '{effect.Id}' is already registered.");

                effects.Add(effect.Id, effect);
                orderedEffects.Add(effect);
            }
        }

        private void unregister(string id)
        {
            lock (syncRoot)
            {
                if (!effects.Remove(id, out var existing))
                    return;

                orderedEffects.Remove(existing);
            }

            EffectsChanged?.Invoke();
        }

        private class Registration : IDisposable
        {
            private readonly CursorTrailEffectRegistry registry;
            private readonly string id;
            private bool disposed;

            public Registration(CursorTrailEffectRegistry registry, string id)
            {
                this.registry = registry;
                this.id = id;
            }

            public void Dispose()
            {
                if (disposed)
                    return;

                disposed = true;
                registry.unregister(id);
            }
        }
    }
}
