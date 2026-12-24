// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Provisioning;
using osu.Game.Testing;

namespace osu.Game.Auth.Tests.Provisioning
{
    [TestFixture]
    public class OfficialFileCacheTest
    {
        private TemporarySpecialStorage storage = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporarySpecialStorage("official-file-cache-test");
        }

        [TearDown]
        public void TearDown()
        {
            storage.Dispose();
        }

        private OfficialFileCache createCache(
            Func<string, string, IProgress<double>?, CancellationToken, Task> prepare,
            IAuthProcessRunner? processRunner = null)
            => new OfficialFileCache(storage, "2026.1203.0", false, prepare, processRunner);

        private static void writeAll(string payloadDirectory, string contentPrefix)
        {
            Directory.CreateDirectory(payloadDirectory);

            foreach (string name in OfficialFileCache.CachedFileNames)
                File.WriteAllText(Path.Combine(payloadDirectory, name), contentPrefix + ":" + name);
        }

        private static void writePartial(string payloadDirectory)
        {
            Directory.CreateDirectory(payloadDirectory);
            File.WriteAllText(Path.Combine(payloadDirectory, OfficialFileCache.CachedFileNames[0]), "partial");
        }

        private static string cachedPath(OfficialFileCache cache, string name) => Path.Combine(cache.Directory, name);

        [Test]
        public async Task TestDownloadPublishesReadyCacheAndCleansStaging()
        {
            string? workDirectory = null;
            var progress = new RecordingProgress();

            var cache = createCache((work, payload, p, token) =>
            {
                workDirectory = work;
                writeAll(payload, "v1");
                p?.Report(0.5);
                return Task.CompletedTask;
            });

            await cache.DownloadAsync(progress, CancellationToken.None).ConfigureAwait(false);

            Assert.That(cache.IsReady, Is.True);
            Assert.That(workDirectory, Is.Not.Null);
            Assert.That(Directory.Exists(workDirectory), Is.False);
            Assert.That(File.Exists(cachedPath(cache, ".version")), Is.True);
            Assert.That(progress.Values, Is.Not.Empty);
            Assert.That(progress.Values, Has.All.InRange(0, 1));
            Assert.That(progress.Values, Has.Some.EqualTo(1));

            foreach (string name in OfficialFileCache.CachedFileNames)
                Assert.That(File.ReadAllText(cachedPath(cache, name)), Is.EqualTo("v1:" + name));
        }

        [Test]
        public async Task TestCorruptCachedFileIsNotReadyAndRedownloadRepairs()
        {
            int version = 0;

            var cache = createCache((_, payload, _, _) =>
            {
                version++;
                writeAll(payload, "v" + version);
                return Task.CompletedTask;
            });

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);
            Assert.That(cache.IsReady, Is.True);

            string corruptedPath = cachedPath(cache, OfficialFileCache.CachedFileNames[0]);
            string original = File.ReadAllText(corruptedPath);
            string sameLengthCorruption = new string('x', original.Length);
            File.WriteAllText(corruptedPath, sameLengthCorruption);

            Assert.That(cache.IsReady, Is.False);

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);

            Assert.That(cache.IsReady, Is.True);
            Assert.That(File.ReadAllText(corruptedPath), Is.EqualTo("v2:" + OfficialFileCache.CachedFileNames[0]));
        }

        [Test]
        public async Task TestCorruptManifestVariantsAreNotReady()
        {
            var cache = createCache((_, payload, _, _) =>
            {
                writeAll(payload, "ok");
                return Task.CompletedTask;
            });

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);
            Assert.That(cache.IsReady, Is.True);

            string markerPath = cachedPath(cache, ".version");
            string validMarker = File.ReadAllText(markerPath);

            string[] corruptMarkers =
            {
                string.Empty,
                "not-a-manifest",
                "authblobs-v1\n",
                "authblobs-v1\nwrong-release\n",
                validMarker.Replace("\t", " "),
                validMarker + "extra\t1\t00\n",
            };

            foreach (string marker in corruptMarkers)
            {
                File.WriteAllText(markerPath, marker);
                Assert.That(cache.IsReady, Is.False, marker);
            }

            File.WriteAllText(markerPath, validMarker);
            File.Delete(cachedPath(cache, OfficialFileCache.CachedFileNames[0]));
            Assert.That(cache.IsReady, Is.False);
        }

        [Test]
        public async Task TestCancelCleansStagingAndAllowsImmediateRetry()
        {
            int attempts = 0;
            var workDirectories = new List<string>();
            var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var cache = createCache(async (work, payload, progress, token) =>
            {
                attempts++;
                workDirectories.Add(work);

                if (attempts == 1)
                {
                    writePartial(payload);
                    progress?.Report(0.2);
                    downloadStarted.SetResult();
                    await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    return;
                }

                writeAll(payload, "retry");
                progress?.Report(0.6);
                await Task.Yield();
            });

            using var cancellation = new CancellationTokenSource();
            Task first = cache.DownloadAsync(null, cancellation.Token);

            await downloadStarted.Task.ConfigureAwait(false);
            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(() => first);
            Assert.That(cache.IsReady, Is.False);
            Assert.That(workDirectories.All(directory => !Directory.Exists(directory)), Is.True);
            Assert.That(File.Exists(cachedPath(cache, ".version")), Is.False);

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(cache.IsReady, Is.True);
            Assert.That(workDirectories.All(directory => !Directory.Exists(directory)), Is.True);
        }

        [Test]
        public async Task TestFailureCleansStagingAndAllowsRetry()
        {
            int attempts = 0;
            var workDirectories = new List<string>();

            var cache = createCache((work, payload, _, _) =>
            {
                attempts++;
                workDirectories.Add(work);

                if (attempts == 1)
                {
                    writePartial(payload);
                    throw new InvalidOperationException("download failed");
                }

                writeAll(payload, "retry");
                return Task.CompletedTask;
            });

            Assert.ThrowsAsync<InvalidOperationException>(() => cache.DownloadAsync(null, CancellationToken.None));

            Assert.That(cache.IsReady, Is.False);
            Assert.That(File.Exists(cachedPath(cache, ".version")), Is.False);
            Assert.That(workDirectories.All(directory => !Directory.Exists(directory)), Is.True);

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(cache.IsReady, Is.True);
            Assert.That(workDirectories.All(directory => !Directory.Exists(directory)), Is.True);
        }

        [Test]
        public async Task TestMissingOrEmptyPreparedFileDoesNotPublish()
        {
            string? workDirectory = null;
            var missingCache = createCache((work, payload, _, _) =>
            {
                workDirectory = work;
                writeAll(payload, "v1");
                File.Delete(Path.Combine(payload, OfficialFileCache.CachedFileNames[0]));
                return Task.CompletedTask;
            });

            Assert.ThrowsAsync<FileNotFoundException>(() => missingCache.DownloadAsync(null, CancellationToken.None));
            Assert.That(missingCache.IsReady, Is.False);
            Assert.That(workDirectory, Is.Not.Null);
            Assert.That(Directory.Exists(workDirectory), Is.False);

            var emptyCache = createCache((_, payload, _, _) =>
            {
                writeAll(payload, "v1");
                File.WriteAllText(Path.Combine(payload, OfficialFileCache.CachedFileNames[0]), string.Empty);
                return Task.CompletedTask;
            });

            Assert.ThrowsAsync<InvalidDataException>(() => emptyCache.DownloadAsync(null, CancellationToken.None));
            Assert.That(emptyCache.IsReady, Is.False);
        }

        [Test]
        public async Task TestConcurrentDownloadsSerializeAndPublishOnce()
        {
            int active = 0;
            int maxActive = 0;
            int calls = 0;
            var workDirectories = new List<string>();
            var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var cache = createCache(async (work, payload, progress, _) =>
            {
                calls++;
                workDirectories.Add(work);

                int current = Interlocked.Increment(ref active);
                maxActive = Math.Max(maxActive, current);

                try
                {
                    if (calls == 1)
                    {
                        writePartial(payload);
                        firstStarted.SetResult();
                        await releaseFirst.Task.ConfigureAwait(false);
                    }

                    writeAll(payload, "concurrent");
                    progress?.Report(0.5);
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            });

            Task first = cache.DownloadAsync(null, CancellationToken.None);
            await firstStarted.Task.ConfigureAwait(false);

            Task second = cache.DownloadAsync(null, CancellationToken.None);
            await Task.Delay(50).ConfigureAwait(false);

            Assert.That(calls, Is.EqualTo(1));
            releaseFirst.SetResult();

            await Task.WhenAll(first, second).ConfigureAwait(false);

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(maxActive, Is.EqualTo(1));
            Assert.That(cache.IsReady, Is.True);
            Assert.That(workDirectories.All(directory => !Directory.Exists(directory)), Is.True);
        }

        [Test]
        public async Task TestRedownloadMarkerBlocksReadyAndIsClearedByDownload()
        {
            var cache = createCache((_, payload, _, _) =>
            {
                writeAll(payload, "fresh");
                return Task.CompletedTask;
            });

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);
            Assert.That(cache.IsReady, Is.True);

            File.WriteAllText(cachedPath(cache, ".redownload"), "2026.1203.0-lazer");
            Assert.That(cache.IsReady, Is.False);

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);

            Assert.That(cache.IsReady, Is.True);
            Assert.That(File.Exists(cachedPath(cache, ".redownload")), Is.False);
        }

        [Test]
        public async Task TestClearRemovesCache()
        {
            var cache = createCache((_, payload, _, _) =>
            {
                writeAll(payload, "v1");
                return Task.CompletedTask;
            });

            await cache.DownloadAsync(null, CancellationToken.None).ConfigureAwait(false);
            Assert.That(cache.IsReady, Is.True);

            Assert.That(cache.Clear(), Is.True);
            Assert.That(cache.IsReady, Is.False);
            Assert.That(File.Exists(cachedPath(cache, ".version")), Is.False);

            foreach (string name in OfficialFileCache.CachedFileNames)
                Assert.That(File.Exists(cachedPath(cache, name)), Is.False);
        }

        private sealed class FakeProcessHandle : IAuthProcessHandle
        {
            public bool HasExited { get; set; }
            public int ExitCode { get; set; }
            public bool WaitIndefinitely;
            public bool Killed;
            public bool KillTree;
            public bool Disposed;

            public Task WaitForExitAsync(CancellationToken token)
            {
                if (WaitIndefinitely)
                    return Task.Delay(Timeout.Infinite, token);

                HasExited = true;
                return Task.CompletedTask;
            }

            public void Kill(bool entireProcessTree)
            {
                Killed = true;
                KillTree = entireProcessTree;
                HasExited = true;
            }

            public void Dispose() => Disposed = true;
        }

        private sealed class FakeProcessRunner : IAuthProcessRunner
        {
            public FakeProcessHandle? NextProcess = new FakeProcessHandle();
            public ProcessStartInfo? LastStartInfo;

            public IAuthProcessHandle? Start(ProcessStartInfo startInfo)
            {
                LastStartInfo = startInfo;
                return NextProcess;
            }
        }

        [Test]
        public async Task TestExtractAppImageRunsProcessWithExpectedArguments()
        {
            var runner = new FakeProcessRunner();
            var cache = createCache((_, _, _, _) => Task.CompletedTask, runner);

            await cache.ExtractAppImageAsync("/cache/osu.AppImage", "/work/extract", "osu.Game.dll", CancellationToken.None).ConfigureAwait(false);

            Assert.That(runner.LastStartInfo, Is.Not.Null);
            Assert.That(runner.LastStartInfo!.FileName, Is.EqualTo("/cache/osu.AppImage"));
            Assert.That(runner.LastStartInfo.WorkingDirectory, Is.EqualTo("/work/extract"));
            Assert.That(runner.LastStartInfo.ArgumentList, Is.EqualTo(new[] { "--appimage-extract", "usr/bin/osu.Game.dll" }));
            Assert.That(runner.NextProcess!.Disposed, Is.True);
        }

        [Test]
        public void TestExtractAppImageNonZeroExitFailsWithoutLeakingPath()
        {
            var runner = new FakeProcessRunner
            {
                NextProcess = new FakeProcessHandle { ExitCode = 7 },
            };
            var cache = createCache((_, _, _, _) => Task.CompletedTask, runner);

            InvalidOperationException? exception = Assert.ThrowsAsync<InvalidOperationException>(() =>
                cache.ExtractAppImageAsync("/cache/osu.AppImage", "/work/extract", "osu.Game.dll", CancellationToken.None));

            Assert.That(exception!.Message, Does.Contain("exit code 7"));
            Assert.That(exception.Message, Does.Contain("osu.Game.dll"));
            Assert.That(runner.NextProcess!.Disposed, Is.True);
        }

        [Test]
        public void TestExtractAppImageMissingProcessFails()
        {
            var runner = new FakeProcessRunner { NextProcess = null };
            var cache = createCache((_, _, _, _) => Task.CompletedTask, runner);

            Assert.ThrowsAsync<InvalidOperationException>(() =>
                cache.ExtractAppImageAsync("/cache/osu.AppImage", "/work/extract", "osu.Game.dll", CancellationToken.None));
        }

        [Test]
        public void TestExtractAppImageCancellationKillsProcess()
        {
            var runner = new FakeProcessRunner
            {
                NextProcess = new FakeProcessHandle { WaitIndefinitely = true },
            };
            var cache = createCache((_, _, _, _) => Task.CompletedTask, runner);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(() =>
                cache.ExtractAppImageAsync("/cache/osu.AppImage", "/work/extract", "osu.Game.dll", cancellation.Token));

            Assert.That(runner.NextProcess!.Killed, Is.True);
            Assert.That(runner.NextProcess.KillTree, Is.True);
            Assert.That(runner.NextProcess.Disposed, Is.True);
        }

        private sealed class RecordingProgress : IProgress<double>
        {
            private readonly object sync = new object();
            public List<double> Values { get; } = new List<double>();

            public void Report(double value)
            {
                lock (sync)
                    Values.Add(value);
            }
        }
    }
}
