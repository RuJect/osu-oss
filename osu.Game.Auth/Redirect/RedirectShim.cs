// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using osu.Framework.Logging;

namespace osu.Game.Auth.Redirect
{
    internal interface IRedirectShim
    {
        bool EnsureActive();
    }

    /// <summary>
    /// Locates and (on Windows) loads the measurement redirect shim (<c>authredirect</c>)
    /// for the current platform.
    /// </summary>
    /// <remarks>
    /// On Linux/macOS the shim must be injected by the dynamic loader at process start
    /// (<c>LD_PRELOAD</c> / <c>DYLD_INSERT_LIBRARIES</c>), because a runtime <c>dlopen</c>
    /// cannot replace already-bound libc symbols. <see cref="RedirectBootstrap"/> arranges
    /// this transparently by re-executing the process. On Windows there is no such
    /// mechanism, so the shim is loaded here; its <c>DllMain</c> registers a DLL-load
    /// notification that redirects the native module's own imports when it is loaded later.
    /// </remarks>
    internal sealed class RedirectShim : IRedirectShim
    {
        /// <summary>Environment variable overriding the shim path.</summary>
        private const string path_env = "OSU_AUTHREDIRECT";

        /// <summary>
        /// Marker set in the environment of a process that was bootstrapped with the shim
        /// preloaded (see <see cref="RedirectBootstrap"/>).
        /// </summary>
        internal const string ACTIVE_ENV = "OSU_AUTHREDIRECT_ACTIVE";

        /// <summary>Common file name stem of the shim on every platform.</summary>
        internal const string SHIM_NAME = "authredirect";

        private readonly IRedirectPlatform platform;
        private readonly Action<string> log;

        private bool? active;

        public RedirectShim()
            : this(new DefaultRedirectPlatform())
        {
        }

        internal RedirectShim(IRedirectPlatform platform, Action<string>? log = null)
        {
            this.platform = platform;
            this.log = log ?? (message => Logger.GetLogger("auth").Add(message));
        }

        /// <summary>
        /// Resolves the shim path for the current platform, honouring <c>OSU_AUTHREDIRECT</c>.
        /// </summary>
        public static string ResolvePath() => ResolvePath(new DefaultRedirectPlatform());

        internal static string ResolvePath(IRedirectPlatform platform)
        {
            string fileName = platform.IsWindows ? "authredirect.dll"
                : platform.IsMacOS ? "authredirect.dylib"
                : "authredirect.so";

            string? overridePath = platform.GetEnvironmentVariable(path_env);

            return !string.IsNullOrEmpty(overridePath)
                ? Path.GetFullPath(overridePath)
                : Path.Combine(AppContext.BaseDirectory, fileName);
        }

        /// <summary>
        /// Ensures the shim is active for this process and reports whether it is.
        /// On Windows this attempts to load the DLL; on Linux/macOS it only verifies that
        /// the process was started with the shim preloaded.
        /// </summary>
        public bool EnsureActive()
        {
            if (active.HasValue)
                return active.Value;

            active = platform.IsWindows ? loadWindowsShim() : isPosixActive();

            return active.Value;
        }

        private bool isPosixActive()
        {
            if (platform.GetEnvironmentVariable(ACTIVE_ENV) == "1")
                return true;

            // The shim may also have been preloaded by hand (documented escape hatch).
            string loaderVar = platform.IsMacOS ? "DYLD_INSERT_LIBRARIES" : "LD_PRELOAD";
            string? loader = platform.GetEnvironmentVariable(loaderVar);

            return loader != null && loader.Contains(SHIM_NAME, StringComparison.Ordinal);
        }

        private bool loadWindowsShim()
        {
            string path = ResolvePath(platform);

            if (!platform.FileExists(path))
            {
                log($"Auth redirect shim not found at {AuthLog.DescribePath(path)}; signing will not be redirected.");
                return false;
            }

            if (platform.TryLoadNativeLibrary(path, out Exception? error))
            {
                log($"Loaded auth redirect shim from {AuthLog.DescribePath(path)}.");
                return true;
            }

            log($"Failed to load auth redirect shim ({AuthLog.FormatException(error!)}).");
            return false;
        }
    }
}
