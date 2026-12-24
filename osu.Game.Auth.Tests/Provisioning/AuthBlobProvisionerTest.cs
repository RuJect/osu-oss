// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Provisioning;
using osu.Game.Online.Auth;

namespace osu.Game.Auth.Tests.Provisioning
{
    [TestFixture]
    public class AuthBlobProvisionerTest
    {
        private const int timeout = 5000;

        private static void waitUntil(Func<bool> condition, string? message = null)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeout);

            while (DateTime.UtcNow < deadline)
            {
                if (condition())
                    return;

                Thread.Sleep(5);
            }

            Assert.That(condition(), Is.True, message ?? "condition was not met before timeout");
        }

        private sealed class FakeEnvironment : IAuthProvisioningEnvironment
        {
            private readonly ConcurrentQueue<Action> scheduled = new ConcurrentQueue<Action>();
            private Action? onLoadComplete;

            public bool IsLoaded { get; set; }
            public IAuthBlobProvisioner? Registered { get; private set; }
            public int RegisterThreadId { get; private set; } = -1;
            public int ScheduleThreadId { get; private set; } = -1;
            public int PumpThreadId { get; private set; } = -1;
            public int ScheduledCount;

            public void OnLoadComplete(Action callback) => onLoadComplete = callback;

            public void CompleteLoad()
            {
                IsLoaded = true;
                onLoadComplete?.Invoke();
            }

            public void RegisterProvisioner(IAuthBlobProvisioner provisioner)
            {
                RegisterThreadId = Environment.CurrentManagedThreadId;
                Registered = provisioner;
            }

            public void Schedule(Action action)
            {
                ScheduleThreadId = Environment.CurrentManagedThreadId;
                Interlocked.Increment(ref ScheduledCount);
                scheduled.Enqueue(action);
            }

            public bool HasScheduled => !scheduled.IsEmpty;

            public void Pump()
            {
                PumpThreadId = Environment.CurrentManagedThreadId;

                while (scheduled.TryDequeue(out Action? action))
                    action();
            }
        }

        private sealed class FakeNotification : IAuthProvisioningNotification
        {
            private readonly FakeNotifier owner;

            public FakeNotification(FakeNotifier owner)
            {
                this.owner = owner;
            }

            public readonly List<double> Progress = new List<double>();
            public readonly List<int> ProgressThreadIds = new List<int>();
            public readonly List<int> CompletionThreadIds = new List<int>();
            public int CompleteCalls;
            public int CompleteSilentlyCalls;
            public int CancelCalls;

            public void ReportProgress(double value)
            {
                Progress.Add(value);
                ProgressThreadIds.Add(Environment.CurrentManagedThreadId);
            }

            public void Complete()
            {
                CompleteCalls++;
                CompletionThreadIds.Add(Environment.CurrentManagedThreadId);
            }

            public void CompleteSilently()
            {
                CompleteSilentlyCalls++;
                CompletionThreadIds.Add(Environment.CurrentManagedThreadId);
            }

            public void Cancel()
            {
                CancelCalls++;
                CompletionThreadIds.Add(Environment.CurrentManagedThreadId);
            }
        }

        private sealed class FakeNotifier : IAuthProvisioningNotifier
        {
            public bool ReturnNullNotification;
            public readonly List<FakeNotification> Notifications = new List<FakeNotification>();
            public readonly List<Func<bool>> CancelCallbacks = new List<Func<bool>>();
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Errors = new List<string>();
            public readonly List<int> ThreadIds = new List<int>();

            public IAuthProvisioningNotification? StartProgress(Func<bool> cancelRequested)
            {
                ThreadIds.Add(Environment.CurrentManagedThreadId);
                CancelCallbacks.Add(cancelRequested);

                if (ReturnNullNotification)
                    return null;

                var notification = new FakeNotification(this);
                Notifications.Add(notification);
                return notification;
            }

            public void PostWarning(string message)
            {
                Warnings.Add(message);
                ThreadIds.Add(Environment.CurrentManagedThreadId);
            }

            public void PostError(string message)
            {
                Errors.Add(message);
                ThreadIds.Add(Environment.CurrentManagedThreadId);
            }
        }

        private sealed class FakeCache : IAuthBlobCache
        {
            private readonly Func<IProgress<double>?, CancellationToken, Task> handler;

            public FakeCache(Func<IProgress<double>?, CancellationToken, Task>? handler = null)
            {
                this.handler = handler ?? ((progress, token) =>
                {
                    progress?.Report(1);
                    return Task.CompletedTask;
                });
            }

            public bool ClearResult = true;
            public int ClearCalls;
            public int DownloadCalls;
            public bool IsReady { get; set; }

            public bool Clear()
            {
                ClearCalls++;
                return ClearResult;
            }

            public Task DownloadAsync(IProgress<double>? progress, CancellationToken token)
            {
                DownloadCalls++;
                return handler(progress, token);
            }
        }

        private static (FakeEnvironment Environment, FakeNotifier Notifier, FakeCache Cache, AuthBlobProvisioner Provisioner) create(
            FakeCache? cache = null,
            bool loaded = true,
            bool returnNullNotification = false)
        {
            var environment = new FakeEnvironment { IsLoaded = loaded };
            var notifier = new FakeNotifier { ReturnNullNotification = returnNullNotification };
            cache ??= new FakeCache();
            var provisioner = new AuthBlobProvisioner(environment, notifier, cache);
            return (environment, notifier, cache, provisioner);
        }

        [Test]
        public void TestConstructorRegistersOnlyWhenLoaded()
        {
            var deferred = create(loaded: false);
            Assert.That(deferred.Environment.Registered, Is.Null);

            var loaded = create(loaded: true);
            Assert.That(loaded.Environment.Registered, Is.SameAs(loaded.Provisioner));
        }

        [Test]
        public void TestAutomaticDownloadIsDeferredUntilLoadCompletes()
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cache = new FakeCache(async (_, _) =>
            {
                started.TrySetResult();
                await release.Task.ConfigureAwait(false);
            });

            var (environment, notifier, _, provisioner) = create(cache, loaded: false);

            provisioner.StartAutomaticDownload();

            Assert.That(cache.DownloadCalls, Is.Zero);
            Assert.That(environment.Registered, Is.Null);

            environment.CompleteLoad();

            Assert.That(environment.Registered, Is.SameAs(provisioner));
            Assert.That(started.Task.Wait(timeout), Is.True);

            environment.Pump();
            Assert.That(notifier.Notifications, Has.Count.EqualTo(1));

            release.SetResult();
            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);

            environment.Pump();

            Assert.That(cache.ClearCalls, Is.Zero);
            Assert.That(cache.DownloadCalls, Is.EqualTo(1));
            Assert.That(notifier.Notifications[0].CompleteCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestRedownloadBeforeLoadTakesPriorityAndClearsCache()
        {
            var cache = new FakeCache();
            var (environment, _, _, provisioner) = create(cache, loaded: false);

            provisioner.StartAutomaticDownload();
            provisioner.Redownload();
            environment.CompleteLoad();

            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(cache.ClearCalls, Is.EqualTo(1));
            Assert.That(cache.DownloadCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestProgressAndCompletionAreDeliveredOnUiThread()
        {
            var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cache = new FakeCache(async (progress, token) =>
            {
                progress?.Report(0.25);
                progress?.Report(2.0);
                reported.TrySetResult();
                await release.Task.ConfigureAwait(false);
                progress?.Report(-1.0);
            });

            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.StartAutomaticDownload();
            Assert.That(reported.Task.Wait(timeout), Is.True);

            waitUntil(() => environment.ScheduledCount >= 3);

            // Before the UI scheduler runs, no notification callbacks may have reached the notifier.
            Assert.That(notifier.Notifications, Is.Empty);
            Assert.That(environment.ScheduleThreadId, Is.Not.EqualTo(environment.PumpThreadId));
            Assert.That(environment.ScheduleThreadId, Is.Not.EqualTo(Environment.CurrentManagedThreadId));

            environment.Pump();
            Assert.That(notifier.Notifications, Has.Count.EqualTo(1));

            FakeNotification notification = notifier.Notifications[0];
            Assert.That(notification.Progress, Is.EqualTo(new[] { 0.25, 1.0 }));
            Assert.That(notification.ProgressThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(notifier.ThreadIds[0], Is.EqualTo(Environment.CurrentManagedThreadId));

            release.SetResult();
            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);

            environment.Pump();

            Assert.That(notification.Progress, Is.EqualTo(new[] { 0.25, 1.0, 0.0 }));
            Assert.That(notification.ProgressThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(notification.CompleteCalls, Is.EqualTo(1));
            Assert.That(notification.CompletionThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
        }

        [Test]
        public void TestCancelFromNotificationClearsStatusAndAllowsImmediateRetry()
        {
            int attempts = 0;
            var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var cache = new FakeCache(async (_, token) =>
            {
                int attempt = Interlocked.Increment(ref attempts);

                if (attempt == 1)
                {
                    firstStarted.TrySetResult();
                    await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                }
            });

            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.StartAutomaticDownload();
            Assert.That(firstStarted.Task.Wait(timeout), Is.True);

            environment.Pump();
            Assert.That(notifier.CancelCallbacks, Has.Count.EqualTo(1));

            bool accepted = notifier.CancelCallbacks[0]();
            Assert.That(accepted, Is.True);

            waitUntil(() => provisioner.State == AuthProvisioningState.Cancelled && provisioner.IsIdle);
            environment.Pump();

            Assert.That(provisioner.State, Is.EqualTo(AuthProvisioningState.Cancelled));
            Assert.That(notifier.Notifications[0].CancelCalls, Is.EqualTo(1));
            Assert.That(notifier.Notifications[0].CompletionThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(provisioner.IsIdle, Is.True);

            // A retry must be accepted right after cancellation settles.
            provisioner.Redownload();

            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(cache.ClearCalls, Is.EqualTo(1));
            Assert.That(cache.DownloadCalls, Is.EqualTo(2));
            Assert.That(notifier.Notifications, Has.Count.EqualTo(2));
            Assert.That(notifier.Notifications[1].CompleteCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestRedownloadDuringActiveDownloadRestartsCleanly()
        {
            int attempts = 0;
            var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var cache = new FakeCache(async (progress, token) =>
            {
                int attempt = Interlocked.Increment(ref attempts);

                if (attempt == 1)
                {
                    firstStarted.TrySetResult();
                    await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    return;
                }

                progress?.Report(0.5);
                secondFinished.TrySetResult();
            });

            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.StartAutomaticDownload();
            Assert.That(firstStarted.Task.Wait(timeout), Is.True);

            environment.Pump();
            Assert.That(notifier.Notifications, Has.Count.EqualTo(1));

            provisioner.Redownload();

            Assert.That(secondFinished.Task.Wait(timeout), Is.True);
            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(cache.ClearCalls, Is.EqualTo(1));
            Assert.That(cache.DownloadCalls, Is.EqualTo(2));
            Assert.That(notifier.Notifications, Has.Count.EqualTo(2));
            Assert.That(notifier.Notifications[0].CancelCalls, Is.EqualTo(1));
            Assert.That(notifier.Notifications[1].CompleteCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestFailureDeliversErrorOnUiThreadAndAllowsRetry()
        {
            int attempts = 0;
            var cache = new FakeCache((_, _) =>
            {
                if (Interlocked.Increment(ref attempts) == 1)
                    throw new InvalidOperationException("download failed");

                return Task.CompletedTask;
            });

            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.StartAutomaticDownload();
            waitUntil(() => provisioner.State == AuthProvisioningState.Failed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(notifier.Errors, Has.Count.EqualTo(1));
            Assert.That(notifier.ThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(notifier.Notifications[0].CompleteSilentlyCalls, Is.EqualTo(1));
            Assert.That(notifier.Notifications[0].CompletionThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));

            provisioner.StartAutomaticDownload();
            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(notifier.Notifications[1].CompleteCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestCacheInUsePostsWarningAndSkipsDownload()
        {
            var cache = new FakeCache { ClearResult = false };
            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.Redownload();

            waitUntil(() => provisioner.State == AuthProvisioningState.CacheInUse && provisioner.IsIdle);
            environment.Pump();

            Assert.That(cache.ClearCalls, Is.EqualTo(1));
            Assert.That(cache.DownloadCalls, Is.Zero);
            Assert.That(notifier.Warnings, Has.Count.EqualTo(1));
            Assert.That(notifier.ThreadIds, Has.All.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(notifier.Notifications[0].CompleteSilentlyCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestNullNotificationDoesNotBlockDownloadState()
        {
            var cache = new FakeCache();
            var (environment, notifier, _, provisioner) = create(cache, returnNullNotification: true);

            provisioner.StartAutomaticDownload();
            waitUntil(() => provisioner.State == AuthProvisioningState.Completed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(cache.DownloadCalls, Is.EqualTo(1));
            Assert.That(notifier.Notifications, Is.Empty);
        }

        [Test]
        public void TestDisposeCancelsActiveDownloadAndIgnoresFurtherRequests()
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cache = new FakeCache(async (_, token) =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            });

            var (environment, notifier, _, provisioner) = create(cache);

            provisioner.StartAutomaticDownload();
            Assert.That(started.Task.Wait(timeout), Is.True);

            provisioner.Dispose();
            provisioner.Dispose();
            provisioner.Redownload();
            provisioner.StartAutomaticDownload();

            waitUntil(() => provisioner.State == AuthProvisioningState.Disposed && provisioner.IsIdle);
            environment.Pump();

            Assert.That(cache.DownloadCalls, Is.EqualTo(1));
            Assert.That(cache.ClearCalls, Is.Zero);
            Assert.That(notifier.Notifications, Is.Empty);
            Assert.That(notifier.Errors, Is.Empty);
            Assert.That(notifier.Warnings, Is.Empty);
        }
    }
}
