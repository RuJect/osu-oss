// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Connections.Client;
using NUnit.Framework;
using osu.Framework.IO.Network;
using osu.Game.Auth.Android;
using osu.Game.Online;
using osu.Game.Online.API;

namespace osu.Game.Auth.Tests.Android
{
    [TestFixture]
    public class AndroidSignerTest
    {
        private const string game_version = "2026.1203.0";

        private static readonly byte[] canonical_key =
        {
            94, 167, 131, 195, 214, 103, 169, 218,
            195, 153, 172, 53, 222, 45, 0, 254
        };

        private Action<WebRequest> previousApiSign = null!;
        private Action<HttpConnectionOptions> previousHubSign = null!;
        private string? previousVersionHash;

        [SetUp]
        public void SetUp()
        {
            previousApiSign = APIRequest.Sign;
            previousHubSign = HubClientConnector.Sign;
            previousVersionHash = Environment.GetEnvironmentVariable("OSU_AUTH_VERSION_HASH");
        }

        [TearDown]
        public void TearDown()
        {
            APIRequest.Sign = previousApiSign;
            HubClientConnector.Sign = previousHubSign;
            Environment.SetEnvironmentVariable("OSU_AUTH_VERSION_HASH", previousVersionHash);
        }

        [Test]
        public void TestSigningDelegatesInstalled()
        {
            Action<WebRequest> api = APIRequest.Sign;
            Action<HttpConnectionOptions> hub = HubClientConnector.Sign;

            using var signer = new AndroidSigner(game_version);

            Assert.That(APIRequest.Sign, Is.Not.SameAs(api));
            Assert.That(HubClientConnector.Sign, Is.Not.SameAs(hub));
        }

        [Test]
        public void TestDisposeRestoresNoOpDelegates()
        {
            var signer = new AndroidSigner(game_version);

            Action<WebRequest> installedApi = APIRequest.Sign;
            Action<HttpConnectionOptions> installedHub = HubClientConnector.Sign;

            signer.Dispose();

            Assert.That(APIRequest.Sign, Is.Not.SameAs(installedApi));
            Assert.That(HubClientConnector.Sign, Is.Not.SameAs(installedHub));

            // The stock delegates are no-ops, so released requests must not be touched.
            using var request = new WebRequest("https://example.com");
            Assert.DoesNotThrow(() => APIRequest.Sign(request));
        }

        [Test]
        public void TestBuildHashMatchesAndroidConvention()
        {
            using var signer = new AndroidSigner(game_version);

            string token = signer.CreateToken(DateTimeOffset.UnixEpoch);

            string expectedBuildHash = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{game_version}-android")));
            Assert.That(token[..32], Is.EqualTo(expectedBuildHash));
        }

        [Test]
        public void TestTokenFormat()
        {
            using var signer = new AndroidSigner(game_version);
            var time = DateTimeOffset.FromUnixTimeSeconds(0x12345678);

            string token = signer.CreateToken(time);

            Assert.That(token.Length, Is.EqualTo(82));

            string expectedBuildHash = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{game_version}-android")));
            string expectedTime = Convert.ToHexString(BitConverter.GetBytes((int)time.ToUnixTimeSeconds()));

            Assert.That(token[..32], Is.EqualTo(expectedBuildHash));
            Assert.That(token.Substring(32, 8), Is.EqualTo(expectedTime));
            Assert.That(token[^2..], Is.EqualTo("01"));
        }

        [Test]
        public void TestTokenHmacUsesCanonicalKey()
        {
            using var signer = new AndroidSigner(game_version);
            var time = DateTimeOffset.FromUnixTimeSeconds(0x0BADF00D);

            string token = signer.CreateToken(time);

            string buildHash = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{game_version}-android")));
            string timeHex = Convert.ToHexString(BitConverter.GetBytes((int)time.ToUnixTimeSeconds()));
            string expectedMac = Convert.ToHexString(HMACSHA1.HashData(canonical_key, Encoding.UTF8.GetBytes(buildHash + timeHex)));

            Assert.That(token.Substring(40, 40), Is.EqualTo(expectedMac));
        }

        [Test]
        public void TestVersionHashEmulatesAndroidClient()
        {
            using var signer = new AndroidSigner(game_version);

            string expected = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{game_version}-Android")));
            Assert.That(Environment.GetEnvironmentVariable("OSU_AUTH_VERSION_HASH"), Is.EqualTo(expected));
        }
    }
}
