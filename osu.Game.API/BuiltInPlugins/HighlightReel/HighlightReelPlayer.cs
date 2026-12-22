// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Screens.Play;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    /// <summary>
    /// Plays a sequence of pre-selected highlight clips by seeking a single replay player between clips.
    /// </summary>
    internal partial class HighlightReelPlayer : ReplayPlayer, IKeyBindingHandler<GlobalAction>
    {
        private readonly HighlightReelSnapshot snapshot;
        private readonly IReadOnlyList<HighlightClip> clips;
        private readonly float mapVolume;
        private readonly float ambientVolume;
        private readonly double ambientFadeMs;
        private readonly double transitionDurationMs;
        private readonly bool showFrame;
        private readonly bool showMomentLabels;

        private double mapVolumeTarget;
        private BindableDouble? mapVolumeBindable;
        private HighlightReelAmbientTrack? ambientTrack;
        private HighlightReelOverlay? overlay;
        private AudioManager? audioManager;
        private int currentClipIndex;
        private bool hasStarted;
        private bool firstUpdate;
        private bool pendingSeek;
        private PlaybackPhase phase = PlaybackPhase.Playing;
        private double phaseStartedAt;
        private bool finishingAfterFade;
        private double fadeOutDuration;
        private double mapVolumeAtFadeStart;
        private const double seek_timeout = 15000;
        private bool exitScheduled;
        private bool cleanedUp;
        private bool finishedNotified;

        public override bool AllowUserExit => true;
        public override bool? AllowGlobalTrackControl => false;
        public override bool HideMenuCursorOnNonMouseInput => false;
        protected override bool PauseOnFocusLost => false;
        protected override bool PlayExitSound => false;

        bool IKeyBindingHandler<GlobalAction>.OnPressed(KeyBindingPressEvent<GlobalAction> e)
            => e.Action is GlobalAction.StepReplayBackward or GlobalAction.StepReplayForward
                           or GlobalAction.SeekReplayBackward or GlobalAction.SeekReplayForward
                           or GlobalAction.TogglePauseReplay or GlobalAction.FastForwardReplay;

        void IKeyBindingHandler<GlobalAction>.OnReleased(KeyBindingReleaseEvent<GlobalAction> e) { }

        public Action? Finished { get; set; }

        public int CurrentClipIndex => currentClipIndex;

        public HighlightReelOverlay? Overlay => overlay;

        internal bool IsTransitioning => !hasStarted || firstUpdate || pendingSeek || phase is not (PlaybackPhase.Playing or PlaybackPhase.Finished);

        internal double MapVolume => mapVolumeBindable?.Value ?? 0;

        internal double PlaybackTime => LoadedBeatmapSuccessfully ? GameplayClockContainer.CurrentTime : 0;

        public HighlightReelPlayer(
            HighlightReelSnapshot snapshot,
            IReadOnlyList<HighlightClip> clips,
            float mapVolume,
            float ambientVolume,
            double ambientFadeMs,
            double transitionDurationMs,
            bool showFrame,
            bool showMomentLabels)
            : base((_, _) => createPlaybackScore(snapshot), createConfiguration())
        {
            this.snapshot = snapshot;
            this.clips = clips;
            this.mapVolume = Math.Clamp(mapVolume, 0, 1);
            this.ambientVolume = Math.Clamp(ambientVolume, 0, 1);
            this.ambientFadeMs = Math.Max(1, ambientFadeMs);
            this.transitionDurationMs = Math.Max(0, transitionDurationMs);
            this.showFrame = showFrame;
            this.showMomentLabels = showMomentLabels;

            // ReplayPlayer enables the leaderboard for replay viewing; the highlight reel is a cinematic overlay.
            Configuration.ShowLeaderboard = false;
        }

        private static PlayerConfiguration createConfiguration() => new PlayerConfiguration
        {
            ShowResults = false,
            AllowPause = false,
            AllowRestart = false,
            AllowUserInteraction = false,
            ShowLeaderboard = false,
            ShowFailingOverlay = false,
            AllowSkipping = false,
            AutomaticallySkipIntro = false,
        };

        private static Score createPlaybackScore(HighlightReelSnapshot snapshot)
        {
            Score score = snapshot.Score.DeepClone();
            score.Replay.HasReceivedAllFrames = true;
            score.ScoreInfo.HealthGraph = new List<HealthValue>(snapshot.Score.ScoreInfo.HealthGraph);
            return score;
        }

        [BackgroundDependencyLoader]
        private void load(AudioManager audio)
        {
            audioManager = audio;

            if (!LoadedBeatmapSuccessfully)
                return;

            if (ambientVolume > 0)
            {
                try
                {
                    ambientTrack = new HighlightReelAmbientTrack(audio);
                    ambientTrack.Volume = 0;
                }
                catch (Exception e)
                {
                    Logger.Error(e, "Could not prepare highlight ambient audio");
                }
            }

            overlay = new HighlightReelOverlay(clips, showFrame, showMomentLabels, SkipClip, exitToResults);
            AddInternal(overlay);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (!LoadedBeatmapSuccessfully)
                return;

            mapVolumeTarget = mapVolume;
            mapVolumeBindable = new BindableDouble(0);
            GameplayClockContainer.AdjustmentsFromMods.AddAdjustment(AdjustableProperty.Volume, mapVolumeBindable);

            hideDefaultOverlays();
        }

        private void hideDefaultOverlays()
        {
            if (!LoadedBeatmapSuccessfully)
                return;

            if (HUDOverlay != null && !HUDOverlay.ShowHud.Disabled)
            {
                HUDOverlay.ShowHud.Value = false;
                HUDOverlay.ShowHud.Disabled = true;
            }

            if (BreakOverlay != null)
                BreakOverlay.Alpha = 0;

            if (ReplayOverlay != null)
            {
                ReplayOverlay.Hide();
                ReplayOverlay.Alpha = 0;
            }
        }

        protected override IReadOnlyList<Mod> GetPlaybackMods() => snapshot.Mods;

        protected override bool CheckModsAllowFailure() => false;

        protected override void PerformFail()
        {
            // Highlight clips are non-interactive playback; a replay segment must never fail out of the reel.
        }

        protected override void StartGameplay()
        {
            if (!LoadedBeatmapSuccessfully || clips.Count == 0)
            {
                base.StartGameplay();
                return;
            }

            hasStarted = true;
            currentClipIndex = 0;
            phase = PlaybackPhase.Playing;
            Beatmap.Value.Track.Stop();
            GameplayClockContainer.Reset();
            firstUpdate = true;
            overlay?.ShowClip(currentClipIndex, clips[currentClipIndex]);
            startAmbient();
        }

        protected override void Update()
        {
            base.Update();

            if (!pendingSeek || !this.IsCurrentScreen() || !hasStarted || !LoadedBeatmapSuccessfully || clips.Count == 0)
                return;

            pendingSeek = false;
            performSeek();
        }

        private void performSeek()
        {
            HighlightClip clip = clips[currentClipIndex];
            double startTime = Math.Clamp(clip.StartTime, 0, Math.Max(0, snapshot.BeatmapLength));
            GameplayClockContainer.Stop();

            // Highlight clips jump arbitrary distances. Use a non-frame-stable seek so intermediate
            // replay frames and hit objects are not processed while catching up.
            SetGameplayStartTime(startTime);

            phase = PlaybackPhase.Seeking;
            phaseStartedAt = Time.Current;
            overlay?.ShowClip(currentClipIndex, clip);
        }

        public void SkipClip()
        {
            if (!this.IsCurrentScreen() || !hasStarted || firstUpdate || phase != PlaybackPhase.Playing)
                return;

            advanceClip();
        }

        private void advanceClip()
        {
            beginFadeOut(currentClipIndex + 1 == clips.Count, Time.Current);
        }

        private void beginFadeOut(bool finishing, double now)
        {
            finishingAfterFade = finishing;
            phase = PlaybackPhase.FadingOut;
            phaseStartedAt = now;
            fadeOutDuration = finishing ? ambientFadeMs : transitionDurationMs;
            mapVolumeAtFadeStart = mapVolumeBindable?.Value ?? mapVolumeTarget;

            if (finishing)
                overlay?.ShowFinishing(fadeOutDuration);
            else
                overlay?.ShowFadingOut(fadeOutDuration);

            if (fadeOutDuration <= 0)
                completeFadeOut(now);
        }

        private void completeFadeOut(double now)
        {
            if (mapVolumeBindable != null)
                mapVolumeBindable.Value = 0;

            if (LoadedBeatmapSuccessfully)
                GameplayClockContainer.Stop();

            if (finishingAfterFade)
            {
                phase = PlaybackPhase.Finished;

                if (!exitScheduled)
                {
                    exitScheduled = true;
                    Schedule(exitToResults);
                }

                return;
            }

            currentClipIndex++;
            pendingSeek = true;
            phase = PlaybackPhase.Seeking;
            phaseStartedAt = now;
        }

        private void beginReveal(double now)
        {
            phase = PlaybackPhase.FadeIn;
            phaseStartedAt = now;

            if (mapVolumeBindable != null)
                mapVolumeBindable.Value = 0;

            GameplayClockContainer.Start();

            if (transitionDurationMs <= 0)
            {
                overlay?.RevealClip(0);

                if (mapVolumeBindable != null)
                    mapVolumeBindable.Value = mapVolumeTarget;

                phase = PlaybackPhase.Playing;
                return;
            }

            overlay?.RevealClip(transitionDurationMs);
        }

        private void startAmbient()
        {
            if (audioManager == null || ambientVolume <= 0)
                return;

            try
            {
                ambientTrack ??= new HighlightReelAmbientTrack(audioManager);
                ambientTrack.Volume = 0;
                ambientTrack.Start();
            }
            catch
            {
                ambientTrack?.Dispose();
                ambientTrack = null;
            }
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (this.IsCurrentScreen() && hasStarted && LoadedBeatmapSuccessfully && clips.Count > 0)
                updatePlayback();
        }

        private void updatePlayback()
        {
            double now = Time.Current;
            double elapsed = Math.Max(0, Clock.ElapsedFrameTime);
            IFrameStableClock stableClock = DrawableRuleset.FrameStableClock;

            if (firstUpdate)
            {
                // The first stable-clock update must consume the initial gameplay time before seeking.
                firstUpdate = false;
                pendingSeek = true;
                phase = PlaybackPhase.Seeking;
                phaseStartedAt = now;
                return;
            }

            switch (phase)
            {
                case PlaybackPhase.Finished:
                    return;

                case PlaybackPhase.FadingOut:
                    updateFadingOut(now, elapsed);
                    return;

                case PlaybackPhase.Seeking:
                    updateSeeking(now, elapsed, stableClock);
                    return;

                case PlaybackPhase.FadeIn:
                    updateFadeIn(now, elapsed, stableClock);
                    return;

                case PlaybackPhase.Playing:
                    updatePlaying(elapsed, stableClock);
                    return;
            }
        }

        private void updateFadingOut(double now, double elapsed)
        {
            double progress = fadeOutDuration <= 0 ? 1 : Math.Clamp((now - phaseStartedAt) / fadeOutDuration, 0, 1);

            if (mapVolumeBindable != null)
                mapVolumeBindable.Value = mapVolumeAtFadeStart * (1 - progress);

            updateAmbient(elapsed, 0);

            if (progress >= 1)
                completeFadeOut(now);
        }

        private void updateSeeking(double now, double elapsed, IFrameStableClock stableClock)
        {
            updateAmbient(elapsed, 0);

            if (pendingSeek)
                return;

            if (!stableClock.IsCatchingUp.Value && !stableClock.WaitingOnFrames.Value
                && Math.Abs(stableClock.CurrentTime - GameplayClockContainer.CurrentTime) < 20)
            {
                beginReveal(now);
            }
            else if (now - phaseStartedAt >= seek_timeout)
            {
                Logger.Log("Could not seek to highlight clip", level: LogLevel.Error);
                phase = PlaybackPhase.Finished;

                if (!exitScheduled)
                {
                    exitScheduled = true;
                    Schedule(exitToResults);
                }
            }
            else
                GameplayClockContainer.Stop();
        }

        private void updateFadeIn(double now, double elapsed, IFrameStableClock stableClock)
        {
            double progress = transitionDurationMs <= 0 ? 1 : Math.Clamp((now - phaseStartedAt) / transitionDurationMs, 0, 1);

            if (mapVolumeBindable != null)
                mapVolumeBindable.Value = mapVolumeTarget * progress;

            HighlightClip clip = clips[currentClipIndex];
            double currentTime = stableClock.CurrentTime;
            updateProgress(clip, currentTime);
            updateAmbient(elapsed, ambientVolume * clipIntensity(clip));

            if (progress >= 1)
            {
                if (mapVolumeBindable != null)
                    mapVolumeBindable.Value = mapVolumeTarget;

                phase = PlaybackPhase.Playing;
            }
        }

        private void updatePlaying(double elapsed, IFrameStableClock stableClock)
        {
            HighlightClip clip = clips[currentClipIndex];
            double currentTime = stableClock.CurrentTime;
            if (currentTime >= clip.EndTime)
            {
                advanceClip();
                return;
            }

            if (mapVolumeBindable != null)
                mapVolumeBindable.Value = mapVolumeTarget;

            updateProgress(clip, currentTime);
            updateAmbient(elapsed, ambientVolume * clipIntensity(clip));
        }

        private static double clipIntensity(HighlightClip clip) => 0.75 + 0.25 * Math.Clamp(clip.Rank, 0, 1);

        private void updateProgress(HighlightClip clip, double currentTime)
        {
            double progress = Math.Clamp((currentTime - clip.StartTime) / Math.Max(0.001, clip.Duration), 0, 1);
            overlay?.SetProgress(progress);
        }

        private void updateAmbient(double elapsedMs, double ambientTarget)
        {
            if (ambientTrack == null)
                return;

            double fadeMs = Math.Max(1, ambientFadeMs);
            double fraction = Math.Clamp(elapsedMs / fadeMs, 0, 1);
            double step = Math.Max(ambientVolume, 0.0001) * fraction;
            ambientTrack.Volume = moveTowards(ambientTrack.Volume, ambientTarget, step);
        }

        private static double moveTowards(double current, double target, double maxDelta)
            => current < target ? Math.Min(target, current + maxDelta) : Math.Max(target, current - maxDelta);

        private void exitToResults()
        {
            if (!this.IsCurrentScreen())
                return;

            if (LoadedBeatmapSuccessfully)
                GameplayClockContainer.Stop();

            ValidForResume = false;
            this.Exit();
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            cleanup();

            if (!finishedNotified)
            {
                finishedNotified = true;
                Finished?.Invoke();
            }

            return base.OnExiting(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
                cleanup();

            base.Dispose(isDisposing);
        }

        private void cleanup()
        {
            if (cleanedUp)
                return;

            cleanedUp = true;

            if (mapVolumeBindable != null && GameplayClockContainer != null)
                GameplayClockContainer.AdjustmentsFromMods.RemoveAdjustment(AdjustableProperty.Volume, mapVolumeBindable);

            ambientTrack?.Dispose();
            ambientTrack = null;
        }

        private enum PlaybackPhase
        {
            Playing,
            FadingOut,
            Seeking,
            FadeIn,
            Finished,
        }
    }
}
