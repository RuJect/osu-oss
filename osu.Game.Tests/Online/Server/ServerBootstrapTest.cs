// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.API.Server;
using osu.Game.IO;
using osu.Game.Online.Server;
using osu.Game.Testing;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class ServerBootstrapTest
    {
        [Test]
        public void TestBanchoRequiresOfficialAuth()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-bancho");
            writeSelectedServer(storage, "bancho");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestDevDoesNotRequireOfficialAuth()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-dev");
            writeSelectedServer(storage, "dev");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.False);
        }

        [Test]
        public void TestG0v0DoesNotRequireOfficialAuth()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-g0v0");
            writeSelectedServer(storage, "g0v0");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.False);
        }

        [Test]
        public void TestProfileCanRequireOfficialAuth()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-profile-auth");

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
            using var storage = new TemporarySpecialStorage("server-bootstrap-profile-loaded");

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
            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.False);
        }

        [Test]
        public void TestDoesNotCreateNestedStorageDirectory()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-no-nested");

            ServerBootstrap.RequiresOfficialAuth(storage);

            Assert.That(storage.ExistsDirectory(SpecialStorage.ROOT_FOLDER), Is.False);
            Assert.That(storage.ExistsDirectory(SpecialStorage.SERVERS_FOLDER), Is.True);
        }

        [Test]
        public void TestUnknownSelectionFallsBackToBancho()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-unknown");
            writeSelectedServer(storage, "does-not-exist");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestDefaultSelectionRequiresOfficialAuth()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-default");

            Assert.That(ServerBootstrap.RequiresOfficialAuth(storage), Is.True);
        }

        [Test]
        public void TestIntegrityModeDefaultsOff()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-integrity-default");
            writeSelectedServer(storage, "bancho");

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.False);
        }

        [Test]
        public void TestDevDoesNotRequireIntegrityMode()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-integrity-dev");
            writeSelectedServer(storage, "dev");

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.False);
        }

        [Test]
        public void TestG0v0RequiresIntegrityMode()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-integrity-g0v0");
            writeSelectedServer(storage, "g0v0");

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.True);
        }

        [Test]
        public void TestProfileCanRequireIntegrityMode()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-profile-integrity");

            var profileStore = new JsonServerProfileStore(storage.GetStorageForDirectory(SpecialStorage.SERVERS_FOLDER));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "integrity",
                    APIUrl = "https://integrity.example.com",
                    RequiresIntegrityMode = true,
                },
            });

            writeSelectedServer(storage, "integrity");

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.True);
        }

        [Test]
        public void TestUserSettingEnablesIntegrityMode()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-integrity-setting");
            writeSelectedServer(storage, "dev", integrityMode: true);

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.True);
        }

        [Test]
        public void TestServerRequirementOverridesUserSetting()
        {
            using var storage = new TemporarySpecialStorage("server-bootstrap-integrity-override");
            writeSelectedServer(storage, "g0v0", integrityMode: false);

            Assert.That(ServerBootstrap.RequiresIntegrityMode(storage), Is.True);
        }

        private static void writeSelectedServer(Storage storage, string serverId, bool integrityMode = false)
        {
            using var stream = storage.CreateFileSafely("config.ini");
            using var writer = new StreamWriter(stream);

            writer.Write($"SelectedServerId = {serverId}\n");

            if (integrityMode)
                writer.Write("IntegrityMode = true\n");
        }
    }
}
