// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Runtime.InteropServices;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Supervisor
{
    /// <summary>
    /// Seccomp user-notification supervisor. Spawned by the game before the filter is installed; it
    /// receives the listener fd over the inherited control socket, then decides every notified
    /// syscall based on whether the faulting instruction pointer lies inside a published
    /// proprietary-module range.
    /// </summary>
    /// <remarks>
    /// Usage: <c>osu-auth-supervisor &lt;ctrl_fd&gt; &lt;target_pid&gt; [net=allow|deny] [audit=0|1] [log=PATH]</c>
    /// </remarks>
    internal static class Program
    {
        private const int eintr = 4;
        private const int enoent = 2;
        private const int enosys = 38;

        private const string usage = "usage: osu-auth-supervisor <ctrl_fd> <target_pid> [net=allow|deny] [audit=0|1] [log=PATH]";

        private static readonly object log_lock = new object();
        private static readonly IsolationPolicy policy = new IsolationPolicy();

        private static TextWriter? logWriter;
        private static bool audit;
        private static bool net_deny = true;

        private static int Main(string[] args)
        {
            if (!SupervisorArguments.TryParse(args, out SupervisorArguments? arguments, out string? error))
            {
                Console.Error.WriteLine(usage);
                if (!string.IsNullOrEmpty(error))
                    Console.Error.WriteLine(error);
                return 2;
            }

            int ctrl = arguments!.ControlFd;
            int targetPid = arguments.TargetPid;
            net_deny = arguments.NetworkDenied;
            audit = arguments.Audit;

            if (!string.IsNullOrEmpty(arguments.LogPath))
            {
                try
                {
                    logWriter = new StreamWriter(arguments.LogPath, append: true) { AutoFlush = true };
                }
                catch
                {
                    // fall back to stderr.
                }
            }

            if (!policy.IsArchitectureSupported)
            {
                log($"unsupported architecture {RuntimeInformation.ProcessArchitecture}; exiting");
                return 1;
            }

            policy.Resolve();

            if (policy.CloneSyscall == Seccomp.SYSCALL_RESOLVE_ERROR || policy.NotifySyscalls.Length == 0)
            {
                log("syscall policy could not be resolved; exiting");
                return 1;
            }

            int listener = Libc.ReceiveFileDescriptor(ctrl);

            if (listener < 0)
            {
                log("did not receive listener fd; exiting");
                return 1;
            }

            log($"supervisor started (target={targetPid}, net={(net_deny ? "deny" : "allow")}, mode={(audit ? "audit" : "enforce")})");

            if (Seccomp.seccomp_notify_alloc(out IntPtr req, out IntPtr resp) != 0)
            {
                log("seccomp_notify_alloc failed; exiting");
                return 1;
            }

            var ranges = new RangeTable();

            unsafe
            {
                var fds = stackalloc Libc.PollFd[2];
                fds[0] = new Libc.PollFd { Fd = listener, Events = Libc.POLLIN };
                fds[1] = new Libc.PollFd { Fd = ctrl, Events = Libc.POLLIN };

                while (true)
                {
                    int r = Libc.poll(fds, 2, -1);

                    if (r < 0)
                    {
                        int err = Marshal.GetLastPInvokeError();

                        if (err == eintr)
                            continue;

                        log($"poll failed (errno={err}); exiting");
                        break;
                    }

                    if ((fds[0].Revents & Libc.POLLIN) != 0 && !handleNotify(listener, req, resp, ranges))
                        break;

                    if ((fds[1].Revents & (Libc.POLLIN | Libc.POLLHUP)) != 0 && !handleControl(ctrl, ranges))
                        break;
                }
            }

            Seccomp.seccomp_notify_free(req, resp);
            return 0;
        }

        private static bool handleNotify(int listener, IntPtr reqPtr, IntPtr respPtr, RangeTable ranges)
        {
            // SECCOMP_IOCTL_NOTIF_RECV expects a zeroed request struct; a leftover id from the
            // previous notification makes the kernel reject it with EINVAL.
            unsafe
            {
                new Span<byte>((void*)reqPtr, sizeof(SeccompNotif)).Clear();
            }

            int rc = Seccomp.seccomp_notify_receive(listener, reqPtr);

            if (rc < 0)
            {
                if (-rc == eintr)
                    return true;

                // ENOENT means the target task is gone.
                log($"notif recv failed (rc={rc}, errno={Marshal.GetLastPInvokeError()}); exiting");
                return false;
            }

            var notif = Marshal.PtrToStructure<SeccompNotif>(reqPtr);
            IsolationVerdict verdict = decide(in notif, ranges);
            bool wouldDeny = verdict != IsolationVerdict.Allow;

            if (wouldDeny && audit)
                verdict = IsolationVerdict.Allow;

            var resp = new SeccompNotifResp { Id = notif.Id };

            switch (verdict)
            {
                case IsolationVerdict.Allow:
                    resp.Flags = Seccomp.USER_NOTIF_FLAG_CONTINUE;
                    resp.Error = 0;
                    resp.Val = 0;
                    break;

                case IsolationVerdict.NotSupported:
                    resp.Flags = 0;
                    resp.Error = -enosys;
                    resp.Val = 0;
                    break;

                default:
                    resp.Flags = 0;
                    resp.Error = -1; // -EPERM
                    resp.Val = 0;
                    break;
            }

            Marshal.StructureToPtr(resp, respPtr, false);

            if (Seccomp.seccomp_notify_respond(listener, respPtr) < 0)
            {
                int err = Marshal.GetLastPInvokeError();

                if (err == enoent)
                {
                    log("target gone while replying; exiting");
                    return false;
                }

                log($"notif send failed (errno={err})");
            }
            else
            {
                string action = wouldDeny
                    ? (audit ? "WOULD-DENY" : verdict == IsolationVerdict.NotSupported ? "DENY(ENOSYS)" : "DENY")
                    : "allow";

                log($"{action} nr={notif.Data.Nr} ip=0x{notif.Data.InstructionPointer:x}");
            }

            return true;
        }

        private static bool handleControl(int ctrl, RangeTable ranges)
        {
            Span<byte> buffer = stackalloc byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            int n;

            unsafe
            {
                fixed (byte* p = buffer)
                    n = (int)Libc.recv(ctrl, p, (nuint)buffer.Length, 0);
            }

            if (n == 0)
            {
                log("control channel closed; exiting");
                return false;
            }

            if (n < 0)
            {
                int err = Marshal.GetLastPInvokeError();
                return err == eintr;
            }

            if (ControlProtocol.TryParseRange(buffer[..n], out ControlProtocol.RangeMessage message))
            {
                ranges.Add(message.Base, message.End);
                log($"published range [0x{message.Base:x},0x{message.End:x})");
            }
            else
                log($"ignored invalid control message (bytes={n})");

            return true;
        }

        private static IsolationVerdict decide(in SeccompNotif notif, RangeTable ranges)
            => policy.Evaluate(in notif.Data, ranges.Contains(notif.Data.InstructionPointer), !net_deny);

        private static void log(string message)
        {
            lock (log_lock)
            {
                if (logWriter != null)
                    logWriter.WriteLine($"[supervisor {Environment.ProcessId}] {message}");
                else
                    Console.Error.WriteLine($"[supervisor {Environment.ProcessId}] {message}");
            }
        }
    }
}
