// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using NUnit.Framework;
using osu.Game.Online.Server;
using osu.Game.Testing;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class JsonServerAccountStoreTest
    {
        [Test]
        public void TestRoundTrip()
        {
            using var storage = new TemporarySpecialStorage("server-accounts-round-trip");

            var store = new JsonServerAccountStore(storage);
            store.Save(new ServerAccount
            {
                ServerId = "g0v0",
                Username = "player",
                Password = "secret",
                Token = "token",
                UserId = 42,
            });

            var reloaded = new JsonServerAccountStore(storage);
            ServerAccount? account = reloaded.Get("g0v0");

            Assert.That(account, Is.Not.Null);
            Assert.That(account!.ServerId, Is.EqualTo("g0v0"));
            Assert.That(account.Username, Is.EqualTo("player"));
            Assert.That(account.Password, Is.EqualTo("secret"));
            Assert.That(account.Token, Is.EqualTo("token"));
            Assert.That(account.UserId, Is.EqualTo(42));
        }

        [Test]
        public void TestLookupIsCaseInsensitive()
        {
            using var storage = new TemporarySpecialStorage("server-accounts-case");

            var store = new JsonServerAccountStore(storage);
            store.Save(new ServerAccount { ServerId = "G0V0", Username = "player" });

            Assert.That(store.Get("g0v0"), Is.Not.Null);
        }

        [Test]
        public void TestRemove()
        {
            using var storage = new TemporarySpecialStorage("server-accounts-remove");

            var store = new JsonServerAccountStore(storage);
            store.Save(new ServerAccount { ServerId = "g0v0", Username = "player" });
            store.Remove("g0v0");

            Assert.That(store.Get("g0v0"), Is.Null);
            Assert.That(new JsonServerAccountStore(storage).Get("g0v0"), Is.Null);
        }

        [Test]
        public void TestMissingServerIdThrows()
        {
            using var storage = new TemporarySpecialStorage("server-accounts-invalid");

            var store = new JsonServerAccountStore(storage);

            Assert.Throws<ArgumentException>(() => store.Save(new ServerAccount()));
        }

        [Test]
        public void TestAccountsAreKeyedPerServer()
        {
            using var storage = new TemporarySpecialStorage("server-accounts-multiple");

            var store = new JsonServerAccountStore(storage);
            store.Save(new ServerAccount { ServerId = "bancho", Username = "bancho-user" });
            store.Save(new ServerAccount { ServerId = "g0v0", Username = "g0v0-user" });

            Assert.That(store.Get("bancho")!.Username, Is.EqualTo("bancho-user"));
            Assert.That(store.Get("g0v0")!.Username, Is.EqualTo("g0v0-user"));
        }

        [Test]
        public void TestPermissionsAreRestrictedOnUnix()
        {
            if (OperatingSystem.IsWindows())
            {
                Assert.Ignore("Unix file modes are not available on Windows.");
                return;
            }

            using var storage = new TemporarySpecialStorage("server-accounts-permissions");

            var store = new JsonServerAccountStore(storage);
            store.Save(new ServerAccount { ServerId = "g0v0", Username = "player", Password = "secret" });

            string path = storage.GetFullPath(JsonServerAccountStore.FILENAME, true);
            UnixFileMode mode = File.GetUnixFileMode(path);

            Assert.That(mode, Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite));
        }
    }
}
