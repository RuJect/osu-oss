// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Timing;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Input.Bindings;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.UI.Scrolling;
using osu.Game.Scoring;
using osu.Game.Screens.Backgrounds;
using osu.Game.Screens.Ranking;
using osu.Game.Skinning;
using osuTK.Graphics;

namespace osu.Game.Screens.Play
{
    internal partial class BlenderPlayer : ScreenWithBeatmapBackground, IKeyBindingHandler<GlobalAction>
    {
        private readonly WorkingBeatmap workingBeatmap;
        private readonly IReadOnlyList<BlenderLayer> selection;
        private readonly Layer[] layers;
        private readonly int retries;
        private MasterGameplayClockContainer clock = null!;
        private OsuSpriteText hud = null!;
        private DimmableStoryboard storyboard = null!;
        private GameplayBackgroundFlash backgroundFlash = null!;
        private SkipOverlay outroSkipOverlay = null!;
        private PauseOverlay pauseOverlay = null!;
        private FailOverlay failOverlay = null!;
        private bool concluded;

        public override bool DisallowExternalBeatmapRulesetChanges => true;
        public override bool HideOverlaysOnEnter => true;
        public override bool? ApplyModTrackAdjustments => false;
        public override bool? AllowGlobalTrackControl => false;
        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.Disabled;

        public BlenderPlayer(WorkingBeatmap workingBeatmap, IReadOnlyList<BlenderLayer> selection, CancellationToken cancellationToken = default, int retries = 0)
        {
            this.workingBeatmap = workingBeatmap;
            this.selection = selection;
            this.retries = retries;
            BlenderLayer.Validate(selection);
            layers = selection.Select(layer => new Layer(workingBeatmap, layer with { Mods = layer.Mods.Select(mod => mod.DeepClone()).ToArray() }, cancellationToken)).ToArray();
        }

        [Resolved(canBeNull: true)]
        private BackgroundScreenStack? backgroundScreens { get; set; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager specialConfig)
        {
            clock = new MasterGameplayClockContainer(workingBeatmap, layers.Min(layer => layer.Drawable.GameplayStartTime));

            AddInternal(clock);

            storyboard = new DimmableStoryboard(workingBeatmap.Storyboard, layers[0].Mods)
            {
                RelativeSizeAxes = Axes.Both,
                IsBreakTime = { BindTarget = layers[0].IsBreakTime },
            };

            clock.Add(new ParallaxContainer
            {
                RelativeSizeAxes = Axes.Both,
                Depth = 1,
                ParallaxAmount = specialConfig.Get<bool>(SpecialSetting.GameplayParallax) ? ParallaxContainer.DEFAULT_PARALLAX_AMOUNT : 0,
                Child = storyboard,
            });
            clock.Add(backgroundFlash = new GameplayBackgroundFlash
            {
                Depth = 0.5f,
                IsBreakTime = { BindTarget = layers[0].IsBreakTime },
            });
            clock.Add(new LetterboxOverlay
            {
                Depth = 0.25f,
                BreakTracker = layers[0].Breaks,
                Alpha = workingBeatmap.Beatmap.LetterboxInBreaks ? 1 : 0,
            });

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                layer.Depth = -i;
                ((IBindable<bool>)layer.Paused).BindTo(clock.IsPaused);
                layer.Health.Failed += () =>
                {
                    if (layer.Mods.OfType<IApplicableFailOverride>().Any(mod => !mod.PerformFail()))
                        return false;

                    Schedule(() => conclude(false));
                    return true;
                };
                clock.Add(layer);
            }

            foreach (var mod in layers[0].Mods.OfType<IApplicableToTrack>())
                mod.ApplyToTrack(clock.AdjustmentsFromMods);

            clock.Add(hud = new OsuSpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Margin = new MarginPadding { Top = 15 },
                Depth = -10,
            });

            clock.Add(outroSkipOverlay = new SkipOverlay(workingBeatmap.Storyboard.LatestEventTime ?? 0)
            {
                Depth = -15,
                Alpha = 0,
                RequestSkip = () => conclude(true),
            });

            clock.Add(pauseOverlay = new PauseOverlay
            {
                Depth = -20,
                Retries = retries,
                OnResume = resume,
                OnRetry = restartMix,
                OnQuit = this.Exit,
            });

            clock.Add(failOverlay = new FailOverlay
            {
                Depth = -20,
                Retries = retries,
                OnRetry = restartMix,
                OnQuit = this.Exit,
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            var storyboardOverlay = storyboard.OverlayLayerContainer.CreateProxy();
            storyboardOverlay.Depth = -5;
            clock.Add(storyboardOverlay);
        }

        protected override BackgroundScreen CreateBackground() => new BackgroundScreenBeatmap(workingBeatmap)
        {
            IgnoreUserSettings = { Value = false },
            StoryboardReplacesBackground = { Value = workingBeatmap.Storyboard.ReplacesBackground && workingBeatmap.Storyboard.HasDrawable },
        };

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);

            if (backgroundScreens != null)
            {
                ApplyToBackground(background =>
                {
                    background.IgnoreUserSettings.Value = false;
                    background.BlurAmount.Value = 0;
                    background.FadeColour(Color4.White, 250);
                    backgroundFlash.IgnoreUserSettings.BindTo(background.IgnoreUserSettings);
                    ((IBindable<bool>)background.IsBreakTime).BindTo(layers[0].IsBreakTime);
                    background.StoryboardReplacesBackground.Value = workingBeatmap.Storyboard.ReplacesBackground && workingBeatmap.Storyboard.HasDrawable;
                });
            }

            clock.Reset(startClock: true);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            restoreBackground();
            pauseOverlay.StopAllSamples();
            failOverlay.StopAllSamples();
            clock.StopUsingBeatmapClock();
            return base.OnExiting(e);
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            restoreBackground();
            this.FadeOut(250);
            base.OnSuspending(e);
        }

        private void restoreBackground()
        {
            if (backgroundScreens != null && this.IsCurrentScreen())
            {
                ApplyToBackground(background =>
                {
                    background.IgnoreUserSettings.Value = true;
                    background.IsBreakTime.UnbindFrom(layers[0].IsBreakTime);
                    background.IsBreakTime.Value = false;
                    background.StoryboardReplacesBackground.Value = false;
                });
            }
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            hud.Text = $"{layers.Average(layer => (double)layer.Score.TotalScore.Value):N0}   {layers.Average(layer => layer.Score.Accuracy.Value):P2}   "
                       + $"{layers.Average(layer => (double)layer.Score.Combo.Value):N0}x   HP {layers.Average(layer => layer.Health.Health.Value):P0}";

            if (concluded || layers.Any(layer => !layer.Score.HasCompleted.Value))
                return;

            bool passed = layers.All(layer => !layer.Health.HasFailed);
            if (passed && storyboard.ContentDisplayed && !storyboard.HasStoryboardEnded.Value)
            {
                outroSkipOverlay.Show();
                return;
            }

            conclude(passed);
        }

        public override bool OnBackButton()
        {
            if (concluded)
                return false;

            if (clock.IsPaused.Value)
                resume();
            else
            {
                clock.Stop();
                pauseOverlay.Show();
            }

            return true;
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e) =>
            e.Action == GlobalAction.PauseGameplay && !e.Repeat && OnBackButton();

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private void resume()
        {
            pauseOverlay.Hide();
            clock.Start();
        }

        private void conclude(bool passed)
        {
            if (concluded)
                return;

            concluded = true;
            clock.Stop();
            pauseOverlay.Hide();
            outroSkipOverlay.Hide();
            foreach (var layer in layers)
                layer.Conclude(passed);

            if (!passed && layers.Any(layer => layer.Health.HasFailed && layer.Mods.OfType<IApplicableFailOverride>().Any(mod => mod.RestartOnFail)))
            {
                restartMix();
                return;
            }

            if (!passed)
            {
                failOverlay.Show();
                return;
            }

            ValidForResume = false;
            Schedule(() =>
            {
                if (this.IsCurrentScreen())
                    showResults();
            });
        }

        private void showResults()
        {
            var layerResults = layers.Select(layer => (Score: layer.GetResult(api), Stars: layer.Difficulty?.StarRating)).ToArray();
            var summary = new ScoreInfo(workingBeatmap.BeatmapInfo, layerResults[0].Score.Ruleset)
            {
                User = layerResults[0].Score.User,
                Date = DateTimeOffset.Now,
                Passed = true,
                Accuracy = layerResults.Average(layer => layer.Score.Accuracy),
                TotalScore = (long)Math.Round(layerResults.Average(layer => (double)layer.Score.TotalScore)),
                MaxCombo = (int)Math.Round(layerResults.Average(layer => layer.Score.MaxCombo)),
                PP = averageIfAvailable(layerResults.Select(layer => layer.Score.PP)),
            };

            foreach (var result in layerResults.SelectMany(layer => layer.Score.Statistics.Keys).Distinct())
                summary.Statistics[result] = (int)Math.Round(layerResults.Average(layer => layer.Score.Statistics.GetValueOrDefault(result)));

            foreach (var result in layerResults.SelectMany(layer => layer.Score.MaximumStatistics.Keys).Distinct())
                summary.MaximumStatistics[result] = (int)Math.Round(layerResults.Average(layer => layer.Score.MaximumStatistics.GetValueOrDefault(result)));

            summary.Rank = layers[0].Score.RankFromScore(summary.Accuracy, summary.Statistics);

            double? stars = averageIfAvailable(layerResults.Select(layer => layer.Stars));
            var restart = this.GetParentScreen() as IBlenderRestart;
            this.Push(new BlenderResultsScreen(summary, stars, layerResults, () => restart?.RestartBlender(workingBeatmap, selection, retries + 1)));
        }

        private static double? averageIfAvailable(IEnumerable<double?> values)
        {
            var metrics = values.ToArray();
            return metrics.All(value => value.HasValue) ? metrics.Average() : null;
        }

        private void restartMix()
        {
            var restart = this.GetParentScreen() as IBlenderRestart;
            this.Exit();
            restart?.RestartBlender(workingBeatmap, selection, retries + 1);
        }

        internal interface IBlenderRestart
        {
            void RestartBlender(WorkingBeatmap beatmap, IReadOnlyList<BlenderLayer> layers, int retries);
        }

        private partial class Layer : BlenderInputManager
        {
            public readonly DrawableRuleset Drawable;
            public readonly ScoreProcessor Score;
            public readonly HealthProcessor Health;
            public readonly DifficultyAttributes? Difficulty;
            public readonly BindableBool Paused = new BindableBool();

            private readonly Ruleset ruleset;
            private readonly GameplayState state;
            private readonly RulesetSkinProvidingContainer skinProvider;
            public readonly BreakTracker Breaks;
            public IBindable<bool> IsBreakTime => Breaks.IsBreakTime;
            private readonly Score? autoplay;
            private readonly Bindable<LocalUserPlayingState> playingState = new Bindable<LocalUserPlayingState>();

            public IReadOnlyList<Mod> Mods => state.Mods;

            public Layer(WorkingBeatmap working, BlenderLayer layer, CancellationToken cancellationToken)
            {
                RelativeSizeAxes = Axes.Both;
                ruleset = layer.Ruleset.CreateInstance();
                var beatmap = layer.Prepare(working, cancellationToken);
                autoplay = layer.Mods.OfType<ModAutoplay>().SingleOrDefault()?.CreateScoreFromReplayData(beatmap, layer.Mods);
                Drawable = ruleset.CreateDrawableRulesetWith(beatmap, layer.Mods);
                Score = ruleset.CreateScoreProcessor();
                Score.Mods.Value = layer.Mods;
                Score.ApplyBeatmap(beatmap);
                double firstObject = beatmap.HitObjects[0].StartTime;
                Health = layer.Mods.OfType<IApplicableHealthProcessor>().FirstOrDefault()?.CreateHealthProcessor(firstObject)
                         ?? ruleset.CreateHealthProcessor(firstObject);
                Health.ApplyBeatmap(beatmap);
                state = new GameplayState(beatmap, ruleset, layer.Mods, scoreProcessor: Score, healthProcessor: Health, storyboard: working.Storyboard, localUserPlayingState: playingState);
                Breaks = new BreakTracker(Drawable.GameplayStartTime, Score)
                {
                    Breaks = GameplaySkipTiming.GetBreaks(beatmap),
                };
                Drawable.FrameStableComponents.AddRange(new Drawable[] { Score, Health, Breaks });
                state.Score.ScoreInfo.Mods = layer.Mods.ToArray();
                state.Score.ScoreInfo.BeatmapInfo = working.BeatmapInfo;

                try
                {
                    Difficulty = ruleset.CreateDifficultyCalculator(working)?.Calculate(layer.Mods, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Logger.Error(ex, $"Could not calculate difficulty for {layer.Ruleset.Name}.");
                }

                Drawable.NewResult += result =>
                {
                    Health.ApplyResult(result);
                    Score.ApplyResult(result);
                    state.ApplyResult(result);
                };

                Drawable.RevertResult += result =>
                {
                    Health.RevertResult(result);
                    Score.RevertResult(result);
                };

                ((IBindable<bool>)Drawable.IsPaused).BindTo(Paused);
                Paused.BindValueChanged(change =>
                {
                    UseParentInput = !change.NewValue;
                    updatePlayingState();
                }, true);
                IsBreakTime.BindValueChanged(_ => updatePlayingState());
                Score.OnLoadComplete += _ =>
                {
                    foreach (var mod in Mods.OfType<IApplicableToScoreProcessor>())
                        mod.ApplyToScoreProcessor(Score);
                };
                Health.OnLoadComplete += _ =>
                {
                    foreach (var mod in Mods.OfType<IApplicableToHealthProcessor>())
                        mod.ApplyToHealthProcessor(Health);
                };

                skinProvider = new RulesetSkinProvidingContainer(ruleset, beatmap, working.Skin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = Drawable,
                };
                AddInternal(skinProvider);
            }

            [BackgroundDependencyLoader]
            private void load(OsuConfigManager config)
            {
                config.BindWith(OsuSetting.BeatmapSkins, skinProvider.BeatmapSkins);
                config.BindWith(OsuSetting.BeatmapColours, skinProvider.BeatmapColours);
                config.BindWith(OsuSetting.BeatmapHitsounds, skinProvider.BeatmapHitsounds);
            }

            protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            {
                var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
                dependencies.CacheAs(Drawable);
                dependencies.CacheAs(Score);
                dependencies.CacheAs(Health);
                dependencies.CacheAs(state);
                if (Drawable is IDrawableScrollingRuleset scrolling)
                    dependencies.CacheAs(scrolling.ScrollingInfo);
                return dependencies;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                if (autoplay != null)
                    Drawable.SetReplayScore(autoplay);

                foreach (var mod in Mods.OfType<IApplicableToBlenderLayer>())
                    mod.ApplyToLayer(IsBreakTime);
            }

            private void updatePlayingState() => playingState.Value = state.HasPassed || state.HasFailed
                ? LocalUserPlayingState.NotPlaying
                : Paused.Value || IsBreakTime.Value ? LocalUserPlayingState.Break : LocalUserPlayingState.Playing;

            public void Conclude(bool passed)
            {
                state.Score.ScoreInfo.Passed = passed;
                state.HasPassed = passed;
                state.HasFailed = !passed;
                updatePlayingState();
            }

            public ScoreInfo GetResult(IAPIProvider api)
            {
                var result = state.Score.ScoreInfo;
                result.User = autoplay?.ScoreInfo.User ?? api.LocalUser.Value;
                result.Date = DateTimeOffset.Now;
                Score.PopulateScore(result);
                result.PP = calculatePerformance();
                return result;
            }

            private double? calculatePerformance()
            {
                if (Difficulty == null)
                    return null;

                try
                {
                    return ruleset.CreatePerformanceCalculator()?.Calculate(state.Score.ScoreInfo, Difficulty).Total;
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, $"Could not calculate performance for {ruleset.Description}.");
                    return null;
                }
            }
        }
    }
}
