// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Framework.Timing;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Scoring;
using osu.Game.Screens.Play;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    /// <summary>
    /// Drives the normal ruleset's replay inputs through its frame-stable clock, without playing
    /// the song or emitting hitsounds. The framework limits catch-up work per update.
    /// </summary>
    internal partial class HighlightReelAnalysisPlayer : ReplayPlayer, ISamplePlaybackDisabler, IKeyBindingHandler<GlobalAction>
    {
        private const double judgement_tail = 2000;
        private const double stall_timeout = 15000;
        private readonly Score originalScore;
        private readonly Action<HighlightReelSnapshot?> completed;
        private readonly BindableBool samplesDisabled = new BindableBool(true);
        private HighlightReelAnalysisOverlay? overlay;
        private HighlightReelSnapshot? result;
        private bool started;
        private bool seekRequested;
        private bool notified;
        private double endTime;
        private double initialTime;
        private double lastProgressTime;
        private double lastProgress;

        public override bool AllowUserExit => true;
        public override bool? AllowGlobalTrackControl => false;
        public override bool HideMenuCursorOnNonMouseInput => false;
        protected override bool PauseOnFocusLost => false;
        protected override bool PlayExitSound => false;
        IBindable<bool> ISamplePlaybackDisabler.SamplePlaybackDisabled => samplesDisabled;

        public HighlightReelAnalysisPlayer(Score score, Action<HighlightReelSnapshot?> completed)
            : base(score.DeepClone(), new PlayerConfiguration
            {
                ShowResults = false,
                AllowPause = false,
                AllowRestart = false,
                AllowUserInteraction = false,
                AllowSkipping = false,
                ShowFailingOverlay = false,
            })
        {
            Configuration.ShowLeaderboard = false;
            originalScore = score;
            this.completed = completed;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(overlay = new HighlightReelAnalysisOverlay(exitAnalysis));
            overlay.SetProgress(0);
        }

        protected override IReadOnlyList<Mod> GetPlaybackMods() => originalScore.ScoreInfo.Mods;

        protected override GameplayClockContainer CreateGameplayClockContainer(WorkingBeatmap beatmap, double gameplayStart)
            => new AnalysisClockContainer(gameplayStart);

        protected override bool CheckModsAllowFailure() => false;
        protected override void PerformFail() { }

        bool IKeyBindingHandler<GlobalAction>.OnPressed(KeyBindingPressEvent<GlobalAction> e)
            => e.Action is GlobalAction.StepReplayBackward or GlobalAction.StepReplayForward
                           or GlobalAction.SeekReplayBackward or GlobalAction.SeekReplayForward
                           or GlobalAction.TogglePauseReplay or GlobalAction.FastForwardReplay;

        void IKeyBindingHandler<GlobalAction>.OnReleased(KeyBindingReleaseEvent<GlobalAction> e) { }

        protected override void StartGameplay()
        {
            if (!LoadedBeatmapSuccessfully || Score.Replay.Frames.Count == 0)
            {
                Schedule(exitAnalysis);
                return;
            }

            Beatmap.Value.Track.Stop();
            double lastFrame = originalScore.Replay.Frames.Max(f => f.Time);
            double lastObject = GameplayState.Beatmap.HitObjects.Max(h => h.GetEndTime());
            endTime = Math.Min(lastObject, lastFrame) + judgement_tail;
            initialTime = Math.Min(0, GameplayClockContainer.GameplayStartTime);
            GameplayClockContainer.Reset(initialTime, startClock: true);
            started = true;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            if (!started || !this.IsCurrentScreen())
                return;

            if (!seekRequested)
            {
                // The first update of FrameStabilityContainer must see the start of gameplay;
                // subsequent seeks simulate each intervening replay frame.
                seekRequested = true;
                lastProgress = initialTime;
                lastProgressTime = Time.Current;
                GameplayClockContainer.Seek(endTime);
                return;
            }

            var clock = DrawableRuleset.FrameStableClock;
            double time = clock.CurrentTime;
            overlay?.SetProgress((time - initialTime) / Math.Max(1, endTime - initialTime));

            if (time > lastProgress)
            {
                lastProgress = time;
                lastProgressTime = Time.Current;
            }

            if (!clock.IsCatchingUp.Value && !clock.WaitingOnFrames.Value && time >= endTime - 20)
            {
                started = false;
                result = HighlightReelSnapshotFactory.CaptureReplay(this, originalScore);
                Schedule(exitAnalysis);
            }
            else if (Time.Current - lastProgressTime >= stall_timeout)
            {
                started = false;
                Logger.Log("Replay analysis stopped making progress", level: LogLevel.Error);
                Schedule(exitAnalysis);
            }
        }

        private void exitAnalysis()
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
            bool cancelled = base.OnExiting(e);
            if (!cancelled && !notified)
            {
                notified = true;
                completed(result);
            }

            return cancelled;
        }

        private partial class AnalysisClockContainer : GameplayClockContainer
        {
            public AnalysisClockContainer(double gameplayStart)
                : this(new AnalysisClock { CurrentTime = Math.Min(0, gameplayStart) }, gameplayStart)
            {
            }

            private AnalysisClockContainer(AnalysisClock clock, double gameplayStart)
                : base(clock, applyOffsets: false, requireDecoupling: false)
            {
                GameplayStartTime = gameplayStart;
                StartTime = Math.Min(0, gameplayStart);

                // Some ruleset components use the clock rate itself, even during replay catch-up.
                // Match the tempo and frequency adjustments of the original play.
                AdjustmentsFromMods.AggregateFrequency.BindValueChanged(_ => updateRate(), true);
                AdjustmentsFromMods.AggregateTempo.BindValueChanged(_ => updateRate(), true);

                void updateRate() => clock.Rate = AdjustmentsFromMods.AggregateFrequency.Value * AdjustmentsFromMods.AggregateTempo.Value;
            }
        }

        private class AnalysisClock : ManualClock, IAdjustableClock
        {
            public AnalysisClock() => Rate = 1;
            public void Start() => IsRunning = true;
            public void Stop() => IsRunning = false;
            public bool Seek(double position)
            {
                CurrentTime = position;
                return true;
            }
            public void Reset()
            {
                Stop();
                CurrentTime = 0;
            }
            public void ResetSpeedAdjustments() { }
        }
    }
}
