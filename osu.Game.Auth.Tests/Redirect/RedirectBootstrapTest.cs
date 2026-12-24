// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Auth.Redirect;

namespace osu.Game.Auth.Tests.Redirect
{
    [TestFixture]
    public class RedirectBootstrapTest
    {
        private FakeRedirectPlatform platform = null!;
        private List<string> logs = null!;
        private string shimPath = null!;

        [SetUp]
        public void SetUp()
        {
            platform = new FakeRedirectPlatform { IsLinux = true };
            logs = new List<string>();
            shimPath = "/opt/osu/authredirect.so";
            platform.Environment["OSU_AUTHREDIRECT"] = shimPath;
            platform.Files.Add(shimPath);
        }

        private void run() => RedirectBootstrap.EnsurePreloaded(platform, logs.Add);

        [Test]
        public void TestUnsupportedPlatformReturnsWithoutAction()
        {
            platform.IsLinux = false;
            platform.IsMacOS = false;

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Is.Empty);
        }

        [Test]
        public void TestAlreadyActiveReturnsWithoutAction()
        {
            platform.Environment[RedirectShim.ACTIVE_ENV] = "1";

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Is.Empty);
        }

        [Test]
        public void TestMissingShimLogsWithoutPathDisclosure()
        {
            platform.Files.Clear();

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("not found"));
            Assert.That(string.Join("\n", logs), Does.Not.Contain("/opt/osu"));
        }

        [Test]
        public void TestOptOutSkipsReexec()
        {
            platform.Environment["OSU_AUTH_NO_REEXEC"] = "1";

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("OSU_AUTH_NO_REEXEC"));
        }

        [Test]
        public void TestExistingLoaderContainingShimSkipsReexec()
        {
            platform.Environment["LD_PRELOAD"] = "/opt/other/libauthredirect-helper.so";

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Is.Empty);
        }

        [Test]
        public void TestReexecPreservesEnvironmentAndArgsOnLinux()
        {
            platform.Environment["FOO"] = "bar";
            platform.Environment["LD_PRELOAD"] = "/opt/other/preload.so";
            platform.CommandLineArgs = new[] { "osu", "--debug" };
            platform.ExecResult = 13;

            run();

            Assert.That(platform.ExecCalls, Is.EqualTo(1));
            Assert.That(platform.LastExecPath, Is.EqualTo("/app/osu"));
            Assert.That(platform.LastExecArgv, Is.EqualTo(new[] { "osu", "--debug" }));
            Assert.That(platform.LastExecEnvp, Does.Contain("FOO=bar"));
            Assert.That(platform.LastExecEnvp, Does.Contain($"{RedirectShim.ACTIVE_ENV}=1"));
            Assert.That(platform.LastExecEnvp, Does.Contain($"LD_PRELOAD={shimPath} /opt/other/preload.so"));
            Assert.That(logs, Has.Some.Contains("Re-executing"));
            Assert.That(logs, Has.Some.Contains("errno 13"));
        }

        [Test]
        public void TestReexecUsesMacLoaderAndSeparator()
        {
            platform.IsLinux = false;
            platform.IsMacOS = true;
            platform.Environment["LD_PRELOAD"] = "/should/not/be/used";
            platform.Environment["DYLD_INSERT_LIBRARIES"] = "/opt/other/dyld.dylib";

            run();

            Assert.That(platform.ExecCalls, Is.EqualTo(1));
            Assert.That(platform.LastExecEnvp, Does.Contain($"DYLD_INSERT_LIBRARIES={shimPath}:/opt/other/dyld.dylib"));
            Assert.That(platform.LastExecEnvp, Does.Contain("LD_PRELOAD=/should/not/be/used"));
        }

        [Test]
        public void TestMissingProcessPathSkipsReexec()
        {
            platform.ProcessPath = null;

            run();

            Assert.That(platform.ExecCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("process path"));
        }
    }
}
