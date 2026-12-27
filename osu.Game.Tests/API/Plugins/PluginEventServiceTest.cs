// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.API.Events;
using osu.Game.API.Plugins;
using osu.Game.Events;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginEventServiceTest
    {
        [Test]
        public void TestDisposedSubscriptionRemovesTrackingAndStopsDelivery()
        {
            var bus = new OsuEventBus();
            using var service = new PluginEventService(bus, createManifest());
            int received = 0;

            IDisposable subscription = service.Subscribe<TestEvent>(_ => received++);
            Assert.That(service.SubscriptionCount, Is.EqualTo(1));

            subscription.Dispose();

            Assert.That(service.SubscriptionCount, Is.Zero);
            service.Publish(new TestEvent());
            Assert.That(received, Is.Zero);

            subscription.Dispose();
            Assert.That(service.SubscriptionCount, Is.Zero);
        }

        [Test]
        public void TestDisposeDetachesAllTrackedSubscriptions()
        {
            var bus = new OsuEventBus();
            var service = new PluginEventService(bus, createManifest());
            int globalReceived = 0;
            int specificReceived = 0;

            service.SubscribeAll(_ => globalReceived++);
            service.Subscribe<TestEvent>(_ => specificReceived++);
            Assert.That(service.SubscriptionCount, Is.EqualTo(2));

            service.Dispose();

            Assert.That(service.SubscriptionCount, Is.Zero);
            bus.Publish(new TestEvent());
            Assert.Multiple(() =>
            {
                Assert.That(globalReceived, Is.Zero);
                Assert.That(specificReceived, Is.Zero);
            });
        }

        private static PluginManifest createManifest() => new PluginManifest
        {
            Id = "events",
            Version = "1.0.0",
            Permissions = new PluginManifest.PluginPermissions { Bus = true },
        };

        private sealed record TestEvent : OsuApiEvent;
    }
}
