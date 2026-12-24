// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using osu.Game.Auth.Redirect;

namespace osu.Game.Auth.Tests.Redirect
{
    [TestFixture]
    public class RedirectShimTest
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

        private RedirectShim createShim() => new RedirectShim(platform, logs.Add);

        [TestCase(false, false, "authredirect.so")]
        [TestCase(true, false, "authredirect.dll")]
        [TestCase(false, true, "authredirect.dylib")]
        public void TestDefaultPathFollowsPlatform(bool windows, bool macos, string expectedFileName)
        {
            platform.IsWindows = windows;
            platform.IsMacOS = macos;
            platform.Environment.Clear();

            Assert.That(RedirectShim.ResolvePath(platform), Is.EqualTo(Path.Combine(AppContext.BaseDirectory, expectedFileName)));
        }

        [Test]
        public void TestOverridePathIsResolved()
        {
            platform.Environment["OSU_AUTHREDIRECT"] = "authredirect.so";

            Assert.That(RedirectShim.ResolvePath(platform), Is.EqualTo(Path.GetFullPath("authredirect.so")));
        }

        [Test]
        public void TestPosixActiveMarker()
        {
            platform.Environment[RedirectShim.ACTIVE_ENV] = "1";

            Assert.That(createShim().EnsureActive(), Is.True);
            Assert.That(platform.NativeLoadCalls, Is.Zero);
        }

        [Test]
        public void TestPosixPreloadWithShimIsActive()
        {
            platform.Environment["LD_PRELOAD"] = "/opt/libauthredirect.so";

            Assert.That(createShim().EnsureActive(), Is.True);
        }

        [Test]
        public void TestMacPreloadUsesDyldVariable()
        {
            platform.IsLinux = false;
            platform.IsMacOS = true;
            platform.Environment["LD_PRELOAD"] = "/opt/libauthredirect.so";

            Assert.That(createShim().EnsureActive(), Is.False);

            platform.Environment["DYLD_INSERT_LIBRARIES"] = "/opt/libauthredirect.dylib";
            Assert.That(createShim().EnsureActive(), Is.True);
        }

        [Test]
        public void TestWindowsMissingShimLogs()
        {
            platform.IsWindows = true;
            platform.Files.Clear();

            Assert.That(createShim().EnsureActive(), Is.False);
            Assert.That(logs, Has.Some.Contains("not found"));
        }

        [Test]
        public void TestWindowsLoadFailureLogsSanitisedError()
        {
            platform.IsWindows = true;
            platform.NativeLibraryError = new InvalidOperationException("load failed for /home/alice/private/authredirect.dll");

            Assert.That(createShim().EnsureActive(), Is.False);
            Assert.That(platform.NativeLoadCalls, Is.EqualTo(1));
            Assert.That(logs, Has.Some.Contains("Failed to load"));
            Assert.That(string.Join("\n", logs), Does.Not.Contain("alice"));
        }

        [Test]
        public void TestWindowsLoadSuccessIsCached()
        {
            platform.IsWindows = true;
            var shim = createShim();

            Assert.That(shim.EnsureActive(), Is.True);
            Assert.That(shim.EnsureActive(), Is.True);
            Assert.That(platform.NativeLoadCalls, Is.EqualTo(1));
            Assert.That(logs, Has.Some.Contains("Loaded auth redirect shim"));
        }
    }
}
