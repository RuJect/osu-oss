// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Logging;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>
    /// Linux isolation: a process-wide <c>SECCOMP_RET_USER_NOTIF</c> filter plus a separate
    /// supervisor process that attributes notified syscalls to the proprietary module by
    /// instruction pointer.
    /// </summary>
    /// <remarks>
    /// The supervisor is spawned (unfiltered) first, then the filter is installed with
    /// <c>TSYNC</c> so existing threads are covered, and finally the listener fd is handed over as
    /// an <c>SCM_RIGHTS</c> ancillary message. The proprietary module's mappings cannot be known at
    /// install time, so they are published by polling <c>/proc/self/maps</c> (a small fail-open
    /// window while the mappings are being published).
    /// </remarks>
    internal sealed class LinuxSeccompBackend : IIsolationBackend
    {
        private readonly Logger logger = Logger.GetLogger("auth");

        private readonly IsolationOptions options;
        private readonly IIsolationNative native;
        private readonly Func<string> resolveSupervisorPath;
        private readonly Action<string> log;
        private readonly Action<CancellationToken>? rangePublisherOverride;
        private readonly IsolationPolicy policy;

        private IntPtr ctx = IntPtr.Zero;
        private int ctrlFd = -1;
        private ISupervisorProcess? supervisor;
        private CancellationTokenSource? rangeCts;

        public LinuxSeccompBackend(IsolationOptions options)
            : this(options, new DefaultIsolationNative())
        {
        }

        internal LinuxSeccompBackend(
            IsolationOptions options,
            IIsolationNative native,
            Func<string>? supervisorPathResolver = null,
            Action<string>? log = null,
            Action<CancellationToken>? rangePublisher = null)
        {
            this.options = options;
            this.native = native;
            resolveSupervisorPath = supervisorPathResolver ?? resolveSupervisor;
            this.log = log ?? (message => logger.Add(message));
            rangePublisherOverride = rangePublisher;
            policy = new IsolationPolicy(native.ResolveSyscall, IsolationPolicy.GetAuditArch(RuntimeInformation.ProcessArchitecture));
        }

        public void Start()
        {
            if (native.IsAlreadyFiltered())
            {
                log("Auth blob isolation: process is already under seccomp; skipping install.");
                return;
            }

            if (!policy.IsArchitectureSupported)
            {
                throw new IsolationException($"Auth blob isolation does not support the {RuntimeInformation.ProcessArchitecture} architecture.");
            }

            string supervisorPath = resolveSupervisorPath();

            if (!File.Exists(supervisorPath))
                throw new IsolationException($"Auth blob isolation: supervisor not found at {AuthLog.DescribePath(supervisorPath)}.");

            uint api = native.GetApi();

            if (api < Seccomp.API_TSYNC_AND_NOTIFY)
                throw new IsolationException($"Auth blob isolation: libseccomp API {api} lacks TSYNC+notify support.");

            policy.Resolve();

            if (policy.CloneSyscall == Seccomp.SYSCALL_RESOLVE_ERROR || policy.NotifySyscalls.Length == 0)
                throw new IsolationException("Auth blob isolation: syscall policy could not be resolved for this platform.");

            if (!native.SocketPair(out int parentFd, out int childFd))
                throw new IsolationException($"Auth blob isolation: socketpair failed (errno {native.LastError()}).");

            bool childClosed = false;

            try
            {
                ctrlFd = parentFd;

                // The parent end must not leak into later children; the child end must be inherited by
                // the supervisor (cleared FD_CLOEXEC).
                if (native.Fcntl(parentFd, Libc.F_SETFD, Libc.FD_CLOEXEC) < 0
                    || native.Fcntl(childFd, Libc.F_SETFD, 0) < 0)
                {
                    throw new IsolationException($"Auth blob isolation: fcntl failed (errno {native.LastError()}).");
                }

                try
                {
                    supervisor = spawn(supervisorPath, childFd);
                }
                catch (Exception e) when (e is not IsolationException)
                {
                    throw new IsolationException("Auth blob isolation: failed to start supervisor.", e);
                }
                finally
                {
                    native.Close(childFd);
                    childClosed = true;
                }
            }
            catch
            {
                if (!childClosed)
                    native.Close(childFd);

                Dispose();
                throw;
            }

            int listener;

            try
            {
                listener = installFilter();
            }
            catch
            {
                Dispose();
                throw;
            }

            if (!native.SendFileDescriptor(ctrlFd, listener))
            {
                int errno = native.LastError();
                native.Close(listener);
                Dispose();
                throw new IsolationException($"Auth blob isolation: failed to hand listener to supervisor (errno {errno}).");
            }

            native.Close(listener);

            if (rangePublisherOverride != null)
            {
                rangeCts = new CancellationTokenSource();
                rangePublisherOverride(rangeCts.Token);
            }
            else
                startRangePublisher();
        }

        private ISupervisorProcess spawn(string path, int childFd)
        {
            var psi = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
            };

            psi.ArgumentList.Add(childFd.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add("net=" + (options.AllowNetwork ? "allow" : "deny"));
            psi.ArgumentList.Add("audit=" + (options.Audit ? "1" : "0"));

            if (!string.IsNullOrEmpty(options.LogPath))
                psi.ArgumentList.Add("log=" + options.LogPath);

            // The supervisor must not preload the redirect shim (it would recursively spawn another
            // supervisor) and must not re-enter the isolation setup.
            psi.Environment.Remove("LD_PRELOAD");
            psi.Environment.Remove("LD_AUDIT");
            psi.Environment.Remove("AUTHISOLATE");

            return native.StartProcess(psi) ?? throw new IsolationException("Process.Start returned null.");
        }

        private int installFilter()
        {
            ctx = native.SeccompInit(Seccomp.ACT_ALLOW);

            if (ctx == IntPtr.Zero)
                throw new IsolationException("Auth blob isolation: seccomp_init failed.");

            if (native.SeccompAttrSet(ctx, Seccomp.FLTATTR_CTL_NNP, 1) != 0)
                throw new IsolationException("Auth blob isolation: could not set NNP attribute.");

            if (native.SeccompAttrSet(ctx, Seccomp.FLTATTR_CTL_TSYNC, 1) != 0)
                throw new IsolationException("Auth blob isolation: could not set TSYNC attribute.");

            int added = 0;

            foreach (int nr in policy.NotifySyscalls)
            {
                if (nr < 0)
                    continue;

                if (native.SeccompRuleAdd(ctx, Seccomp.ACT_NOTIFY, nr, 0) != 0)
                    throw new IsolationException($"Auth blob isolation: could not add rule for syscall {nr}.");

                added++;
            }

            int load = native.SeccompLoad(ctx);

            if (load != 0)
                throw new IsolationException($"Auth blob isolation: seccomp_load failed (errno {-load}).");

            int fd = native.SeccompNotifyFd(ctx);

            if (fd < 0)
                throw new IsolationException("Auth blob isolation: seccomp_notify_fd failed.");

            log($"Auth blob isolation active ({added} syscalls, mode={(options.Audit ? "audit" : "enforce")}).");
            return fd;
        }

        private void startRangePublisher()
        {
            rangeCts = new CancellationTokenSource();
            CancellationToken token = rangeCts.Token;

            Task.Run(async () =>
            {
                // ~2 minutes should comfortably outlast the module's load-and-init.
                for (int i = 0; i < 1200 && !token.IsCancellationRequested; i++)
                {
                    if (publishRanges("AuthNative"))
                        return;

                    try
                    {
                        await Task.Delay(100, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            });
        }

        private bool publishRanges(string needle)
        {
            if (ctrlFd < 0)
                return false;

            string[] lines;

            try
            {
                lines = File.ReadAllLines("/proc/self/maps");
            }
            catch
            {
                return false;
            }

            int sent = 0;
            Span<byte> buffer = stackalloc byte[ControlProtocol.RANGE_MESSAGE_SIZE];

            foreach (string line in lines)
            {
                if (!line.Contains(needle, StringComparison.Ordinal))
                    continue;

                int dash = line.IndexOf('-');
                int space = dash < 0 ? -1 : line.IndexOf(' ', dash);

                if (dash <= 0 || space < 0)
                    continue;

                if (!ulong.TryParse(line.AsSpan(0, dash), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong start))
                    continue;

                if (!ulong.TryParse(line.AsSpan(dash + 1, space - dash - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong end))
                    continue;

                if (!ControlProtocol.TryCreateRange(start, end, out ControlProtocol.RangeMessage message))
                    continue;

                if (!ControlProtocol.TryWriteRange(buffer, in message) || !native.SendMessage(ctrlFd, buffer))
                    break;

                sent++;
            }

            if (sent > 0)
            {
                log($"Auth blob isolation: published {sent} mapping range(s) for {needle}.");
                return true;
            }

            return false;
        }

        private static string resolveSupervisor()
        {
            string? @override = Environment.GetEnvironmentVariable("AUTHSUPERVISOR");

            if (!string.IsNullOrEmpty(@override))
                return Path.GetFullPath(@override);

            string name = OperatingSystem.IsWindows() ? "osu-auth-supervisor.exe" : "osu-auth-supervisor";
            return Path.Combine(AppContext.BaseDirectory, name);
        }

        public void Dispose()
        {
            rangeCts?.Cancel();
            rangeCts?.Dispose();
            rangeCts = null;

            if (ctrlFd >= 0)
            {
                native.Close(ctrlFd);
                ctrlFd = -1;
            }

            if (ctx != IntPtr.Zero)
            {
                native.SeccompRelease(ctx);
                ctx = IntPtr.Zero;
            }

            if (supervisor != null)
            {
                try
                {
                    if (!supervisor.HasExited)
                    {
                        supervisor.Kill();
                        supervisor.WaitForExit(1000);
                    }
                }
                catch
                {
                    // best effort.
                }

                supervisor.Dispose();
                supervisor = null;
            }
        }
    }
}
