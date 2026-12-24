// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Logging;

namespace osu.Game.Auth.Redirect
{
    /// <summary>
    /// Makes the measurement redirect shim transparent on Linux/macOS.
    /// </summary>
    /// <remarks>
    /// The shim (<c>authredirect</c>) must be present when the process starts, because it
    /// interposes libc file APIs that are already bound by the time managed code runs. To
    /// avoid requiring a manual prelude, this re-executes the current process with
    /// <c>LD_PRELOAD</c> / <c>DYLD_INSERT_LIBRARIES</c> pointing at the shim. A marker is set
    /// in the child environment so the re-exec happens at most once.
    /// <para>
    /// Set <c>OSU_AUTH_NO_REEXEC=1</c> to opt out (e.g. when attaching a debugger); the
    /// shim may then be preloaded by hand. If the shim is unavailable, signing is disabled.
    /// </para>
    /// </remarks>
    public static class RedirectBootstrap
    {
        private const string disable_env = "OSU_AUTH_NO_REEXEC";

        /// <summary>
        /// Re-executes the process with the redirect shim preloaded when required,
        /// returning only if no re-exec is necessary (or if it failed).
        /// </summary>
        public static void EnsurePreloaded()
            => EnsurePreloaded(new DefaultRedirectPlatform(), message => Logger.Log(message, LoggingTarget.Runtime, LogLevel.Verbose));

        internal static void EnsurePreloaded(IRedirectPlatform platform, Action<string> log)
        {
            if (!platform.IsLinux && !platform.IsMacOS)
                return;

            if (platform.GetEnvironmentVariable(RedirectShim.ACTIVE_ENV) == "1")
                return;

            string shim = RedirectShim.ResolvePath(platform);

            if (!platform.FileExists(shim))
            {
                log($"Auth redirect shim not found at {AuthLog.DescribePath(shim)}; signing disabled.");
                return;
            }

            if (platform.GetEnvironmentVariable(disable_env) == "1")
            {
                log($"{disable_env} is set; not re-executing with the auth redirect shim.");
                return;
            }

            reexec(platform, shim, log);
        }

        private static void reexec(IRedirectPlatform platform, string shim, Action<string> log)
        {
            bool macos = platform.IsMacOS;
            string loaderVar = macos ? "DYLD_INSERT_LIBRARIES" : "LD_PRELOAD";
            string separator = macos ? ":" : " ";

            var env = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> entry in platform.GetEnvironmentVariables())
                env[entry.Key] = entry.Value;

            env.TryGetValue(loaderVar, out string? existing);

            if (existing != null && existing.Contains(RedirectShim.SHIM_NAME, StringComparison.Ordinal))
                return;

            env[loaderVar] = string.IsNullOrEmpty(existing) ? shim : shim + separator + existing;
            env[RedirectShim.ACTIVE_ENV] = "1";

            string? processPath = platform.ProcessPath;

            if (string.IsNullOrEmpty(processPath))
            {
                log("Could not resolve the process path; not re-executing with the auth redirect shim.");
                return;
            }

            log($"Re-executing with auth redirect shim {AuthLog.DescribePath(shim)} preloaded.");

            int error = platform.Exec(processPath, platform.GetCommandLineArgs(), env.Select(kv => $"{kv.Key}={kv.Value}").ToArray());

            // execve only returns on failure.
            log($"Failed to re-execute with the auth redirect shim (errno {error}); continuing without it.");
        }
    }
}
