// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public class ScriptSecurityBoundaryTest
    {
        private ScriptingTestFixture fixture = null!;
        private OsuEventBus bus = null!;
        private TemporarySpecialStorage configStorage = null!;
        private OsuConfigManager configManager = null!;
        private ConfigService configService = null!;
        private ScriptManager manager = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new ScriptingTestFixture();
            bus = new OsuEventBus();
            configStorage = new TemporarySpecialStorage("script-security-config");
            configManager = new OsuConfigManager(configStorage);
            configService = new ConfigService(configManager);
            configManager.SetValue(OsuSetting.Username, "player");
        }

        [TearDown]
        public void TearDown()
        {
            manager?.Runner.StopAll();
            configManager.Dispose();
            configStorage.Dispose();
            fixture.Dispose();
        }

        [Test]
        public void TestTrustedScriptWithoutClrCannotReachRawServicesOrTypes()
        {
            manager = createManager(new PluginManifest.PluginPermissions { Trusted = true }, allowClr: false);

            ScriptInstance instance = run(
                "osu.log('game=' + (internal.game === undefined));"
                + "osu.log('host=' + (internal.host === undefined));"
                + "osu.log('type=' + (osu.type('System.String') === undefined));"
                + "osu.log('system=' + typeof System);"
                + "osu.log('config=' + osu.config.get('Username'));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(instance.AllowClrAccess, Is.False);
            Assert.Multiple(() =>
            {
                Assert.That(logged("game=true"), Is.True);
                Assert.That(logged("host=true"), Is.True);
                Assert.That(logged("type=true"), Is.True);
                Assert.That(logged("system=undefined"), Is.True);
                Assert.That(logged("config=player"), Is.True);
            });
        }

        [Test]
        public void TestEngineFactoryDeniesClrWithoutJsPermissionEvenWhenClrPreferenceIsOn()
        {
            manager = createManager(new PluginManifest.PluginPermissions
            {
                Services = true,
                Config = true,
                Bus = true,
            }, allowClr: true);

            ScriptInstance instance = run(
                "osu.log('system=' + typeof System);"
                + "osu.log('type=' + (osu.type('System.String') === undefined));"
                + "osu.log('game=' + (internal.game === undefined));");

            Assert.That(instance.AllowClrAccess, Is.False);
            Assert.Multiple(() =>
            {
                Assert.That(logged("system=undefined"), Is.True);
                Assert.That(logged("type=true"), Is.True);
                Assert.That(logged("game=true"), Is.True);
            });
        }

        [Test]
        public void TestEventPayloadsAreSanitizedForClrOffScripts()
        {
            manager = createManager(new PluginManifest.PluginPermissions { Trusted = true }, allowClr: false);

            var dictionary = new Dictionary<string, object?>
            {
                ["secret"] = new SecretObject(),
                ["array"] = new object?[] { 42 },
                ["enum"] = DayOfWeek.Monday,
            };

            run(
                "osu.on('custom', (a, b, c, d, e) => {"
                + " osu.log('secret=' + (a === undefined));"
                + " osu.log('array=' + b.join(','));"
                + " osu.log('nested=' + (c.secret === undefined) + ',' + c.array[0] + ',' + c.enum);"
                + " osu.log('type=' + (d === undefined));"
                + " osu.log('null=' + (e === null));"
                + " });");

            manager.Runner.Emit("custom", new object?[]
            {
                new SecretObject(),
                new[] { "x", "y" },
                dictionary,
                typeof(string),
                null,
            });

            Assert.Multiple(() =>
            {
                Assert.That(logged("secret=true"), Is.True);
                Assert.That(logged("array=x,y"), Is.True);
                Assert.That(logged("nested=true,42,Monday"), Is.True);
                Assert.That(logged("type=true"), Is.True);
                Assert.That(logged("null=true"), Is.True);
            });
        }

        [Test]
        public void TestMappedEventClrPayloadsAreSuppressedWithoutClrAccess()
        {
            manager = createManager(new PluginManifest.PluginPermissions { Trusted = true }, allowClr: false);

            run("osu.on('beatmapSelected', b => osu.log('beatmap=' + (b === undefined) + ',' + typeof b));");

            bus.Publish(new BeatmapSelectedEvent(new BeatmapInfo()));

            Assert.That(logged("beatmap=true,undefined"), Is.True);
        }

        [Test]
        public void TestEmitConvertsJsPayloadsSafelyAndSkipsAccessors()
        {
            manager = createManager(new PluginManifest.PluginPermissions { Trusted = true }, allowClr: false);

            run(
                "osu.on('echo', p => osu.log('echo=' + typeof p + ',' + p.a + ',' + Array.isArray(p.arr) + ',' + p.arr[0] + ',' + (p.fn === undefined) + ',' + (p.boom === undefined)));"
                + "const payload = { a: 1, arr: [2], fn: () => {} };"
                + "Object.defineProperty(payload, 'boom', { enumerable: true, get() { throw new Error('getter must not run'); } });"
                + "osu.emit('echo', payload);");

            Assert.That(logged("echo=object,1,true,2,true,true"), Is.True);
        }

        private ScriptManager createManager(PluginManifest.PluginPermissions permissions, bool allowClr)
        {
            var manifest = new PluginManifest
            {
                Id = permissions.Trusted ? PluginManifest.SYSTEM_ID : "untrusted",
                Version = "1.0.0",
                Permissions = permissions,
            };

            var services = new ApiServices(manifest.Permissions, new OsuGame(), null!, fixture.Output, config: configService);
            var context = new PluginContext(
                services,
                new PluginEventService(bus, manifest, fixture.CreateLogger(manifest.Id)),
                new SchedulerService(),
                fixture.CreateLogger(manifest.Id),
                manifest);

            var scriptManager = new ScriptManager(context);
            scriptManager.AttachStorage(fixture.CreateScriptStorage());
            scriptManager.AllowClrAccess = allowClr;

            return scriptManager;
        }

        private ScriptInstance run(string source)
            => manager.Runner.Run(new ScriptDefinition("test", null, source));

        private bool logged(string text) => fixture.Output.History.Any(o => o.Text == text);

        private sealed class SecretObject
        {
            public string Secret { get; } = "secret";
        }
    }
}
