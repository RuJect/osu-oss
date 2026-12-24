// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Logging;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>Thrown when isolation is required but could not be established.</summary>
    internal sealed class IsolationException : Exception
    {
        public IsolationException(string message)
            : base(message)
        {
        }

        public IsolationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>Platform isolation backend controlled by <see cref="IsolationController"/>.</summary>
    internal interface IIsolationBackend : IDisposable
    {
        void Start();
    }

    internal interface IIsolationController
    {
        IDisposable? Start(IsolationOptions options);
    }

    /// <summary>
    /// Starts the platform isolation backend. In enforce mode a failure is fatal to the redirect
    /// signing startup rather than silently continuing without protection; <c>AUTHISOLATE=0</c>
    /// and audit mode are explicit opt-outs.
    /// </summary>
    internal sealed class IsolationController : IIsolationController
    {
        private readonly Logger logger = Logger.GetLogger("auth");
        private readonly Func<IsolationOptions, IIsolationBackend> backendFactory;
        private readonly Func<bool> isPlatformSupported;
        private readonly Action<string> log;

        public IsolationController()
            : this(options => new LinuxSeccompBackend(options), () => OperatingSystem.IsLinux(), message => Logger.GetLogger("auth").Add(message))
        {
        }

        internal IsolationController(
            Func<IsolationOptions, IIsolationBackend> backendFactory,
            Func<bool> isPlatformSupported,
            Action<string>? log = null)
        {
            this.backendFactory = backendFactory;
            this.isPlatformSupported = isPlatformSupported;
            this.log = log ?? (message => logger.Add(message));
        }

        public IDisposable? Start(IsolationOptions options)
        {
            if (!options.Enabled)
            {
                log("Auth blob isolation disabled (AUTHISOLATE=0).");
                return null;
            }

            // Only Linux has a syscall-notification backend. On Windows/macOS the measurement
            // redirect shim is the only isolation layer.
            if (!isPlatformSupported())
            {
                log("Auth blob isolation is not available on this platform.");
                return null;
            }

            IIsolationBackend? backend = null;

            try
            {
                backend = backendFactory(options);
                backend.Start();
                return backend;
            }
            catch (Exception e)
            {
                try
                {
                    backend?.Dispose();
                }
                catch
                {
                    // best effort.
                }

                log($"Auth blob isolation setup failed ({AuthLog.FormatException(e)}).");

                if (options.Audit)
                    return null;

                throw new IsolationException("Auth blob isolation could not be started.", e);
            }
        }
    }
}
