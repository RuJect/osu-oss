// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Game.API.Plugins;
using osu.Game.Overlays.Toolbar;

namespace osu.Game.API.Services
{
    /// <summary>
    /// Controls toolbar widgets owned by one plugin. All operations run on the game update thread.
    /// Without the "toolbar" permission registrations are detached and layout operations are no-ops.
    /// </summary>
    public sealed class ToolbarWidgetService : IDisposable
    {
        private readonly Toolbar toolbar;
        private readonly string owner;
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly Dictionary<string, Registration> registrations = new Dictionary<string, Registration>(StringComparer.Ordinal);
        private bool disposed;

        internal ToolbarWidgetService(Toolbar toolbar, string owner, PluginManifest.PluginPermissions permissions)
        {
            this.toolbar = toolbar;
            this.owner = owner;
            this.permissions = permissions;
        }

        public IDisposable RegisterWidget(ToolbarWidgetDefinition definition)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseToolbar)
                return new InvokeOnDisposal(() => { });

            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);

            if (registrations.ContainsKey(definition.Id))
                throw new ArgumentException("A widget with this ID is already registered.", nameof(definition));

            var handle = toolbar.RegisterWidget(definition with { Id = fullId(definition.Id) });
            var registration = new Registration(this, definition.Id, handle);
            registrations.Add(definition.Id, registration);
            return registration;
        }

        public void Move(string id, ToolbarGroup group, int index)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseToolbar)
                return;

            toolbar.WidgetLayout.Move(getRegisteredId(id), group, index);
        }

        public void SetVisible(string id, bool visible)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseToolbar)
                return;

            toolbar.WidgetLayout.SetVisible(getRegisteredId(id), visible);
        }

        private string fullId(string id) => $"plugin:{owner}:{id}";

        private string getRegisteredId(string id)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!registrations.ContainsKey(id))
                throw new KeyNotFoundException($"Unknown toolbar widget: {id}");

            return fullId(id);
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            var errors = new List<Exception>();

            foreach (var registration in registrations.Values.ToArray())
            {
                try
                {
                    registration.Dispose();
                }
                catch (Exception e)
                {
                    errors.Add(e);
                }
            }

            if (errors.Count > 0)
                throw new AggregateException(errors);
        }

        private sealed class Registration : IDisposable
        {
            private readonly ToolbarWidgetService owner;
            private readonly string id;
            private IDisposable? handle;

            public Registration(ToolbarWidgetService owner, string id, IDisposable handle)
            {
                this.owner = owner;
                this.id = id;
                this.handle = handle;
            }

            public void Dispose()
            {
                if (handle == null)
                    return;

                var registration = handle;
                handle = null;
                owner.registrations.Remove(id);
                registration.Dispose();
            }
        }
    }
}
