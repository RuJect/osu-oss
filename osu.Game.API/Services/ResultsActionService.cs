// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.API.Plugins;
using osu.Game.Screens.Ranking;

namespace osu.Game.API.Services
{
    /// <summary>Registers results actions owned by a plugin activation. Access from the update thread.</summary>
    public sealed class ResultsActionService : IDisposable
    {
        private readonly ResultsActionRegistry registry;
        private readonly string owner;
        private readonly PluginLogger logger;
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly Dictionary<string, Registration> registrations = new Dictionary<string, Registration>(StringComparer.Ordinal);
        private bool disposed;

        internal ResultsActionService(ResultsActionRegistry registry, string owner, PluginLogger logger, PluginManifest.PluginPermissions permissions)
        {
            this.registry = registry;
            this.owner = owner;
            this.logger = logger;
            this.permissions = permissions;
        }

        public IDisposable Register(ResultsActionDefinition definition)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseResultsActions)
                return new DetachedRegistration();

            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);
            if (registrations.ContainsKey(definition.Id))
                throw new ArgumentException("An action with this ID is already registered.", nameof(definition));

            ArgumentNullException.ThrowIfNull(definition.Action);
            ArgumentNullException.ThrowIfNull(definition.IsAvailable);

            bool registered = true;
            bool predicateFailed = false;
            var handle = registry.Register(definition with
            {
                Id = $"plugin:{owner}:{definition.Id}",
                IsAvailable = context =>
                {
                    if (disposed || !registered || predicateFailed)
                        return false;

                    try
                    {
                        return definition.IsAvailable(context);
                    }
                    catch (Exception e)
                    {
                        predicateFailed = true;
                        logger.Error($"Results action '{definition.Id}' availability check failed: {e}");
                        return false;
                    }
                },
                Action = context =>
                {
                    if (disposed || !registered)
                        return;

                    try
                    {
                        definition.Action(context);
                    }
                    catch (Exception e)
                    {
                        logger.Error($"Results action '{definition.Id}' failed: {e}");
                    }
                },
            });

            var registration = new Registration(this, definition.Id, handle, () => registered = false);
            registrations.Add(definition.Id, registration);
            return registration;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            foreach (var registration in registrations.Values.ToArray())
            {
                try
                {
                    registration.Dispose();
                }
                catch (Exception e)
                {
                    logger.Error($"Failed to remove results action: {e}");
                }
            }
        }

        private sealed class DetachedRegistration : IDisposable
        {
            public void Dispose()
            {
            }
        }

        private sealed class Registration : IDisposable
        {
            private readonly ResultsActionService owner;
            private readonly string id;
            private IDisposable? handle;
            private readonly Action invalidate;

            public Registration(ResultsActionService owner, string id, IDisposable handle, Action invalidate)
            {
                this.owner = owner;
                this.id = id;
                this.handle = handle;
                this.invalidate = invalidate;
            }

            public void Dispose()
            {
                if (handle == null)
                    return;

                var previous = handle;
                handle = null;
                invalidate();
                owner.registrations.Remove(id);
                previous.Dispose();
            }
        }
    }
}
