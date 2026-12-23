// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using NuGet.Versioning;
using osu.Game.API.Plugins;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class PluginApiTest
    {
        [Test]
        public void TestAssemblyVersionMatchesApiContractVersion()
        {
            string? projectPath = findApiProjectPath();

            Assert.That(projectPath, Is.Not.Null, "Could not locate osu.Game.API.csproj from the test output directory.");

            XDocument project = XDocument.Load(projectPath!);
            string? projectVersion = project.Root?
                                             .Elements()
                                             .FirstOrDefault(e => e.Name.LocalName == "PropertyGroup")?
                                             .Elements()
                                             .FirstOrDefault(e => e.Name.LocalName == "Version")?
                                             .Value;

            Assert.That(projectVersion, Is.EqualTo(PluginApi.VERSION),
                "osu.Game.API.csproj <Version> and PluginApi.VERSION must stay in sync.");
        }

        [Test]
        public void TestCurrentVersionMatchesVersionString()
        {
            Assert.That(PluginApi.CurrentVersion, Is.EqualTo(SemanticVersion.Parse(PluginApi.VERSION)));
        }

        [TestCase("0.0.0")]
        [TestCase("1.6.0")]
        [TestCase("1.6.0-beta.1")]
        [TestCase("1.6.0+build.5")]
        [TestCase("1.6.0-rc.1+build.5")]
        public void TestValidVersions(string value)
        {
            Assert.That(PluginApi.TryParseVersion(value, out SemanticVersion? version), Is.True);
            Assert.That(version, Is.EqualTo(SemanticVersion.Parse(value)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("1")]
        [TestCase("1.6")]
        [TestCase("1.6.0.0")]
        [TestCase("v1.6.0")]
        [TestCase("1.6.x")]
        [TestCase("1.6.0 beta")]
        [TestCase(" 1.6.0")]
        [TestCase("1.6.0-")]
        [TestCase("1.6.0+")]
        public void TestInvalidVersions(string? value)
        {
            Assert.That(PluginApi.TryParseVersion(value, out SemanticVersion? version), Is.False);
            Assert.That(version, Is.Null);
        }

        private static string? findApiProjectPath()
        {
            DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, "osu.Game.API", "osu.Game.API.csproj");

                if (File.Exists(candidate))
                    return candidate;

                directory = directory.Parent;
            }

            return null;
        }
    }
}
