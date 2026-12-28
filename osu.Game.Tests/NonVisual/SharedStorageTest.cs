// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.IO;
using osu.Game.Testing;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SharedStorageTest
    {
        [Test]
        public void TestDefaultPathUsesUserStoragePath()
        {
            using var userStorage = new TemporarySpecialStorage();

            string path = SharedStorage.ResolveOfficialDataPath(new[] { userStorage.RootPath }, createStorage);

            Assert.That(path, Is.EqualTo(Path.Combine(userStorage.RootPath, SharedStorage.OFFICIAL_DATA_FOLDER)));
        }

        [Test]
        public void TestExistingOfficialInstallationIsPreferred()
        {
            using var firstUserStorage = new TemporarySpecialStorage();
            using var secondUserStorage = new TemporarySpecialStorage();

            string expectedPath = Path.Combine(secondUserStorage.RootPath, SharedStorage.OFFICIAL_DATA_FOLDER);
            Directory.CreateDirectory(expectedPath);

            string path = SharedStorage.ResolveOfficialDataPath(new[] { firstUserStorage.RootPath, secondUserStorage.RootPath }, createStorage);

            Assert.That(path, Is.EqualTo(expectedPath));
        }

        [Test]
        public void TestOfficialStorageIniOverrideIsUsed()
        {
            using var userStorage = new TemporarySpecialStorage();
            using var configuredStorage = new TemporarySpecialStorage();

            writeStorageIni(userStorage, $"FullPath = {configuredStorage.RootPath}");

            string path = SharedStorage.ResolveOfficialDataPath(new[] { userStorage.RootPath }, createStorage);

            Assert.That(path, Is.EqualTo(configuredStorage.RootPath));
        }

        [Test]
        public void TestEmptyOfficialStorageIniFallsBackToDefault()
        {
            using var userStorage = new TemporarySpecialStorage();

            writeStorageIni(userStorage, "FullPath =");

            string path = SharedStorage.ResolveOfficialDataPath(new[] { userStorage.RootPath }, createStorage);

            Assert.That(path, Is.EqualTo(Path.Combine(userStorage.RootPath, SharedStorage.OFFICIAL_DATA_FOLDER)));
        }

        [Test]
        public void TestMalformedOfficialStorageIniFallsBackToDefault()
        {
            using var userStorage = new TemporarySpecialStorage();

            writeStorageIni(userStorage, "this is not a valid storage configuration");

            string path = SharedStorage.ResolveOfficialDataPath(new[] { userStorage.RootPath }, createStorage);

            Assert.That(path, Is.EqualTo(Path.Combine(userStorage.RootPath, SharedStorage.OFFICIAL_DATA_FOLDER)));
        }

        [Test]
        public void TestExplicitDataPathTakesPriorityOverShared()
        {
            using var userStorage = new TemporarySpecialStorage();
            string explicitPath = Path.Combine(userStorage.RootPath, "explicit");

            int storageCreations = 0;

            string? path = SharedStorage.ResolveDataPath(explicitPath, sharedData: true, new[] { userStorage.RootPath }, path =>
            {
                storageCreations++;
                return createStorage(path);
            });

            Assert.That(path, Is.EqualTo(explicitPath));
            Assert.That(storageCreations, Is.Zero);
        }

        [Test]
        public void TestSharedDisabledDoesNotResolveDataPath()
        {
            using var userStorage = new TemporarySpecialStorage();

            string? path = SharedStorage.ResolveDataPath(null, sharedData: false, new[] { userStorage.RootPath }, _ => throw new AssertionException("Storage should not be inspected."));

            Assert.That(path, Is.Null);
        }

        private static Storage createStorage(string path) => new NativeStorage(path);

        private static void writeStorageIni(TemporarySpecialStorage userStorage, string contents)
        {
            string officialPath = Path.Combine(userStorage.RootPath, SharedStorage.OFFICIAL_DATA_FOLDER);
            Directory.CreateDirectory(officialPath);
            File.WriteAllText(Path.Combine(officialPath, "storage.ini"), contents);
        }
    }
}
