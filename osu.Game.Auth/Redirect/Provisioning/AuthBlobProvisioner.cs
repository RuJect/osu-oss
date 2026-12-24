// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Online.Auth;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Auth.Redirect.Provisioning
{
    internal enum AuthProvisioningState
    {
        Idle,
        Downloading,
        Completed,
        Cancelled,
        Failed,
        CacheInUse,
        Disposed,
    }

    internal interface IAuthProvisioningEnvironment
    {
        bool IsLoaded { get; }

        void OnLoadComplete(Action callback);

        void RegisterProvisioner(IAuthBlobProvisioner provisioner);

        void Schedule(Action action);
    }

    internal interface IAuthProvisioningNotification
    {
        void ReportProgress(double value);

        void Complete();

        void CompleteSilently();

        void Cancel();
    }

    internal interface IAuthProvisioningNotifier
    {
        IAuthProvisioningNotification? StartProgress(Func<bool> cancelRequested);

        void PostWarning(string message);

        void PostError(string message);
    }

    internal interface IAuthProvisioningHandle : IAuthBlobProvisioner, IDisposable
    {
        void StartAutomaticDownload();
    }

    /// <summary>
    /// Fetches the official (measured) assemblies needed by the Redirect signer. Signing stays
    /// disabled while the cache is incomplete; a redownload can also be requested from settings.
    /// </summary>
    internal sealed class AuthBlobProvisioner : IAuthProvisioningHandle
    {
        private readonly Logger logger = Logger.GetLogger("auth");
        private readonly IAuthProvisioningEnvironment environment;
        private readonly IAuthProvisioningNotifier notifier;
        private readonly IAuthBlobCache files;
        private readonly object stateLock = new object();

        private DownloadOperation? activeOperation;
        private AuthProvisioningState state = AuthProvisioningState.Idle;
        private bool loaded;
        private bool autoDownloadRequested;
        private bool redownloadRequested;
        private bool pendingRestart;
        private bool disposed;

        public AuthBlobProvisioner(GameHost host, OsuGameBase game, OfficialFileCache files)
            : this(new GameEnvironment(host, game), new GameNotifier(game), files)
        {
        }

        internal AuthBlobProvisioner(IAuthProvisioningEnvironment environment, IAuthProvisioningNotifier notifier, IAuthBlobCache files)
        {
            this.environment = environment;
            this.notifier = notifier;
            this.files = files;

            loaded = environment.IsLoaded;

            if (loaded)
                register();
            else
                environment.OnLoadComplete(onLoadComplete);
        }

        internal AuthProvisioningState State
        {
            get
            {
                lock (stateLock)
                    return state;
            }
        }

        internal bool IsIdle
        {
            get
            {
                lock (stateLock)
                    return activeOperation == null && !pendingRestart && !autoDownloadRequested && !redownloadRequested;
            }
        }

        public void StartAutomaticDownload()
        {
            lock (stateLock)
            {
                if (disposed)
                    return;

                if (!loaded)
                {
                    autoDownloadRequested = true;
                    return;
                }

                if (activeOperation != null)
                    return;
            }

            startDownload(clearFirst: false);
        }

        public void Redownload()
        {
            lock (stateLock)
            {
                if (disposed)
                    return;

                if (!loaded)
                {
                    redownloadRequested = true;
                    autoDownloadRequested = false;
                    return;
                }

                if (activeOperation != null)
                {
                    pendingRestart = true;
                    activeOperation.Cancellation.Cancel();
                    return;
                }
            }

            startDownload(clearFirst: true);
        }

        private void onLoadComplete()
        {
            bool automatic;
            bool redownload;

            lock (stateLock)
            {
                if (disposed)
                    return;

                loaded = true;
                automatic = autoDownloadRequested;
                redownload = redownloadRequested;
                autoDownloadRequested = false;
                redownloadRequested = false;
            }

            register();

            if (redownload)
                startDownload(clearFirst: true);
            else if (automatic)
                startDownload(clearFirst: false);
        }

        private void register()
        {
            lock (stateLock)
            {
                if (disposed)
                    return;
            }

            environment.RegisterProvisioner(this);
        }

        private void startDownload(bool clearFirst)
        {
            DownloadOperation operation;

            lock (stateLock)
            {
                if (disposed || activeOperation != null)
                    return;

                operation = new DownloadOperation(clearFirst);
                activeOperation = operation;
                state = AuthProvisioningState.Downloading;
            }

            scheduleUi(() => operation.Notification = notifier.StartProgress(() => requestCancel(operation)));

            Task.Run(() => runOperationAsync(operation));
        }

        private async Task runOperationAsync(DownloadOperation operation)
        {
            CancellationToken token = operation.Cancellation.Token;

            try
            {
                token.ThrowIfCancellationRequested();

                if (operation.ClearFirst && !files.Clear())
                {
                    logger.Add("Cached official auth files are still in use; they will be removed on next launch.");
                    finishOperation(operation, AuthProvisioningState.CacheInUse, () =>
                    {
                        operation.Notification?.CompleteSilently();
                        notifier.PostWarning("Cached authentication files are in use and will be cleared on next launch.");
                    });
                    return;
                }

                token.ThrowIfCancellationRequested();

                var progress = new ProgressAdapter(value => reportProgress(operation, value));

                await files.DownloadAsync(progress, token).ConfigureAwait(false);

                logger.Add("Official auth files downloaded; signing will be enabled on next launch.");
                finishOperation(operation, AuthProvisioningState.Completed, () => operation.Notification?.Complete());
            }
            catch (OperationCanceledException) when (operation.Cancellation.IsCancellationRequested)
            {
                logger.Add("Official auth file download cancelled.");
                finishOperation(operation, AuthProvisioningState.Cancelled, () => operation.Notification?.Cancel());
            }
            catch (Exception e)
            {
                logger.Add($"Failed to download official auth files: {AuthLog.FormatException(e)}");
                finishOperation(operation, AuthProvisioningState.Failed, () =>
                {
                    operation.Notification?.CompleteSilently();
                    notifier.PostError("Failed to download official authentication files. Signing will remain disabled.");
                });
            }
            finally
            {
                bool restart = false;

                lock (stateLock)
                {
                    if (activeOperation == operation)
                    {
                        activeOperation = null;
                        restart = pendingRestart && !disposed;
                        pendingRestart = false;
                    }
                }

                operation.Cancellation.Dispose();

                if (restart)
                    startDownload(clearFirst: true);
            }
        }

        private void finishOperation(DownloadOperation operation, AuthProvisioningState finalState, Action uiAction)
        {
            lock (stateLock)
            {
                if (activeOperation == operation)
                    state = disposed ? AuthProvisioningState.Disposed : finalState;
            }

            scheduleUi(uiAction);
        }

        private void reportProgress(DownloadOperation operation, double value)
        {
            double clamped = Math.Clamp(value, 0, 1);

            lock (stateLock)
            {
                if (disposed || activeOperation != operation)
                    return;
            }

            scheduleUi(() => operation.Notification?.ReportProgress(clamped));
        }

        private bool requestCancel(DownloadOperation operation)
        {
            lock (stateLock)
            {
                if (activeOperation != operation || disposed)
                    return false;

                operation.Cancellation.Cancel();
                return true;
            }
        }

        private void scheduleUi(Action action)
        {
            try
            {
                environment.Schedule(() =>
                {
                    lock (stateLock)
                    {
                        if (disposed)
                            return;
                    }

                    action();
                });
            }
            catch (Exception e)
            {
                logger.Add($"Could not schedule auth provisioning update: {AuthLog.FormatException(e)}");
            }
        }

        public void Dispose()
        {
            lock (stateLock)
            {
                if (disposed)
                    return;

                disposed = true;
                state = AuthProvisioningState.Disposed;
                pendingRestart = false;
                autoDownloadRequested = false;
                redownloadRequested = false;
                activeOperation?.Cancellation.Cancel();
            }
        }

        private sealed class DownloadOperation
        {
            public readonly CancellationTokenSource Cancellation = new CancellationTokenSource();
            public readonly bool ClearFirst;
            public IAuthProvisioningNotification? Notification;

            public DownloadOperation(bool clearFirst)
            {
                ClearFirst = clearFirst;
            }
        }

        private sealed class ProgressAdapter : IProgress<double>
        {
            private readonly Action<double> report;

            public ProgressAdapter(Action<double> report)
            {
                this.report = report;
            }

            public void Report(double value) => report(value);
        }

        private sealed class GameEnvironment : IAuthProvisioningEnvironment
        {
            private readonly GameHost host;
            private readonly OsuGameBase game;

            public GameEnvironment(GameHost host, OsuGameBase game)
            {
                this.host = host;
                this.game = game;
            }

            public bool IsLoaded => game.IsLoaded;

            public void OnLoadComplete(Action callback) => game.OnLoadComplete += _ => callback();

            public void RegisterProvisioner(IAuthBlobProvisioner provisioner) => game.RegisterDependency(provisioner);

            public void Schedule(Action action) => host.UpdateThread.Scheduler.Add(action);
        }

        private sealed class GameNotifier : IAuthProvisioningNotifier
        {
            private readonly OsuGameBase game;
            private readonly Logger logger = Logger.GetLogger("auth");

            public GameNotifier(OsuGameBase game)
            {
                this.game = game;
            }

            public IAuthProvisioningNotification? StartProgress(Func<bool> cancelRequested)
            {
                INotificationOverlay? notifications = getNotifications();

                if (notifications == null)
                    return null;

                var notification = new ProgressNotification
                {
                    Text = "Downloading official authentication files…",
                    State = ProgressNotificationState.Active,
                    CompletionText = "Official authentication files downloaded. Restart the game to enable signing.",
                    CancelRequested = cancelRequested,
                };

                notifications.Post(notification);
                return new NotificationAdapter(notification);
            }

            public void PostWarning(string message) => getNotifications()?.Post(new SimpleNotification { Text = message });

            public void PostError(string message) => getNotifications()?.Post(new SimpleNotification { Text = message });

            private INotificationOverlay? getNotifications()
            {
                try
                {
                    return game.Dependencies.Get<INotificationOverlay>();
                }
                catch (Exception e)
                {
                    logger.Add($"Could not retrieve notification overlay: {AuthLog.FormatException(e)}");
                    return null;
                }
            }

            private sealed class NotificationAdapter : IAuthProvisioningNotification
            {
                private readonly ProgressNotification notification;

                public NotificationAdapter(ProgressNotification notification)
                {
                    this.notification = notification;
                }

                public void ReportProgress(double value) => notification.Progress = (float)value;

                public void Complete() => notification.State = ProgressNotificationState.Completed;

                public void CompleteSilently() => notification.CompleteSilently();

                public void Cancel() => notification.State = ProgressNotificationState.Cancelled;
            }
        }
    }
}
