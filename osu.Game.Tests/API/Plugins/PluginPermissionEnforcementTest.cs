// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Input.StateChanges;
using osu.Framework.Localisation;
using osu.Game.API.Events;
using osu.Game.API.Plugins;
using osu.Game.API.Server;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.IO;
using osu.Game.Input;
using osu.Game.Online.Server;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Ranking;
using osu.Game.Testing;
using osuTK.Input;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginPermissionEnforcementTest
    {
        private TemporarySpecialStorage dataStorage = null!;
        private TemporarySpecialStorage resourceStorage = null!;
        private TemporarySpecialStorage configStorage = null!;
        private OsuGame game = null!;
        private OutputLog output = null!;
        private StorageService storage = null!;
        private ResourceStore resources = null!;
        private ConfigService config = null!;
        private OsuConfigManager configManager = null!;
        private NotificationService notifications = null!;
        private RecordingNotificationOverlay notificationOverlay = null!;
        private MusicService music = null!;
        private InputManagerProvider inputProvider = null!;
        private IServerRegistry servers = null!;
        private CursorTrailEffectRegistry cursorTrailRegistry = null!;
        private CursorTrailService cursorTrails = null!;

        [SetUp]
        public void SetUp()
        {
            dataStorage = new TemporarySpecialStorage("permission-data");
            resourceStorage = new TemporarySpecialStorage("permission-resources");
            configStorage = new TemporarySpecialStorage("permission-config");

            game = new OsuGame();
            output = new OutputLog();
            storage = new StorageService(new FileStore(dataStorage));
            resources = new ResourceStore(new FileStore(resourceStorage));
            configManager = new OsuConfigManager(configStorage);
            config = new ConfigService(configManager);
            notificationOverlay = new RecordingNotificationOverlay();
            notifications = new NotificationService(notificationOverlay);
            music = new MusicService(null!, null!);
            inputProvider = new InputManagerProvider();
            servers = ServerRegistry.CreateDefault();
            cursorTrailRegistry = new CursorTrailEffectRegistry();
            cursorTrails = new CursorTrailService(cursorTrailRegistry);
        }

        [TearDown]
        public void TearDown()
        {
            configManager?.Dispose();
            dataStorage.Dispose();
            resourceStorage.Dispose();
            configStorage.Dispose();
        }

        [Test]
        public void TestApiServicesDenyCapabilitiesByDefault()
        {
            var services = createServices(new PluginManifest.PluginPermissions());

            Assert.Multiple(() =>
            {
                Assert.That(services.Game, Is.Null);
                Assert.That(services.Host, Is.Null);
                Assert.That(services.Storage, Is.Null);
                Assert.That(services.Data, Is.Null);
                Assert.That(services.Music, Is.Null);
                Assert.That(services.Config, Is.Null);
                Assert.That(services.Notifications, Is.Null);
                Assert.That(services.InputManager, Is.Null);
                Assert.That(services.Servers, Is.Null);
                Assert.That(services.CursorTrails, Is.Null);
                Assert.That(services.Output, Is.SameAs(output));
                Assert.That(services.Resources, Is.SameAs(resources));
            });
        }

        [Test]
        public void TestExplicitPermissionsGrantOnlyTheirCapability()
        {
            var services = createServices(new PluginManifest.PluginPermissions
            {
                Data = true,
                Music = true,
                Config = true,
                Notifications = true,
                Input = true,
                Servers = true,
                CursorTrails = true,
                Services = true,
            });

            Assert.Multiple(() =>
            {
                Assert.That(services.Game, Is.SameAs(game));
                Assert.That(services.Storage, Is.SameAs(storage));
                Assert.That(services.Data, Is.SameAs(storage));
                Assert.That(services.Music, Is.SameAs(music));
                Assert.That(services.Config, Is.SameAs(config));
                Assert.That(services.Notifications, Is.SameAs(notifications));
                Assert.That(services.Servers, Is.SameAs(servers));
                Assert.That(services.CursorTrails, Is.SameAs(cursorTrails));
                Assert.That(services.InputManager, Is.Null);
            });
        }

        [Test]
        public void TestApiServicesSnapshotPermissionsFromManifestMutation()
        {
            var permissions = new PluginManifest.PluginPermissions();
            var services = createServices(permissions);

            permissions.Data = true;
            permissions.Services = true;
            permissions.CursorTrails = true;

            Assert.Multiple(() =>
            {
                Assert.That(services.Game, Is.Null);
                Assert.That(services.Data, Is.Null);
                Assert.That(services.CursorTrails, Is.Null);
            });
        }

        [Test]
        public void TestDefaultPermissionsDenyPluginContextSurface()
        {
            var manifest = createManifest(new PluginManifest.PluginPermissions());
            var services = createServices(manifest.Permissions!);
            using var context = createContext(manifest, services, configStorage);

            Assert.Multiple(() =>
            {
                Assert.That(context.Data, Is.Null);
                Assert.That(context.CursorTrails, Is.Null);
                Assert.That(context.Toolbar, Is.Null);
                Assert.That(context.Services.Game, Is.Null);
                Assert.That(context.Services.Host, Is.Null);
                Assert.That(context.Services.Storage, Is.Null);
            });

            Assert.That(
                () => context.CreateConfig<TestSetting>(),
                Throws.InvalidOperationException.With.Message.Contains("config"));

            using (context.ResultsActions.Register(new ResultsActionDefinition(
                       "action", "Action", FontAwesome.Solid.Play, _ => true, _ => { })))
            {
                Assert.That(game.ResultsActions.Actions, Is.Empty);
            }

            Assert.DoesNotThrow(() =>
            {
                using var registration = context.Hud.Register(new Box());
            });

            context.Mods.Scope.BeginRegistration();
            context.Mods.Register<DeniedMod>("denied", "osu", 1);
            context.Mods.Scope.EndRegistration();
            Assert.That(PluginModRegistry.GetMods("osu").Any(m => m.PluginId == "denied"), Is.False);

            using var inputManager = new OsuUserInputManager();
            inputProvider.Value = inputManager;
            var events = new List<RootInputEvent>();
            using var inputSubscription = context.Input.Subscribe(events.Add);
            new KeyboardKeyInput(Key.A, true).Apply(inputManager.CurrentState, inputManager);
            Assert.That(events, Is.Empty);

            int busCallbacks = 0;
            using var busSubscription = context.Events.Subscribe<TestEvent>(_ => busCallbacks++);
            context.Events.Publish(new TestEvent());
            Assert.That(busCallbacks, Is.Zero);
        }

        [Test]
        public void TestManifestPermissionMutationDoesNotGrantContextAccess()
        {
            var permissions = new PluginManifest.PluginPermissions();
            var manifest = createManifest(permissions);
            var services = createServices(permissions);
            using var context = createContext(manifest, services, configStorage);

            permissions.Data = true;
            permissions.Config = true;
            permissions.Hud = true;
            permissions.ResultsActions = true;
            permissions.Mods = true;
            permissions.Bus = true;

            Assert.Multiple(() =>
            {
                Assert.That(context.Data, Is.Null);
                Assert.That(context.Services.Game, Is.Null);
                Assert.That(context.Events.Subscribe<TestEvent>(_ => { }), Is.Not.Null);
            });

            Assert.That(() => context.CreateConfig<TestSetting>(), Throws.InvalidOperationException);

            var bus = new OsuEventBus();
            var eventPermissions = new PluginManifest.PluginPermissions();
            var eventService = new PluginEventService(bus, createManifest(eventPermissions));
            eventPermissions.Bus = true;
            int received = 0;
            using var subscription = eventService.Subscribe<TestEvent>(_ => received++);
            eventService.Publish(new TestEvent());
            Assert.That(received, Is.Zero);
        }

        [Test]
        public void TestToolbarServiceDeniesRegistrationAndLayoutChanges()
        {
            using var toolbar = new Toolbar();
            using var service = new ToolbarWidgetService(toolbar, "denied", new PluginManifest.PluginPermissions());

            using var registration = service.RegisterWidget(new ToolbarWidgetDefinition("widget", "Widget", ToolbarGroup.Start, _ => new Box()));
            service.Move("widget", ToolbarGroup.End, 0);
            service.SetVisible("widget", false);

            Assert.That(toolbar.WidgetLayout.Definitions.Any(d => d.Id.StartsWith("plugin:denied:", StringComparison.Ordinal)), Is.False);
        }

        [Test]
        public void TestCursorTrailServiceDeniesRegistrationWhenDisabled()
        {
            using var service = new CursorTrailService(cursorTrailRegistry, enabled: false);

            using var registration = service.Register("denied_trail", "Denied trail", () => new DefaultCursorTrail());

            Assert.That(cursorTrailRegistry.All.Any(e => e.Id == "denied_trail"), Is.False);
        }

        private ApiServices createServices(PluginManifest.PluginPermissions permissions)
            => new ApiServices(permissions, game, null!, output, storage, music, config, notifications, inputProvider, servers, resources, cursorTrails);

        private static PluginManifest createManifest(PluginManifest.PluginPermissions permissions) => new PluginManifest
        {
            Id = "denied",
            Version = "1.0.0",
            Permissions = permissions,
        };

        private static PluginContext createContext(PluginManifest manifest, ApiServices services, TemporarySpecialStorage configRoot)
            => new PluginContext(
                services,
                new PluginEventService(new OsuEventBus(), manifest),
                new SchedulerService(),
                new PluginLogger(manifest.Id),
                manifest,
                configRoot);

        private enum TestSetting
        {
            Enabled,
        }

        private sealed record TestEvent : OsuApiEvent;

        private sealed class DeniedMod : PluginMod
        {
            public override string Name => "Denied";
            public override string Acronym => "DN";
            public override LocalisableString Description => "Denied mod";
        }

        private sealed class RecordingNotificationOverlay : INotificationOverlay
        {
            public List<Notification> Posted { get; } = new List<Notification>();

            public void Post(Notification notification) => Posted.Add(notification);

            public void Hide()
            {
            }

            public IBindable<int> UnreadCount { get; } = new Bindable<int>();

            public IEnumerable<Notification> AllNotifications => Posted;
        }
    }
}
