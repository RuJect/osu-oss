// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Input.StateChanges;
using osu.Framework.Input.StateChanges.Events;
using osu.Framework.Allocation;
using osu.Game.API.Plugins;
using osu.Game.Input;
using osuTK.Input;

namespace osu.Game.API.Services
{
    public abstract record RootInputEvent;
    public sealed record RootKeyChanged(Key Key, bool Pressed) : RootInputEvent;
    public sealed record RootMouseButtonChanged(MouseButton Button, bool Pressed) : RootInputEvent;
    public sealed record RootInputReset : RootInputEvent;

    /// <summary>Observes keyboard and mouse button transitions from the root user input manager.</summary>
    public sealed class RootInputService : IDisposable
    {
        private readonly InputManagerProvider provider;
        private readonly PluginLogger logger;
        private readonly PluginManifest.PluginPermissions permissions;
        private OsuUserInputManager? manager;
        private event Action<RootInputEvent>? received;
        private bool disposed;

        internal RootInputService(InputManagerProvider provider, PluginLogger logger, PluginManifest.PluginPermissions permissions)
        {
            this.provider = provider;
            this.logger = logger;
            this.permissions = permissions;
        }

        /// <summary>
        /// Subscribes on the update thread. The subscription ends with the plugin context.
        /// Without the "input" permission the returned subscription is detached.
        /// </summary>
        public IDisposable Subscribe(Action<RootInputEvent> handler)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseInput)
                return new InvokeOnDisposal(() => { });

            bool first = received == null;
            received += handler;

            if (first)
            {
                provider.Changed += attach;
                attach();
            }

            return new InvokeOnDisposal(() =>
            {
                received -= handler;
                if (received == null)
                    detach();
            });
        }

        private void attach()
        {
            if (manager != null)
                manager.InputStateChanged -= onInput;

            manager = provider.Value as OsuUserInputManager;
            if (manager != null)
                manager.InputStateChanged += onInput;

            publish(new RootInputReset());
        }

        private void onInput(InputStateChangeEvent change)
        {
            if (Translate(change) is RootInputEvent button)
                publish(button);
        }

        internal static RootInputEvent? Translate(InputStateChangeEvent change) => change switch
        {
            ButtonStateChangeEvent<Key> key => new RootKeyChanged(key.Button, key.Kind == ButtonStateChangeKind.Pressed),
            ButtonStateChangeEvent<MouseButton> mouse => new RootMouseButtonChanged(mouse.Button, mouse.Kind == ButtonStateChangeKind.Pressed),
            _ => null,
        };

        private void publish(RootInputEvent change)
        {
            if (received == null)
                return;

            foreach (Action<RootInputEvent> handler in received.GetInvocationList())
            {
                try
                {
                    handler(change);
                }
                catch (Exception e)
                {
                    logger.Error($"root input callback failed: {e.Message}");
                }
            }
        }

        private void detach()
        {
            provider.Changed -= attach;
            if (manager != null)
                manager.InputStateChanged -= onInput;
            manager = null;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            detach();
            received = null;
        }
    }
}
