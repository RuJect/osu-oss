// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Testing;
using osu.Game.API.Plugins;
using osu.Game.API.BuiltInPlugins.GameplayMods;
using osu.Game.Rulesets.Osu;
using osu.Game.API.Services;
using osu.Game.Events;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginToggleControllerTest
    {
        private TemporaryNativeStorage storage = null!;
        private TemporaryNativeStorage logsStorage = null!;
        private PluginSettingsStore settings = null!;
        private PluginHost host = null!;
        private List<PluginManifest> requestedLoads = null!;
        private PluginToggleController controller = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage("plugin-toggle");
            logsStorage = new TemporaryNativeStorage("plugin-toggle-logs");

            settings = new PluginSettingsStore(storage, new PluginLogger("plugins", logsStorage));
            host = new PluginHost(new OsuEventBus(), _ => new ApiServices(new OsuGame(), null!, new OutputLog()),
                manifest => new PluginLogger(manifest.Id));
            requestedLoads = new List<PluginManifest>();

            controller = new PluginToggleController(host, settings, requestedLoads.Add);
        }

        [TearDown]
        public void TearDown()
        {
            host.Shutdown();
            storage.Dispose();
            logsStorage.Dispose();
        }

        [Test]
        public void TestDisableLoadedPluginRequiresRestartWhenUnloadUnsupported()
        {
            PluginManifest manifest = createManifest(canUnload: false);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            PluginToggleResult result = controller.SetEnabled(manifest, false);

            ClassicAssert.AreEqual(PluginToggleResult.RestartRequired, result);
            ClassicAssert.IsFalse(settings.IsEnabled(manifest));
            ClassicAssert.IsNotNull(host.GetLoaded(manifest.Id));
            ClassicAssert.IsFalse(plugin.Unloaded);
        }

        [Test]
        public void TestDisableRemovesModsEvenWhenPluginRequiresRestart()
        {
            var manifest = createManifest(canUnload: false);
            host.Load(new PluginLoadResult(manifest, new GameplayModsPlugin(), null));
            var ruleset = new OsuRuleset();
            const string id = "plugin:test:bpm_limiter:1";
            Assert.That(ruleset.CreateModFromAcronym(id), Is.Not.Null);
            Assert.That(controller.SetEnabled(manifest, false), Is.EqualTo(PluginToggleResult.RestartRequired));
            Assert.That(ruleset.CreateModFromAcronym(id), Is.Null);
            Assert.That(controller.SetEnabled(manifest, true), Is.EqualTo(PluginToggleResult.Applied));
            Assert.That(ruleset.CreateModFromAcronym(id), Is.Not.Null);
        }

        [Test]
        public void TestDisableLoadedPluginUnloadsWhenSupported()
        {
            PluginManifest manifest = createManifest(canUnload: true);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            PluginToggleResult result = controller.SetEnabled(manifest, false);

            ClassicAssert.AreEqual(PluginToggleResult.Applied, result);
            ClassicAssert.IsFalse(settings.IsEnabled(manifest));
            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));
            ClassicAssert.IsTrue(plugin.Unloaded);
        }

        [Test]
        public void TestEnableRequiresRestartWhenLoadUnsupported()
        {
            PluginManifest manifest = createManifest(canLoad: false);
            settings.SetEnabled(manifest.Id, false);

            PluginToggleResult result = controller.SetEnabled(manifest, true);

            ClassicAssert.AreEqual(PluginToggleResult.RestartRequired, result);
            ClassicAssert.IsTrue(settings.IsEnabled(manifest));
            ClassicAssert.IsEmpty(requestedLoads);
            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));
        }

        [Test]
        public void TestEnablePluginDisabledByDefault()
        {
            PluginManifest manifest = createManifest(canUnload: true);
            manifest.EnabledByDefault = false;

            ClassicAssert.AreEqual(PluginToggleResult.AlreadyInState, controller.SetEnabled(manifest, false));
            ClassicAssert.IsEmpty(requestedLoads);
            ClassicAssert.AreEqual(PluginToggleResult.Pending, controller.SetEnabled(manifest, true));
            ClassicAssert.AreSame(manifest, requestedLoads[0]);
            ClassicAssert.IsTrue(settings.IsEnabled(manifest));

            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            ClassicAssert.AreEqual(PluginToggleResult.Applied, controller.SetEnabled(manifest, false));
            ClassicAssert.IsTrue(plugin.Unloaded);
            ClassicAssert.IsFalse(settings.IsEnabled(manifest));
        }

        [Test]
        public void TestEnableRequestsLoadWhenSupported()
        {
            PluginManifest manifest = createManifest(canLoad: true);
            settings.SetEnabled(manifest.Id, false);

            PluginToggleResult result = controller.SetEnabled(manifest, true);

            ClassicAssert.AreEqual(PluginToggleResult.Pending, result);
            ClassicAssert.IsTrue(settings.IsEnabled(manifest));
            ClassicAssert.AreEqual(1, requestedLoads.Count);
            ClassicAssert.AreSame(manifest, requestedLoads[0]);
        }

        [Test]
        public void TestEnableAfterDeferredDisableIsAppliedWithoutLoad()
        {
            PluginManifest manifest = createManifest(canUnload: false);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            ClassicAssert.AreEqual(PluginToggleResult.RestartRequired, controller.SetEnabled(manifest, false));
            ClassicAssert.AreEqual(PluginToggleResult.Applied, controller.SetEnabled(manifest, true));

            ClassicAssert.IsTrue(settings.IsEnabled(manifest));
            ClassicAssert.IsEmpty(requestedLoads);
            ClassicAssert.IsNotNull(host.GetLoaded(manifest.Id));
        }

        [Test]
        public void TestAlreadyInStateIsNotReportedAsChange()
        {
            PluginManifest manifest = createManifest();

            PluginToggleResult result = controller.SetEnabled(manifest, true);

            ClassicAssert.AreEqual(PluginToggleResult.AlreadyInState, result);
            ClassicAssert.IsEmpty(requestedLoads);
        }

        [Test]
        public void TestDisableFailedPluginDoesNotRequireUnloadSupport()
        {
            PluginManifest manifest = createManifest(canUnload: false);
            var plugin = new RecordingPlugin();
            LoadedPlugin entry = load(manifest, plugin);
            entry.State = PluginState.Error;

            PluginToggleResult result = controller.SetEnabled(manifest, false);

            ClassicAssert.AreEqual(PluginToggleResult.Applied, result);
            ClassicAssert.IsFalse(settings.IsEnabled(manifest));
            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));
        }

        [Test]
        public void TestEnableFailedPluginRequestsFreshLoad()
        {
            PluginManifest manifest = createManifest(canLoad: true);
            var plugin = new RecordingPlugin();
            LoadedPlugin entry = load(manifest, plugin);
            entry.State = PluginState.Error;
            settings.SetEnabled(manifest.Id, false);

            PluginToggleResult result = controller.SetEnabled(manifest, true);

            ClassicAssert.AreEqual(PluginToggleResult.Pending, result);
            ClassicAssert.IsTrue(settings.IsEnabled(manifest));
            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));
            ClassicAssert.AreEqual(1, requestedLoads.Count);
        }

        [Test]
        public void TestReloadDisabledPluginDoesNotRequestLoad()
        {
            PluginManifest manifest = createManifest(canUnload: true);
            manifest.EnabledByDefault = false;

            ClassicAssert.AreEqual(PluginToggleResult.AlreadyInState, controller.Reload(manifest));
            ClassicAssert.IsEmpty(requestedLoads);
        }

        [Test]
        public void TestReloadRequiresUnloadSupport()
        {
            PluginManifest manifest = createManifest(canUnload: false);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            PluginToggleResult result = controller.Reload(manifest);

            ClassicAssert.AreEqual(PluginToggleResult.RestartRequired, result);
            ClassicAssert.IsEmpty(requestedLoads);
            ClassicAssert.IsNotNull(host.GetLoaded(manifest.Id));
        }

        [Test]
        public void TestReloadRequiresLoadSupport()
        {
            PluginManifest manifest = createManifest(canLoad: false, canUnload: true);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            PluginToggleResult result = controller.Reload(manifest);

            ClassicAssert.AreEqual(PluginToggleResult.RestartRequired, result);
            ClassicAssert.IsEmpty(requestedLoads);
            ClassicAssert.IsNotNull(host.GetLoaded(manifest.Id));
        }

        [Test]
        public void TestReloadUnloadsAndRequestsLoad()
        {
            PluginManifest manifest = createManifest(canLoad: true, canUnload: true);
            var plugin = new RecordingPlugin();
            load(manifest, plugin);

            PluginToggleResult result = controller.Reload(manifest);

            ClassicAssert.AreEqual(PluginToggleResult.Pending, result);
            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));
            ClassicAssert.IsTrue(plugin.Unloaded);
            ClassicAssert.AreEqual(1, requestedLoads.Count);
        }

        private PluginManifest createManifest(bool canLoad = true, bool canUnload = false)
        {
            return new PluginManifest
            {
                Id = "test",
                Version = "1.0.0",
                CanLoadAtRuntime = canLoad,
                CanUnloadAtRuntime = canUnload,
            };
        }

        private LoadedPlugin load(PluginManifest manifest, RecordingPlugin plugin)
        {
            return host.Load(new PluginLoadResult(manifest, plugin, null))!;
        }

        private class RecordingPlugin : PluginBase
        {
            public bool Unloaded { get; private set; }

            public override void Unload()
            {
                Unloaded = true;
            }
        }
    }
}
