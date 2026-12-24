// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Input;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Server;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.IO;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Testing;
using osuTK;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public class ScriptPermissionEnforcementTest
    {
        private ScriptingTestFixture fixture = null!;
        private OsuGame game = null!;
        private TemporarySpecialStorage configStorage = null!;
        private OsuConfigManager configManager = null!;
        private ConfigService configService = null!;
        private RecordingNotificationOverlay notificationOverlay = null!;
        private PassThroughInputManager inputManager = null!;
        private OsuEventBus bus = null!;
        private ScriptManager manager = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new ScriptingTestFixture();
            game = new OsuGame();
            configStorage = new TemporarySpecialStorage("script-permission-config");
            configManager = new OsuConfigManager(configStorage);
            configService = new ConfigService(configManager);
            notificationOverlay = new RecordingNotificationOverlay();
            inputManager = new PassThroughInputManager();
            bus = new OsuEventBus();

            var manifest = new PluginManifest
            {
                Id = "untrusted",
                Version = "1.0.0",
                Permissions = new PluginManifest.PluginPermissions(),
            };

            var inputProvider = new InputManagerProvider { Value = inputManager };
            var services = new ApiServices(
                manifest.Permissions,
                game,
                null!,
                fixture.Output,
                new StorageService(new FileStore(fixture.DataRoot)),
                new MusicService(null!, null!),
                configService,
                new NotificationService(notificationOverlay),
                inputProvider,
                ServerRegistry.CreateDefault(),
                new ResourceStore(new FileStore(fixture.DataRoot)),
                new CursorTrailService(new CursorTrailEffectRegistry()));

            var context = new PluginContext(
                services,
                new PluginEventService(bus, manifest),
                new SchedulerService(),
                fixture.CreateLogger(manifest.Id),
                manifest);

            manager = new ScriptManager(context);
            manager.AttachStorage(fixture.CreateScriptStorage());
            manager.AllowClrAccess = true;
        }

        [TearDown]
        public void TearDown()
        {
            manager.Runner.StopAll();
            configManager.Dispose();
            configStorage.Dispose();
            fixture.Dispose();
        }

        [Test]
        public void TestDeniedProvidersDoNotExposeServicesOrMutateState()
        {
            configManager.SetValue(OsuSetting.Username, "original");
            Vector2 originalMousePosition = inputManager.CurrentState.Mouse.Position;

            ScriptInstance instance = run(
                "osu.storage.write('denied.txt', 'x');"
                + "osu.kv.set('denied_key', 'x');"
                + "osu.config.set('Username', 'hacker');"
                + "osu.notify.post('denied');"
                + "osu.music.play();"
                + "osu.keyboard.down('a');"
                + "osu.cursor.moveTo(100, 200);"
                + "const overlay = osu.ui.overlay('Denied');"
                + "const button = osu.ui.toolbarButton('denied', 'Denied', () => {});"
                + "const progress = osu.notify.progress('Denied');"
                + "osu.log('overlay=' + (overlay === undefined));"
                + "osu.log('button=' + (button === undefined));"
                + "osu.log('progress=' + (progress === undefined));"
                + "osu.log('storage=' + osu.storage.exists('denied.txt'));"
                + "osu.log('kv=' + (osu.kv.get('denied_key') === undefined));"
                + "osu.log('config=' + osu.config.get('Username'));"
                + "osu.log('keys=' + osu.config.keys().length);"
                + "osu.log('music=' + osu.music.isPlaying());"
                + "osu.log('cursor=' + (osu.cursor.position() === undefined));"
                + "osu.log('keyboard=' + osu.keyboard.isDown('a'));"
                + "osu.log('game=' + (internal.game === undefined));"
                + "osu.log('host=' + (internal.host === undefined));"
                + "osu.log('type=' + (osu.type('System.String') === undefined));"
                + "osu.log('system=' + typeof System);");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));

            Assert.Multiple(() =>
            {
                Assert.That(logged("overlay=true"), Is.True);
                Assert.That(logged("button=true"), Is.True);
                Assert.That(logged("progress=true"), Is.True);
                Assert.That(logged("storage=false"), Is.True);
                Assert.That(logged("kv=true"), Is.True);
                Assert.That(logged("config=undefined"), Is.True);
                Assert.That(logged("keys=0"), Is.True);
                Assert.That(logged("music=false"), Is.True);
                Assert.That(logged("cursor=true"), Is.True);
                Assert.That(logged("keyboard=false"), Is.True);
                Assert.That(logged("game=true"), Is.True);
                Assert.That(logged("host=true"), Is.True);
                Assert.That(logged("type=true"), Is.True);
                Assert.That(logged("system=undefined"), Is.True);
            });

            Assert.That(File.Exists(Path.Combine(fixture.DataRoot.GetFullPath(string.Empty), "denied.txt")), Is.False);
            Assert.That(configService.GetValue(OsuSetting.Username), Is.EqualTo("original"));
            Assert.That(notificationOverlay.Posted, Is.Empty);
            Assert.That(inputManager.CurrentState.Mouse.Position, Is.EqualTo(originalMousePosition));
            Assert.That(inputManager.CurrentState.Keyboard.Keys.IsPressed(osuTK.Input.Key.A), Is.False);
        }

        [Test]
        public void TestDeniedEventSubscriptionDoesNotRegister()
        {
            run("osu.on('screen', () => osu.log('denied-screen'));", "observer");

            manager.Events.PublishScreen("SongSelect");

            Assert.That(logged("denied-screen"), Is.False);
        }

        private ScriptInstance run(string source, string name = "test")
            => manager.Runner.Run(new ScriptDefinition(name, null, source));

        private bool logged(string text) => fixture.Output.History.Any(o => o.Text == text);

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
