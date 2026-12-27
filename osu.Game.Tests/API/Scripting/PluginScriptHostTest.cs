// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Scripting.Api;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public class PluginScriptHostTest
    {
        private ScriptingTestFixture fixture = null!;
        private OsuEventBus bus = null!;
        private ScriptingSettings settings = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new ScriptingTestFixture();
            bus = new OsuEventBus();
            settings = new ScriptingSettings();
        }

        [TearDown]
        public void TearDown()
        {
            fixture.Dispose();
        }

        [Test]
        public void TestGlobalHostRunsLaunchScript()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write(ScriptStorage.LAUNCH_SCRIPT, "osu.log('global launch');");

            var context = createContext(createManifest(PluginManifest.SYSTEM_ID, true));
            using var host = new PluginScriptHost(context, storage, null, true, null, settings);

            host.Start();

            ClassicAssert.IsTrue(logged("global launch"));

            host.Shutdown();
            ClassicAssert.IsEmpty(host.Manager.Runner.Running);
        }

        [Test]
        public void TestExternalHostRunsEntryPoint()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('plugin js');");

            var context = createContext(createManifest("test", true));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();

            ClassicAssert.IsTrue(logged("plugin js"));

            host.Shutdown();
            ClassicAssert.IsEmpty(host.Manager.Runner.Running);
        }

        [Test]
        public void TestDisabledSettingsPreventStartAndCanBeEnabledLater()
        {
            settings.Update(false, true);

            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('plugin js');");

            var context = createContext(createManifest("test", true));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();
            ClassicAssert.IsFalse(logged("plugin js"));

            settings.Update(true, true);
            host.ApplySettings(settings);

            ClassicAssert.IsTrue(logged("plugin js"));
        }

        [Test]
        public void TestAndroidSettingsDoNotInheritDesktopOptIn()
        {
            using var storage = new TemporarySpecialStorage("android-scripting-config");

            using (var config = storage.CreateConfigManager())
            {
                config.SetValue(SpecialSetting.ScriptingEnabled, true);
                config.SetValue(SpecialSetting.AllowClrAccess, true);
                config.Save();
            }

            using var reloaded = storage.CreateConfigManager();
            Assert.That(reloaded.Get<bool>(SpecialSetting.AndroidScriptingEnabled), Is.False);
            Assert.That(reloaded.Get<bool>(SpecialSetting.AndroidAllowClrAccess), Is.False);
        }

        [Test]
        public void TestGlobalScriptsRespectOptInAndStopWhenDisabled()
        {
            settings.Update(false, false);

            var storage = fixture.CreateScriptStorage();
            storage.Write(ScriptStorage.LAUNCH_SCRIPT, "osu.log('started'); osu.every(100, () => osu.log('tick'));");
            storage.Write(ScriptStorage.EXIT_SCRIPT, "osu.log('exited');");

            using var context = createContext(createManifest(PluginManifest.SYSTEM_ID, true));
            using var host = new PluginScriptHost(context, storage, null, true, null, settings);

            host.Start();
            Assert.That(host.Manager.Runner.Enabled, Is.False);
            Assert.That(host.Manager.AllowClrAccess, Is.False);
            Assert.That(logged("started"), Is.False);
            Assert.That(host.Manager.RunFile(ScriptStorage.LAUNCH_SCRIPT)?.State, Is.EqualTo(ScriptExecutionState.Stopped));

            settings.Update(true, false);
            host.ApplySettings(settings);

            Assert.That(logged("started"), Is.True);
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            settings.Update(false, false);
            host.ApplySettings(settings);
            host.Shutdown();

            Assert.That(host.Manager.Runner.Running, Is.Empty);
            Assert.That(logged("exited"), Is.False);
        }

        [Test]
        public void TestClrAccessRequiresJsPermission()
        {
            var context = createContext(createManifest("test", false));
            using var host = new PluginScriptHost(context, fixture.CreateScriptStorage(), null, false, null, settings);

            ClassicAssert.IsFalse(host.Manager.AllowClrAccess);
        }

        [Test]
        public void TestHostWithoutJsPermissionDoesNotStartOrEnableScripts()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('denied js');");

            using var context = createContext(createManifest("test", new PluginManifest.PluginPermissions()));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();
            Assert.That(logged("denied js"), Is.False);
            Assert.That(host.Manager.Runner.Enabled, Is.False);
            Assert.That(host.Manager.AllowClrAccess, Is.False);

            settings.Update(true, true);
            host.ApplySettings(settings);

            Assert.That(logged("denied js"), Is.False);
            Assert.That(host.Manager.Runner.Enabled, Is.False);
            Assert.That(host.Manager.AllowClrAccess, Is.False);
            Assert.That(host.Manager.RunFile("test.js")?.State, Is.EqualTo(ScriptExecutionState.Stopped));

            host.Shutdown();
            Assert.That(logged("denied js"), Is.False);
        }

        [Test]
        public void TestClrAccessFollowsSettingsForJsPlugin()
        {
            settings.Update(true, false);
            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, fixture.CreateScriptStorage(), null, false, "test.js", settings);

            Assert.That(host.Manager.Runner.Enabled, Is.True);
            Assert.That(host.Manager.AllowClrAccess, Is.False);

            settings.Update(true, true);
            host.ApplySettings(settings);

            Assert.That(host.Manager.AllowClrAccess, Is.True);

            settings.Update(false, true);
            host.ApplySettings(settings);

            Assert.That(host.Manager.Runner.Enabled, Is.False);
            Assert.That(host.Manager.AllowClrAccess, Is.False);
        }

        [Test]
        public void TestDisablingClrAccessStopsRunningScript()
        {
            settings.Update(true, true);

            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('clr=' + (typeof System !== 'undefined')); osu.every(1000, () => {});");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();

            Assert.That(logged("clr=true"), Is.True);
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            settings.Update(true, false);
            host.ApplySettings(settings);

            Assert.That(host.Manager.AllowClrAccess, Is.False);
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            host.Manager.RunFile("test.js");

            Assert.That(logged("clr=false"), Is.True);
        }

        [Test]
        public void TestRuntimeDisableAndReenableDoesNotRestartStoppedScriptUntilExplicitRun()
        {
            settings.Update(true, true);
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('run'); osu.every(1000, () => {});");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();
            Assert.That(countLogged("run"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            settings.Update(false, true);
            host.ApplySettings(settings);
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            settings.Update(true, true);
            host.ApplySettings(settings);
            Assert.That(countLogged("run"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            host.Manager.RunFile("test.js");
            Assert.That(countLogged("run"), Is.EqualTo(2));
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            host.Shutdown();
        }

        [Test]
        public void TestStartupDisabledScriptStartsWithFirstEnableAndDoesNotRestartAfterDisable()
        {
            settings.Update(false, true);
            var storage = fixture.CreateScriptStorage();
            storage.Write(ScriptStorage.LAUNCH_SCRIPT, "osu.log('launch'); osu.every(1000, () => {});");

            var context = createContext(createManifest(PluginManifest.SYSTEM_ID, true));
            using var host = new PluginScriptHost(context, storage, null, true, null, settings);

            host.Start();
            Assert.That(countLogged("launch"), Is.Zero);

            settings.Update(true, true);
            host.ApplySettings(settings);
            Assert.That(countLogged("launch"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            settings.Update(false, true);
            host.ApplySettings(settings);
            settings.Update(true, true);
            host.ApplySettings(settings);

            Assert.That(countLogged("launch"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            host.Shutdown();
        }

        [Test]
        public void TestRuntimeClrOffAndReenableDoesNotRestartStoppedScript()
        {
            settings.Update(true, true);
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('clr=' + (typeof System !== 'undefined')); osu.every(1000, () => {});");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();
            Assert.That(countLogged("clr=true"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            settings.Update(true, false);
            host.ApplySettings(settings);
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            settings.Update(true, true);
            host.ApplySettings(settings);
            Assert.That(countLogged("clr=true"), Is.EqualTo(1));
            Assert.That(host.Manager.Runner.Running, Is.Empty);

            host.Manager.RunFile("test.js");
            Assert.That(countLogged("clr=true"), Is.EqualTo(2));
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            host.Shutdown();
        }

        [Test]
        public void TestEnablingClrDoesNotGrantAccessToAlreadyRunningScript()
        {
            settings.Update(true, false);
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('initial=' + (typeof System !== 'undefined')); osu.setTimeout(() => osu.log('old=' + (typeof System !== 'undefined')), 10); osu.every(1000, () => {});");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);

            host.Start();
            Assert.That(logged("initial=false"), Is.True);

            settings.Update(true, true);
            host.ApplySettings(settings);
            host.Tick(0);
            host.Tick(20);

            Assert.That(logged("old=false"), Is.True);
            Assert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            host.Manager.RunFile("test.js");
            Assert.That(countLogged("initial=true"), Is.EqualTo(1));

            host.Shutdown();
        }

        [Test]
        public void TestShutdownDuringAsyncExecutionStopsScriptAndClearsCallbacks()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.log('start'); osu.every(10, () => osu.log('tick')); await osu.sleep(1000); osu.log('resumed');");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);
            host.Start();

            ClassicAssert.IsTrue(logged("start"));
            ClassicAssert.That(host.Manager.Runner.Running, Has.Count.EqualTo(1));

            host.Tick(0);
            host.Shutdown();
            host.Tick(2000);

            ClassicAssert.IsEmpty(host.Manager.Runner.Running);
            ClassicAssert.IsFalse(logged("resumed"));
            ClassicAssert.IsFalse(fixture.Output.History.Any(o => o.Level == OutputLevel.Error));
        }

        [Test]
        public void TestShutdownRemovesSubscriptionsTimersAndHostReferences()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js",
                "osu.on('probe', () => osu.log('event'));"
                + "osu.setInterval(() => osu.log('tick'), 10);"
                + "osu.log('started');");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true, Bus = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);
            host.Start();

            ScriptInstance instance = host.Manager.Runner.Running.Single();
            host.Tick(0);
            host.Tick(20);

            int tickCount = countLogged("tick");
            Assert.That(tickCount, Is.EqualTo(1));
            Assert.That(context.Events.SubscriptionCount, Is.EqualTo(1));

            host.Shutdown();

            Assert.Multiple(() =>
            {
                Assert.That(host.Manager.Runner.Running, Is.Empty);
                Assert.That(context.Events.SubscriptionCount, Is.Zero);
                Assert.That(host.Manager.Events.TrackedInstanceCount, Is.Zero);
                Assert.That(instance.Scheduler.HasPendingCallbacks, Is.False);
            });

            int outputCount = fixture.Output.History.Count;
            host.Manager.Runner.Emit("probe", Array.Empty<object?>());
            host.Tick(1000);
            Assert.That(fixture.Output.History.Count, Is.EqualTo(outputCount));
            Assert.That(logged("event"), Is.False);
            Assert.That(countLogged("tick"), Is.EqualTo(tickCount));
        }

        [Test]
        public void TestReentrantShutdownDuringCallbackInterruptsExecution()
        {
            var storage = fixture.CreateScriptStorage();
            storage.Write("test.js", "osu.onUpdate(() => { osu.log('stopping'); osu.invoke(); osu.log('after'); while (true) {} });");

            var context = createContext(createManifest("test", new PluginManifest.PluginPermissions { Js = true }));
            using var host = new PluginScriptHost(context, storage, null, false, "test.js", settings);
            host.Manager.RegisterApiProvider(() => new CallbackApiProvider(() => host.Shutdown()));

            host.Start();
            host.Tick(0);

            ClassicAssert.IsEmpty(host.Manager.Runner.Running);
            ClassicAssert.IsTrue(logged("stopping"));
            ClassicAssert.IsFalse(logged("after"));
            ClassicAssert.IsFalse(fixture.Output.History.Any(o => o.Level == OutputLevel.Error));
        }

        [Test]
        public void TestExternalPluginOutputIsScoped()
        {
            var services = new GameServices(new OsuGame(), null!, fixture.Output, fixture.ScriptsRoot, fixture.ScriptsRoot,
                null!, null!, null!, null!, new InputManagerProvider(), new CursorTrailEffectRegistry());

            ApiServices system = services.CreatePluginServices(createManifest(PluginManifest.SYSTEM_ID, true));
            ApiServices external = services.CreatePluginServices(createManifest("test", false));

            ClassicAssert.AreSame(fixture.Output, system.Output);
            ClassicAssert.AreNotSame(fixture.Output, external.Output);
        }

        private sealed class CallbackApiProvider : ScriptApiProvider
        {
            private readonly Action callback;

            public CallbackApiProvider(Action callback)
            {
                this.callback = callback;
            }

            [ScriptApi]
            public void Invoke() => callback();
        }

        private static PluginManifest createManifest(string id, bool trusted)
            => createManifest(id, new PluginManifest.PluginPermissions { Trusted = trusted });

        private static PluginManifest createManifest(string id, PluginManifest.PluginPermissions permissions) => new PluginManifest
        {
            Id = id,
            Version = "1.0.0",
            Permissions = permissions,
        };

        private PluginContext createContext(PluginManifest manifest)
        {
            var logger = fixture.CreateLogger(manifest.Id);
            var services = new ApiServices(manifest.Permissions, new OsuGame(), null!, fixture.Output);

            return new PluginContext(services, new PluginEventService(bus, manifest, logger), new SchedulerService(), logger, manifest);
        }

        private bool logged(string text) => fixture.Output.History.Any(o => o.Text == text);

        private int countLogged(string text) => fixture.Output.History.Count(o => o.Text == text);
    }
}
