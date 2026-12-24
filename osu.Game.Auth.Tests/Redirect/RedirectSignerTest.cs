// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Auth.Redirect;
using osu.Game.Auth.Redirect.Provisioning;

namespace osu.Game.Auth.Tests.Redirect
{
    [TestFixture]
    public class RedirectSignerTest
    {
        private sealed class FakeCache : IOfficialAuthCache
        {
            public bool IsReady { get; set; }
            public string Directory { get; set; } = "/auth/blobs";
            public string ReleaseTag { get; set; } = "2026.1203.0-lazer";

            public bool Clear() => true;

            public Task DownloadAsync(IProgress<double>? progress, CancellationToken token) => Task.CompletedTask;
        }

        private sealed class FakeProvisioner : IAuthProvisioningHandle
        {
            public int StartAutomaticDownloadCalls;
            public int RedownloadCalls;
            public bool Disposed;
            public List<string>? DisposeOrder;

            public void StartAutomaticDownload() => StartAutomaticDownloadCalls++;

            public void Redownload() => RedownloadCalls++;

            public void Dispose()
            {
                Disposed = true;
                DisposeOrder?.Add("provisioner");
            }
        }

        private sealed class FakeEnvironmentWriter : INativeEnvironmentWriter
        {
            public readonly List<(string Name, string Value)> Sets = new List<(string, string)>();
            public Exception? Error;

            public void Set(string name, string value)
            {
                if (Error != null)
                    throw Error;

                Sets.Add((name, value));
            }
        }

        private sealed class FakeShim : IRedirectShim
        {
            public bool Result;
            public int Calls;

            public bool EnsureActive()
            {
                Calls++;
                return Result;
            }
        }

        private sealed class FakeTransplant : IDisposable
        {
            public string? Directory;
            public bool Disposed;
            public List<string>? DisposeOrder;

            public void Dispose()
            {
                Disposed = true;
                DisposeOrder?.Add("transplant");
            }
        }

        private List<string> logs = null!;
        private FakeCache cache = null!;
        private FakeProvisioner provisioner = null!;
        private FakeEnvironmentWriter environment = null!;
        private FakeShim shim = null!;

        [SetUp]
        public void SetUp()
        {
            logs = new List<string>();
            cache = new FakeCache();
            provisioner = new FakeProvisioner();
            environment = new FakeEnvironmentWriter();
            shim = new FakeShim();
        }

        private RedirectSigner create(
            Func<IOfficialAuthCache>? cacheFactory = null,
            Func<IOfficialAuthCache, IAuthProvisioningHandle>? provisionerFactory = null,
            Func<IRedirectShim>? shimFactory = null,
            Func<osu.Framework.Platform.GameHost, OsuGameBase, string, IDisposable?>? transplantFactory = null)
        {
            return new RedirectSigner(
                null!,
                null!,
                cacheFactory ?? (() => cache),
                provisionerFactory ?? (_ => provisioner),
                environment,
                shimFactory ?? (() => shim),
                transplantFactory ?? ((_, _, _) => new FakeTransplant()),
                logs.Add);
        }

        [Test]
        public void TestCacheResolutionFailureLogsSanitisedAndDisablesSigning()
        {
            int provisionerCalls = 0;

            using (create(
                       () => throw new InvalidOperationException("cannot use /home/alice/private/auth"),
                       _ =>
                       {
                           provisionerCalls++;
                           return provisioner;
                       }))
            {
            }

            Assert.That(provisionerCalls, Is.Zero);
            Assert.That(logs, Has.Some.Contains("Could not resolve auth storage"));
            Assert.That(string.Join("\n", logs), Does.Not.Contain("alice"));
        }

        [Test]
        public void TestMissingCacheStartsAutomaticDownloadWithoutIsolation()
        {
            cache.IsReady = false;
            int transplantCalls = 0;

            using (create(transplantFactory: (_, _, _) =>
                   {
                       transplantCalls++;
                       return new FakeTransplant();
                   }))
            {
                Assert.That(provisioner.StartAutomaticDownloadCalls, Is.EqualTo(1));
                Assert.That(environment.Sets, Is.Empty);
                Assert.That(shim.Calls, Is.Zero);
                Assert.That(transplantCalls, Is.Zero);
                Assert.That(logs, Has.Some.Contains(cache.ReleaseTag));
            }

            Assert.That(provisioner.Disposed, Is.True);
        }

        [Test]
        public void TestInactiveShimSkipsTransplant()
        {
            cache.IsReady = true;
            shim.Result = false;
            int transplantCalls = 0;

            using (create(transplantFactory: (_, _, _) =>
                   {
                       transplantCalls++;
                       return new FakeTransplant();
                   }))
            {
                Assert.That(environment.Sets, Is.EqualTo(new[] { (OfficialFileCache.DIR_ENV, cache.Directory) }));
                Assert.That(shim.Calls, Is.EqualTo(1));
                Assert.That(transplantCalls, Is.Zero);
                Assert.That(logs, Has.Some.Contains("not active"));
            }

            Assert.That(provisioner.Disposed, Is.True);
        }

        [Test]
        public void TestActiveShimTransplantsAndDisposesInOrder()
        {
            cache.IsReady = true;
            shim.Result = true;
            var order = new List<string>();
            provisioner.DisposeOrder = order;
            FakeTransplant? transplant = null;

            using (create(transplantFactory: (_, _, directory) =>
                   {
                       transplant = new FakeTransplant { Directory = directory, DisposeOrder = order };
                       return transplant;
                   }))
            {
                Assert.That(environment.Sets, Is.EqualTo(new[] { (OfficialFileCache.DIR_ENV, cache.Directory) }));
                Assert.That(transplant, Is.Not.Null);
                Assert.That(transplant!.Directory, Is.EqualTo(cache.Directory));
                Assert.That(logs, Has.Some.Contains("Using transplanted"));
                Assert.That(transplant.Disposed, Is.False);
            }

            Assert.That(transplant!.Disposed, Is.True);
            Assert.That(provisioner.Disposed, Is.True);
            Assert.That(order, Is.EqualTo(new[] { "transplant", "provisioner" }));
        }

        [Test]
        public void TestTransplantFailureLogsSanitisedAndStillDisposesProvisioner()
        {
            cache.IsReady = true;
            shim.Result = true;

            using (create(transplantFactory: (_, _, _) => throw new InvalidOperationException("bad module at /home/alice/private/module.dll")))
            {
                Assert.That(logs, Has.Some.Contains("Managed auth transplant failed"));
                Assert.That(string.Join("\n", logs), Does.Not.Contain("alice"));
            }

            Assert.That(provisioner.Disposed, Is.True);
        }

        [Test]
        public void TestEnvironmentWriteFailureStopsBeforeShim()
        {
            cache.IsReady = true;
            environment.Error = new InvalidOperationException("setenv failed");

            using (create())
            {
                Assert.That(shim.Calls, Is.Zero);
                Assert.That(logs, Has.Some.Contains("Managed auth transplant failed"));
            }

            Assert.That(provisioner.Disposed, Is.True);
        }
    }
}
