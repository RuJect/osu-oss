// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Testing;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public class PluginScriptHostTest
    {
        private TemporaryNativeStorage scriptRoot = null!;
        private TemporaryNativeStorage logsStorage = null!;
        private OutputLog output = null!;
        private OsuEventBus bus = null!;
        private ScriptingSettings settings = null!;

        [SetUp]
        public void SetUp()
        {
            scriptRoot = new TemporaryNativeStorage("plugin-script-host-scripts");
            logsStorage = new TemporaryNativeStorage("plugin-script-host-logs");
            output = new OutputLog();
            bus = new OsuEventBus();
            settings = new ScriptingSettings();
        }

        [TearDown]
        public void TearDown()
        {
            scriptRoot.Dispose();
            logsStorage.Dispose();
        }

        [Test]
        public void TestGlobalHostRunsLaunchScript()
        {
            var storage = new ScriptStorage(scriptRoot);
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
            var storage = new ScriptStorage(scriptRoot);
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

            var storage = new ScriptStorage(scriptRoot);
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
            using var storage = new TemporaryNativeStorage("android-scripting-config");

            using (var config = new SpecialConfigManager(storage))
            {
                config.SetValue(SpecialSetting.ScriptingEnabled, true);
                config.SetValue(SpecialSetting.AllowClrAccess, true);
                config.Save();
            }

            using var reloaded = new SpecialConfigManager(storage);
            Assert.That(reloaded.Get<bool>(SpecialSetting.AndroidScriptingEnabled), Is.False);
            Assert.That(reloaded.Get<bool>(SpecialSetting.AndroidAllowClrAccess), Is.False);
        }

        [Test]
        public void TestGlobalScriptsRespectOptInAndStopWhenDisabled()
        {
            settings.Update(false, false);

            var storage = new ScriptStorage(scriptRoot);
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
            using var host = new PluginScriptHost(context, new ScriptStorage(scriptRoot), null, false, null, settings);

            ClassicAssert.IsFalse(host.Manager.AllowClrAccess);
        }

        [Test]
        public void TestExternalPluginOutputIsScoped()
        {
            var services = new GameServices(new OsuGame(), null!, output, scriptRoot, scriptRoot,
                null!, null!, null!, null!, new InputManagerProvider(), new CursorTrailEffectRegistry());

            ApiServices system = services.CreatePluginServices(createManifest(PluginManifest.SYSTEM_ID, true));
            ApiServices external = services.CreatePluginServices(createManifest("test", false));

            ClassicAssert.AreSame(output, system.Output);
            ClassicAssert.AreNotSame(output, external.Output);
        }

        private static PluginManifest createManifest(string id, bool trusted) => new PluginManifest
        {
            Id = id,
            Version = "1.0.0",
            Permissions = new PluginManifest.PluginPermissions { Trusted = trusted },
        };

        private PluginContext createContext(PluginManifest manifest)
        {
            var logger = new PluginLogger(manifest.Id, logsStorage);
            var services = new ApiServices(new OsuGame(), null!, output);

            return new PluginContext(services, new PluginEventService(bus, manifest, logger), new SchedulerService(), logger, manifest);
        }

        private bool logged(string text) => output.History.Any(o => o.Text == text);
    }
}
