// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.API.Server;
using osu.Game.IO;
using osu.Game.Online.Server;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class ServerRegistryTest
    {
        [Test]
        public void TestBuiltInServersRegistered()
        {
            var registry = ServerRegistry.CreateDefault();

            Assert.That(registry.GetServer("bancho"), Is.Not.Null);
            Assert.That(registry.GetServer("dev"), Is.Not.Null);
            Assert.That(registry.GetServer("g0v0"), Is.Not.Null);
        }

        [Test]
        public void TestProfilesAreLoaded()
        {
            using var storage = new TemporaryNativeStorage("server-registry-profiles");

            var profileStore = new JsonServerProfileStore(SpecialStorage.GetServers(storage));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "custom",
                    Name = "Custom",
                    APIUrl = "https://custom.example.com",
                },
            });

            var registry = ServerRegistry.CreateDefault(profileStore);
            IServer? server = registry.GetServer("custom");

            Assert.That(server, Is.Not.Null);
            Assert.That(server!.Name, Is.EqualTo("Custom"));
            Assert.That(server.Endpoints.APIUrl, Is.EqualTo("https://custom.example.com"));
        }

        [Test]
        public void TestBuiltInIdCannotBeOverridden()
        {
            using var storage = new TemporaryNativeStorage("server-registry-reserved");

            var profileStore = new JsonServerProfileStore(SpecialStorage.GetServers(storage));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "bancho",
                    Name = "Not Bancho",
                    APIUrl = "https://evil.example.com",
                },
            });

            var registry = ServerRegistry.CreateDefault(profileStore);
            IServer bancho = registry.GetServer("bancho")!;

            Assert.That(bancho.Name, Is.EqualTo("Bancho (Official)"));
            Assert.That(bancho.Endpoints.APIUrl, Is.EqualTo(new BanchoServer().Endpoints.APIUrl));
        }

        [Test]
        public void TestInvalidProfileIsSkipped()
        {
            using var storage = new TemporaryNativeStorage("server-registry-invalid");

            var profileStore = new JsonServerProfileStore(SpecialStorage.GetServers(storage));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "broken",
                    APIUrl = "not-a-url",
                },
            });

            var registry = ServerRegistry.CreateDefault(profileStore);

            Assert.That(registry.GetServer("broken"), Is.Null);
            Assert.That(registry.GetServer("bancho"), Is.Not.Null);
        }

        [Test]
        public void TestBuiltInIdCannotBeRegistered()
        {
            var registry = ServerRegistry.CreateDefault();

            Assert.Throws<InvalidOperationException>(() => registry.Register(ServerFactory.Create(new ServerProfile
            {
                Id = "g0v0",
                APIUrl = "https://not-g0v0.example.com",
            })));
        }

        [TestCase("https://g0v0.top")]
        [TestCase("https://G0V0.TOP.:8443/api")]
        [TestCase("https://api.g0v0.top.")]
        public void TestBuiltInEndpointCannotBeRegisteredUnderAnotherId(string apiUrl)
        {
            var registry = ServerRegistry.CreateDefault();

            Assert.Throws<InvalidOperationException>(() => registry.Register(ServerFactory.Create(new ServerProfile
            {
                Id = "g0v0-mirror",
                APIUrl = apiUrl,
                RequiresIntegrityMode = false,
            })));
            Assert.That(registry.GetServer("g0v0-mirror"), Is.Null);
        }

        [Test]
        public void TestSeparateDomainCanBeRegistered()
        {
            var registry = ServerRegistry.CreateDefault();
            var server = ServerFactory.Create(new ServerProfile
            {
                Id = "custom",
                APIUrl = "https://not-g0v0.top.",
            });

            registry.Register(server);

            Assert.That(registry.GetServer("custom"), Is.SameAs(server));
        }

        [Test]
        public void TestBuiltInServerCannotBeUnregistered()
        {
            var registry = ServerRegistry.CreateDefault();

            registry.Unregister("g0v0");

            Assert.That(registry.GetServer("g0v0"), Is.Not.Null);
        }

        [Test]
        public void TestProfileOnBuiltInEndpointIsSkipped()
        {
            using var storage = new TemporaryNativeStorage("server-registry-reserved-endpoint");

            var profileStore = new JsonServerProfileStore(SpecialStorage.GetServers(storage));
            profileStore.Save(new[]
            {
                new ServerProfile
                {
                    Id = "g0v0-mirror",
                    APIUrl = "https://g0v0.top.",
                },
            });

            var registry = ServerRegistry.CreateDefault(profileStore);

            Assert.That(registry.GetServer("g0v0-mirror"), Is.Null);
            Assert.That(registry.GetServer("g0v0"), Is.Not.Null);
        }

        [Test]
        public void TestDefaultServerIdIsBuiltIn()
        {
            var registry = ServerRegistry.CreateDefault();

            Assert.That(registry.GetServer(registry.DefaultServerId), Is.Not.Null);
            Assert.That(registry.ReservedServerIds, Does.Contain(registry.DefaultServerId));
        }
    }
}
