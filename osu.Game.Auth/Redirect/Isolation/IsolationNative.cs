// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>Handle to the spawned supervisor process.</summary>
    internal interface ISupervisorProcess : IDisposable
    {
        bool HasExited { get; }

        void Kill();

        bool WaitForExit(int milliseconds);
    }

    /// <summary>
    /// Native and process operations used by <see cref="LinuxSeccompBackend"/>. Kept behind an
    /// interface so failure handling can be tested without installing a real filter.
    /// </summary>
    internal interface IIsolationNative
    {
        bool IsAlreadyFiltered();

        uint GetApi();

        IntPtr SeccompInit(uint defaultAction);

        int SeccompRelease(IntPtr ctx);

        int SeccompAttrSet(IntPtr ctx, int attr, uint value);

        int ResolveSyscall(string name);

        int SeccompRuleAdd(IntPtr ctx, uint action, int syscall, uint argCnt);

        int SeccompLoad(IntPtr ctx);

        int SeccompNotifyFd(IntPtr ctx);

        bool SocketPair(out int parentFd, out int childFd);

        int Fcntl(int fd, int cmd, int arg);

        int Close(int fd);

        bool SendFileDescriptor(int socket, int fd);

        bool SendMessage(int socket, ReadOnlySpan<byte> message);

        ISupervisorProcess? StartProcess(ProcessStartInfo startInfo);

        int LastError();
    }

    internal sealed class DefaultSupervisorProcess : ISupervisorProcess
    {
        private readonly Process process;

        public DefaultSupervisorProcess(Process process)
        {
            this.process = process;
        }

        public bool HasExited => process.HasExited;

        public void Kill() => process.Kill();

        public bool WaitForExit(int milliseconds) => process.WaitForExit(milliseconds);

        public void Dispose() => process.Dispose();
    }

    internal sealed class DefaultIsolationNative : IIsolationNative
    {
        public bool IsAlreadyFiltered()
        {
            try
            {
                foreach (string line in System.IO.File.ReadLines("/proc/self/status"))
                {
                    if (line.StartsWith("Seccomp:", StringComparison.Ordinal))
                        return line[8..].Trim() == "2"; // 2 = SECCOMP_MODE_FILTER
                }
            }
            catch
            {
                // treat as unfiltered.
            }

            return false;
        }

        public uint GetApi() => Seccomp.seccomp_api_get();

        public IntPtr SeccompInit(uint defaultAction) => Seccomp.seccomp_init(defaultAction);

        public int SeccompRelease(IntPtr ctx) => Seccomp.seccomp_release(ctx);

        public int SeccompAttrSet(IntPtr ctx, int attr, uint value) => Seccomp.seccomp_attr_set(ctx, attr, value);

        public int ResolveSyscall(string name) => Seccomp.seccomp_syscall_resolve_name(name);

        public int SeccompRuleAdd(IntPtr ctx, uint action, int syscall, uint argCnt) => Seccomp.seccomp_rule_add(ctx, action, syscall, argCnt);

        public int SeccompLoad(IntPtr ctx) => Seccomp.seccomp_load(ctx);

        public int SeccompNotifyFd(IntPtr ctx) => Seccomp.seccomp_notify_fd(ctx);

        public bool SocketPair(out int parentFd, out int childFd)
        {
            int[] sv = new int[2];

            if (Libc.socketpair(Libc.AF_UNIX, Libc.SOCK_SEQPACKET, 0, sv) != 0)
            {
                parentFd = -1;
                childFd = -1;
                return false;
            }

            parentFd = sv[0];
            childFd = sv[1];
            return true;
        }

        public int Fcntl(int fd, int cmd, int arg) => Libc.fcntl(fd, cmd, arg);

        public int Close(int fd) => Libc.close(fd);

        public bool SendFileDescriptor(int socket, int fd) => Libc.SendFileDescriptor(socket, fd);

        public bool SendMessage(int socket, ReadOnlySpan<byte> message) => Libc.SendMessage(socket, message);

        public ISupervisorProcess? StartProcess(ProcessStartInfo startInfo)
        {
            Process? process = Process.Start(startInfo);
            return process == null ? null : new DefaultSupervisorProcess(process);
        }

        public int LastError() => Marshal.GetLastPInvokeError();
    }
}
