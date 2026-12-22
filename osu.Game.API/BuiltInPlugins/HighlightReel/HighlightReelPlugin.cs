// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Screens;
using osu.Game.API.Plugins;
using osu.Game.Events;
using osu.Game.Graphics;
using osu.Game.Overlays;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Scoring;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal sealed class HighlightReelPlugin : PluginBase
    {
        private PluginContext? context;
        private PluginConfigManager<HighlightReelSetting>? config;
        private OsuScreenStack? stack;
        private Player? completedPlayer;
        private HighlightReelSnapshot? recentSnapshot;
        private OsuScreen? recentResults;
        private IScoreInfo? recentResultScore;
        private HighlightReelSession? session;
        private bool autoShowPending;

        public override void Load(PluginContext context)
        {
            this.context = context;
            config = context.CreateConfig<HighlightReelSetting>(HighlightReelSettings.SetDefaults);
            context.Settings.Register(() => new HighlightReelSettingsView(config));
            context.ResultsActions.Register(new ResultsActionDefinition("highlights", "Highlights", OsuIcon.Reel,
                action => action.Score.IsReplayAvailable || findSnapshot(action) != null,
                action => startSession(action.Screen, action.Score, findSnapshot(action)), OverlayColourScheme.Lime));
            context.Events.Subscribe<GameplayPassedEvent>(onGameplayPassed);
            context.Scheduler.AddUpdateHandler(update);
            stack = context.Services.Game?.ScreenStack;
            if (stack != null)
            {
                stack.ScreenPushed += screenPushed;
                stack.ScreenExited += screenExited;
            }
        }

        public override void Unload()
        {
            if (stack != null)
            {
                stack.ScreenPushed -= screenPushed;
                stack.ScreenExited -= screenExited;
            }
            clearRecent();
            session?.Cancel();
            session = null;
            stack = null;
            context = null;
            config = null;
        }

        private void onGameplayPassed(GameplayPassedEvent e)
        {
            if (!HighlightReelSnapshotFactory.IsEligiblePlayer(e.Player))
                return;

            clearRecent();
            completedPlayer = e.Player;
        }

        private void screenPushed(IScreen previous, IScreen next)
        {
            if (ReferenceEquals(previous, completedPlayer) && next is OsuScreen results && next is IResultsActionSource source)
            {
                recentSnapshot = HighlightReelSnapshotFactory.TryCapture(completedPlayer!);
                recentResults = results;
                recentResultScore = source.CurrentScore;
                if (recentSnapshot != null && recentResultScore is ScoreInfo achievedScore)
                {
                    var healthGraph = recentSnapshot.Score.ScoreInfo.HealthGraph;
                    recentSnapshot.Score.ScoreInfo = achievedScore.DeepClone();
                    recentSnapshot.Score.ScoreInfo.HealthGraph = healthGraph;
                }
                autoShowPending = recentSnapshot != null && config?.Get<bool>(HighlightReelSetting.AutoShow) == true;
                completedPlayer = null;
            }
            else if (completedPlayer != null)
                clearRecent();
            else if (autoShowPending)
                autoShowPending = false;
        }

        private void screenExited(IScreen previous, IScreen next)
        {
            if (ReferenceEquals(previous, recentResults) || ReferenceEquals(previous, completedPlayer))
                clearRecent();
            if (ReferenceEquals(previous, session))
                session = null;
        }

        private void update()
        {
            if (!autoShowPending || recentResults == null || stack == null)
                return;
            if (!recentResults.IsLoaded)
                return;
            if (!ReferenceEquals(stack.CurrentScreen, recentResults))
            {
                autoShowPending = false;
                return;
            }
            if (!recentResults.IsCurrentScreen())
                return;

            autoShowPending = false;
            if (config?.Get<bool>(HighlightReelSetting.AutoShow) == true && recentResults is IResultsActionSource { CurrentScore: { } score }
                && findSnapshot(new ResultsActionContext(recentResults, score)) is { } snapshot)
                startSession(recentResults, score, snapshot);
        }

        private HighlightReelSnapshot? findSnapshot(ResultsActionContext action)
        {
            if (!ReferenceEquals(action.Screen, recentResults) || recentSnapshot == null)
                return null;
            if (ReferenceEquals(recentResultScore, action.Score))
                return recentSnapshot;

            return recentResultScore is ScoreInfo achieved && action.Score is ScoreInfo selected
                   && achieved.ID != Guid.Empty && achieved.ID == selected.ID ? recentSnapshot : null;
        }

        private void startSession(OsuScreen source, IScoreInfo score, HighlightReelSnapshot? snapshot)
        {
            if (context == null || config == null || stack == null || session != null || !source.IsCurrentScreen())
                return;

            autoShowPending = false;
            var settings = new HighlightReelRuntimeSettings(
                config.Get<int>(HighlightReelSetting.MaxClips), config.Get<int>(HighlightReelSetting.MinClipDuration),
                config.Get<int>(HighlightReelSetting.MaxClipDuration), config.Get<int>(HighlightReelSetting.ClipPadding),
                config.Get<bool>(HighlightReelSetting.ShowFrame), config.Get<bool>(HighlightReelSetting.ShowAmbientEffects),
                config.Get<bool>(HighlightReelSetting.ShowMomentLabels), config.Get<float>(HighlightReelSetting.MapVolume),
                config.Get<float>(HighlightReelSetting.AmbientVolume), config.Get<int>(HighlightReelSetting.AmbientFadeDuration));
            var next = new HighlightReelSession(score, snapshot, settings, context.Logger);
            session = next;
            try
            {
                source.Push(next);
            }
            catch
            {
                session = null;
                if (!ReferenceEquals(source.GetChildScreen(), next))
                    next.Dispose();
                throw;
            }
        }

        private void clearRecent()
        {
            completedPlayer = null;
            recentResults = null;
            recentResultScore = null;
            recentSnapshot = null;
            autoShowPending = false;
        }
    }
}
