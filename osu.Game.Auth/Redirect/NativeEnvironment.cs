// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;

namespace osu.Game.Auth.Redirect
{
    internal interface INativeEnvironmentWriter
    {
        void Set(string name, string value);
    }

    /// <summary>Writes process environment variables through libc so native code can read them.</summary>
    internal sealed class UnixNativeEnvironmentWriter : INativeEnvironmentWriter
    {
        [DllImport("libc", SetLastError = true)]
        private static extern int setenv(string name, string value, int overwrite);

        public void Set(string name, string value)
        {
            if (setenv(name, value, 1) != 0)
                throw new InvalidOperationException($"Failed to set native environment variable '{name}' (errno {Marshal.GetLastPInvokeError()}).");
        }
    }

    /// <summary>Writes process environment variables through the managed runtime on platforms without libc.</summary>
    internal sealed class ManagedNativeEnvironmentWriter : INativeEnvironmentWriter
    {
        public void Set(string name, string value) => Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>
    /// Sets environment variables in the process' native environment.
    /// </summary>
    /// <remarks>
    /// On Unix, <see cref="Environment.SetEnvironmentVariable(string,string)"/> does not
    /// update the native <c>environ</c> block, so it is not visible to native code via
    /// <c>getenv</c> (e.g. the LD_PRELOAD measurement redirect shim). This helper calls
    /// libc directly so native code observes the value.
    /// </remarks>
    internal static class NativeEnvironment
    {
        internal static INativeEnvironmentWriter Default { get; } = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
            ? new UnixNativeEnvironmentWriter()
            : new ManagedNativeEnvironmentWriter();

        public static void Set(string name, string value) => Default.Set(name, value);
    }
}
