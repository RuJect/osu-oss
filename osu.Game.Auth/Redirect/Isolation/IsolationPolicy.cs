// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>Outcome of evaluating a notified syscall against the isolation policy.</summary>
    public enum IsolationVerdict
    {
        /// <summary>Let the syscall execute normally.</summary>
        Allow,

        /// <summary>Fail the syscall with <c>EPERM</c>.</summary>
        Deny,

        /// <summary>Fail the syscall with <c>ENOSYS</c>, allowing libc to fall back to <c>clone</c>.</summary>
        NotSupported,
    }

    /// <summary>
    /// The syscall policy applied to proprietary-origin callers. Ported from the former
    /// <c>authisolate.h</c>; kept as syscall names so libseccomp resolves the arch-specific
    /// numbers.
    /// </summary>
    public sealed class IsolationPolicy
    {
        // Denied for proprietary-origin callers (non-network).
        private readonly string[] deny =
        {
            // process creation / launch
            "execve", "execveat", "fork", "vfork",
            // tracing / cross-process memory
            "ptrace", "process_vm_readv", "process_vm_writev",
            // namespaces / mounts
            "mount", "umount2", "pivot_root", "setns", "unshare", "chroot",
            // credentials
            "setuid", "setgid", "setreuid", "setregid", "setresuid", "setresgid", "setfsuid", "setfsgid", "setgroups",
            // kernel modules / bpf / kexec
            "init_module", "finit_module", "delete_module", "kexec_load", "kexec_file_load", "bpf", "perf_event_open", "userfaultfd",
            // kernel keyring / file handles
            "keyctl", "add_key", "request_key", "open_by_handle_at", "name_to_handle_at",
            // power
            "reboot", "swapon", "swapoff",
            // sandbox configuration
            "seccomp",
        };

        // Network syscalls denied for proprietary-origin callers (configurable).
        //
        // The send/recv family is intentionally absent: the control channel hands the listener fd
        // to the supervisor using sendmsg, so notifying it would deadlock the handoff. Network is
        // enforced at socket-creation / connect.
        private readonly string[] network =
        {
            "socket", "socketpair", "connect", "bind", "listen", "accept", "accept4",
        };

        private readonly Func<string, int> resolveSyscall;
        private readonly uint? auditArch;

        private int[]? notifySyscalls;
        private int[]? networkSyscalls;

        public IsolationPolicy()
            : this(Seccomp.seccomp_syscall_resolve_name, GetAuditArch(RuntimeInformation.ProcessArchitecture))
        {
        }

        internal IsolationPolicy(Func<string, int> resolveSyscall, uint? auditArch)
        {
            this.resolveSyscall = resolveSyscall;
            this.auditArch = auditArch;
        }

        /// <summary>All syscalls the filter notifies on (deny set + network set).</summary>
        public int[] NotifySyscalls => notifySyscalls ??= resolve(deny, network);

        /// <summary>The network subset of <see cref="NotifySyscalls"/>.</summary>
        public int[] NetworkSyscalls => networkSyscalls ??= resolve(network);

        /// <summary><c>__NR_clone</c> for this architecture, or -1.</summary>
        public int CloneSyscall { get; private set; } = Seccomp.SYSCALL_RESOLVE_ERROR;

        /// <summary><c>__NR_clone3</c> for this architecture, or -1.</summary>
        public int Clone3Syscall { get; private set; } = Seccomp.SYSCALL_RESOLVE_ERROR;

        /// <summary>Expected <c>seccomp_data.arch</c> value, or <c>null</c> on unsupported architectures.</summary>
        public uint? AuditArch => auditArch;

        /// <summary>Whether the current architecture has a known <c>seccomp_data.arch</c> value.</summary>
        public bool IsArchitectureSupported => auditArch.HasValue;

        /// <summary>Resolves all policy names once the native library is loaded.</summary>
        public void Resolve()
        {
            notifySyscalls = resolve(deny, network);
            networkSyscalls = resolve(network);
            CloneSyscall = resolveSyscall("clone");
            Clone3Syscall = resolveSyscall("clone3");
        }

        private int[] resolve(params string[][] groups)
        {
            var result = new List<int>();

            foreach (string[] group in groups)
            {
                foreach (string name in group)
                {
                    int nr = resolveSyscall(name);

                    if (nr != Seccomp.SYSCALL_RESOLVE_ERROR && !result.Contains(nr))
                        result.Add(nr);
                }
            }

            return result.ToArray();
        }

        /// <summary>True if <paramref name="nr"/> is one of the network policy syscalls.</summary>
        public bool IsNetwork(int nr)
        {
            foreach (int n in NetworkSyscalls)
            {
                if (n == nr)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Evaluates a notified syscall. The decision is fail-closed: only explicitly allowed
        /// proprietary-origin syscalls pass, and unexpected architectures are denied.
        /// </summary>
        public IsolationVerdict Evaluate(in SeccompData data, bool inProprietaryRange, bool allowNetwork)
        {
            if (!auditArch.HasValue || data.Arch != auditArch.Value)
                return IsolationVerdict.Deny;

            if (!inProprietaryRange)
                return IsolationVerdict.Allow;

            int nr = data.Nr;

            if (nr == CloneSyscall)
                return (data.Arg0 & CLONE_THREAD) != 0 ? IsolationVerdict.Allow : IsolationVerdict.Deny;

            // clone3 takes a pointer to a struct in the target's memory. Denying it with ENOSYS
            // lets libc fall back to clone, where the flags can be inspected directly.
            if (nr == Clone3Syscall)
                return IsolationVerdict.NotSupported;

            if (IsNetwork(nr))
                return allowNetwork ? IsolationVerdict.Allow : IsolationVerdict.Deny;

            return IsolationVerdict.Deny;
        }

        /// <summary>Architecture guard: only supported architectures install the filter.</summary>
        public const uint AUDIT_ARCH_X86_64 = 0xC000003Eu;

        /// <summary>Architecture guard for AArch64.</summary>
        public const uint AUDIT_ARCH_AARCH64 = 0xC00000B7u;

        /// <summary>Architecture guard for 32-bit x86.</summary>
        public const uint AUDIT_ARCH_I386 = 0x40000003u;

        /// <summary>Architecture guard for 32-bit ARM.</summary>
        public const uint AUDIT_ARCH_ARM = 0x40000028u;

        /// <summary>Returns the <c>seccomp_data.arch</c> value for <paramref name="architecture"/>.</summary>
        public static uint? GetAuditArch(Architecture architecture)
        {
            return architecture switch
            {
                Architecture.X64 => AUDIT_ARCH_X86_64,
                Architecture.Arm64 => AUDIT_ARCH_AARCH64,
                Architecture.X86 => AUDIT_ARCH_I386,
                Architecture.Arm => AUDIT_ARCH_ARM,
                _ => null,
            };
        }

        /// <summary><c>CLONE_THREAD</c>; thread creation is legitimate, process creation is not.</summary>
        public const ulong CLONE_THREAD = 0x00010000UL;
    }
}
