// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Auth.Redirect.Isolation;
using osu.Game.Auth.Redirect.Provisioning;

namespace osu.Game.Auth.Redirect
{
    /// <summary>
    /// Signing method which transplants the proprietary managed auth module from the
    /// provisioned official-file cache into an isolated load context and delegates to
    /// its <c>Loader</c>, which installs the real <c>APIRequest.Sign</c> /
    /// <c>HubClientConnector.Sign</c> delegates.
    /// </summary>
    /// <remarks>
    /// The proprietary native module measures the game assemblies, so the process must
    /// run with the measurement redirect active. On Linux/macOS this is arranged
    /// transparently by <see cref="RedirectBootstrap"/> (which re-executes the process
    /// with the shim preloaded); on Windows <see cref="RedirectShim"/> loads it in-process.
    /// See <c>osu.Game.Auth/Redirect/native/authredirect.c</c>.
    /// </remarks>
    internal sealed class TransplantSigner : IDisposable
    {
        /// <summary>Environment variable overriding the proprietary assembly path.</summary>
        private const string path_env = "OSU_AUTH_TRANSPLANT";

        private readonly string authFilesDirectory;
        private readonly IIsolationController isolationController;
        private readonly Func<string, string?> getEnvironmentVariable;
        private readonly Func<string, bool> fileExists;
        private readonly Action<string> log;

        private readonly AssemblyLoadContext context;
        private readonly IDisposable loader;
        private readonly IDisposable? isolation;

        public TransplantSigner(GameHost host, OsuGameBase game, string authFilesDirectory)
            : this(
                host,
                game,
                authFilesDirectory,
                new IsolationController(),
                name => Environment.GetEnvironmentVariable(name),
                File.Exists,
                message => Logger.GetLogger("auth").Add(message))
        {
        }

        internal TransplantSigner(
            GameHost host,
            OsuGameBase game,
            string authFilesDirectory,
            IIsolationController isolationController,
            Func<string, string?> getEnvironmentVariable,
            Func<string, bool> fileExists,
            Action<string>? log = null)
        {
            this.authFilesDirectory = authFilesDirectory;
            this.isolationController = isolationController;
            this.getEnvironmentVariable = getEnvironmentVariable;
            this.fileExists = fileExists;
            this.log = log ?? (message => Logger.GetLogger("auth").Add(message));

            // Establish the syscall isolation before the proprietary module can execute anything.
            IDisposable? startedIsolation = this.isolationController.Start(IsolationOptions.FromEnvironment());

            try
            {
                string path = resolvePath();

                context = new TransplantLoadContext(path);
                Assembly assembly = context.LoadFromAssemblyPath(path);

                // Resolved by name (not a compile-time reference) to avoid clashing with
                // this project's identically-named assembly.
                Type? loaderType = assembly.GetType("osu.Game.Auth.Loader", throwOnError: true);

                loader = (IDisposable)Activator.CreateInstance(loaderType!, host, game)!;
                this.log($"Transplanted managed auth module from {AuthLog.DescribePath(path)}.");
            }
            catch
            {
                startedIsolation?.Dispose();
                throw;
            }

            isolation = startedIsolation;
        }

        private string resolvePath()
        {
            string? overridePath = getEnvironmentVariable(path_env);

            if (!string.IsNullOrEmpty(overridePath))
                return Path.GetFullPath(overridePath);

            string path = Path.Combine(authFilesDirectory, OfficialFileCache.AUTH_MODULE_CACHE_NAME);

            if (!fileExists(path))
                throw new FileNotFoundException($"Transplant auth module not found at {path}.", path);

            return path;
        }

        public void Dispose()
        {
            try
            {
                loader.Dispose();
            }
            finally
            {
                isolation?.Dispose();
            }
        }

        /// <summary>
        /// Load context for the proprietary assembly. <see cref="Load"/> returns
        /// <c>null</c> so every dependency resolves against the already-loaded
        /// default context, preserving type identity for <c>osu.Game</c> and
        /// <c>osu.Framework</c>.
        /// </summary>
        private sealed class TransplantLoadContext : AssemblyLoadContext
        {
            public TransplantLoadContext(string mainAssemblyPath)
                : base($"osu.Game.Auth.transplant:{Path.GetFileNameWithoutExtension(mainAssemblyPath)}")
            {
            }

            protected override Assembly? Load(AssemblyName assemblyName) => null;
        }
    }
}
