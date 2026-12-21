// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;

namespace osu.Game.API.Services
{
    /// <summary>Provides a plugin-owned settings view to the plugin manager.</summary>
    public sealed partial class PluginSettingsService : IDisposable
    {
        private readonly List<SettingsView> views = new List<SettingsView>();
        private Func<Drawable>? factory;
        private bool disposed;

        public void Register(Func<Drawable> create)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (factory != null)
                throw new InvalidOperationException("Plugin settings have already been registered.");

            factory = create;
        }

        internal Drawable? CreateView()
        {
            if (disposed || factory == null)
                return null;

            var view = new SettingsView(this)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Child = factory(),
            };
            views.Add(view);
            return view;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            factory = null;

            foreach (SettingsView view in views.ToArray())
                view.Clear();

            views.Clear();
        }

        private partial class SettingsView : Container
        {
            private readonly PluginSettingsService owner;

            public SettingsView(PluginSettingsService owner)
            {
                this.owner = owner;
            }

            protected override void Dispose(bool isDisposing)
            {
                if (isDisposing)
                    owner.views.Remove(this);

                base.Dispose(isDisposing);
            }
        }
    }
}
