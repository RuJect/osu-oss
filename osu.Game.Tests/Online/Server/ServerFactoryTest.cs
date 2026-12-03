// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Online;
using osu.Game.Online.Server;

namespace osu.Game.Tests.Online.Server
{
    [TestFixture]
    public class ServerFactoryTest
    {
        [Test]
        public void TestDerivesEndpointsFromApiUrl()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "custom",
                Name = "Custom",
                APIUrl = "https://example.com/",
            });

            Assert.That(server.Id, Is.EqualTo("custom"));
            Assert.That(server.Name, Is.EqualTo("Custom"));
            Assert.That(server.Endpoints.APIUrl, Is.EqualTo("https://example.com"));
            Assert.That(server.Endpoints.WebsiteUrl, Is.EqualTo("https://example.com"));
            Assert.That(server.Endpoints.SpectatorUrl, Is.EqualTo("https://example.com/signalr/spectator"));
            Assert.That(server.Endpoints.MultiplayerUrl, Is.EqualTo("https://example.com/signalr/multiplayer"));
            Assert.That(server.Endpoints.MetadataUrl, Is.EqualTo("https://example.com/signalr/metadata"));
            Assert.That(server.Endpoints.BeatmapSubmissionServiceUrl, Is.EqualTo("https://example.com/beatmap-submission"));
            Assert.That(server.Endpoints.APIClientID, Is.EqualTo(G0v0EndpointConfiguration.DEFAULT_CLIENT_ID));
            Assert.That(server.Endpoints.APIClientSecret, Is.EqualTo(G0v0EndpointConfiguration.DEFAULT_CLIENT_SECRET));
            Assert.That(server.Endpoints.APIRequestRoute, Is.EqualTo("v2"));
        }

        [Test]
        public void TestWebsiteUrlUsedWhenApiUrlMissing()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "website-only",
                WebsiteUrl = "https://example.com/",
            });

            Assert.That(server.Endpoints.APIUrl, Is.EqualTo("https://example.com"));
            Assert.That(server.Endpoints.WebsiteUrl, Is.EqualTo("https://example.com"));
            Assert.That(server.Name, Is.EqualTo("website-only"));
        }

        [Test]
        public void TestExplicitEndpointsOverrideDerivedValues()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "override",
                APIUrl = "https://example.com",
                WebsiteUrl = "https://website.example.com",
                APIRequestRoute = "private",
                ClientId = "custom-id",
                ClientSecret = "custom-secret",
                SpectatorUrl = "https://spectator.example.com",
                MultiplayerUrl = "https://multiplayer.example.com",
                MetadataUrl = "https://metadata.example.com",
                BeatmapSubmissionServiceUrl = "https://bss.example.com",
                LivenessProbeUrl = "https://example.com/probe",
            });

            Assert.That(server.Endpoints.WebsiteUrl, Is.EqualTo("https://website.example.com"));
            Assert.That(server.Endpoints.APIRequestRoute, Is.EqualTo("private"));
            Assert.That(server.Endpoints.APIClientID, Is.EqualTo("custom-id"));
            Assert.That(server.Endpoints.APIClientSecret, Is.EqualTo("custom-secret"));
            Assert.That(server.Endpoints.SpectatorUrl, Is.EqualTo("https://spectator.example.com"));
            Assert.That(server.Endpoints.MultiplayerUrl, Is.EqualTo("https://multiplayer.example.com"));
            Assert.That(server.Endpoints.MetadataUrl, Is.EqualTo("https://metadata.example.com"));
            Assert.That(server.Endpoints.BeatmapSubmissionServiceUrl, Is.EqualTo("https://bss.example.com"));
            Assert.That(server.Endpoints.LivenessProbeUrl, Is.EqualTo("https://example.com/probe"));
        }

        [Test]
        public void TestCapabilitiesComeFromProfile()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "official-auth",
                APIUrl = "https://example.com",
                RequiresOfficialAuth = true,
                SupportsPrivateApi = true,
                SupportsCustomRulesetMetadata = true,
                RequiresIntegrityMode = true,
            });

            Assert.That(server.Capabilities.AuthPolicy, Is.EqualTo(ServerAuthPolicy.Official));
            Assert.That(server.Capabilities.RequiresOfficialAuth, Is.True);
            Assert.That(server.Capabilities.SupportsPrivateAPI, Is.True);
            Assert.That(server.Capabilities.SupportsCustomRulesetMetadata, Is.True);
            Assert.That(server.Capabilities.RequiresIntegrityMode, Is.True);
            Assert.That(server.RulesetProvider, Is.Not.Null);
        }

        [Test]
        public void TestIntegrityModeDefaultsOff()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "normal",
                APIUrl = "https://example.com",
            });

            Assert.That(server.Capabilities.RequiresIntegrityMode, Is.False);
        }

        [Test]
        public void TestRulesetProviderOnlyCreatedWhenMetadataSupported()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "no-metadata",
                APIUrl = "https://example.com",
                SupportsPrivateApi = true,
            });

            Assert.That(server.RulesetProvider, Is.Null);
        }

        [Test]
        public void TestTrustedHostsComeFromProfile()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "trusted",
                APIUrl = "https://example.com",
                TrustedHosts = new[] { "cdn.example.com", "assets.example.net" },
            });

            Assert.That(server.Endpoints.TrustedAssetHosts, Is.EqualTo(new[] { "cdn.example.com", "assets.example.net" }));
        }

        [Test]
        public void TestClientVersionHashComesFromProfile()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "hashed",
                APIUrl = "https://example.com",
                ClientVersionHash = "0123456789abcdef0123456789abcdef",
            });

            Assert.That(server.Endpoints.ClientVersionHash, Is.EqualTo("0123456789abcdef0123456789abcdef"));
        }

        [Test]
        public void TestClientVersionHashDefaultsToEmpty()
        {
            IServer server = ServerFactory.Create(new ServerProfile
            {
                Id = "local-hash",
                APIUrl = "https://example.com",
            });

            Assert.That(server.Endpoints.ClientVersionHash, Is.Empty);
        }

        [Test]
        public void TestMissingIdThrows()
        {
            Assert.Throws<ArgumentException>(() => ServerFactory.Create(new ServerProfile { APIUrl = "https://example.com" }));
        }

        [Test]
        public void TestInvalidBaseUrlThrows()
        {
            Assert.Throws<ArgumentException>(() => ServerFactory.Create(new ServerProfile { Id = "broken", APIUrl = "not-a-url" }));
            Assert.Throws<ArgumentException>(() => ServerFactory.Create(new ServerProfile { Id = "broken", APIUrl = "ftp://example.com" }));
        }
    }
}
