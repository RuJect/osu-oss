// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.ScreenshotGallery;
using osu.Game.API.Plugins;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class ScreenshotGalleryPluginTest
    {
        [Test]
        public void TestCatalogIncludesImagesNewestFirstAndUpdatesAfterChanges()
        {
            using var storage = new TemporarySpecialStorage("screenshot-gallery");
            string directory = storage.GetFullPath(string.Empty);
            createFile("older.png", 1);
            createFile("newer.JPG", 2);
            createFile("ignored.txt", 3);
            Directory.CreateDirectory(Path.Combine(directory, "folder.png"));

            Assert.That(ScreenshotCatalog.Read(directory).Select(entry => entry.Name), Is.EqualTo(new[] { "newer.JPG", "older.png" }));

            storage.Delete("older.png");
            createFile("latest.jpeg", 4);
            Assert.That(ScreenshotCatalog.Read(directory).Select(entry => entry.Name), Is.EqualTo(new[] { "latest.jpeg", "newer.JPG" }));

            void createFile(string filename, int day)
            {
                string path = storage.GetFullPath(filename);
                File.WriteAllText(path, "test");
                File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc));
            }
        }

        [Test]
        public void TestBuiltInRegistration()
        {
            var registration = BuiltInPluginRegistry.Create().SingleOrDefault(r => r.Manifest.Id == "screenshot_gallery");

            Assert.That(registration, Is.Not.Null);
            Assert.That(registration!.Origin, Is.EqualTo(PluginOrigin.BuiltIn));
            Assert.That(registration.Manifest.EnabledByDefault, Is.True);
            Assert.That(registration.Manifest.CanUnloadAtRuntime, Is.True);
            Assert.That(registration.Manifest.Permissions.Toolbar, Is.True);
            Assert.That(registration.Manifest.Permissions.Services, Is.True);
            Assert.That(registration.Manifest.Permissions.Data, Is.False);
            Assert.That(registration.Manifest.TryValidate(out _), Is.True);
        }
    }
}
