// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Screens.Ranking;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class ResultsActionsTest
    {
        [Test]
        public void TestRemovedRegistrationCannotInvokeStaleCallbacks()
        {
            var registry = new ResultsActionRegistry();
            using var service = new ResultsActionService(registry, "test", new PluginLogger("test"), new PluginManifest.PluginPermissions { ResultsActions = true });
            int invocations = 0;
            using var handle = service.Register(new ResultsActionDefinition(
                "action", "Action", FontAwesome.Solid.Play, _ => true, _ => invocations++));
            var stale = registry.Actions[0];
            Assert.That(stale.IsAvailable(null!), Is.True);
            handle.Dispose();
            Assert.That(stale.IsAvailable(null!), Is.False);
            stale.Action(null!);
            Assert.That(invocations, Is.Zero);
        }

        [Test]
        public void TestRegistrationRollsBackWhenObserverFails()
        {
            var registry = new ResultsActionRegistry();
            using var service = new ResultsActionService(registry, "test", new PluginLogger("test"), new PluginManifest.PluginPermissions { ResultsActions = true });
            registry.Changed += () => throw new InvalidOperationException("observer failed");
            Assert.Throws<InvalidOperationException>(() => service.Register(new ResultsActionDefinition(
                "action", "Action", FontAwesome.Solid.Play, _ => true, _ => { })));
            Assert.That(registry.Actions, Is.Empty);
        }

        [Test]
        public void TestScopeAndIndividualRegistrationDisposal()
        {
            var registry = new ResultsActionRegistry();
            using var first = new ResultsActionService(registry, "first", new PluginLogger("first"), new PluginManifest.PluginPermissions { ResultsActions = true });
            using var second = new ResultsActionService(registry, "second", new PluginLogger("second"), new PluginManifest.PluginPermissions { ResultsActions = true });
            int changes = 0;
            registry.Changed += () => changes++;

            var action = new ResultsActionDefinition("action", "Action", FontAwesome.Solid.Play, _ => true, _ => { });
            using var registration = first.Register(action);
            using var otherRegistration = second.Register(action);
            Assert.That(registry.Actions, Has.Count.EqualTo(2));
            Assert.Throws<ArgumentException>(() => first.Register(action));
            first.Dispose();
            Assert.That(registry.Actions, Has.Count.EqualTo(1));
            registration.Dispose();
            otherRegistration.Dispose();
            Assert.That(registry.Actions, Is.Empty);
            Assert.That(changes, Is.EqualTo(4));
            Assert.Throws<ObjectDisposedException>(() => first.Register(action));
        }
    }
}
