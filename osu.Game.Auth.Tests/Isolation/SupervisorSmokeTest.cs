// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class SupervisorSmokeTest
    {
        [Test]
        public void TestSupervisorRejectsMissingArguments()
        {
            if (!OperatingSystem.IsLinux())
                Assert.Ignore("The supervisor smoke test requires Linux.");

            ProcessStartInfo? startInfo = createSupervisorStartInfo();

            if (startInfo == null)
                Assert.Ignore("The supervisor binary is not present in the test output.");

            using Process process = Process.Start(startInfo)!;
            process.StandardInput.Close();

            string stderr = process.StandardError.ReadToEnd();
            string stdout = process.StandardOutput.ReadToEnd();

            Assert.That(process.WaitForExit(5000), Is.True, "supervisor did not exit promptly");

            // Running with no arguments must fail before any native setup.
            Assert.That(process.ExitCode, Is.EqualTo(2));
            Assert.That(stdout + stderr, Does.Contain("usage:"));
        }

        [Test]
        public void TestSupervisorExitsWithoutListener()
        {
            if (!OperatingSystem.IsLinux())
                Assert.Ignore("The supervisor smoke test requires Linux.");

            if (!NativeLibrary.TryLoad("libseccomp.so.2", out IntPtr handle))
                Assert.Ignore("libseccomp is not available on this machine.");

            NativeLibrary.Free(handle);

            ProcessStartInfo? startInfo = createSupervisorStartInfo();

            if (startInfo == null)
                Assert.Ignore("The supervisor binary is not present in the test output.");

            // An obviously invalid descriptor; the child must exit after failing to receive the
            // listener fd rather than touching the test host.
            startInfo.ArgumentList.Add("999999");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString());

            using Process process = Process.Start(startInfo)!;
            process.StandardInput.Close();

            string stderr = process.StandardError.ReadToEnd();
            string stdout = process.StandardOutput.ReadToEnd();

            Assert.That(process.WaitForExit(5000), Is.True, "supervisor did not exit promptly");
            Assert.That(process.ExitCode, Is.EqualTo(1));
            Assert.That(stdout + stderr, Does.Contain("did not receive listener fd"));
        }

        private static ProcessStartInfo? createSupervisorStartInfo()
        {
            string baseDir = AppContext.BaseDirectory;
            string apphost = Path.Combine(baseDir, OperatingSystem.IsWindows() ? "osu-auth-supervisor.exe" : "osu-auth-supervisor");

            if (File.Exists(apphost))
            {
                return new ProcessStartInfo(apphost)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
            }

            string dll = Path.Combine(baseDir, "osu-auth-supervisor.dll");

            if (!File.Exists(dll))
                return null;

            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
            var psi = new ProcessStartInfo(dotnet)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            psi.ArgumentList.Add(dll);
            return psi;
        }
    }
}
