// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.API.Plugins;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Online;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Play;
using osuTK;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    /// <summary>Owns the download, analysis and playback of a single results action.</summary>
    internal partial class HighlightReelSession : OsuScreen
    {
        private readonly IScoreInfo requestedScore;
        private readonly HighlightReelRuntimeSettings settings;
        private readonly PluginLogger logger;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private HighlightReelSnapshot? snapshot;
        private OsuSpriteText status = null!;
        private bool downloadRequested;
        private bool cancelled;
        private bool exiting;
        private bool disposed;
        private bool started;
        private bool scanning;
        private bool played;
        private bool selectionChanged;
        private WorkingBeatmap? previousBeatmap;
        private RulesetInfo? previousRuleset;
        private IReadOnlyList<Mod>? previousMods;
        private HighlightLoader? loader;
        private Task<List<HighlightClip>>? planning;

        [Resolved]
        private ScoreManager scoreManager { get; set; } = null!;

        [Resolved]
        private ScoreModelDownloader downloader { get; set; } = null!;

        [Resolved]
        private BeatmapManager beatmapManager { get; set; } = null!;

        public override LocalisableString Title => "Highlight Reel";
        public override bool DisallowExternalBeatmapRulesetChanges => true;

        public HighlightReelSession(IScoreInfo score, HighlightReelSnapshot? snapshot, HighlightReelRuntimeSettings settings, PluginLogger logger)
        {
            requestedScore = score;
            this.snapshot = snapshot;
            this.settings = settings;
            this.logger = logger;
            FooterContent.Value = ScreenFooterContent.Argon();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    new OsuSpriteText { Text = Title, Font = OsuFont.Style.Heading1 },
                    status = new OsuSpriteText { Text = "Preparing replay…", Font = OsuFont.Style.Body },
                }
            };
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            previousBeatmap = Beatmap.Value;
            previousRuleset = Ruleset.Value;
            previousMods = Mods.Value;
            Schedule(begin);
        }

        private void begin()
        {
            if (!this.IsCurrentScreen())
                return;
            if (cancelled)
            {
                this.Exit();
                return;
            }
            if (snapshot != null)
            {
                plan(snapshot);
                return;
            }

            var tracker = new ScoreDownloadTracker(requestedScore);
            AddInternal(tracker);
            tracker.State.BindValueChanged(change => Schedule(() => downloadStateChanged(change.NewValue)), true);
        }

        private void downloadStateChanged(DownloadState state)
        {
            if (cancelled || started || !this.IsCurrentScreen())
                return;
            switch (state)
            {
                case DownloadState.NotDownloaded:
                    if (downloadRequested)
                    {
                        fail("Replay download failed.");
                        return;
                    }
                    downloadRequested = true;
                    if (downloader.GetExistingDownload(requestedScore) == null && !downloader.Download(requestedScore))
                        fail("Replay is unavailable.");
                    break;
                case DownloadState.Downloading:
                case DownloadState.Importing:
                    downloadRequested = true;
                    status.Text = "Downloading replay…";
                    break;
                case DownloadState.LocallyAvailable:
                    started = true;
                    prepareReplay();
                    break;
            }
        }

        private void prepareReplay()
        {
            try
            {
                Score? score = scoreManager.GetScore(requestedScore);
                if (score == null || score.Replay.Frames.Count == 0 || !score.Replay.HasReceivedAllFrames)
                {
                    fail("Replay contains no complete playback data.");
                    return;
                }
                if (Game is OsuGame game && !game.TryPrepareReplayScore(score))
                {
                    fail("Replay cannot be played with the current settings.");
                    return;
                }
                WorkingBeatmap working = beatmapManager.GetWorkingBeatmap(score.ScoreInfo.BeatmapInfo);
                if (working is DummyWorkingBeatmap)
                {
                    fail("The beatmap is unavailable.");
                    return;
                }
                configurePlayback(working, score.ScoreInfo);
                scanning = true;
                pushLoader(() => new HighlightReelAnalysisPlayer(score, result => snapshot = result));
            }
            catch (Exception e)
            {
                fail($"Could not prepare replay: {e.Message}");
            }
        }

        private void configurePlayback(WorkingBeatmap working, ScoreInfo score, IReadOnlyList<Mod>? mods = null)
        {
            selectionChanged = true;
            if (!ReferenceEquals(Beatmap.Value, working))
                Beatmap.Value = working;
            if (!Ruleset.Value.Equals(score.Ruleset))
                Ruleset.Value = score.Ruleset;
            Mods.Value = mods ?? score.Mods;
        }

        private void plan(HighlightReelSnapshot data)
        {
            status.Text = "Finding highlights…";
            CancellationToken token = cancellation.Token;
            planning = Task.Run(() =>
            {
                var candidates = new List<HighlightMomentCandidate>();
                foreach (IHighlightMomentDetector detector in HighlightMomentDetectors.All)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (detector.Supports(data))
                            candidates.AddRange(detector.Detect(data, token));
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        logger.Warn($"{detector.Type}: {e.Message}");
                    }
                }
                token.ThrowIfCancellationRequested();
                return HighlightClipPlanner.BuildClips(data, candidates, settings.MaxClips, settings.MinClipDuration,
                    settings.MaxClipDuration, settings.ClipPadding);
            }, token);
        }

        protected override void Update()
        {
            base.Update();
            if (cancelled || !this.IsCurrentScreen() || planning is not { IsCompleted: true } task)
                return;
            planning = null;
            try
            {
                var clips = task.GetAwaiter().GetResult();
                if (clips.Count == 0)
                {
                    fail("No highlights were found in this replay.");
                    return;
                }
                HighlightReelSnapshot data = snapshot!;
                configurePlayback(data.WorkingBeatmap, data.Score.ScoreInfo, data.Mods);
                played = true;
                pushLoader(() => new HighlightReelPlayer(data, clips, settings.MapVolume, settings.AmbientVolume,
                    settings.AmbientFadeDuration, settings.ShowFrame, settings.ShowAmbientEffects, settings.ShowMomentLabels));
            }
            catch (Exception e)
            {
                fail($"Could not create highlights: {e.Message}");
            }
        }

        private void pushLoader(Func<Player> factory)
        {
            loader = new HighlightLoader(factory);
            this.Push(loader);
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            loader = null;
            Schedule(() =>
            {
                if (!this.IsCurrentScreen())
                    return;
                if (cancelled || played || (scanning && snapshot == null))
                    this.Exit();
                else if (scanning)
                {
                    scanning = false;
                    plan(snapshot!);
                }
            });
        }

        public void Cancel()
        {
            if (exiting || disposed)
                return;
            cancelled = true;
            cancellation.Cancel();
            if (!IsLoaded)
            {
                ValidForResume = false;
                return;
            }
            if (!this.IsCurrentScreen() && loader != null && (loader.IsCurrentScreen() || loader.CurrentPlayer?.IsCurrentScreen() == true))
                this.MakeCurrent();
            if (this.IsCurrentScreen())
                this.Exit();
            else
                ValidForResume = false;
        }

        private void fail(string message)
        {
            logger.Warn(message);
            status.Text = message;
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            exiting = true;
            cancellation.Cancel();
            if (selectionChanged)
            {
                Beatmap.Value = previousBeatmap!;
                Ruleset.Value = previousRuleset!;
                Mods.Value = previousMods!;
                selectionChanged = false;
            }
            return base.OnExiting(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && !disposed)
            {
                disposed = true;
                cancellation.Cancel();
                cancellation.Dispose();
            }
            base.Dispose(isDisposing);
        }

        private partial class HighlightLoader : PlayerLoader
        {
            public HighlightLoader(Func<Player> factory)
                : base(factory)
            {
                WindowShouldBeActiveForGameplayStart = false;
            }

            protected override bool ReadyForGameplay => true;
        }
    }
}
