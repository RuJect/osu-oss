// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginLoaderTest
    {
        private PluginTestFixture fixture = null!;
        private OutputLog output = null!;
        private PluginLoader loader = null!;
        private string root = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new PluginTestFixture();
            output = new OutputLog();
            loader = new PluginLoader(output, manifest => fixture.CreateLogger(manifest.Id));
            root = fixture.RootPath;
        }

        [TearDown]
        public void TearDown()
        {
            fixture.Dispose();
        }

        [Test]
        public void TestRegistrationClearsTrustedPermission()
        {
            var manifest = new PluginManifest
            {
                Id = "spoofed_csharp",
                Version = "1.0.0",
                Permissions = new PluginManifest.PluginPermissions { Trusted = true },
            };

            PluginRegistration registration = loader.Register(manifest);

            ClassicAssert.IsFalse(registration.Manifest.Permissions.Trusted);
            ClassicAssert.IsFalse(registration.Manifest.Permissions.CanUseBus);
            ClassicAssert.IsFalse(registration.Manifest.Permissions.CanUseData);
            ClassicAssert.IsFalse(registration.Manifest.Permissions.CanUseHarmony);
            ClassicAssert.AreEqual(PluginOrigin.External, registration.Origin);
        }

        [Test]
        public void TestRegistrationResolvesEntryPointWhenActivated()
        {
            const string id = "script_only";
            var manifest = new PluginManifest { Id = id, DirectoryPath = createPluginDirectory(id) };
            PluginRegistration registration = loader.Register(manifest);

            ClassicAssert.IsNull(manifest.JavaScriptEntryPoint);
            string scripts = Path.Combine(manifest.DirectoryPath, "scripts");
            Directory.CreateDirectory(scripts);
            File.WriteAllText(Path.Combine(scripts, $"{id}.js"), "console.log('hi')");

            PluginLoadResult? result = registration.CreateLoadResult();

            ClassicAssert.AreSame(manifest, result!.Manifest);
            ClassicAssert.IsTrue(result.HasJavaScript);
        }

        [Test]
        public void TestScriptOnlyPluginProducesOneResult()
        {
            const string id = "script_only";
            string directory = createPluginDirectory(id);
            string scripts = Path.Combine(directory, "scripts");
            Directory.CreateDirectory(scripts);
            File.WriteAllText(Path.Combine(scripts, $"{id}.js"), "console.log('hi')");

            var manifest = new PluginManifest { Id = id, DirectoryPath = directory };

            PluginLoadResult[] results = loader.LoadFromManifest(manifest).ToArray();

            ClassicAssert.AreEqual(1, results.Length);
            ClassicAssert.IsNull(results[0].CSharpPlugin);
            ClassicAssert.IsFalse(results[0].HasCSharp);
            ClassicAssert.IsTrue(results[0].HasJavaScript);
            ClassicAssert.IsNull(manifest.CSharpEntryPoint);
            ClassicAssert.AreEqual(Path.Combine(scripts, $"{id}.js"), manifest.JavaScriptEntryPoint);
            ClassicAssert.AreEqual(Path.Combine(scripts, $"{id}.js"), results[0].JavaScriptEntryPoint);
            ClassicAssert.IsFalse(output.History.Any(o => o.Text.Contains("JS plugins are not supported yet")));
        }

        [Test]
        public void TestMissingCSharpEntryPointIsNotSet()
        {
            const string id = "missing_dll";
            string directory = createPluginDirectory(id);

            var manifest = new PluginManifest { Id = id, DirectoryPath = directory };

            PluginLoadResult[] results = loader.LoadFromManifest(manifest).ToArray();

            ClassicAssert.IsEmpty(results);
            ClassicAssert.IsNull(manifest.CSharpEntryPoint);
            ClassicAssert.IsTrue(output.History.Any(o => o.Level == OutputLevel.Warn && o.Text.Contains("no entry point found")));
        }

        [Test]
        public void TestExplicitMissingAssemblyLogsError()
        {
            const string id = "broken";
            string directory = createPluginDirectory(id);
            string bin = Path.Combine(directory, "bin");
            Directory.CreateDirectory(bin);
            string missing = Path.Combine(bin, $"{id}.dll");
            File.WriteAllBytes(missing, Array.Empty<byte>());

            var manifest = new PluginManifest { Id = id, DirectoryPath = directory };

            PluginLoadResult[] results = loader.LoadFromManifest(manifest).ToArray();

            ClassicAssert.IsEmpty(results);
            ClassicAssert.AreEqual(missing, manifest.CSharpEntryPoint);
            ClassicAssert.IsTrue(output.History.Any(o => o.Level == OutputLevel.Error && o.Text.Contains("failed to load assembly")));
            ClassicAssert.IsTrue(File.ReadAllText(fixture.LogsStorage.GetFullPath("plugin.log")).Contains("failed to load assembly"));
        }

        [TestCase("0Harmony.dll")]
        [TestCase("osu.Game.dll")]
        [TestCase("osu.Game.API.dll")]
        public void TestBundledSharedAssemblyIsRejected(string sharedAssembly)
        {
            const string id = "bundled";
            string directory = createPluginDirectory(id);
            string bin = Path.Combine(directory, "bin");
            Directory.CreateDirectory(bin);
            File.WriteAllBytes(Path.Combine(bin, $"{id}.dll"), Array.Empty<byte>());
            File.WriteAllBytes(Path.Combine(bin, sharedAssembly), Array.Empty<byte>());

            var manifest = new PluginManifest { Id = id, DirectoryPath = directory };

            PluginLoadResult[] results = loader.LoadFromManifest(manifest).ToArray();

            ClassicAssert.IsEmpty(results);
            ClassicAssert.IsTrue(output.History.Any(o => o.Level == OutputLevel.Error && o.Text.Contains("shared assembly") && o.Text.Contains(sharedAssembly)));
        }

        private string createPluginDirectory(string id)
        {
            string directory = Path.Combine(root, id);
            Directory.CreateDirectory(directory);
            return directory;
        }
    }
}
