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
using osu.Framework.Graphics.Shapes;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Timing;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.UI.Scrolling;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.Play
{
    internal partial class BlenderPlayer : OsuScreen
    {
        private readonly WorkingBeatmap workingBeatmap;
        private readonly IReadOnlyList<BlenderLayer> selection;
        private readonly Layer[] layers;
        private MasterGameplayClockContainer clock = null!;
        private OsuSpriteText hud = null!;
        private FillFlowContainer menu = null!;
        private bool concluded;

        public override bool DisallowExternalBeatmapRulesetChanges => true;
        public override bool HideOverlaysOnEnter => true;
        public override bool? ApplyModTrackAdjustments => false;
        public override bool? AllowGlobalTrackControl => false;
        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.Disabled;

        public BlenderPlayer(WorkingBeatmap workingBeatmap, IReadOnlyList<BlenderLayer> selection, CancellationToken cancellationToken = default)
        {
            this.workingBeatmap = workingBeatmap;
            this.selection = selection;
            BlenderLayer.Validate(selection);
            layers = selection.Select(layer => new Layer(workingBeatmap, layer with { Mods = layer.Mods.Select(mod => mod.DeepClone()).ToArray() }, cancellationToken)).ToArray();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            clock = new MasterGameplayClockContainer(workingBeatmap, layers.Min(layer => layer.Drawable.GameplayStartTime));

            AddInternal(new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("#16131c") });
            AddInternal(clock);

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

            AddInternal(hud = new OsuSpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Margin = new MarginPadding { Top = 15 },
                Depth = -10,
            });

            AddInternal(menu = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Depth = -20,
                Alpha = 0,
            });
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            clock.Reset(startClock: true);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            clock.StopUsingBeatmapClock();
            return base.OnExiting(e);
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            hud.Text = $"{layers.Average(layer => (double)layer.Score.TotalScore.Value):N0}   {layers.Average(layer => layer.Score.Accuracy.Value):P2}   "
                       + $"{layers.Average(layer => (double)layer.Score.Combo.Value):N0}x   HP {layers.Average(layer => layer.Health.Health.Value):P0}";

            if (!concluded && layers.All(layer => layer.Score.HasCompleted.Value))
                conclude(layers.All(layer => !layer.Health.HasFailed));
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
                showMenu("Paused", true);
            }

            return true;
        }

        private void resume()
        {
            menu.Hide();
            clock.Start();
        }

        private void conclude(bool passed)
        {
            if (concluded)
                return;

            concluded = true;
            clock.Stop();
            foreach (var layer in layers)
                layer.Conclude(passed);

            if (!passed && layers.Any(layer => layer.Health.HasFailed && layer.Mods.OfType<IApplicableFailOverride>().Any(mod => mod.RestartOnFail)))
            {
                restartMix();
                return;
            }

            string stars = formatAverage(layers.Select(layer => layer.Difficulty?.StarRating));
            string pp = formatAverage(layers.Select(layer => layer.GetPerformance()));
            showMenu($"{(passed ? "Passed" : "Failed")}   {stars} ★   {pp} pp", false);
        }

        private static string formatAverage(IEnumerable<double?> values)
        {
            var metrics = values.ToArray();
            return metrics.All(value => value.HasValue) ? $"{metrics.Average():N2}" : "—";
        }

        private void showMenu(string title, bool canResume)
        {
            menu.Clear();
            menu.Add(new OsuSpriteText { Text = title });
            if (canResume)
                addButton("Resume", resume);
            addButton("Restart", restartMix);
            addButton("Back", this.Exit);
            menu.Show();
        }

        private void restartMix()
        {
            var restart = this.GetParentScreen() as IBlenderRestart;
            this.Exit();
            restart?.RestartBlender(workingBeatmap, selection);
        }

        private void addButton(string text, Action action) => menu.Add(new RoundedButton { Text = text, Width = 200, Height = 40, Action = action });

        internal interface IBlenderRestart
        {
            void RestartBlender(WorkingBeatmap beatmap, IReadOnlyList<BlenderLayer> layers);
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
            private readonly BreakTracker breaks;
            private readonly Bindable<LocalUserPlayingState> playingState = new Bindable<LocalUserPlayingState>();

            public IReadOnlyList<Mod> Mods => state.Mods;

            public Layer(WorkingBeatmap working, BlenderLayer layer, CancellationToken cancellationToken)
            {
                RelativeSizeAxes = Axes.Both;
                ruleset = layer.Ruleset.CreateInstance();
                var beatmap = layer.Prepare(working, cancellationToken);
                Drawable = ruleset.CreateDrawableRulesetWith(beatmap, layer.Mods);
                Score = ruleset.CreateScoreProcessor();
                Score.Mods.Value = layer.Mods;
                Score.ApplyBeatmap(beatmap);
                double firstObject = beatmap.HitObjects[0].StartTime;
                Health = layer.Mods.OfType<IApplicableHealthProcessor>().FirstOrDefault()?.CreateHealthProcessor(firstObject)
                         ?? ruleset.CreateHealthProcessor(firstObject);
                Health.ApplyBeatmap(beatmap);
                state = new GameplayState(beatmap, ruleset, layer.Mods, scoreProcessor: Score, healthProcessor: Health, storyboard: working.Storyboard, localUserPlayingState: playingState);
                breaks = new BreakTracker(Drawable.GameplayStartTime, Score)
                {
                    Breaks = GameplaySkipTiming.GetBreaks(beatmap),
                };
                Drawable.FrameStableComponents.AddRange(new Drawable[] { Score, Health, breaks });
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
                breaks.IsBreakTime.BindValueChanged(_ => updatePlayingState());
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
                foreach (var mod in Mods.OfType<IApplicableToBlenderLayer>())
                    mod.ApplyToLayer(breaks.IsBreakTime);
            }

            private void updatePlayingState() => playingState.Value = state.HasPassed || state.HasFailed
                ? LocalUserPlayingState.NotPlaying
                : Paused.Value || breaks.IsBreakTime.Value ? LocalUserPlayingState.Break : LocalUserPlayingState.Playing;

            public void Conclude(bool passed)
            {
                state.Score.ScoreInfo.Passed = passed;
                state.HasPassed = passed;
                state.HasFailed = !passed;
                updatePlayingState();
            }

            public double? GetPerformance()
            {
                if (Difficulty == null)
                    return null;

                try
                {
                    Score.PopulateScore(state.Score.ScoreInfo);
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
