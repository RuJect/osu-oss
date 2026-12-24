// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.Auth.Redirect;

namespace osu.Game.Auth.Tests.Redirect
{
    internal sealed class FakeRedirectPlatform : IRedirectPlatform
    {
        public bool IsLinux { get; set; }

        public bool IsMacOS { get; set; }

        public bool IsWindows { get; set; }

        public Dictionary<string, string> Environment { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public string? ProcessPath { get; set; } = "/app/osu";

        public string[] CommandLineArgs { get; set; } = { "osu", "--flag" };

        public HashSet<string> Files { get; } = new HashSet<string>(StringComparer.Ordinal);

        public Exception? NativeLibraryError;

        public int NativeLoadCalls;

        public int ExecResult;

        public int ExecCalls;

        public string? LastExecPath;

        public string[]? LastExecArgv;

        public string[]? LastExecEnvp;

        public string? GetEnvironmentVariable(string name)
            => Environment.TryGetValue(name, out string? value) ? value : null;

        public IReadOnlyDictionary<string, string> GetEnvironmentVariables()
            => new Dictionary<string, string>(Environment, StringComparer.Ordinal);

        public string[] GetCommandLineArgs() => CommandLineArgs;

        public bool FileExists(string path) => Files.Contains(path);

        public bool TryLoadNativeLibrary(string path, out Exception? error)
        {
            NativeLoadCalls++;

            if (NativeLibraryError != null)
            {
                error = NativeLibraryError;
                return false;
            }

            error = null;
            return true;
        }

        public int Exec(string path, string[] argv, string[] envp)
        {
            ExecCalls++;
            LastExecPath = path;
            LastExecArgv = argv;
            LastExecEnvp = envp;
            return ExecResult;
        }
    }
}
