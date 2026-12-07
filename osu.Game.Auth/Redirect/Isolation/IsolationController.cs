// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Logging;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>
    /// Starts the platform isolation backend. Failures are logged and swallowed so that
    /// signing continues unguarded rather than breaking.
    /// </summary>
    internal sealed class IsolationController
    {
        private readonly Logger logger = Logger.GetLogger("auth");

        public IDisposable? Start(IsolationOptions options)
        {
            if (!options.Enabled)
            {
                logger.Add("Auth blob isolation disabled (AUTHISOLATE=0).");
                return null;
            }

            // Only Linux has a syscall-notification backend. On Windows/macOS the measurement
            // redirect shim is the only isolation layer.
            if (!OperatingSystem.IsLinux())
            {
                logger.Add("Auth blob isolation is not available on this platform.");
                return null;
            }

            var backend = new LinuxSeccompBackend(options);

            try
            {
                backend.Start();
                return backend;
            }
            catch (Exception e)
            {
                logger.Add($"Auth blob isolation setup failed ({e.Message}); continuing without it.");
                backend.Dispose();
                return null;
            }
        }
    }
}
