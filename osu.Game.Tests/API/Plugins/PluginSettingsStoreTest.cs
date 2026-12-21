// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Testing;
using osu.Game.API.Plugins;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginSettingsStoreTest
    {
        private TemporaryNativeStorage storage = null!;
        private TemporaryNativeStorage logsStorage = null!;
        private PluginLogger logger = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage("plugin-settings");
            logsStorage = new TemporaryNativeStorage("plugin-settings-logs");
            logger = new PluginLogger("plugins", logsStorage);
        }

        [TearDown]
        public void TearDown()
        {
            storage.Dispose();
            logsStorage.Dispose();
        }

        [Test]
        public void TestMissingEntryDefaultsToEnabled()
        {
            var store = new PluginSettingsStore(storage, logger);

            ClassicAssert.IsTrue(store.IsEnabled(new PluginManifest { Id = "missing" }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestMissingEntryUsesManifestDefault(bool enabledByDefault)
        {
            var manifest = new PluginManifest { Id = "test", EnabledByDefault = enabledByDefault };
            var store = new PluginSettingsStore(storage, logger);

            ClassicAssert.AreEqual(enabledByDefault, store.IsEnabled(manifest));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestSavedStateOverridesManifestDefault(bool enabledByDefault)
        {
            var manifest = new PluginManifest { Id = "test", EnabledByDefault = enabledByDefault };
            var store = new PluginSettingsStore(storage, logger);
            store.SetEnabled(manifest.Id, !enabledByDefault);

            var reloaded = new PluginSettingsStore(storage, logger);

            ClassicAssert.AreEqual(!enabledByDefault, reloaded.IsEnabled(manifest));
        }

        [Test]
        public void TestDisabledStatePersists()
        {
            var store = new PluginSettingsStore(storage, logger);
            store.SetEnabled("test", false);

            var reloaded = new PluginSettingsStore(storage, logger);

            ClassicAssert.IsFalse(reloaded.IsEnabled(new PluginManifest { Id = "test" }));
        }

        [Test]
        public void TestIdsAreCaseInsensitive()
        {
            var store = new PluginSettingsStore(storage, logger);
            store.SetEnabled("Test", false);

            ClassicAssert.IsFalse(store.IsEnabled(new PluginManifest { Id = "test" }));
            ClassicAssert.IsFalse(new PluginSettingsStore(storage, logger).IsEnabled(new PluginManifest { Id = "TEST" }));
        }

        [Test]
        public void TestCorruptSettingsFallBackToDefaults()
        {
            File.WriteAllText(storage.GetFullPath("plugins.json"), "{ not valid json");

            var store = new PluginSettingsStore(storage, logger);

            ClassicAssert.IsTrue(store.IsEnabled(new PluginManifest { Id = "test" }));
        }
    }
}
