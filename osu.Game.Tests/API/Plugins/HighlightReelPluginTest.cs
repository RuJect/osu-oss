// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Events;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    [NonParallelizable]
    public class HighlightReelPluginTest
    {
        private TemporaryNativeStorage storage = null!;
        private OsuGame game = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage("highlight-reel-plugin");
            game = new OsuGame();
        }

        [TearDown]
        public void TearDown()
        {
            storage?.Dispose();
        }

        [Test]
        public void TestBuiltInRegistrationManifest()
        {
            PluginRegistration registration = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == HighlightReelConstants.PLUGIN_ID);
            PluginManifest manifest = registration.Manifest;

            ClassicAssert.AreEqual(PluginOrigin.BuiltIn, registration.Origin);
            ClassicAssert.AreEqual("Highlight Reel", manifest.Name);
            ClassicAssert.IsTrue(manifest.EnabledByDefault);
            ClassicAssert.IsTrue(manifest.CanLoadAtRuntime);
            ClassicAssert.IsTrue(manifest.CanUnloadAtRuntime);
            ClassicAssert.IsTrue(manifest.Permissions.Bus);
            ClassicAssert.IsFalse(manifest.Permissions.Data);
            ClassicAssert.IsTrue(manifest.TryValidate(out _));

            PluginLoadResult loadResult = registration.CreateLoadResult()!;
            ClassicAssert.IsInstanceOf<HighlightReelPlugin>(loadResult.CSharpPlugin);
        }

        [Test]
        public void TestPluginRegistersSettingsAndCleansUpOnUnload()
        {
            var bus = new OsuEventBus();
            var output = new OutputLog();
            var host = new PluginHost(bus,
                _ => new ApiServices(game, null!, output),
                manifest => new PluginLogger(manifest.Id),
                configStorageFactory: _ => storage);

            PluginManifest manifest = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == HighlightReelConstants.PLUGIN_ID).Manifest;
            LoadedPlugin entry = host.Load(new PluginLoadResult(manifest, new HighlightReelPlugin(), null))!;

            ClassicAssert.AreEqual(PluginState.Running, entry.State);
            ClassicAssert.IsNotNull(entry.Context.Config);

            var config = entry.Context.CreateConfig<HighlightReelSetting>();
            ClassicAssert.AreEqual(4, config.Get<int>(HighlightReelSetting.MaxClips));
            ClassicAssert.AreEqual(6, config.Get<int>(HighlightReelSetting.MinClipDuration));
            ClassicAssert.AreEqual(16, config.Get<int>(HighlightReelSetting.MaxClipDuration));
            ClassicAssert.AreEqual(1500, config.Get<int>(HighlightReelSetting.ClipPadding));
            ClassicAssert.AreEqual(400, config.Get<int>(HighlightReelSetting.TransitionDuration));
            ClassicAssert.IsFalse(config.Get<bool>(HighlightReelSetting.AutoShow));
            ClassicAssert.IsFalse(config.Get<bool>(HighlightReelSetting.ShowFrame));
            ClassicAssert.IsTrue(config.Get<bool>(HighlightReelSetting.ShowMomentLabels));
            ClassicAssert.AreEqual(1f, config.Get<float>(HighlightReelSetting.MapVolume));
            ClassicAssert.AreEqual(0f, config.Get<float>(HighlightReelSetting.AmbientVolume));
            ClassicAssert.AreEqual(600, config.Get<int>(HighlightReelSetting.AmbientFadeDuration));

            var view = entry.Context.Settings.CreateView();
            ClassicAssert.IsNotNull(view);
            ClassicAssert.IsTrue(view!.ChildrenOfType<HighlightReelSettingsView>().Any());

            host.Unload(entry);

            ClassicAssert.AreEqual(PluginState.Stopped, entry.State);
            ClassicAssert.IsFalse(entry.Context.Scheduler.HasPendingCallbacks);
        }

        [Test]
        public void TestSettingsControlsPersistValuesAfterCollectionAndReopen()
        {
            using (var config = new PluginConfigManager<HighlightReelSetting>(storage, new PluginLogger("highlight_reel"), HighlightReelSettings.SetDefaults))
            {
                using (var view = new HighlightReelSettingsView(config))
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();

                    var toggles = view.ChildrenOfType<FormCheckBox>().ToArray();
                    Assert.That(toggles.Length, Is.EqualTo(3));
                    toggles.Single(t => t.Caption.ToString() == "Automatically show after local play").Current.Value = true;
                    toggles.Single(t => t.Caption.ToString() == "Show highlight frame").Current.Value = true;
                    toggles.Single(t => t.Caption.ToString() == "Show moment labels").Current.Value = false;
                    view.ChildrenOfType<FormSliderBar<int>>().Single(t => t.Caption.ToString() == "Maximum clips").Current.Value = 5;
                    view.ChildrenOfType<FormSliderBar<int>>().Single(t => t.Caption.ToString() == "Transition duration (ms)").Current.Value = 250;
                    Assert.That(config.Get<int>(HighlightReelSetting.MaxClips), Is.EqualTo(5));
                    Assert.That(config.Get<int>(HighlightReelSetting.TransitionDuration), Is.EqualTo(250));
                    Assert.That(config.Get<bool>(HighlightReelSetting.AutoShow), Is.True);
                    Assert.That(config.Get<bool>(HighlightReelSetting.ShowFrame), Is.True);
                    Assert.That(config.Get<bool>(HighlightReelSetting.ShowMomentLabels), Is.False);
                }
                using var reopened = new HighlightReelSettingsView(config);
                Assert.That(reopened.ChildrenOfType<FormCheckBox>().Single(t => t.Caption.ToString() == "Show highlight frame").Current.Value, Is.True);
            }
            using var reloaded = new PluginConfigManager<HighlightReelSetting>(storage, new PluginLogger("highlight_reel"), HighlightReelSettings.SetDefaults);
            Assert.That(reloaded.Get<int>(HighlightReelSetting.MaxClips), Is.EqualTo(5));
            Assert.That(reloaded.Get<bool>(HighlightReelSetting.AutoShow), Is.True);
            Assert.That(reloaded.Get<bool>(HighlightReelSetting.ShowFrame), Is.True);
            Assert.That(reloaded.Get<bool>(HighlightReelSetting.ShowMomentLabels), Is.False);
        }

        [Test]
        public void TestPluginCanReloadAfterBeingDisabled()
        {
            var bus = new OsuEventBus();
            var output = new OutputLog();
            var host = new PluginHost(bus,
                _ => new ApiServices(game, null!, output),
                manifest => new PluginLogger(manifest.Id),
                configStorageFactory: _ => storage);

            PluginManifest manifest = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == HighlightReelConstants.PLUGIN_ID).Manifest;
            LoadedPlugin first = host.Load(new PluginLoadResult(manifest, new HighlightReelPlugin(), null))!;
            host.Unload(first);

            ClassicAssert.IsNull(host.GetLoaded(manifest.Id));

            LoadedPlugin second = host.Load(new PluginLoadResult(manifest, new HighlightReelPlugin(), null))!;
            ClassicAssert.AreEqual(PluginState.Running, second.State);
            ClassicAssert.AreNotSame(first, second);
            ClassicAssert.IsNotNull(second.Context.Config);

            host.Unload(second);
        }

    }
}
