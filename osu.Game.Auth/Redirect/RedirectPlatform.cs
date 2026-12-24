// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace osu.Game.Auth.Redirect
{
    /// <summary>
    /// Platform operations used by the redirect bootstrap and shim. All static OS, environment
    /// and native calls are contained here so tests can substitute a fake platform.
    /// </summary>
    internal interface IRedirectPlatform
    {
        bool IsLinux { get; }

        bool IsMacOS { get; }

        bool IsWindows { get; }

        string? GetEnvironmentVariable(string name);

        IReadOnlyDictionary<string, string> GetEnvironmentVariables();

        string? ProcessPath { get; }

        string[] GetCommandLineArgs();

        bool FileExists(string path);

        bool TryLoadNativeLibrary(string path, out Exception? error);

        int Exec(string path, string[] argv, string[] envp);
    }

    internal sealed class DefaultRedirectPlatform : IRedirectPlatform
    {
        public bool IsLinux => OperatingSystem.IsLinux();

        public bool IsMacOS => OperatingSystem.IsMacOS();

        public bool IsWindows => OperatingSystem.IsWindows();

        public string? GetEnvironmentVariable(string name) => Environment.GetEnvironmentVariable(name);

        public IReadOnlyDictionary<string, string> GetEnvironmentVariables()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                if (entry.Key is string key && entry.Value is string value)
                    result[key] = value;
            }

            return result;
        }

        public string? ProcessPath => Environment.ProcessPath;

        public string[] GetCommandLineArgs()
        {
            if (OperatingSystem.IsLinux())
            {
                try
                {
                    string raw = Encoding.UTF8.GetString(File.ReadAllBytes("/proc/self/cmdline"));

                    if (raw.EndsWith('\0'))
                        raw = raw[..^1];

                    if (raw.Length > 0)
                        return raw.Split('\0');
                }
                catch
                {
                    // fall through to the managed command line.
                }
            }

            return Environment.GetCommandLineArgs();
        }

        public bool FileExists(string path) => File.Exists(path);

        public bool TryLoadNativeLibrary(string path, out Exception? error)
        {
            try
            {
                NativeLibrary.Load(path);
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e;
                return false;
            }
        }

        public int Exec(string path, string[] argv, string[] envp)
        {
            IntPtr[] argvPtr = toNative(argv);
            IntPtr[] envpPtr = toNative(envp);

            try
            {
                execve(path, argvPtr, envpPtr);
                return Marshal.GetLastPInvokeError();
            }
            finally
            {
                free(argvPtr);
                free(envpPtr);
            }
        }

        private static IntPtr[] toNative(string[] values)
        {
            nint[] result = new IntPtr[values.Length + 1];

            for (int i = 0; i < values.Length; i++)
                result[i] = Marshal.StringToCoTaskMemUTF8(values[i]);

            return result;
        }

        private static void free(IntPtr[] values)
        {
            foreach (IntPtr value in values)
            {
                if (value != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(value);
            }
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int execve(string path, IntPtr[] argv, IntPtr[] envp);
    }
}
