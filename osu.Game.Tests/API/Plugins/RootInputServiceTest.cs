// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Input;
using osu.Framework.Input.StateChanges;
using osu.Framework.Input.StateChanges.Events;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Input;
using osuTK.Input;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class RootInputServiceTest
    {
        [Test]
        public void TestMouseTransitionTranslation()
        {
            using var manager = new PassThroughInputManager();
            var receiver = new CapturingHandler();
            new MouseButtonInput(MouseButton.Left, true).Apply(manager.CurrentState, receiver);
            new MouseButtonInput(MouseButton.Left, false).Apply(manager.CurrentState, receiver);

            Assert.That(receiver.Events, Is.EqualTo(new RootInputEvent[]
            {
                new RootMouseButtonChanged(MouseButton.Left, true),
                new RootMouseButtonChanged(MouseButton.Left, false),
            }));
        }

        private sealed class CapturingHandler : IInputStateChangeHandler
        {
            public List<RootInputEvent?> Events { get; } = new List<RootInputEvent?>();

            public void HandleInputStateChange(InputStateChangeEvent inputStateChange)
                => Events.Add(RootInputService.Translate(inputStateChange));
        }

        [Test]
        public void TestRootTransitionsAndDisposal()
        {
            using var root = new OsuUserInputManager();
            using var nested = new PassThroughInputManager();
            var provider = new InputManagerProvider { Value = root };
            using var service = new RootInputService(provider, new PluginLogger("input-test"), new PluginManifest.PluginPermissions { Input = true });
            var events = new List<RootInputEvent>();
            using var subscription = service.Subscribe(events.Add);

            new KeyboardKeyInput(Key.A, true).Apply(root.CurrentState, root);
            new KeyboardKeyInput(Key.A, true).Apply(root.CurrentState, root);
            new KeyboardKeyInput(Key.A, false).Apply(root.CurrentState, root);
            new KeyboardKeyInput(Key.B, true).Apply(nested.CurrentState, nested);
            new KeyboardKeyInput(Key.B, false).Apply(nested.CurrentState, nested);
            Assert.That(events.OfType<RootKeyChanged>(), Is.EqualTo(new[]
            {
                new RootKeyChanged(Key.A, true),
                new RootKeyChanged(Key.A, false),
            }));

            service.Dispose();
            new KeyboardKeyInput(Key.A, true).Apply(root.CurrentState, root);
            Assert.That(events.OfType<RootKeyChanged>().Count(), Is.EqualTo(2));
        }
    }
}
