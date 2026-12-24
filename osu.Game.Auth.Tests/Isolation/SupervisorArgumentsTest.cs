// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

extern alias supervisor;

using NUnit.Framework;
using SupervisorArguments = supervisor::osu.Game.Auth.Supervisor.SupervisorArguments;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class SupervisorArgumentsTest
    {
        [Test]
        public void TestMinimalArgumentsUseFailClosedDefaults()
        {
            Assert.That(SupervisorArguments.TryParse(new[] { "3", "1234" }, out SupervisorArguments? args, out string? error), Is.True);

            Assert.That(error, Is.Null);
            Assert.That(args!.ControlFd, Is.EqualTo(3));
            Assert.That(args.TargetPid, Is.EqualTo(1234));
            Assert.That(args.NetworkDenied, Is.True);
            Assert.That(args.Audit, Is.False);
            Assert.That(args.LogPath, Is.Null);
        }

        [Test]
        public void TestOptionsAreParsed()
        {
            Assert.That(SupervisorArguments.TryParse(new[] { "3", "1234", "net=allow", "audit=1", "log=/tmp/supervisor.log" }, out SupervisorArguments? args, out _), Is.True);

            Assert.That(args!.NetworkDenied, Is.False);
            Assert.That(args.Audit, Is.True);
            Assert.That(args.LogPath, Is.EqualTo("/tmp/supervisor.log"));
        }

        [TestCase("deny", true)]
        [TestCase("DENY", true)]
        [TestCase("allow", false)]
        [TestCase("ALLOW", false)]
        public void TestNetworkMode(string value, bool denied)
        {
            Assert.That(SupervisorArguments.TryParse(new[] { "3", "1234", "net=" + value }, out SupervisorArguments? args, out _), Is.True);
            Assert.That(args!.NetworkDenied, Is.EqualTo(denied));
        }

        [Test]
        public void TestEmptyLogPathIsIgnored()
        {
            Assert.That(SupervisorArguments.TryParse(new[] { "3", "1234", "log=" }, out SupervisorArguments? args, out _), Is.True);
            Assert.That(args!.LogPath, Is.Null);
        }

        [Test]
        public void TestInvalidArgumentsAreRejected()
        {
            string[][] cases =
            {
                System.Array.Empty<string>(),
                new[] { "3" },
                new[] { "not-a-fd", "1234" },
                new[] { "-1", "1234" },
                new[] { "3", "0" },
                new[] { "3", "not-a-pid" },
                new[] { "3", "1234", "unknown" },
                new[] { "3", "1234", "net=maybe" },
                new[] { "3", "1234", "audit=maybe" },
            };

            foreach (string[] args in cases)
            {
                Assert.That(SupervisorArguments.TryParse(args, out SupervisorArguments? parsed, out string? error), Is.False, string.Join(' ', args));
                Assert.That(parsed, Is.Null);
                Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
        }
    }
}
