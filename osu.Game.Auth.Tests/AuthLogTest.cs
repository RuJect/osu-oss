// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Auth;

namespace osu.Game.Auth.Tests
{
    [TestFixture]
    public class AuthLogTest
    {
        private const string token_canary = "token-canary-3f5c7d";

        [TestCase("Authorization: Bearer " + token_canary)]
        [TestCase("authorization: basic dXNlcjpwYXNz")]
        [TestCase("Cookie: session=" + token_canary + "; theme=dark")]
        [TestCase("https://example.test/callback?access_token=" + token_canary + "&state=ok")]
        [TestCase("refresh_token=" + token_canary + " next")]
        [TestCase("token: " + token_canary)]
        [TestCase("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJ1c2VyIn0." + token_canary)]
        public void TestSecretsAreRedacted(string input)
        {
            string sanitized = AuthLog.Sanitize(input);

            Assert.That(sanitized, Does.Not.Contain(token_canary));
            Assert.That(sanitized, Does.Not.Contain("dXNlcjpwYXNz"));
            Assert.That(sanitized, Does.Contain("<redacted>"));
        }

        [Test]
        public void TestNonSecretQueryParametersRemainReadable()
        {
            string sanitized = AuthLog.Sanitize("https://example.test/release?tag=2026.1203.0-lazer&page=1");

            Assert.That(sanitized, Does.Contain("tag=2026.1203.0-lazer"));
            Assert.That(sanitized, Does.Contain("page=1"));
        }

        [Test]
        public void TestPathsAreReplaced()
        {
            string unix = AuthLog.Sanitize("failed to read /home/alice/.local/share/osu/auth-blobs/file.dll");
            string windows = AuthLog.Sanitize(@"failed to read C:\Users\alice\AppData\osu\auth-blobs\file.dll");

            Assert.That(unix, Does.Not.Contain("alice"));
            Assert.That(unix, Does.Not.Contain(".local"));
            Assert.That(windows, Does.Not.Contain("alice"));
            Assert.That(windows, Does.Not.Contain("AppData"));
        }

        [Test]
        public void TestExceptionFormattingOmitsStackAndSecrets()
        {
            Exception exception = new InvalidOperationException($"request failed: bearer {token_canary} at /home/alice/private/file", new Exception("inner " + token_canary));

            string formatted = AuthLog.FormatException(exception);

            Assert.That(formatted, Does.StartWith("InvalidOperationException:"));
            Assert.That(formatted, Does.Not.Contain(token_canary));
            Assert.That(formatted, Does.Not.Contain("alice"));
            Assert.That(formatted, Does.Not.Contain("inner"));
            Assert.That(formatted, Does.Not.Contain(Environment.NewLine));
        }

        [Test]
        public void TestDescribePathOnlyReturnsFileName()
        {
            Assert.That(AuthLog.DescribePath("/home/alice/osu/osu-auth-supervisor"), Is.EqualTo("osu-auth-supervisor"));
            Assert.That(AuthLog.DescribePath(@"C:\Users\alice\osu\authredirect.dll"), Is.EqualTo("authredirect.dll"));
            Assert.That(AuthLog.DescribePath(null), Is.Empty);
        }
    }
}
