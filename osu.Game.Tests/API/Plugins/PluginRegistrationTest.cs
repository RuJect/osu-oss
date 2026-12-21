// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginRegistrationTest
    {
        [Test]
        public void TestBuiltInFactoryCreatesFreshInstancesWithoutExternalEntryPoints()
        {
            using var storage = new TemporaryNativeStorage("builtin-registration");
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

        public sealed class TestPlugin : PluginBase
        {
        }
    }
}
