// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class LinuxSeccompBackendTest
    {
        private string supervisor_file = null!;

        [SetUp]
        public void SetUp()
        {
            if (IsolationPolicy.GetAuditArch(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture) == null)
                Assert.Ignore("Isolation policy does not support the current architecture.");

            supervisor_file = Path.GetTempFileName();
        }

        [TearDown]
        public void TearDown()
        {
            if (supervisor_file != null && File.Exists(supervisor_file))
                File.Delete(supervisor_file);
        }

        private static IsolationOptions defaultOptions() => IsolationOptions.FromEnvironment(_ => null);

        private sealed class FakeSupervisorProcess : ISupervisorProcess
        {
            public bool HasExited { get; private set; }
            public bool Killed { get; private set; }
            public bool Disposed { get; private set; }
            public int? Waited { get; private set; }

            public void Kill()
            {
                Killed = true;
                HasExited = true;
            }

            public bool WaitForExit(int milliseconds)
            {
                Waited = milliseconds;
                return true;
            }

            public void Dispose() => Disposed = true;
        }

        private sealed class FakeIsolationNative : IIsolationNative
        {
            private readonly Dictionary<string, int> syscall_numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            private int next_syscall = 200;

            public bool AlreadyFiltered;
            public uint Api = Seccomp.API_TSYNC_AND_NOTIFY;
            public bool FailResolve;
            public IntPtr InitResult = (IntPtr)0x1234;
            public int AttrResult;
            public int RuleResult;
            public int LoadResult;
            public int NotifyFdResult = 42;
            public bool SocketPairResult = true;
            public int ParentFd = 10;
            public int ChildFd = 11;
            public int FcntlResult;
            public bool SendFdResult = true;
            public bool SendMessageResult = true;
            public Exception? StartProcessException;
            public FakeSupervisorProcess? Supervisor = new FakeSupervisorProcess();
            public int LastErrorValue = 97;

            public int ApiCalls;
            public int SocketPairCalls;
            public int InitCalls;
            public int SendFdCalls;
            public int StartProcessCalls;
            public readonly List<int> ClosedFds = new List<int>();
            public readonly List<IntPtr> ReleasedContexts = new List<IntPtr>();
            public readonly List<int> AddedRules = new List<int>();
            public ProcessStartInfo? LastStartInfo;

            public bool IsAlreadyFiltered() => AlreadyFiltered;

            public uint GetApi()
            {
                ApiCalls++;
                return Api;
            }

            public IntPtr SeccompInit(uint defaultAction)
            {
                InitCalls++;
                return InitResult;
            }

            public int SeccompRelease(IntPtr ctx)
            {
                ReleasedContexts.Add(ctx);
                return 0;
            }

            public int SeccompAttrSet(IntPtr ctx, int attr, uint value) => AttrResult;

            public int ResolveSyscall(string name)
            {
                if (FailResolve)
                    return Seccomp.SYSCALL_RESOLVE_ERROR;

                if (!syscall_numbers.TryGetValue(name, out int nr))
                {
                    nr = name switch
                    {
                        "clone" => 56,
                        "clone3" => 435,
                        "socket" => 41,
                        _ => next_syscall++,
                    };

                    syscall_numbers[name] = nr;
                }

                return nr;
            }

            public int SeccompRuleAdd(IntPtr ctx, uint action, int syscall, uint argCnt)
            {
                AddedRules.Add(syscall);
                return RuleResult;
            }

            public int SeccompLoad(IntPtr ctx) => LoadResult;

            public int SeccompNotifyFd(IntPtr ctx) => NotifyFdResult;

            public bool SocketPair(out int parentFd, out int childFd)
            {
                SocketPairCalls++;

                if (!SocketPairResult)
                {
                    parentFd = -1;
                    childFd = -1;
                    return false;
                }

                parentFd = ParentFd;
                childFd = ChildFd;
                return true;
            }

            public int Fcntl(int fd, int cmd, int arg) => FcntlResult;

            public int Close(int fd)
            {
                ClosedFds.Add(fd);
                return 0;
            }

            public bool SendFileDescriptor(int socket, int fd)
            {
                SendFdCalls++;
                return SendFdResult;
            }

            public bool SendMessage(int socket, ReadOnlySpan<byte> message) => SendMessageResult;

            public ISupervisorProcess? StartProcess(ProcessStartInfo startInfo)
            {
                StartProcessCalls++;
                LastStartInfo = startInfo;

                if (StartProcessException != null)
                    throw StartProcessException;

                return Supervisor;
            }

            public int LastError() => LastErrorValue;
        }

        private LinuxSeccompBackend createBackend(FakeIsolationNative native, List<string>? logs = null, Action<System.Threading.CancellationToken>? publisher = null)
            => new LinuxSeccompBackend(defaultOptions(), native, () => supervisor_file, logs == null ? null : logs.Add, publisher ?? (_ => { }));

        [Test]
        public void TestAlreadyFilteredSkipsInstall()
        {
            var native = new FakeIsolationNative { AlreadyFiltered = true };
            var logs = new List<string>();
            bool publisherCalled = false;
            var backend = createBackend(native, logs, _ => publisherCalled = true);

            backend.Start();

            Assert.That(native.ApiCalls, Is.Zero);
            Assert.That(native.SocketPairCalls, Is.Zero);
            Assert.That(native.StartProcessCalls, Is.Zero);
            Assert.That(publisherCalled, Is.False);
            Assert.That(logs, Has.Some.Contains("already under seccomp"));
            backend.Dispose();
        }

        [Test]
        public void TestMissingSupervisorFails()
        {
            var native = new FakeIsolationNative();
            var backend = new LinuxSeccompBackend(defaultOptions(), native, () => supervisor_file + ".missing");

            Assert.Throws<IsolationException>(() => backend.Start());
            Assert.That(native.ApiCalls, Is.Zero);
            Assert.That(native.SocketPairCalls, Is.Zero);
        }

        [Test]
        public void TestInsufficientApiFails()
        {
            var native = new FakeIsolationNative { Api = Seccomp.API_TSYNC_AND_NOTIFY - 1 };
            var backend = createBackend(native);

            var exception = Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(exception!.Message, Does.Contain("libseccomp API"));
            Assert.That(native.SocketPairCalls, Is.Zero);
        }

        [Test]
        public void TestPolicyResolutionFailureFails()
        {
            var native = new FakeIsolationNative { FailResolve = true };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());
            Assert.That(native.SocketPairCalls, Is.Zero);
        }

        [Test]
        public void TestSocketPairFailureFails()
        {
            var native = new FakeIsolationNative { SocketPairResult = false };
            var backend = createBackend(native);

            var exception = Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(exception!.Message, Does.Contain("97"));
            Assert.That(native.StartProcessCalls, Is.Zero);
        }

        [Test]
        public void TestFcntlFailureClosesBothEnds()
        {
            var native = new FakeIsolationNative { FcntlResult = -1 };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ClosedFds, Does.Contain(native.ParentFd));
            Assert.That(native.ClosedFds, Does.Contain(native.ChildFd));
            Assert.That(native.StartProcessCalls, Is.Zero);
        }

        [Test]
        public void TestSpawnFailureClosesDescriptors()
        {
            var native = new FakeIsolationNative { StartProcessException = new InvalidOperationException("spawn failed") };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());
            Assert.That(native.ClosedFds, Does.Contain(native.ParentFd));
            Assert.That(native.ClosedFds, Does.Contain(native.ChildFd));
        }

        [Test]
        public void TestSeccompInitFailureDisposesSupervisor()
        {
            var native = new FakeIsolationNative { InitResult = IntPtr.Zero };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ReleasedContexts, Is.Empty);
            Assert.That(native.Supervisor!.Disposed, Is.True);
            Assert.That(native.ClosedFds, Does.Contain(native.ParentFd));
        }

        [Test]
        public void TestAttributeFailureReleasesContext()
        {
            var native = new FakeIsolationNative { AttrResult = -1 };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(native.AddedRules, Is.Empty);
        }

        [Test]
        public void TestRuleFailureReleasesContext()
        {
            var native = new FakeIsolationNative { RuleResult = -1 };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(native.Supervisor!.Disposed, Is.True);
        }

        [Test]
        public void TestLoadFailureReleasesContext()
        {
            var native = new FakeIsolationNative { LoadResult = -13 };
            var backend = createBackend(native);

            var exception = Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(exception!.Message, Does.Contain("13"));
            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(native.Supervisor!.Disposed, Is.True);
        }

        [Test]
        public void TestNotifyFdFailureReleasesContext()
        {
            var native = new FakeIsolationNative { NotifyFdResult = -1 };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(native.Supervisor!.Disposed, Is.True);
        }

        [Test]
        public void TestSendListenerFailureCleansUp()
        {
            var native = new FakeIsolationNative { SendFdResult = false };
            var backend = createBackend(native);

            Assert.Throws<IsolationException>(() => backend.Start());

            Assert.That(native.ClosedFds, Does.Contain(native.NotifyFdResult));
            Assert.That(native.ClosedFds, Does.Contain(native.ParentFd));
            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(native.Supervisor!.Disposed, Is.True);
        }

        [Test]
        public void TestSuccessfulStartAndDispose()
        {
            var native = new FakeIsolationNative();
            var logs = new List<string>();
            System.Threading.CancellationToken? publisherToken = null;
            var backend = createBackend(native, logs, token => publisherToken = token);

            backend.Start();

            Assert.That(native.InitCalls, Is.EqualTo(1));
            Assert.That(native.AddedRules, Is.Not.Empty);
            Assert.That(native.SendFdCalls, Is.EqualTo(1));
            Assert.That(native.ClosedFds, Does.Contain(native.ChildFd));
            Assert.That(native.ClosedFds, Does.Contain(native.NotifyFdResult));
            Assert.That(native.ClosedFds, Does.Not.Contain(native.ParentFd));
            Assert.That(publisherToken.HasValue, Is.True);
            Assert.That(publisherToken!.Value.IsCancellationRequested, Is.False);
            Assert.That(logs, Has.Some.Contains("isolation active"));
            Assert.That(native.LastStartInfo!.ArgumentList, Does.Contain("net=deny"));
            Assert.That(native.LastStartInfo.ArgumentList, Does.Contain("audit=0"));

            backend.Dispose();

            Assert.That(native.ClosedFds, Does.Contain(native.ParentFd));
            Assert.That(native.ReleasedContexts, Does.Contain(native.InitResult));
            Assert.That(publisherToken.Value.IsCancellationRequested, Is.True);
            Assert.That(native.Supervisor!.Killed, Is.True);
            Assert.That(native.Supervisor.Disposed, Is.True);

            Assert.DoesNotThrow(() => backend.Dispose());
        }
    }
}
