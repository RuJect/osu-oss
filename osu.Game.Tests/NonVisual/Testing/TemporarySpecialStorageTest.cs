// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Testing;

namespace osu.Game.Tests.NonVisual.Testing
{
    [TestFixture]
    [NonParallelizable]
    public class TemporarySpecialStorageTest
    {
        [Test]
        public void TestCreatesUniqueDirectoryAndCleansUp()
        {
            string path;
            string filePath;

            using (var storage = new TemporarySpecialStorage("cleanup"))
            {
                path = storage.RootPath;
                filePath = Path.Combine(path, "config.ini");
                File.WriteAllText(filePath, "test");

                Assert.That(Directory.Exists(path), Is.True);
                Assert.That(File.Exists(filePath), Is.True);
            }

            Assert.That(Directory.Exists(path), Is.False);
            Assert.That(File.Exists(filePath), Is.False);
        }

        [Test]
        public void TestTwoInstancesAreIsolated()
        {
            using var first = new TemporarySpecialStorage("isolated");
            using var second = new TemporarySpecialStorage("isolated");

            File.WriteAllText(first.GetFullPath("shared.txt"), "first");
            File.WriteAllText(second.GetFullPath("shared.txt"), "second");

            Assert.That(first.RootPath, Is.Not.EqualTo(second.RootPath));
            Assert.That(File.ReadAllText(first.GetFullPath("shared.txt")), Is.EqualTo("first"));
            Assert.That(File.ReadAllText(second.GetFullPath("shared.txt")), Is.EqualTo("second"));
        }

        [Test]
        public void TestConfigManagerPersistsAcrossReload()
        {
            using var storage = new TemporarySpecialStorage("config-reload");

            using (var config = storage.CreateConfigManager())
            {
                config.SetValue(SpecialSetting.AuthMode, AuthMode.Android);
                config.SetValue(SpecialSetting.CameraTiltLimit, 7f);
            }

            using var reloaded = storage.CreateConfigManager();

            Assert.That(reloaded.Get<AuthMode>(SpecialSetting.AuthMode), Is.EqualTo(AuthMode.Android));
            Assert.That(reloaded.Get<float>(SpecialSetting.CameraTiltLimit), Is.EqualTo(7f));
        }

        [Test]
        public void TestSpecialSubStoragesAreScopedToRoot()
        {
            using var storage = new TemporarySpecialStorage("sub-storages");

            Assert.That(storage.GetSpecialRoot().GetFullPath(string.Empty),
                Is.EqualTo(Path.Combine(storage.RootPath, "osu-oss")));
            Assert.That(storage.GetPluginsStorage().GetFullPath(string.Empty),
                Does.StartWith(storage.RootPath));
            Assert.That(storage.GetScriptsStorage().GetFullPath(string.Empty),
                Does.StartWith(storage.RootPath));
        }

        [Test]
        public void TestPluginFixtureProvidesIsolatedStorageAndLogger()
        {
            using var first = new PluginTestFixture();
            using var second = new PluginTestFixture();

            string pluginDirectory = first.CreatePluginDirectory("example");
            first.CreateLogger("example").Info("message");

            Assert.That(Directory.Exists(pluginDirectory), Is.True);
            Assert.That(pluginDirectory, Does.StartWith(first.RootPath));
            Assert.That(first.LogsStorage.Exists("plugin.log"), Is.True);
            Assert.That(second.LogsStorage.GetFullPath("plugin.log"), Is.Not.EqualTo(first.LogsStorage.GetFullPath("plugin.log")));
            Assert.That(second.RootPath, Is.Not.EqualTo(first.RootPath));
        }

        [Test]
        public void TestScriptingFixtureCreatesIsolatedScriptStorage()
        {
            using var fixture = new ScriptingTestFixture();
            var scriptStorage = fixture.CreateScriptStorage();

            scriptStorage.Write("test.js", "osu.log('hello');");

            Assert.That(scriptStorage.Exists("test.js"), Is.True);
            Assert.That(fixture.ScriptsRoot.RootPath, Does.StartWith(Path.GetTempPath()));
            Assert.That(fixture.DataRoot.RootPath, Is.Not.EqualTo(fixture.ScriptsRoot.RootPath));
            fixture.CreateLogger("plugin").Info("message");
            Assert.That(fixture.LogsStorage.Exists("plugin.log"), Is.True);
        }

        [Test]
        public void TestEnvironmentScopeRestoresValueAfterException()
        {
            const string variable = "OSU_OSS_TEST_ENV_SCOPE";
            string? original = Environment.GetEnvironmentVariable(variable);

            try
            {
                Environment.SetEnvironmentVariable(variable, "outer");

                Assert.Throws<InvalidOperationException>(() =>
                {
                    using var scope = new EnvironmentScope().Set(variable, "inner");
                    Assert.That(Environment.GetEnvironmentVariable(variable), Is.EqualTo("inner"));
                    throw new InvalidOperationException();
                });

                Assert.That(Environment.GetEnvironmentVariable(variable), Is.EqualTo("outer"));
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, original);
            }
        }

        [Test]
        public void TestEnvironmentScopeTracksExternalMutation()
        {
            const string variable = "OSU_OSS_TEST_ENV_TRACKED";
            string? original = Environment.GetEnvironmentVariable(variable);

            try
            {
                using (new EnvironmentScope().Track(variable))
                {
                    Environment.SetEnvironmentVariable(variable, "mutated");
                    Assert.That(Environment.GetEnvironmentVariable(variable), Is.EqualTo("mutated"));
                }

                Assert.That(Environment.GetEnvironmentVariable(variable), Is.EqualTo(original));
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, original);
            }
        }

        [Test]
        public void TestStoragesAreUniqueUnderParallelCreation()
        {
            TemporarySpecialStorage[] storages = Enumerable.Range(0, 16)
                                                            .AsParallel()
                                                            .Select(i => new TemporarySpecialStorage($"parallel-{i}"))
                                                            .ToArray();
            try
            {
                Assert.That(storages.Select(s => s.RootPath).Distinct().Count(), Is.EqualTo(storages.Length));
            }
            finally
            {
                foreach (TemporarySpecialStorage storage in storages)
                    storage.Dispose();
            }
        }

        [Test]
        public void TestRepeatedCreateAndDisposeWorks()
        {
            var paths = new List<string>();

            for (int i = 0; i < 3; i++)
            {
                using (var storage = new TemporarySpecialStorage("repeat"))
                {
                    paths.Add(storage.RootPath);
                    File.WriteAllText(storage.GetFullPath("file.txt"), i.ToString());
                    Assert.That(File.ReadAllText(storage.GetFullPath("file.txt")), Is.EqualTo(i.ToString()));
                }
            }

            Assert.That(paths.Distinct().Count(), Is.EqualTo(paths.Count));
        }
    }
}
