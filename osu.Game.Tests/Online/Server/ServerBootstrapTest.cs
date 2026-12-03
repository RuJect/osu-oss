// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.Server;
using osu.Game.IO;
using osu.Game.Online.Server;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class ServerBootstrapTest
    {
        [Test]
        public void TestBanchoRequiresOfficialAuth()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-bancho");
            writeSelectedServer(storage, "bancho");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestDevDoesNotRequireOfficialAuth()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-dev");
            writeSelectedServer(storage, "dev");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.False);
        }

        [Test]
        public void TestG0v0DoesNotRequireOfficialAuth()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-g0v0");
            writeSelectedServer(storage, "g0v0");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.False);
        }

        [Test]
        public void TestProfileCanRequireOfficialAuth()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-profile-auth");

            var profileStore = new JsonServerProfileStore(storage.GetStorageForDirectory(SpecialStorage.SERVERS_FOLDER));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "signed",
                    APIUrl = "https://signed.example.com",
                    RequiresOfficialAuth = true,
                },
            });

            writeSelectedServer(storage, "signed");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestProfileIsLoadedFromServersFolder()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-profile-loaded");

            var profileStore = new JsonServerProfileStore(storage.GetStorageForDirectory(SpecialStorage.SERVERS_FOLDER));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "oauth-only",
                    APIUrl = "https://oauth.example.com",
                },
            });

            writeSelectedServer(storage, "oauth-only");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.False);
        }

        [Test]
        public void TestDoesNotCreateNestedStorageDirectory()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-no-nested");

            ServerBootstrap.RequiresOfficialAuth(storage);

            Assert.That(storage.ExistsDirectory(SpecialStorage.ROOT_FOLDER), Is.False);
            Assert.That(storage.ExistsDirectory(SpecialStorage.SERVERS_FOLDER), Is.True);
        }

        [Test]
        public void TestUnknownSelectionFallsBackToBancho()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-unknown");
            writeSelectedServer(storage, "does-not-exist");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestDefaultSelectionRequiresOfficialAuth()
        {
            using var storage = new TemporaryNativeStorage("server-bootstrap-default");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        private static void writeSelectedServer(Storage storage, string serverId)
        {
            using var stream = storage.CreateFileSafely("config.ini");
            using var writer = new StreamWriter(stream);

            writer.Write($"SelectedServerId = {serverId}\n");
        }
    }
}
