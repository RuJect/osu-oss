// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginRegistrationTest
    {
        [Test]
        public void TestBuiltInFactoryCreatesFreshInstancesWithoutExternalEntryPoints()
        {
            using var storage = new TemporarySpecialStorage("builtin-registration");
            var manifest = new PluginManifest
            {
                Id = "builtin",
                Version = "1.0.0",
                DirectoryPath = storage.GetFullPath(string.Empty),
            };

            File.WriteAllText(storage.GetStorageForDirectory("bin").GetFullPath("builtin.dll"), "invalid dll");
            File.WriteAllText(storage.GetStorageForDirectory("scripts").GetFullPath("builtin.js"), "console.log('external')");

            PluginRegistration registration = BuiltInPluginRegistry.Register<TestPlugin>(manifest);
            PluginLoadResult first = registration.CreateLoadResult()!;
            PluginLoadResult second = registration.CreateLoadResult()!;

            ClassicAssert.AreEqual(PluginOrigin.BuiltIn, registration.Origin);
            ClassicAssert.AreSame(manifest, first.Manifest);
            ClassicAssert.IsInstanceOf<TestPlugin>(first.CSharpPlugin);
            ClassicAssert.AreNotSame(first.CSharpPlugin, second.CSharpPlugin);
            ClassicAssert.IsFalse(first.HasJavaScript);
            ClassicAssert.IsNull(manifest.CSharpEntryPoint);
            ClassicAssert.IsNull(manifest.JavaScriptEntryPoint);
        }

        [Test]
        public void TestBuiltInPluginsUseLeastPrivilegePermissions()
        {
            PluginManifest gameplayMods = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == "gameplay_mods").Manifest;
            ClassicAssert.IsFalse(gameplayMods.Permissions.Trusted);
            ClassicAssert.IsTrue(gameplayMods.Permissions.CanUseMods);
            ClassicAssert.IsFalse(gameplayMods.Permissions.CanUseBus);
            ClassicAssert.IsFalse(gameplayMods.Permissions.CanUseJs);
            ClassicAssert.IsFalse(gameplayMods.Permissions.CanUseConfig);
            ClassicAssert.IsFalse(gameplayMods.Permissions.CanUseServices);

            PluginManifest highlightReel = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == "highlight_reel").Manifest;
            ClassicAssert.IsFalse(highlightReel.Permissions.Trusted);
            ClassicAssert.IsTrue(highlightReel.Permissions.CanUseBus);
            ClassicAssert.IsTrue(highlightReel.Permissions.CanUseResultsActions);
            ClassicAssert.IsTrue(highlightReel.Permissions.CanUseConfig);
            ClassicAssert.IsTrue(highlightReel.Permissions.CanUseServices);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseData);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseJs);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseHarmony);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseMods);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseToolbar);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseHud);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseInput);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseCursorTrails);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseMusic);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseNotifications);
            ClassicAssert.IsFalse(highlightReel.Permissions.CanUseServers);

            PluginManifest keyOverlay = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == "key_overlay").Manifest;
            ClassicAssert.IsFalse(keyOverlay.Permissions.Trusted);
            ClassicAssert.IsTrue(keyOverlay.Permissions.CanUseHud);
            ClassicAssert.IsTrue(keyOverlay.Permissions.CanUseInput);
            ClassicAssert.IsTrue(keyOverlay.Permissions.CanUseConfig);
            ClassicAssert.IsTrue(keyOverlay.Permissions.CanUseServices);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseBus);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseData);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseJs);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseHarmony);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseMods);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseToolbar);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseResultsActions);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseCursorTrails);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseMusic);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseNotifications);
            ClassicAssert.IsFalse(keyOverlay.Permissions.CanUseServers);
        }

        public sealed class TestPlugin : PluginBase
        {
        }
    }
}
