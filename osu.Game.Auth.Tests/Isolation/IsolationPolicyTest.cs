// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class IsolationPolicyTest
    {
        private const int clone_nr = 56;
        private const int clone3_nr = 435;
        private const int socket_nr = 41;
        private const int connect_nr = 42;
        private const int execve_nr = 59;

        private static IsolationPolicy createPolicy(Dictionary<string, int>? map = null, uint? arch = IsolationPolicy.AUDIT_ARCH_X86_64)
        {
            var names = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["clone"] = clone_nr,
                ["clone3"] = clone3_nr,
                ["socket"] = socket_nr,
                ["connect"] = connect_nr,
                ["execve"] = execve_nr,
            };

            int next = 100;

            int resolve(string name)
            {
                if (names.TryGetValue(name, out int nr))
                    return nr;

                if (map != null && map.TryGetValue(name, out nr))
                    return nr;

                names[name] = next++;
                return names[name];
            }

            var policy = new IsolationPolicy(resolve, arch);
            policy.Resolve();
            return policy;
        }

        private static SeccompData createData(int nr, uint arch = IsolationPolicy.AUDIT_ARCH_X86_64, ulong arg0 = 0)
            => new SeccompData
            {
                Nr = nr,
                Arch = arch,
                Arg0 = arg0,
            };

        [Test]
        public void TestArchitectureMapping()
        {
            Assert.That(IsolationPolicy.GetAuditArch(Architecture.X64), Is.EqualTo(IsolationPolicy.AUDIT_ARCH_X86_64));
            Assert.That(IsolationPolicy.GetAuditArch(Architecture.Arm64), Is.EqualTo(IsolationPolicy.AUDIT_ARCH_AARCH64));
            Assert.That(IsolationPolicy.GetAuditArch(Architecture.X86), Is.EqualTo(IsolationPolicy.AUDIT_ARCH_I386));
            Assert.That(IsolationPolicy.GetAuditArch(Architecture.Arm), Is.EqualTo(IsolationPolicy.AUDIT_ARCH_ARM));
            Assert.That(IsolationPolicy.GetAuditArch((Architecture)999), Is.Null);
        }

        [Test]
        public void TestResolveUsesInjectedResolver()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.IsArchitectureSupported, Is.True);
            Assert.That(policy.CloneSyscall, Is.EqualTo(clone_nr));
            Assert.That(policy.Clone3Syscall, Is.EqualTo(clone3_nr));
            Assert.That(policy.NotifySyscalls, Does.Contain(execve_nr));
            Assert.That(policy.NotifySyscalls, Does.Contain(socket_nr));
            Assert.That(policy.NetworkSyscalls, Does.Contain(socket_nr));
            Assert.That(policy.NetworkSyscalls, Does.Not.Contain(execve_nr));
            Assert.That(policy.IsNetwork(socket_nr), Is.True);
            Assert.That(policy.IsNetwork(connect_nr), Is.True);
            Assert.That(policy.IsNetwork(execve_nr), Is.False);
        }

        [Test]
        public void TestUnsupportedArchitectureDeniesEverything()
        {
            IsolationPolicy policy = createPolicy(arch: null);

            Assert.That(policy.IsArchitectureSupported, Is.False);
            Assert.That(policy.Evaluate(createData(execve_nr), true, true), Is.EqualTo(IsolationVerdict.Deny));
            Assert.That(policy.Evaluate(createData(execve_nr), false, true), Is.EqualTo(IsolationVerdict.Deny));
        }

        [Test]
        public void TestUnknownSyscallArchitectureDenies()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(execve_nr, IsolationPolicy.AUDIT_ARCH_AARCH64), true, true), Is.EqualTo(IsolationVerdict.Deny));
            Assert.That(policy.Evaluate(createData(execve_nr, IsolationPolicy.AUDIT_ARCH_AARCH64), false, true), Is.EqualTo(IsolationVerdict.Deny));
        }

        [Test]
        public void TestSyscallOutsideProprietaryRangeIsAllowed()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(execve_nr), false, false), Is.EqualTo(IsolationVerdict.Allow));
            Assert.That(policy.Evaluate(createData(socket_nr), false, false), Is.EqualTo(IsolationVerdict.Allow));
        }

        [Test]
        public void TestCloneAllowsOnlyThreads()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(clone_nr, arg0: IsolationPolicy.CLONE_THREAD), true, false), Is.EqualTo(IsolationVerdict.Allow));
            Assert.That(policy.Evaluate(createData(clone_nr, arg0: IsolationPolicy.CLONE_THREAD | 0x100), true, false), Is.EqualTo(IsolationVerdict.Allow));
            Assert.That(policy.Evaluate(createData(clone_nr, arg0: 0), true, false), Is.EqualTo(IsolationVerdict.Deny));
            Assert.That(policy.Evaluate(createData(clone_nr, arg0: 0x400), true, false), Is.EqualTo(IsolationVerdict.Deny));
        }

        [Test]
        public void TestClone3IsRejectedAsNotSupported()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(clone3_nr, arg0: IsolationPolicy.CLONE_THREAD), true, true), Is.EqualTo(IsolationVerdict.NotSupported));
        }

        [Test]
        public void TestNetworkPolicy()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(socket_nr), true, allowNetwork: true), Is.EqualTo(IsolationVerdict.Allow));
            Assert.That(policy.Evaluate(createData(socket_nr), true, allowNetwork: false), Is.EqualTo(IsolationVerdict.Deny));
            Assert.That(policy.Evaluate(createData(connect_nr), true, allowNetwork: true), Is.EqualTo(IsolationVerdict.Allow));
            Assert.That(policy.Evaluate(createData(connect_nr), true, allowNetwork: false), Is.EqualTo(IsolationVerdict.Deny));
        }

        [Test]
        public void TestDeniedSyscallsRemainDeniedWhenNetworkAllowed()
        {
            IsolationPolicy policy = createPolicy();

            Assert.That(policy.Evaluate(createData(execve_nr), true, allowNetwork: true), Is.EqualTo(IsolationVerdict.Deny));
            Assert.That(policy.Evaluate(createData(999), true, allowNetwork: true), Is.EqualTo(IsolationVerdict.Deny));
        }
    }
}
