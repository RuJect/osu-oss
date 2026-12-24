// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using osu.Game.Auth.Redirect;
using osu.Game.Testing;

namespace osu.Game.Auth.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class NativeEnvironmentTest
    {
        [DllImport("libc", SetLastError = true)]
        private static extern IntPtr getenv(string name);

        [DllImport("libc", SetLastError = true)]
        private static extern int unsetenv(string name);

        [Test]
        public void TestSetUpdatesNativeEnvironment()
        {
            string name = "OSU_AUTH_NATIVE_ENV_TEST_" + Guid.NewGuid().ToString("N");

            if (OperatingSystem.IsWindows())
            {
                using var scope = new EnvironmentScope().Track(name);

                NativeEnvironment.Set(name, "value-1");
                Assert.That(Environment.GetEnvironmentVariable(name), Is.EqualTo("value-1"));

                NativeEnvironment.Set(name, "value-2");
                Assert.That(Environment.GetEnvironmentVariable(name), Is.EqualTo("value-2"));
                return;
            }

            try
            {
                NativeEnvironment.Set(name, "value-1");
                Assert.That(readNative(name), Is.EqualTo("value-1"));

                NativeEnvironment.Set(name, "value-2");
                Assert.That(readNative(name), Is.EqualTo("value-2"));
            }
            finally
            {
                unsetenv(name);
            }
        }

        [Test]
        public void TestDefaultWriterMatchesPlatform()
        {
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                Assert.That(NativeEnvironment.Default, Is.InstanceOf<UnixNativeEnvironmentWriter>());
            else
                Assert.That(NativeEnvironment.Default, Is.InstanceOf<ManagedNativeEnvironmentWriter>());
        }

        [Test]
        public void TestManagedWriterSetsEnvironmentVariable()
        {
            string name = "OSU_AUTH_MANAGED_ENV_TEST_" + Guid.NewGuid().ToString("N");

            using var scope = new EnvironmentScope().Track(name);

            new ManagedNativeEnvironmentWriter().Set(name, "managed-value");
            Assert.That(Environment.GetEnvironmentVariable(name), Is.EqualTo("managed-value"));
        }

        private static string? readNative(string name)
        {
            IntPtr value = getenv(name);
            return value == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(value);
        }
    }
}
