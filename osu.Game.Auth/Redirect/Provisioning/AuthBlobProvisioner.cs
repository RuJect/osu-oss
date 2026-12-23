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
    /// <summary>
    /// Fetches the official (measured) assemblies needed by the Redirect signer. Signing stays
    /// disabled while the cache is incomplete; a redownload can also be requested from settings.
    /// </summary>
    internal sealed class AuthBlobProvisioner : IAuthBlobProvisioner, IDisposable
    {
        private readonly Logger logger = Logger.GetLogger("auth");

        private readonly GameHost host;
        private readonly OsuGameBase game;
        private readonly OfficialFileCache files;
        private readonly object stateLock = new object();

        private CancellationTokenSource? downloadCancellation;
        private bool loaded;
        private bool downloadRunning;
        private bool autoDownloadRequested;
        private bool redownloadRequested;
        private bool disposed;

        public AuthBlobProvisioner(GameHost host, OsuGameBase game, OfficialFileCache files)
        {
            this.host = host;
            this.game = game;
            this.files = files;

            loaded = game.IsLoaded;

            if (loaded)
                register();
            else
                game.OnLoadComplete += _ => onLoadComplete();
        }

        public void StartAutomaticDownload()
        {
            lock (stateLock)
            {
                if (!loaded)
                {
                    autoDownloadRequested = true;
                    return;
                }
            }

            startDownload(clearFirst: false);
        }

        public void Redownload()
        {
            lock (stateLock)
            {
                if (!loaded)
                {
                    redownloadRequested = true;
                    return;
                }
            }

            startDownload(clearFirst: true);
        }

        private void onLoadComplete()
        {
            if (disposed)
                return;

            bool automatic;
            bool redownload;

            lock (stateLock)
            {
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
            if (disposed)
                return;

            game.RegisterDependency<IAuthBlobProvisioner>(this);
        }

        private void startDownload(bool clearFirst)
        {
            CancellationToken token;

            lock (stateLock)
            {
                if (disposed || downloadRunning)
                    return;

                downloadRunning = true;
                downloadCancellation = new CancellationTokenSource();
                token = downloadCancellation.Token;
            }

            INotificationOverlay? notifications = null;

            try
            {
                notifications = game.Dependencies.Get<INotificationOverlay>();
            }
            catch (Exception e)
            {
                logger.Add($"Could not retrieve notification overlay: {AuthLog.FormatException(e)}");
            }

            ProgressNotification? notification = null;

            if (notifications != null)
            {
                notification = new ProgressNotification
                {
                    Text = "Downloading official authentication files…",
                    State = ProgressNotificationState.Active,
                    CompletionText = "Official authentication files downloaded. Restart the game to enable signing.",
                    CancelRequested = () =>
                    {
                        lock (stateLock)
                            downloadCancellation?.Cancel();

                        return true;
                    },
                };

                notifications.Post(notification);
            }

            var progress = new Progress<double>(value => host.UpdateThread.Scheduler.Add(() =>
            {
                if (notification != null)
                    notification.Progress = (float)value;
            }));

            Task.Run(async () =>
            {
                try
                {
                    if (clearFirst && !files.Clear())
                    {
                        logger.Add("Cached official auth files are still in use; they will be removed on next launch.");

                        host.UpdateThread.Scheduler.Add(() =>
                        {
                            notification?.CompleteSilently();
                            notifications?.Post(new SimpleNotification
                            {
                                Text = "Cached authentication files are in use and will be cleared on next launch.",
                            });
                        });

                        return;
                    }

                    await files.DownloadAsync(progress, token).ConfigureAwait(false);

                    logger.Add("Official auth files downloaded; signing will be enabled on next launch.");

                    host.UpdateThread.Scheduler.Add(() =>
                    {
                        if (notification != null)
                            notification.State = ProgressNotificationState.Completed;
                    });
                }
                catch (OperationCanceledException)
                {
                    logger.Add("Official auth file download cancelled.");

                    host.UpdateThread.Scheduler.Add(() =>
                    {
                        if (notification != null)
                            notification.State = ProgressNotificationState.Cancelled;
                    });
                }
                catch (Exception e)
                {
                    logger.Add($"Failed to download official auth files: {AuthLog.FormatException(e)}");

                    host.UpdateThread.Scheduler.Add(() =>
                    {
                        notification?.CompleteSilently();
                        notifications?.Post(new SimpleNotification
                        {
                            Text = "Failed to download official authentication files. Signing will remain disabled.",
                        });
                    });
                }
                finally
                {
                    lock (stateLock)
                    {
                        downloadRunning = false;
                        downloadCancellation?.Dispose();
                        downloadCancellation = null;
                    }
                }
            }, token);
        }

        public void Dispose()
        {
            lock (stateLock)
            {
                if (disposed)
                    return;

                disposed = true;
                downloadCancellation?.Cancel();
            }
        }
    }
}
