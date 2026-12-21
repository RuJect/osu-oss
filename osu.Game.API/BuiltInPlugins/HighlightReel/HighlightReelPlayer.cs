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
using osu.Game.Input.Bindings;
using osu.Framework.Screens;
using osu.Game.Rulesets.Scoring;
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
        private readonly bool showFrame;
        private readonly bool showAmbientEffects;
        private readonly bool showMomentLabels;

        private double mapVolumeTarget;
        private BindableDouble? mapVolumeBindable;
        private HighlightReelAmbientTrack? ambientTrack;
        private HighlightReelOverlay? overlay;
        private AudioManager? audioManager;
        private int currentClipIndex;
        private bool hasStarted;
        private bool seeking;
        private bool transitioning;
        private bool firstUpdate;
        private double phaseStartedAt;
        private const double transition_duration = 120;
        private const double seek_timeout = 15000;
        private bool finishing;
        private double finishStartedAt;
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

        public HighlightReelPlayer(
            HighlightReelSnapshot snapshot,
            IReadOnlyList<HighlightClip> clips,
            float mapVolume,
            float ambientVolume,
            double ambientFadeMs,
            bool showFrame,
            bool showAmbientEffects,
            bool showMomentLabels)
            : base((_, _) => createPlaybackScore(snapshot), createConfiguration())
        {
            this.snapshot = snapshot;
            this.clips = clips;
            this.mapVolume = Math.Clamp(mapVolume, 0, 1);
            this.ambientVolume = Math.Clamp(ambientVolume, 0, 1);
            this.ambientFadeMs = Math.Max(1, ambientFadeMs);
            this.showFrame = showFrame;
            this.showAmbientEffects = showAmbientEffects;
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

            overlay = new HighlightReelOverlay(clips, showFrame, showAmbientEffects, showMomentLabels, SkipClip, exitToResults);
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
            Beatmap.Value.Track.Stop();
            GameplayClockContainer.Reset();
            firstUpdate = true;
            overlay?.ShowClip(currentClipIndex, clips[currentClipIndex]);
            startAmbient();
        }

        private void seekClip()
        {
            HighlightClip clip = clips[currentClipIndex];
            double startTime = Math.Clamp(clip.StartTime, 0, Math.Max(0, snapshot.BeatmapLength));
            GameplayClockContainer.Stop();
            GameplayClockContainer.Seek(startTime);
            seeking = true;
            phaseStartedAt = Time.Current;
            overlay?.ShowClip(currentClipIndex, clip);
        }

        public void SkipClip()
        {
            if (!this.IsCurrentScreen() || !hasStarted || firstUpdate || seeking || transitioning || finishing)
                return;

            advanceClip();
        }

        private void advanceClip()
        {
            GameplayClockContainer.Stop();
            phaseStartedAt = Time.Current;
            if (currentClipIndex + 1 == clips.Count)
            {
                finishing = true;
                finishStartedAt = Time.Current;
                overlay?.ShowFinishing(ambientFadeMs);
                return;
            }

            transitioning = true;
            overlay?.ShowSeeking();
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
            var stableClock = DrawableRuleset.FrameStableClock;

            if (firstUpdate)
            {
                // The first stable-clock update must consume the initial gameplay time before seeking.
                firstUpdate = false;
                seekClip();
                return;
            }

            if (finishing)
            {
                updateAudio(elapsed, 0);
                if (!exitScheduled && now - finishStartedAt >= ambientFadeMs)
                {
                    exitScheduled = true;
                    Schedule(exitToResults);
                }
                return;
            }

            if (transitioning)
            {
                updateAudio(elapsed, 0);
                if (now - phaseStartedAt >= transition_duration)
                {
                    transitioning = false;
                    currentClipIndex++;
                    seekClip();
                }
                return;
            }

            if (seeking)
            {
                updateAudio(elapsed, 0);
                if (!stableClock.IsCatchingUp.Value && !stableClock.WaitingOnFrames.Value
                    && Math.Abs(stableClock.CurrentTime - GameplayClockContainer.CurrentTime) < 20)
                {
                    seeking = false;
                    GameplayClockContainer.Start();
                    overlay?.RevealClip();
                }
                else if (now - phaseStartedAt >= seek_timeout)
                {
                    Logger.Log("Could not seek to highlight clip", level: LogLevel.Error);
                    Schedule(exitToResults);
                }
                else
                    GameplayClockContainer.Stop();
                return;
            }

            HighlightClip clip = clips[currentClipIndex];
            double currentTime = stableClock.CurrentTime;
            if (currentTime >= clip.EndTime)
            {
                advanceClip();
                return;
            }

            double progress = Math.Clamp((currentTime - clip.StartTime) / Math.Max(0.001, clip.Duration), 0, 1);
            overlay?.SetProgress(progress);
            double clipIntensity = 0.75 + 0.25 * Math.Clamp(clip.Rank, 0, 1);
            updateAudio(elapsed, ambientVolume * clipIntensity);
        }

        private void updateAudio(double elapsedMs, double ambientTarget)
        {
            double fadeMs = Math.Max(1, ambientFadeMs);
            double fraction = Math.Clamp(elapsedMs / fadeMs, 0, 1);

            if (mapVolumeBindable != null)
            {
                double target = finishing || transitioning || seeking ? 0 : mapVolumeTarget;
                double step = Math.Max(mapVolumeTarget, 0.0001) * fraction;
                mapVolumeBindable.Value = moveTowards(mapVolumeBindable.Value, target, step);
            }

            if (ambientTrack != null)
            {
                double step = Math.Max(ambientVolume, 0.0001) * fraction;
                ambientTrack.Volume = moveTowards(ambientTrack.Volume, ambientTarget, step);
            }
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
    }
}
