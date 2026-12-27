// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using osu.Game.API.Events;
using osu.Game.Events;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Per-plugin gate over the shared <see cref="OsuEventBus"/>. Bus access is granted by the
    /// plugin manifest ("bus" permission, or <see cref="PluginManifest.PluginPermissions.Trusted"/>).
    /// Tracks every subscription it creates so surviving handlers can be detached on unload.
    /// Handler exceptions are isolated, logged and reported as <see cref="PluginErrorEvent"/>.
    /// </summary>
    public class PluginEventService : IDisposable
    {
        private readonly OsuEventBus bus;
        private readonly PluginManifest manifest;
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly PluginLogger logger;
        private readonly Action<Exception>? onHandlerError;
        private readonly List<TrackedSubscription> subscriptions = new List<TrackedSubscription>();
        private readonly object subscriptionsLock = new object();
        private volatile bool disposed;

        /// <summary>Whether this service may subscribe to and publish bus events.</summary>
        internal bool IsEnabled => permissions.CanUseBus;

        /// <summary>Number of currently tracked subscriptions. Exposed internally for lifecycle tests.</summary>
        internal int SubscriptionCount
        {
            get
            {
                lock (subscriptionsLock)
                    return subscriptions.Count;
            }
        }

        public PluginEventService(OsuEventBus bus, PluginManifest manifest)
            : this(bus, manifest, new PluginLogger(manifest.Id))
        {
        }

        public PluginEventService(OsuEventBus bus, PluginManifest manifest, PluginLogger logger, Action<Exception>? onHandlerError = null)
        {
            this.bus = bus;
            this.manifest = manifest;
            permissions = manifest.Permissions?.Clone() ?? new PluginManifest.PluginPermissions();
            this.logger = logger;
            this.onHandlerError = onHandlerError;
        }

        /// <summary>Subscribes to events of type <typeparamref name="TEvent"/>. Dispose the token to detach.</summary>
        public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
            where TEvent : OsuApiEvent
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseBus)
                return new DetachedSubscription();

            lock (subscriptionsLock)
            {
                ObjectDisposedException.ThrowIf(disposed, this);

                IDisposable token = bus.Subscribe<TEvent>(@event => invoke(handler, @event));
                var subscription = new TrackedSubscription(this, token);
                subscriptions.Add(subscription);
                return subscription;
            }
        }

        /// <summary>Subscribes to every event published on the bus. Dispose the token to detach.</summary>
        public IDisposable SubscribeAll(Action<OsuApiEvent> handler)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseBus)
                return new DetachedSubscription();

            lock (subscriptionsLock)
            {
                ObjectDisposedException.ThrowIf(disposed, this);

                IDisposable token = bus.SubscribeAll(@event => invoke(handler, @event));
                var subscription = new TrackedSubscription(this, token);
                subscriptions.Add(subscription);
                return subscription;
            }
        }

        /// <summary>Publishes an event on the shared bus. A no-op without the "bus" permission.</summary>
        public void Publish<TEvent>(TEvent @event)
            where TEvent : OsuApiEvent
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!permissions.CanUseBus)
                return;

            bus.Publish(@event);
        }

        public void Dispose()
        {
            TrackedSubscription[] snapshot;

            lock (subscriptionsLock)
            {
                if (disposed)
                    return;

                disposed = true;
                snapshot = subscriptions.ToArray();
                subscriptions.Clear();
            }

            foreach (TrackedSubscription subscription in snapshot)
                subscription.Dispose();
        }

        internal void LogCleanupError(string resource, Exception exception)
        {
            try
            {
                logger.Error($"failed to clean up {resource}: {exception.Message}");
            }
            catch
            {
                // Cleanup must continue even if logging fails.
            }
        }

        private void remove(TrackedSubscription subscription)
        {
            lock (subscriptionsLock)
                subscriptions.Remove(subscription);
        }

        private void invoke<TEvent>(Action<TEvent> handler, TEvent @event)
            where TEvent : OsuApiEvent
        {
            if (disposed)
                return;

            try
            {
                handler(@event);
            }
            catch (Exception e)
            {
                handleException(e, @event is PluginErrorEvent);
            }
        }

        private void handleException(Exception exception, bool isPluginErrorEvent)
        {
            string message = $"event handler failed: {exception.Message}";

            logger.Error(message);
            onHandlerError?.Invoke(exception);

            if (!isPluginErrorEvent)
                bus.Publish(new PluginErrorEvent(manifest, message));
        }

        private sealed class TrackedSubscription : IDisposable
        {
            private PluginEventService? owner;
            private IDisposable? inner;

            public TrackedSubscription(PluginEventService owner, IDisposable inner)
            {
                this.owner = owner;
                this.inner = inner;
            }

            public void Dispose()
            {
                IDisposable? token = Interlocked.Exchange(ref inner, null);

                if (token == null)
                    return;

                PluginEventService? service = Interlocked.Exchange(ref owner, null);
                service?.remove(this);

                try
                {
                    token.Dispose();
                }
                catch (Exception e)
                {
                    service?.LogCleanupError("event subscription", e);
                }
            }
        }

        private class DetachedSubscription : IDisposable
        {
            public void Dispose() { }
        }
    }
}
