// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.API.Server;
using osu.Game.Online.Server;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class BuiltInServerCapabilitiesTest
    {
        [Test]
        public void TestBanchoRequiresOfficialAuth()
        {
            var server = new BanchoServer();

            Assert.That(server.Capabilities.AuthPolicy, Is.EqualTo(ServerAuthPolicy.Official));
            Assert.That(server.Capabilities.RequiresOfficialAuth, Is.True);
            Assert.That(server.RulesetProvider, Is.Null);
        }

        [Test]
        public void TestDevDoesNotRequireOfficialAuth()
        {
            var server = new DevServer();

            Assert.That(server.Capabilities.AuthPolicy, Is.EqualTo(ServerAuthPolicy.None));
            Assert.That(server.Capabilities.RequiresOfficialAuth, Is.False);
            Assert.That(server.Capabilities.RequiresIntegrityMode, Is.False);
        }

        [Test]
        public void TestG0v0DoesNotRequireOfficialAuth()
        {
            var server = new G0v0Server();

            Assert.That(server.Capabilities.AuthPolicy, Is.EqualTo(ServerAuthPolicy.None));
            Assert.That(server.Capabilities.RequiresOfficialAuth, Is.False);
            Assert.That(server.Capabilities.RequiresIntegrityMode, Is.True);
            Assert.That(server.Capabilities.SupportsPrivateAPI, Is.True);
            Assert.That(server.Capabilities.SupportsCustomRulesetMetadata, Is.True);
            Assert.That(server.RulesetProvider, Is.Not.Null);
            Assert.That(server.Endpoints.TrustedAssetHosts, Does.Contain("g0v0.top"));
            Assert.That(server.Endpoints.ClientVersionHash, Is.EqualTo(G0v0Server.OFFICIAL_CLIENT_VERSION_HASH));
        }
    }
}
