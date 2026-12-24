// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Allocation;
using osu.Game.API.Plugins;

namespace osu.Game.API.Services
{
    /// <summary>Registers passive game-wide HUD drawables for the lifetime of a plugin.</summary>
    public sealed class PluginHudService : IDisposable
    {
        private readonly OsuGame? game;
        private readonly PluginLogger logger;
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly List<IDisposable> registrations = new List<IDisposable>();
        private bool disposed;

        internal PluginHudService(OsuGame? game, PluginLogger logger, PluginManifest.PluginPermissions permissions)
        {
            this.game = game;
            this.logger = logger;
            this.permissions = permissions;
        }

        public IDisposable Register(Drawable drawable)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseHud || game == null)
                return new InvokeOnDisposal(() => { });

            IDisposable registration = game.RegisterExternalHud(drawable);
            registrations.Add(registration);
            return new InvokeOnDisposal(() =>
            {
                if (registrations.Remove(registration))
                    registration.Dispose();
            });
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            foreach (IDisposable registration in registrations.ToArray())
            {
                if (!registrations.Remove(registration))
                    continue;

                try
                {
                    registration.Dispose();
                }
                catch (Exception e)
                {
                    logger.Error($"HUD disposal failed: {e.Message}");
                }
            }
        }
    }
}
