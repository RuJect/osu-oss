// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.Plugins;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginManifestTest
    {
        [TestCase("test")]
        [TestCase("system")]
        [TestCase("plugin_1")]
        [TestCase("a")]
        [TestCase("abc123")]
        public void TestValidId(string id)
        {
            var manifest = new PluginManifest { Id = id };

            ClassicAssert.IsTrue(manifest.IsValidId);
        }

        [TestCase("Test")]
        [TestCase("my-plugin")]
        [TestCase("1plugin")]
        [TestCase("")]
        [TestCase("plugin.name")]
        [TestCase("plugin/name")]
        [TestCase("plugin name")]
        public void TestInvalidId(string id)
        {
            var manifest = new PluginManifest { Id = id };

            ClassicAssert.IsFalse(manifest.IsValidId);
        }

        [Test]
        public void TestDefaultPermissionsDenyEverything()
        {
            var permissions = new PluginManifest.PluginPermissions();

            assertDenied(permissions);
        }

        [Test]
        public void TestTrustedGrantsEverything()
        {
            var permissions = new PluginManifest.PluginPermissions { Trusted = true };

            ClassicAssert.IsTrue(permissions.CanUseBus);
            ClassicAssert.IsTrue(permissions.CanUseData);
            ClassicAssert.IsTrue(permissions.CanUseJs);
            ClassicAssert.IsTrue(permissions.CanUseHarmony);
            ClassicAssert.IsTrue(permissions.CanUseMods);
            ClassicAssert.IsTrue(permissions.CanUseToolbar);
            ClassicAssert.IsTrue(permissions.CanUseHud);
            ClassicAssert.IsTrue(permissions.CanUseResultsActions);
            ClassicAssert.IsTrue(permissions.CanUseInput);
            ClassicAssert.IsTrue(permissions.CanUseCursorTrails);
            ClassicAssert.IsTrue(permissions.CanUseMusic);
            ClassicAssert.IsTrue(permissions.CanUseConfig);
            ClassicAssert.IsTrue(permissions.CanUseNotifications);
            ClassicAssert.IsTrue(permissions.CanUseServers);
            ClassicAssert.IsTrue(permissions.CanUseServices);
        }

        [Test]
        public void TestEachExplicitPermissionGrantsOnlyItsCapability()
        {
            var permissions = new PluginManifest.PluginPermissions { Bus = true };
            ClassicAssert.IsTrue(permissions.CanUseBus);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Bus));

            permissions = new PluginManifest.PluginPermissions { Data = true };
            ClassicAssert.IsTrue(permissions.CanUseData);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Data));

            permissions = new PluginManifest.PluginPermissions { Js = true };
            ClassicAssert.IsTrue(permissions.CanUseJs);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Js));

            permissions = new PluginManifest.PluginPermissions { Harmony = true };
            ClassicAssert.IsTrue(permissions.CanUseHarmony);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Harmony));

            permissions = new PluginManifest.PluginPermissions { Mods = true };
            ClassicAssert.IsTrue(permissions.CanUseMods);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Mods));

            permissions = new PluginManifest.PluginPermissions { Toolbar = true };
            ClassicAssert.IsTrue(permissions.CanUseToolbar);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Toolbar));

            permissions = new PluginManifest.PluginPermissions { Hud = true };
            ClassicAssert.IsTrue(permissions.CanUseHud);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Hud));

            permissions = new PluginManifest.PluginPermissions { ResultsActions = true };
            ClassicAssert.IsTrue(permissions.CanUseResultsActions);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.ResultsActions));

            permissions = new PluginManifest.PluginPermissions { Input = true };
            ClassicAssert.IsTrue(permissions.CanUseInput);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Input));

            permissions = new PluginManifest.PluginPermissions { CursorTrails = true };
            ClassicAssert.IsTrue(permissions.CanUseCursorTrails);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.CursorTrails));

            permissions = new PluginManifest.PluginPermissions { Music = true };
            ClassicAssert.IsTrue(permissions.CanUseMusic);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Music));

            permissions = new PluginManifest.PluginPermissions { Config = true };
            ClassicAssert.IsTrue(permissions.CanUseConfig);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Config));

            permissions = new PluginManifest.PluginPermissions { Notifications = true };
            ClassicAssert.IsTrue(permissions.CanUseNotifications);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Notifications));

            permissions = new PluginManifest.PluginPermissions { Servers = true };
            ClassicAssert.IsTrue(permissions.CanUseServers);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Servers));

            permissions = new PluginManifest.PluginPermissions { Services = true };
            ClassicAssert.IsTrue(permissions.CanUseServices);
            assertDenied(permissions, nameof(PluginManifest.PluginPermissions.Services));
        }

        private static void assertDenied(PluginManifest.PluginPermissions permissions, params string[] granted)
        {
            var grantedSet = new System.Collections.Generic.HashSet<string>(granted);

            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Bus)))
                ClassicAssert.IsFalse(permissions.CanUseBus);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Data)))
                ClassicAssert.IsFalse(permissions.CanUseData);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Js)))
                ClassicAssert.IsFalse(permissions.CanUseJs);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Harmony)))
                ClassicAssert.IsFalse(permissions.CanUseHarmony);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Mods)))
                ClassicAssert.IsFalse(permissions.CanUseMods);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Toolbar)))
                ClassicAssert.IsFalse(permissions.CanUseToolbar);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Hud)))
                ClassicAssert.IsFalse(permissions.CanUseHud);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.ResultsActions)))
                ClassicAssert.IsFalse(permissions.CanUseResultsActions);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Input)))
                ClassicAssert.IsFalse(permissions.CanUseInput);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.CursorTrails)))
                ClassicAssert.IsFalse(permissions.CanUseCursorTrails);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Music)))
                ClassicAssert.IsFalse(permissions.CanUseMusic);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Config)))
                ClassicAssert.IsFalse(permissions.CanUseConfig);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Notifications)))
                ClassicAssert.IsFalse(permissions.CanUseNotifications);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Servers)))
                ClassicAssert.IsFalse(permissions.CanUseServers);
            if (!grantedSet.Contains(nameof(PluginManifest.PluginPermissions.Services)))
                ClassicAssert.IsFalse(permissions.CanUseServices);
        }

        [Test]
        public void TestBusPermission()
        {
            var permissions = new PluginManifest.PluginPermissions { Bus = true };

            ClassicAssert.IsTrue(permissions.CanUseBus);
            ClassicAssert.IsFalse(permissions.CanUseData);
            ClassicAssert.IsFalse(permissions.CanUseJs);
        }

        [Test]
        public void TestDataPermission()
        {
            var permissions = new PluginManifest.PluginPermissions { Data = true };

            ClassicAssert.IsFalse(permissions.CanUseBus);
            ClassicAssert.IsTrue(permissions.CanUseData);
            ClassicAssert.IsFalse(permissions.CanUseJs);
        }

        [Test]
        public void TestJsPermission()
        {
            var permissions = new PluginManifest.PluginPermissions { Js = true };

            ClassicAssert.IsFalse(permissions.CanUseBus);
            ClassicAssert.IsFalse(permissions.CanUseData);
            ClassicAssert.IsTrue(permissions.CanUseJs);
        }

        [Test]
        public void TestHarmonyPermission()
        {
            var permissions = new PluginManifest.PluginPermissions { Harmony = true };

            ClassicAssert.IsFalse(permissions.CanUseBus);
            ClassicAssert.IsFalse(permissions.CanUseData);
            ClassicAssert.IsFalse(permissions.CanUseJs);
            ClassicAssert.IsTrue(permissions.CanUseHarmony);
        }

        [Test]
        public void TestRuntimeCapabilityDefaults()
        {
            var manifest = new PluginManifest();

            ClassicAssert.IsTrue(manifest.CanLoadAtRuntime);
            ClassicAssert.IsFalse(manifest.CanUnloadAtRuntime);
        }

        [Test]
        public void TestRuntimeCapabilitiesCanBeConfigured()
        {
            var manifest = new PluginManifest
            {
                CanLoadAtRuntime = false,
                CanUnloadAtRuntime = true,
            };

            ClassicAssert.IsFalse(manifest.CanLoadAtRuntime);
            ClassicAssert.IsTrue(manifest.CanUnloadAtRuntime);
        }

        [Test]
        public void TestDisplayMetadataDefaultsToNull()
        {
            var manifest = new PluginManifest();

            ClassicAssert.IsNull(manifest.Name);
            ClassicAssert.IsNull(manifest.Description);
            ClassicAssert.IsNull(manifest.Author);
            ClassicAssert.IsNull(manifest.Homepage);
        }

        [Test]
        public void TestDisplayMetadataCanBeConfigured()
        {
            var manifest = new PluginManifest
            {
                Name = "Test Plugin",
                Description = "A plugin used for testing.",
                Author = "osu!oss",
                Homepage = "https://example.com/plugin",
            };

            ClassicAssert.AreEqual("Test Plugin", manifest.Name);
            ClassicAssert.AreEqual("A plugin used for testing.", manifest.Description);
            ClassicAssert.AreEqual("osu!oss", manifest.Author);
            ClassicAssert.AreEqual("https://example.com/plugin", manifest.Homepage);
        }

        [Test]
        public void TestValidVersion()
        {
            var manifest = new PluginManifest { Id = "test", Version = "1.2.3" };

            ClassicAssert.IsTrue(manifest.TryValidate(out string? error));
            ClassicAssert.IsNull(error);
        }

        [Test]
        public void TestMissingVersionIsInvalid()
        {
            var manifest = new PluginManifest { Id = "test" };

            ClassicAssert.IsFalse(manifest.TryValidate(out string? error));
            ClassicAssert.IsNotNull(error);
        }

        [Test]
        public void TestInvalidVersionIsInvalid()
        {
            var manifest = new PluginManifest { Id = "test", Version = "not-a-version" };

            ClassicAssert.IsFalse(manifest.TryValidate(out string? error));
            ClassicAssert.IsNotNull(error);
        }

        [Test]
        public void TestMissingApiVersionIsAccepted()
        {
            var manifest = new PluginManifest { Id = "test", Version = "1.0.0" };

            ClassicAssert.IsTrue(manifest.TryValidate(out _));
        }

        [Test]
        public void TestMatchingApiMajorIsAccepted()
        {
            var manifest = new PluginManifest { Id = "test", Version = "1.0.0", ApiVersion = $"{PluginApi.CurrentVersion.Major}.0.0" };

            ClassicAssert.IsTrue(manifest.TryValidate(out _));
        }

        [Test]
        public void TestIncompatibleApiMajorIsInvalid()
        {
            var manifest = new PluginManifest { Id = "test", Version = "1.0.0", ApiVersion = $"{PluginApi.CurrentVersion.Major + 1}.0.0" };

            ClassicAssert.IsFalse(manifest.TryValidate(out string? error));
            ClassicAssert.IsNotNull(error);
        }

        [TestCase("not-a-version")]
        [TestCase("1")]
        [TestCase("1.0")]
        public void TestMalformedApiVersionIsInvalid(string apiVersion)
        {
            var manifest = new PluginManifest { Id = "test", Version = "1.0.0", ApiVersion = apiVersion };

            ClassicAssert.IsFalse(manifest.TryValidate(out string? error));
            ClassicAssert.IsTrue(error!.Contains("API version"));
        }

        [Test]
        public void TestMalformedManifestJsonIsRejected()
        {
            ClassicAssert.Throws<System.Text.Json.JsonException>(() => PluginManifestJson.Deserialize("{ not valid json", "/tmp/plugin"));
        }

        [Test]
        public void TestDeeplyNestedManifestJsonIsRejected()
        {
            string json = "{\"Id\":\"deep\",\"Version\":\"1.0.0\",\"Name\":" + new string('[', 32) + new string(']', 32) + "}";

            ClassicAssert.Throws<System.Text.Json.JsonException>(() => PluginManifestJson.Deserialize(json, "/tmp/plugin"));
        }

        [Test]
        public void TestDeserializeDefaultsPermissionsAndIgnoresHostPaths()
        {
            PluginManifest manifest = PluginManifestJson.Deserialize(
                "{\"Id\":\"test\",\"Version\":\"1.0.0\",\"Permissions\":null,\"DirectoryPath\":\"/tmp/escape\",\"CSharpEntryPoint\":\"/tmp/escape.dll\",\"JavaScriptEntryPoint\":\"/tmp/escape.js\"}", "/tmp/real")!;

            ClassicAssert.AreEqual("/tmp/real", manifest.DirectoryPath);
            ClassicAssert.IsNull(manifest.CSharpEntryPoint);
            ClassicAssert.IsNull(manifest.JavaScriptEntryPoint);
            ClassicAssert.IsNotNull(manifest.Permissions);
            ClassicAssert.IsFalse(manifest.Permissions.Trusted);
        }
    }
}
