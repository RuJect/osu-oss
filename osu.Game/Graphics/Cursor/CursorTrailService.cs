// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Localisation;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Plugin-scoped access to the cursor trail effect registry. Registrations made through this
    /// service are removed automatically when the owning plugin is unloaded.
    /// </summary>
    public class CursorTrailService : IDisposable
    {
        private readonly CursorTrailEffectRegistry registry;
        private readonly List<IDisposable> registrations = new List<IDisposable>();
        private bool disposed;

        /// <summary>
        /// Every registered effect, including built-ins.
        /// </summary>
        public IReadOnlyList<CursorTrailEffect> All => registry.All;

        public CursorTrailService(CursorTrailEffectRegistry registry)
        {
            this.registry = registry;
        }

        /// <summary>
        /// Registers a custom trail effect.
        /// </summary>
        public IDisposable Register(CursorTrailEffect effect)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            IDisposable registration = registry.Register(effect);
            registrations.Add(registration);
            return registration;
        }

        /// <summary>
        /// Registers a custom trail effect.
        /// </summary>
        public IDisposable Register(string id, LocalisableString displayName, Func<CursorTrail> createTrail)
            => Register(new CursorTrailEffect(id, displayName, createTrail));

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            var errors = new List<Exception>();

            for (int i = registrations.Count - 1; i >= 0; i--)
            {
                try
                {
                    registrations[i].Dispose();
                }
                catch (Exception e)
                {
                    errors.Add(e);
                }
            }

            registrations.Clear();

            if (errors.Count > 0)
                throw new AggregateException(errors);
        }
    }
}
