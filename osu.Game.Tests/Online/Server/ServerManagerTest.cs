// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.API.Server;
using osu.Game.Configuration;
using osu.Game.Online.Server;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class ServerManagerTest
    {
        [Test]
        public void TestSwitchingBetweenNonIntegrityServersIsAllowed()
        {
            using var storage = new TemporaryNativeStorage("server-manager-switch");
            using var config = new SpecialConfigManager(storage);

            var manager = new ServerManager(ServerRegistry.CreateDefault(), config);

            manager.SelectServer("dev");

            Assert.That(manager.SelectedServerId.Value, Is.EqualTo("dev"));
            Assert.That(manager.ActiveServer.Value.Id, Is.EqualTo("dev"));
        }

        [Test]
        public void TestIntegrityServerCannotBeActivatedAtRuntime()
        {
            using var storage = new TemporaryNativeStorage("server-manager-runtime-integrity");
            using var config = new SpecialConfigManager(storage);

            var manager = new ServerManager(ServerRegistry.CreateDefault(), config);
            IServer initialServer = manager.ActiveServer.Value;

            manager.SelectServer("g0v0");

            Assert.That(manager.SelectedServerId.Value, Is.EqualTo("g0v0"));
            Assert.That(manager.ActiveServer.Value, Is.SameAs(initialServer));
        }

        [Test]
        public void TestRefreshDoesNotActivateIntegrityServerAtRuntime()
        {
            using var storage = new TemporaryNativeStorage("server-manager-refresh-integrity");
            using var config = new SpecialConfigManager(storage);

            var manager = new ServerManager(ServerRegistry.CreateDefault(), config);
            IServer initialServer = manager.ActiveServer.Value;

            manager.SelectServer("g0v0");
            manager.RefreshActiveServer();

            Assert.That(manager.ActiveServer.Value, Is.SameAs(initialServer));
        }

        [Test]
        public void TestIntegrityServerCanBeActiveAtStartup()
        {
            using var storage = new TemporaryNativeStorage("server-manager-startup-integrity");
            using var config = new SpecialConfigManager(storage);

            config.SetValue(SpecialSetting.SelectedServerId, "g0v0");

            var manager = new ServerManager(ServerRegistry.CreateDefault(), config, integrityModeActive: true);

            Assert.That(manager.ActiveServer.Value.Id, Is.EqualTo("g0v0"));
        }

        [Test]
        public void TestIntegrityServerIsNotActiveAtStartupWithoutIntegrityMode()
        {
            using var storage = new TemporaryNativeStorage("server-manager-startup-no-integrity");
            using var config = new SpecialConfigManager(storage);

            config.SetValue(SpecialSetting.SelectedServerId, "g0v0");

            var manager = new ServerManager(ServerRegistry.CreateDefault(), config, integrityModeActive: false);

            Assert.That(manager.SelectedServerId.Value, Is.EqualTo("g0v0"));
            Assert.That(manager.ActiveServer.Value.Id, Is.EqualTo("bancho"));
        }

        [Test]
        public void TestIntegrityToIntegritySwitchIsBlocked()
        {
            using var storage = new TemporaryNativeStorage("server-manager-integrity-to-integrity");
            using var config = new SpecialConfigManager(storage);

            config.SetValue(SpecialSetting.SelectedServerId, "g0v0");

            var registry = ServerRegistry.CreateDefault();
            registry.Register(ServerFactory.Create(new ServerProfile
            {
                Id = "other-integrity",
                Name = "Other Integrity",
                APIUrl = "https://other-integrity.example.com",
                RequiresIntegrityMode = true,
            }));

            var manager = new ServerManager(registry, config, integrityModeActive: true);
            IServer initialServer = manager.ActiveServer.Value;

            manager.SelectServer("other-integrity");

            Assert.That(manager.SelectedServerId.Value, Is.EqualTo("other-integrity"));
            Assert.That(manager.ActiveServer.Value, Is.SameAs(initialServer));
            Assert.That(manager.ActiveServer.Value.Id, Is.EqualTo("g0v0"));
        }
    }
}
