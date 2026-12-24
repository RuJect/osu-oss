// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;

namespace osu.Game.Auth.Supervisor
{
    /// <summary>Parsed command-line configuration of the isolation supervisor.</summary>
    internal sealed class SupervisorArguments
    {
        public int ControlFd { get; }
        public int TargetPid { get; }
        public bool NetworkDenied { get; }
        public bool Audit { get; }
        public string? LogPath { get; }

        private SupervisorArguments(int controlFd, int targetPid, bool networkDenied, bool audit, string? logPath)
        {
            ControlFd = controlFd;
            TargetPid = targetPid;
            NetworkDenied = networkDenied;
            Audit = audit;
            LogPath = logPath;
        }

        public static bool TryParse(string[]? args, out SupervisorArguments? result, out string? error)
        {
            result = null;
            error = null;

            if (args == null || args.Length < 2)
            {
                error = "missing required arguments";
                return false;
            }

            if (!int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int controlFd) || controlFd < 0)
            {
                error = "invalid control file descriptor";
                return false;
            }

            if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetPid) || targetPid <= 0)
            {
                error = "invalid target pid";
                return false;
            }

            bool networkDenied = true;
            bool audit = false;
            string? logPath = null;

            for (int i = 2; i < args.Length; i++)
            {
                string arg = args[i];

                if (arg.StartsWith("net=", StringComparison.Ordinal))
                {
                    string value = arg[4..];

                    if (string.Equals(value, "allow", StringComparison.OrdinalIgnoreCase))
                        networkDenied = false;
                    else if (string.Equals(value, "deny", StringComparison.OrdinalIgnoreCase))
                        networkDenied = true;
                    else
                    {
                        error = "invalid network mode";
                        return false;
                    }
                }
                else if (arg.StartsWith("audit=", StringComparison.Ordinal))
                {
                    string value = arg[6..];

                    if (value == "0")
                        audit = false;
                    else if (value == "1")
                        audit = true;
                    else
                    {
                        error = "invalid audit mode";
                        return false;
                    }
                }
                else if (arg.StartsWith("log=", StringComparison.Ordinal))
                {
                    string value = arg[4..];
                    logPath = string.IsNullOrEmpty(value) ? null : value;
                }
                else
                {
                    error = "unknown argument";
                    return false;
                }
            }

            result = new SupervisorArguments(controlFd, targetPid, networkDenied, audit, logPath);
            return true;
        }
    }
}
