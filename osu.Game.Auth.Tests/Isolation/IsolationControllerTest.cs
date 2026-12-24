// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class IsolationControllerTest
    {
        private static IsolationOptions defaultOptions() => IsolationOptions.FromEnvironment(_ => null);

        private sealed class FakeBackend : IIsolationBackend
        {
            public Exception? StartException;
            public int StartCalls;
            public int DisposeCalls;

            public void Start()
            {
                StartCalls++;

                if (StartException != null)
                    throw StartException;
            }

            public void Dispose() => DisposeCalls++;
        }

        [Test]
        public void TestDisabledDoesNotCreateBackend()
        {
            int factoryCalls = 0;
            var logs = new List<string>();
            var controller = new IsolationController(
                _ =>
                {
                    factoryCalls++;
                    return new FakeBackend();
                },
                () => true,
                logs.Add);

            using IDisposable? started = controller.Start(IsolationOptions.FromEnvironment(name => name == "AUTHISOLATE" ? "0" : null));

            Assert.That(started, Is.Null);
            Assert.That(factoryCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("disabled"));
        }

        [Test]
        public void TestUnsupportedPlatformReturnsNull()
        {
            int factoryCalls = 0;
            var logs = new List<string>();
            var controller = new IsolationController(
                _ =>
                {
                    factoryCalls++;
                    return new FakeBackend();
                },
                () => false,
                logs.Add);

            using IDisposable? started = controller.Start(defaultOptions());

            Assert.That(started, Is.Null);
            Assert.That(factoryCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("not available"));
        }

        [Test]
        public void TestSuccessfulStartReturnsBackend()
        {
            var backend = new FakeBackend();
            var logs = new List<string>();
            var controller = new IsolationController(_ => backend, () => true, logs.Add);

            IDisposable? started = controller.Start(defaultOptions());

            Assert.That(started, Is.SameAs(backend));
            Assert.That(backend.StartCalls, Is.EqualTo(1));
            Assert.That(backend.DisposeCalls, Is.Zero);

            started!.Dispose();
            Assert.That(backend.DisposeCalls, Is.EqualTo(1));
            Assert.That(logs, Is.Empty);
        }

        [Test]
        public void TestEnforceFailureThrowsAndDisposesBackend()
        {
            var backend = new FakeBackend { StartException = new InvalidOperationException("boom") };
            var logs = new List<string>();
            var controller = new IsolationController(_ => backend, () => true, logs.Add);

            Assert.Throws<IsolationException>(() => controller.Start(defaultOptions()));

            Assert.That(backend.StartCalls, Is.EqualTo(1));
            Assert.That(backend.DisposeCalls, Is.EqualTo(1));
            Assert.That(logs, Has.Some.Contains("setup failed"));
        }

        [Test]
        public void TestFactoryFailureThrowsInEnforceMode()
        {
            var logs = new List<string>();
            var controller = new IsolationController(
                _ => throw new InvalidOperationException("factory failed"),
                () => true,
                logs.Add);

            Assert.Throws<IsolationException>(() => controller.Start(defaultOptions()));
            Assert.That(logs, Has.Some.Contains("setup failed"));
        }

        [Test]
        public void TestAuditFailureReturnsNull()
        {
            var backend = new FakeBackend { StartException = new InvalidOperationException("boom") };
            var logs = new List<string>();
            var controller = new IsolationController(_ => backend, () => true, logs.Add);

            using IDisposable? started = controller.Start(IsolationOptions.FromEnvironment(name => name == "AUTHISOLATE" ? "audit" : null));

            Assert.That(started, Is.Null);
            Assert.That(backend.DisposeCalls, Is.EqualTo(1));
            Assert.That(logs, Has.Some.Contains("setup failed"));
        }

        [Test]
        public void TestFailureLogRedactsSecrets()
        {
            const string canary = "token-canary-3f5c7d";
            var backend = new FakeBackend { StartException = new InvalidOperationException($"Authorization: Bearer {canary} failed at /home/alice/private/file") };
            var logs = new List<string>();
            var controller = new IsolationController(_ => backend, () => true, logs.Add);

            Assert.Throws<IsolationException>(() => controller.Start(defaultOptions()));

            string combined = string.Join("\n", logs);
            Assert.That(combined, Does.Not.Contain(canary));
            Assert.That(combined, Does.Not.Contain("alice"));
        }
    }
}
