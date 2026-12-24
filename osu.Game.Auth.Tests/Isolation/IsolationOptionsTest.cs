// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class IsolationOptionsTest
    {
        private static IsolationOptions parse(params (string Name, string Value)[] values)
        {
            var environment = new Dictionary<string, string>();

            foreach ((string name, string value) in values)
                environment[name] = value;

            return IsolationOptions.FromEnvironment(name => environment.TryGetValue(name, out string? value) ? value : null);
        }

        [Test]
        public void TestDefaultsAreFailClosed()
        {
            IsolationOptions options = parse();

            Assert.That(options.Enabled, Is.True);
            Assert.That(options.Audit, Is.False);
            Assert.That(options.AllowNetwork, Is.False);
            Assert.That(options.LogPath, Is.Null);
        }

        [Test]
        public void TestDisabled()
        {
            IsolationOptions options = parse(("AUTHISOLATE", "0"));

            Assert.That(options.Enabled, Is.False);
            Assert.That(options.Audit, Is.False);
        }

        [Test]
        public void TestAudit()
        {
            IsolationOptions options = parse(("AUTHISOLATE", "audit"));

            Assert.That(options.Enabled, Is.True);
            Assert.That(options.Audit, Is.True);
        }

        [Test]
        public void TestUnknownModeStaysEnforcing()
        {
            IsolationOptions options = parse(("AUTHISOLATE", "something-else"));

            Assert.That(options.Enabled, Is.True);
            Assert.That(options.Audit, Is.False);
        }

        [Test]
        public void TestNetworkAllow()
        {
            Assert.That(parse(("AUTHISOLATE_NET", "allow")).AllowNetwork, Is.True);
            Assert.That(parse(("AUTHISOLATE_NET", "ALLOW")).AllowNetwork, Is.True);
            Assert.That(parse(("AUTHISOLATE_NET", "deny")).AllowNetwork, Is.False);
            Assert.That(parse(("AUTHISOLATE_NET", "other")).AllowNetwork, Is.False);
        }

        [Test]
        public void TestLogPathPrecedence()
        {
            Assert.That(parse(("AUTHREDIRECT_LOG", "/tmp/redirect.log")).LogPath, Is.EqualTo("/tmp/redirect.log"));
            Assert.That(parse(("AUTHREDIRECT_LOG", "/tmp/redirect.log"), ("AUTHISOLATE_LOG", "/tmp/isolate.log")).LogPath, Is.EqualTo("/tmp/isolate.log"));
            Assert.That(parse(("AUTHISOLATE_LOG", ""), ("AUTHREDIRECT_LOG", "/tmp/fallback.log")).LogPath, Is.EqualTo("/tmp/fallback.log"));
            Assert.That(parse(("AUTHISOLATE_LOG", "")).LogPath, Is.Null);
        }
    }
}
