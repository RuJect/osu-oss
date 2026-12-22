// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JetBrains.Annotations;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Timing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Events;
using osu.Game.Extensions;
using osu.Game.Graphics.Containers;
using osu.Game.IO.Archives;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.UI.Scrolling;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using osu.Game.Skinning;
using osu.Game.Users;
using osu.Game.Utils;
using osuTK.Graphics;

namespace osu.Game.Screens.Play
{
    [Cached]
    public abstract partial class Player : ScreenWithBeatmapBackground, ISamplePlaybackDisabler, ILocalUserPlayInfo
    {
        /// <summary>
        /// The delay upon completion of the beatmap before displaying the results screen.
        /// </summary>
        public const double RESULTS_DISPLAY_DELAY = 1000.0;

        /// <summary>
        /// Raised after <see cref="StartGameplay"/> is called.
        /// </summary>
        public event Action OnGameplayStarted;

        public override bool AllowUserExit => false; // handled by HoldForMenuButton

        /// <summary>
        /// Raised after all gameplay has finished.
        /// </summary>
        public event Action OnShowingResults;

        protected override bool PlayExitSound => !isRestarting;

        protected override UserActivity InitialActivity => new UserActivity.InSoloGame(Beatmap.Value.BeatmapInfo, Ruleset.Value);

        private const float gameplay_parallax_amount = 1f;

        public override float BackgroundParallaxAmount => specialConfig?.Get<bool>(SpecialSetting.GameplayParallax) == false ? 0 : gameplay_parallax_amount;

        public override bool HideOverlaysOnEnter => true;

        public override bool HideMenuCursorOnNonMouseInput => true;

        public override bool RequiresPortraitOrientation
        {
            get
            {
                if (!LoadedBeatmapSuccessfully)
                    return false;

                return DrawableRuleset!.RequiresPortraitOrientation;
            }
        }

        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.UserTriggered;

        // We are managing our own adjustments (see OnEntering/OnExiting).
        public override bool? ApplyModTrackAdjustments => false;

        private readonly IBindable<bool> gameActive = new Bindable<bool>(true);

        private readonly Bindable<bool> samplePlaybackDisabled = new Bindable<bool>();

        /// <summary>
        /// Whether gameplay should pause when the game window focus is lost.
        /// </summary>
        protected virtual bool PauseOnFocusLost => true;

        public Action<bool> PrepareLoaderForRestart;

        private bool isRestarting;
        private bool skipExitTransition;

        private readonly Bindable<bool> storyboardReplacesBackground = new Bindable<bool>();

        public IBindable<bool> LocalUserPlaying => localUserPlaying;

        private readonly Bindable<bool> localUserPlaying = new Bindable<bool>();
        private readonly Bindable<LocalUserPlayingState> playingState = new Bindable<LocalUserPlayingState>();

        public int RestartCount;

        /// <summary>
        /// Whether the <see cref="HUDOverlay"/> is currently visible.
        /// </summary>
        public IBindable<bool> ShowingOverlayComponents = new Bindable<bool>();

        protected IBindable<bool> UseResultsV2 => useResultsV2;
        private readonly Bindable<bool> useResultsV2 = new Bindable<bool>();

        /// <summary>
        /// A flag which can be checked to decide whether we are in a state where settings that affect
        /// game balance should be allowed to be applied at the current point in time.
        /// </summary>
        public virtual bool AllowCriticalSettingsAdjustment { get; } = true;

        // Should match PlayerLoader for consistency. Cached here for the rare case we push a Player
        // without the loading screen (one such usage is the skin editor's scene library).
        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        [Resolved]
        private ScoreManager scoreManager { get; set; }

        [Resolved]
        private IAPIProvider api { get; set; }

        [Resolved]
        private MusicController musicController { get; set; }

        [Resolved]
        private OsuGameBase game { get; set; }

        [Resolved]
        private OsuEventBus events { get; set; } = null!;

        public GameplayState GameplayState { get; private set; }

        private Ruleset ruleset;

        public BreakOverlay BreakOverlay;

        private LetterboxOverlay letterboxOverlay;

        private GameplayBackgroundFlash gameplayBackgroundFlash;

        /// <summary>
        /// Whether the gameplay is currently in a break.
        /// </summary>
        public readonly IBindable<bool> IsBreakTime = new BindableBool();

        private BreakTracker breakTracker;

        protected SkipOverlay SkipIntroOverlay { get; private set; }
        private SkipOverlay skipOutroOverlay;

        /// <summary>
        /// Whether the player may currently be affected by the osu!oss skip settings.
        /// This is only the case during actual local gameplay, not while watching a replay or spectating another user.
        /// </summary>
        private bool isLocalGameplay => LoadedBeatmapSuccessfully
                                        && this is not ReplayPlayer
                                        && this is not SpectatorPlayer
                                        && !DrawableRuleset.HasReplayLoaded.Value;

        [Resolved(CanBeNull = true)]
        private SpecialConfigManager specialConfig { get; set; }

        private Bindable<bool> allowBreakSkip = new BindableBool();
        private Bindable<AutoSkipMode> autoSkip = new Bindable<AutoSkipMode>();
        private Bindable<bool> gameplayParallax = new BindableBool();

        private Container breakSkipOverlayContainer;
        private Container hudContainer;
        private SkipOverlay activeBreakSkipOverlay;
        private BreakPeriod activeBreak;
        private bool activeBreakAutoSkipped;
        private bool outroSkipPending;

        /// <summary>
        /// The effective breaks of the playable beatmap (post-conversion, post-mod), used to decide when a break may be skipped.
        /// Reads from the playable beatmap rather than the raw beatmap so that mods which add, remove or alter breaks are respected.
        /// </summary>
        private IReadOnlyList<BreakPeriod> breakSkipPeriods = Array.Empty<BreakPeriod>();

        /// <summary>
        /// The target time which has been requested to be sought to, pending application at the start of the next update.
        /// The seek must be applied before the <see cref="DrawableRuleset"/> updates so the <see cref="FrameStabilityContainer"/>
        /// observes frame-stable playback as disabled on the frame the seek takes effect.
        /// </summary>
        private double? pendingBreakSkipTarget;

        private bool autoSkipBreaks => autoSkip.Value is AutoSkipMode.Breaks or AutoSkipMode.BreaksAndIntroOutro;

        private bool autoSkipIntroOutro => autoSkip.Value is AutoSkipMode.IntroOutro or AutoSkipMode.BreaksAndIntroOutro;

        /// <summary>
        /// Whether the intro should currently be skipped automatically by the osu!oss settings.
        /// </summary>
        protected bool AutoSkipIntroEnabled => isLocalGameplay && autoSkipIntroOutro;

        protected ScoreProcessor ScoreProcessor { get; private set; }

        protected HealthProcessor HealthProcessor { get; private set; }

        protected DrawableRuleset DrawableRuleset { get; private set; }

        protected HUDOverlay HUDOverlay { get; private set; }

        private PluginModRegistry.Usage pluginModUsage;

        private string loadFailureReason;
        public string LoadFailureReason => pluginModUsage?.IsFaulted == true ? "A required mod plugin failed." : loadFailureReason;

        [Resolved(canBeNull: true)]
        private INotificationOverlay pluginNotifications { get; set; }

        public bool LoadedBeatmapSuccessfully => DrawableRuleset?.Objects.Any() == true && LoadFailureReason == null;

        protected GameplayClockContainer GameplayClockContainer { get; private set; }

        public DimmableStoryboard DimmableStoryboard { get; private set; }

        private ParallaxContainer storyboardParallax;

        /// <summary>
        /// Whether failing should be allowed.
        /// By default, this checks whether all selected mods allow failing.
        /// </summary>
        protected virtual bool CheckModsAllowFailure() => GameplayState.Mods.OfType<IApplicableFailOverride>().All(mod => PluginModRegistry.InvokeOrDefault((Mod)mod, mod.PerformFail, false));

        public readonly PlayerConfiguration Configuration;

        /// <summary>
        /// The score for the current play session.
        /// Available only after the player is loaded.
        /// </summary>
        public Score Score { get; private set; }

        /// <summary>
        /// Create a new player instance.
        /// </summary>
        protected Player(PlayerConfiguration configuration = null)
        {
            Configuration = configuration ?? new PlayerConfiguration();
        }

        private ScreenSuspensionHandler screenSuspension;

        private DependencyContainer dependencies;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            => dependencies = new DependencyContainer(base.CreateChildDependencies(parent));

        protected override void LoadComplete()
        {
            base.LoadComplete();

            attachHudCamera();

            if (!LoadedBeatmapSuccessfully)
                return;

            PrepareReplay();

            ScoreProcessor.NewJudgement += _ => ScoreProcessor.PopulateScore(Score.ScoreInfo);
            ScoreProcessor.OnResetFromReplayFrame += () => ScoreProcessor.PopulateScore(Score.ScoreInfo);

            HealthProcessor.NewJudgement += _ => HealthProcessor.PopulateScore(Score.ScoreInfo);

            gameActive.BindValueChanged(_ => updatePauseOnFocusLostState(), true);
        }

        /// <summary>
        /// Run any recording / playback setup for replays.
        /// </summary>
        protected virtual void PrepareReplay()
        {
            DrawableRuleset.SetRecordTarget(Score);
        }

        private void attachHudCamera()
        {
            if (hudContainer == null || HUDOverlay == null || DrawableRuleset == null)
                return;

            if (DrawableRuleset.CreateGameplayCameraView(HUDOverlay) is Drawable hudCameraView)
                hudContainer.Add(hudCameraView);
        }

        [BackgroundDependencyLoader(true)]
        private void load(OsuConfigManager config, OsuGameBase game, CancellationToken cancellationToken)
        {
            if (Beatmap.Value is DummyWorkingBeatmap)
                return;

            IBeatmap playableBeatmap = loadPlayableBeatmap(out var gameplayMods, cancellationToken);

            if (playableBeatmap == null)
                return;

            if (!ModUtils.CheckModsBelongToRuleset(ruleset, gameplayMods.Where(mod => mod is not PluginMod)))
            {
                Logger.Log($@"Gameplay was started with a mod belonging to a ruleset different than '{ruleset.Description}'.", level: LogLevel.Important);
                return;
            }

            if (game != null)
                gameActive.BindTo(game.IsActive);

            DrawableRuleset = ruleset.CreateDrawableRulesetWith(playableBeatmap, gameplayMods);
            dependencies.CacheAs(DrawableRuleset);

            if (DrawableRuleset is IDrawableScrollingRuleset scrollingRuleset)
                dependencies.CacheAs(scrollingRuleset.ScrollingInfo);

            ScoreProcessor = ruleset.CreateScoreProcessor();
            ScoreProcessor.Mods.Value = gameplayMods;
            ScoreProcessor.ApplyBeatmap(playableBeatmap);

            dependencies.CacheAs(ScoreProcessor);

            var healthMod = gameplayMods.OfType<IApplicableHealthProcessor>().FirstOrDefault();
            if (healthMod != null)
                HealthProcessor = PluginModRegistry.InvokeOrDefault((Mod)healthMod, () => healthMod.CreateHealthProcessor(playableBeatmap.HitObjects[0].StartTime), null);
            HealthProcessor ??= ruleset.CreateHealthProcessor(playableBeatmap.HitObjects[0].StartTime);
            HealthProcessor.ApplyBeatmap(playableBeatmap);

            dependencies.CacheAs(HealthProcessor);

            InternalChildren = new Drawable[]
            {
                GameplayClockContainer = CreateGameplayClockContainer(Beatmap.Value, DrawableRuleset.GameplayStartTime),
            };

            AddInternal(screenSuspension = new ScreenSuspensionHandler(GameplayClockContainer));

            try
            {
                Score = CreateScore(playableBeatmap);
            }
            catch (InvalidOperationException e) when (gameplayMods.Any(mod => mod is PluginMod))
            {
                loadFailureReason = e.Message;
                return;
            }

            // ensure the score is in a consistent state with the current player.
            Score.ScoreInfo.BeatmapInfo = Beatmap.Value.BeatmapInfo;
            Score.ScoreInfo.BeatmapHash = Beatmap.Value.BeatmapInfo.Hash;
            Score.ScoreInfo.Ruleset = ruleset.RulesetInfo;
            Score.ScoreInfo.Mods = gameplayMods;

            dependencies.CacheAs(GameplayState = new GameplayState(playableBeatmap, ruleset, gameplayMods, Score, ScoreProcessor, HealthProcessor, Beatmap.Value.Storyboard, PlayingState));

            var rulesetSkinProvider = new RulesetSkinProvidingContainer(ruleset, playableBeatmap, Beatmap.Value.Skin);
            config.BindWith(OsuSetting.BeatmapSkins, rulesetSkinProvider.BeatmapSkins);
            config.BindWith(OsuSetting.BeatmapColours, rulesetSkinProvider.BeatmapColours);
            config.BindWith(OsuSetting.BeatmapHitsounds, rulesetSkinProvider.BeatmapHitsounds);

            GameplayClockContainer.Add(new GameplayScrollWheelHandling());

            breakSkipPeriods = GameplaySkipTiming.GetBreaks(playableBeatmap);

            // needs to exist in frame stable content, but is used by underlay layers so make sure assigned early.
            breakTracker = new BreakTracker(DrawableRuleset.GameplayStartTime, ScoreProcessor)
            {
                Breaks = breakSkipPeriods
            };

            // load the skinning hierarchy first.
            // this is intentionally done in two stages to ensure things are in a loaded state before exposing the ruleset to skin sources.
            GameplayClockContainer.Add(rulesetSkinProvider);

            if (cancellationToken.IsCancellationRequested)
                return;

            rulesetSkinProvider.AddRange(new Drawable[]
            {
                failAnimationContainer = new FailAnimationContainer(DrawableRuleset)
                {
                    OnComplete = onFailComplete,
                    Children = new[]
                    {
                        // underlay and gameplay should have access to the skinning sources.
                        createUnderlayComponents(Beatmap.Value),
                        createGameplayComponents()
                    }
                },
                FailOverlay = new FailOverlay
                {
                    SaveReplay = Configuration.AllowUserInteraction ? async () => await prepareAndImportScoreAsync(true).ConfigureAwait(false) : null,
                    OnRetry = Configuration.AllowUserInteraction ? () => Restart() : null,
                    OnQuit = () => PerformExitWithConfirmation(),
                },
            });

            if (cancellationToken.IsCancellationRequested)
                return;

            GameplayClockContainer.Add(exitOverlay = new HotkeyExitOverlay
            {
                Depth = float.MinValue,
                Action = () =>
                {
                    if (!this.IsCurrentScreen()) return;

                    PerformExit(skipTransition: true);
                },
            });

            if (Configuration.AllowRestart)
            {
                GameplayClockContainer.Add(retryOverlay = new HotkeyRetryOverlay
                {
                    Depth = float.MinValue,
                    Action = () =>
                    {
                        if (!this.IsCurrentScreen()) return;

                        Restart(true);
                    },
                });
            }

            dependencies.CacheAs(DrawableRuleset.FrameStableClock);
            dependencies.CacheAs<IGameplayClock>(DrawableRuleset.FrameStableClock);

            letterboxOverlay.Clock = DrawableRuleset.FrameStableClock;
            letterboxOverlay.ProcessCustomClock = false;

            // add the overlay components as a separate step as they proxy some elements from the above underlay/gameplay components.
            // also give the overlays the ruleset skin provider to allow rulesets to potentially override HUD elements (used to disable combo counters etc.)
            // we may want to limit this in the future to disallow rulesets from outright replacing elements the user expects to be there.
            var overlayComponents = createOverlayComponents();

            // ReplaySettingsOverlay needs the HUD for button positioning. Cache it before attaching the overlay,
            // as its skinnable components resolve dependencies on a background thread.
            dependencies.CacheAs(HUDOverlay);
            failAnimationContainer.Add(overlayComponents);

            if (!DrawableRuleset.AllowGameplayOverlays)
            {
                HUDOverlay.ShowHud.Value = false;
                HUDOverlay.ShowHud.Disabled = true;
                BreakOverlay.Hide();
            }

            DrawableRuleset.FrameStableClock.WaitingOnFrames.BindValueChanged(waiting =>
            {
                if (waiting.NewValue)
                    GameplayClockContainer.Stop();
                else
                    GameplayClockContainer.Start();
            });

            DrawableRuleset.IsPaused.BindValueChanged(_ =>
            {
                updateGameplayState();
                updateSampleDisabledState();
            });

            DrawableRuleset.FrameStableClock.IsCatchingUp.BindValueChanged(_ => updateSampleDisabledState());

            DrawableRuleset.HasReplayLoaded.BindValueChanged(_ => updateGameplayState());

            // bind clock into components that require it
            ((IBindable<bool>)DrawableRuleset.IsPaused).BindTo(GameplayClockContainer.IsPaused);

            DrawableRuleset.NewResult += r =>
            {
                HealthProcessor.ApplyResult(r);
                ScoreProcessor.ApplyResult(r);
                GameplayState.ApplyResult(r);
            };

            DrawableRuleset.RevertResult += r =>
            {
                HealthProcessor.RevertResult(r);
                ScoreProcessor.RevertResult(r);
            };

            DimmableStoryboard.HasStoryboardEnded.ValueChanged += _ => checkScoreCompleted();

            // Bind the judgement processors to ourselves
            ScoreProcessor.HasCompleted.BindValueChanged(_ => checkScoreCompleted());
            HealthProcessor.Failed += onFail;

            // Provide judgement processors to mods after they're loaded so that they're on the gameplay clock,
            // this is required for mods that apply transforms to these processors.
            ScoreProcessor.OnLoadComplete += _ =>
            {
                foreach (var mod in gameplayMods.OfType<IApplicableToScoreProcessor>())
                    PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToScoreProcessor(ScoreProcessor));
            };

            HealthProcessor.OnLoadComplete += _ =>
            {
                foreach (var mod in gameplayMods.OfType<IApplicableToHealthProcessor>())
                    PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToHealthProcessor(HealthProcessor));
            };

            IsBreakTime.BindTo(breakTracker.IsBreakTime);
            IsBreakTime.BindValueChanged(onBreakTimeChanged, true);

            config.BindWith(OsuSetting.UseResultsV2, useResultsV2);

            if (specialConfig != null)
            {
                allowBreakSkip = specialConfig.GetBindable<bool>(SpecialSetting.AllowBreakSkip);
                autoSkip = specialConfig.GetBindable<AutoSkipMode>(SpecialSetting.AutoSkip);
                autoSkip.BindValueChanged(_ => onAutoSkipChanged());
                gameplayParallax = specialConfig.GetBindable<bool>(SpecialSetting.GameplayParallax);
                gameplayParallax.BindValueChanged(_ => updateStoryboardParallax(), true);
            }
        }

        private void updateStoryboardParallax()
        {
            float amount = specialConfig?.Get<bool>(SpecialSetting.GameplayParallax) == false ? 0 : ParallaxContainer.DEFAULT_PARALLAX_AMOUNT;

            if (storyboardParallax != null)
                storyboardParallax.ParallaxAmount = amount;
        }

        protected virtual GameplayClockContainer CreateGameplayClockContainer(WorkingBeatmap beatmap, double gameplayStart) => new MasterGameplayClockContainer(beatmap, gameplayStart);

        private Drawable createUnderlayComponents(WorkingBeatmap working)
        {
            var container = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    storyboardParallax = new ParallaxContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ParallaxAmount = ParallaxContainer.DEFAULT_PARALLAX_AMOUNT,
                        Child = DimmableStoryboard = new DimmableStoryboard(GameplayState.Storyboard, GameplayState.Mods)
                        {
                            RelativeSizeAxes = Axes.Both
                        },
                    },
                    gameplayBackgroundFlash = new GameplayBackgroundFlash(),
                    letterboxOverlay = new LetterboxOverlay
                    {
                        BreakTracker = breakTracker,
                        Alpha = working.Beatmap.LetterboxInBreaks ? 1 : 0,
                    },
                    new KiaiGameplayFountains(),
                },
            };

            return container;
        }

        private Drawable createGameplayComponents() => new ScalingContainer(ScalingMode.Gameplay)
        {
            Children = new Drawable[]
            {
                DrawableRuleset.With(r =>
                    r.FrameStableComponents.Children = new Drawable[]
                    {
                        ScoreProcessor,
                        HealthProcessor,
                        new ComboEffects(ScoreProcessor),
                        breakTracker,
                    }),
            }
        };

        private Drawable createOverlayComponents()
        {
            Drawable storyboardOverlay = DimmableStoryboard.OverlayLayerContainer.CreateProxy();

            HUDOverlay = new HUDOverlay(DrawableRuleset, GameplayState.Mods, Configuration)
            {
                HoldToQuit =
                {
                    Action = () => PerformExitWithConfirmation(),
                    IsPaused = { BindTarget = GameplayClockContainer.IsPaused },
                    ReplayLoaded = { BindTarget = DrawableRuleset.HasReplayLoaded },
                },
                InputCountController =
                {
                    IsCounting =
                    {
                        Value = false
                    },
                },
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre
            };

            hudContainer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Child = HUDOverlay,
            };

            var container = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new[]
                {
                    storyboardOverlay,
                    hudContainer,
                    BreakOverlay = new BreakOverlay(ScoreProcessor)
                    {
                        Clock = DrawableRuleset.FrameStableClock,
                        ProcessCustomClock = false,
                        BreakTracker = breakTracker,
                    },
                    // display the cursor above some HUD elements.
                    DrawableRuleset.CreateGameplayCursorProxy(),
                    SkipIntroOverlay = CreateSkipOverlay(DrawableRuleset.GameplayStartTime).With(o =>
                    {
                        o.RequestSkip = RequestIntroSkip;
                    }),
                    skipOutroOverlay = new SkipOverlay(GameplayState.Storyboard.LatestEventTime ?? 0)
                    {
                        RequestSkip = () => progressToResults(false),
                        Alpha = 0
                    },
                    breakSkipOverlayContainer = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    DrawableRuleset.ResumeOverlay?.CreateProxy() ?? new Container(),
                    PauseOverlay = new PauseOverlay
                    {
                        OnResume = Resume,
                        Retries = RestartCount,
                        OnRetry = () => Restart(),
                        OnQuit = () => PerformExitWithConfirmation(),
                    },
                },
            };

            if (!Configuration.AllowSkipping || !DrawableRuleset.AllowGameplayOverlays)
            {
                SkipIntroOverlay.Expire();
                skipOutroOverlay.Expire();
            }

            return container;
        }

        protected virtual SkipOverlay CreateSkipOverlay(double startTime) => new SkipOverlay(startTime);

        private void onBreakTimeChanged(ValueChangedEvent<bool> isBreakTime)
        {
            updateGameplayState();
            updatePauseOnFocusLostState();
            HUDOverlay.InputCountController.IsCounting.Value = !isBreakTime.NewValue;
        }

        private void onAutoSkipChanged()
        {
            if (!isLocalGameplay)
                return;

            if (autoSkipIntroOutro && SkipIntroOverlay != null && SkipIntroOverlay.IsAlive)
                SkipIntroOverlay.SkipWhenReady();

            if (autoSkipIntroOutro && outroSkipPending)
            {
                outroSkipPending = false;
                progressToResults(false);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (pluginModUsage?.IsFaulted == true)
            {
                if (this.IsCurrentScreen())
                {
                    ValidForResume = false;
                    resultsDisplayDelegate?.Cancel();
                    if (GameplayState != null)
                        GameplayState.HasQuit = true;
                    pluginNotifications?.Post(new SimpleNotification { Text = "Gameplay ended because a required mod plugin failed." });
                    this.Exit();
                }
                return;
            }
            processPendingBreakSkip();
            updateBreakSkipping();
        }

        private void updateBreakSkipping()
        {
            if (breakSkipOverlayContainer == null)
                return;

            BreakPeriod current = findCurrentBreak();

            if (current == null || (!allowBreakSkip.Value && !autoSkipBreaks))
            {
                clearBreakSkipOverlay();
                return;
            }

            if (activeBreakSkipOverlay == null || activeBreak != current)
            {
                clearBreakSkipOverlay();

                double target = GameplaySkipTiming.GetBreakTarget(GameplayState.Beatmap, current);

                // The break may be too short, may contain an active object, or gameplay may already be past the safe resume point.
                if (!double.IsFinite(target) || target <= getBreakSkipCurrentTime())
                    return;

                activeBreak = current;
                activeBreakSkipOverlay = createBreakSkipOverlay(target);
                breakSkipOverlayContainer.Add(activeBreakSkipOverlay);
                activeBreakAutoSkipped = false;
            }

            if (autoSkipBreaks && !activeBreakAutoSkipped)
            {
                activeBreakAutoSkipped = true;
                activeBreakSkipOverlay.SkipWhenReady();
            }
        }

        private BreakPeriod findCurrentBreak()
        {
            if (!isLocalGameplay || !DrawableRuleset.AllowGameplayOverlays)
                return null;

            if (GameplayState.HasPassed || GameplayState.HasFailed || GameplayClockContainer.IsPaused.Value)
                return null;

            // Use the same clock as the break tracker and gameplay itself so the overlay does not appear a frame early/late.
            double time = DrawableRuleset.FrameStableClock.CurrentTime;

            return breakSkipPeriods.FirstOrDefault(b => b.Contains(time));
        }

        private SkipOverlay createBreakSkipOverlay(double target)
        {
            // skip overlays interpret their start time as the moment just after which the button fades out.
            // offsetting by the minimum skip time makes the overlay's skippable period span the entire break.
            return new SkipOverlay(target + MasterGameplayClockContainer.MINIMUM_SKIP_TIME)
            {
                RequestSkip = () => performBreakSkip(target)
            };
        }

        private void clearBreakSkipOverlay()
        {
            if (activeBreakSkipOverlay == null)
                return;

            activeBreakSkipOverlay.RemoveAndDisposeImmediately();
            activeBreakSkipOverlay = null;
            activeBreak = null;
            activeBreakAutoSkipped = false;
        }

        /// <summary>
        /// Skip forward to the safe resume point of the current break.
        /// </summary>
        private void performBreakSkip(double target)
        {
            if (!isLocalGameplay || !DrawableRuleset.AllowGameplayOverlays)
                return;

            // A stale overlay or a repeated automatic skip request may arrive after the clock has already passed the target.
            if (!double.IsFinite(target) || target <= getBreakSkipCurrentTime())
                return;

            // stop currently playing samples before the seek; the state is restored once the frame-stable clock has settled.
            samplePlaybackDisabled.Value = true;

            // the actual seek is deferred to the start of the next update (see processPendingBreakSkip)
            // so that the FrameStabilityContainer updates on the same frame that frame-stable playback is disabled.
            pendingBreakSkipTarget = target;
        }

        private void processPendingBreakSkip()
        {
            if (pendingBreakSkipTarget == null)
                return;

            double target = pendingBreakSkipTarget.Value;
            pendingBreakSkipTarget = null;

            if (GameplayClockContainer.IsPaused.Value
                || GameplayState.HasPassed
                || GameplayState.HasFailed
                || !double.IsFinite(target)
                || target <= getBreakSkipCurrentTime())
            {
                updateSampleDisabledState();
                return;
            }

            if (frameStablePlaybackResetDelegate?.Cancelled == false && !frameStablePlaybackResetDelegate.Completed)
                frameStablePlaybackResetDelegate.RunTask();

            // keep samples disabled until the seek has been consumed.
            samplePlaybackDisabled.Value = true;

            bool wasFrameStable = DrawableRuleset.FrameStablePlayback;
            DrawableRuleset.FrameStablePlayback = false;

            GameplayClockContainer.Seek(target);

            // delay resetting frame-stable playback for one frame to give the FrameStabilityContainer a chance to seek.
            // without this, the seek is discarded as a likely-invalid time value and gameplay freezes.
            frameStablePlaybackResetDelegate = ScheduleAfterChildren(() =>
            {
                DrawableRuleset.FrameStablePlayback = wasFrameStable;
                updateSampleDisabledState();
            });
        }

        /// <summary>
        /// The latest time known to either the master or frame-stable gameplay clock.
        /// Seeking from either clock's perspective must always move forward.
        /// </summary>
        private double getBreakSkipCurrentTime() => Math.Max(GameplayClockContainer.CurrentTime, DrawableRuleset.FrameStableClock.CurrentTime);

        private void cancelPendingBreakSkip()
        {
            if (pendingBreakSkipTarget == null)
                return;

            pendingBreakSkipTarget = null;
            updateSampleDisabledState();
        }

        private void updateGameplayState()
        {
            bool inGameplay = !DrawableRuleset.HasReplayLoaded.Value && !GameplayState.HasPassed && !GameplayState.HasFailed;
            bool inBreak = breakTracker.IsBreakTime.Value || DrawableRuleset.IsPaused.Value;

            if (inGameplay)
                playingState.Value = inBreak ? LocalUserPlayingState.Break : LocalUserPlayingState.Playing;
            else
                playingState.Value = LocalUserPlayingState.NotPlaying;

            localUserPlaying.Value = playingState.Value == LocalUserPlayingState.Playing;
            OverlayActivationMode.Value = playingState.Value == LocalUserPlayingState.Playing ? OverlayActivation.Disabled : OverlayActivation.UserTriggered;
        }

        private void updateSampleDisabledState()
        {
            samplePlaybackDisabled.Value = DrawableRuleset.FrameStableClock.IsCatchingUp.Value || GameplayClockContainer.IsPaused.Value;
        }

        private void updatePauseOnFocusLostState()
        {
            if (!PauseOnFocusLost || !pausingSupportedByCurrentState || breakTracker.IsBreakTime.Value)
                return;

            if (gameActive.Value == false)
            {
                bool paused = Pause();

                // if the initial pause could not be satisfied, the pause cooldown may be active.
                // reschedule the pause attempt until it can be achieved.
                if (!paused)
                    Scheduler.AddOnce(updatePauseOnFocusLostState);
            }
        }

        /// <summary>
        /// The mods to use when loading gameplay. Defaults to the currently selected mods.
        /// </summary>
        protected virtual IReadOnlyList<Mod> GetPlaybackMods() => Mods.Value;

        private IBeatmap loadPlayableBeatmap(out Mod[] gameplayMods, CancellationToken cancellationToken)
        {
            gameplayMods = Array.Empty<Mod>();
            IBeatmap playable;

            try
            {
                if (Beatmap.Value.Beatmap == null)
                    throw new InvalidOperationException("Beatmap was not loaded");

                var rulesetInfo = Ruleset.Value ?? Beatmap.Value.BeatmapInfo.Ruleset;
                ruleset = rulesetInfo.CreateInstance();

                if (ruleset == null)
                    throw new RulesetLoadException("Instantiation failure");

                // Resolve configured plugin mods against the current activation before taking a session lease.
                var playbackMods = GetPlaybackMods().Select(mod => PluginModRegistry.IsPluginIdentifier(mod.SerializationAcronym)
                    ? new APIMod(mod).ToMod(ruleset, allowOutOfRange: true)
                    : mod).ToArray();
                if (this is RoomSubmittingPlayer or SpectatorPlayer && playbackMods.Any(mod => PluginModRegistry.IsPluginIdentifier(mod.SerializationAcronym)))
                {
                    loadFailureReason = "Plugin mods can only be used in local gameplay and replays.";
                    return null;
                }

                try
                {
                    pluginModUsage = PluginModRegistry.AcquireUsage(playbackMods, ruleset.ShortName);
                }
                catch (InvalidOperationException e)
                {
                    loadFailureReason = e.Message;
                    return null;
                }

                gameplayMods = ruleset.CreateGameplayMods(playbackMods);
                pluginModUsage.AuthorizeMods(gameplayMods);
                if (gameplayMods.Any(mod => mod is UnknownMod))
                {
                    Logger.Log("Gameplay was started with an unknown mod applied.", level: LogLevel.Important);
                    return null;
                }

                try
                {
                    playable = Beatmap.Value.GetPlayableBeatmap(ruleset.RulesetInfo, gameplayMods, cancellationToken);
                }
                catch (BeatmapInvalidForRulesetException)
                {
                    Logger.Log($"The current beatmap is not playable in {ruleset.RulesetInfo.Name}!", level: LogLevel.Important);
                    return null;
                }

                if (playable.HitObjects.Count == 0)
                {
                    Logger.Log("Beatmap contains no hit objects!", level: LogLevel.Important);
                    return null;
                }
            }
            catch (OperationCanceledException)
            {
                // Load has been cancelled. No logging is required.
                return null;
            }
            catch (Exception e)
            {
                if (gameplayMods.Any(mod => mod is PluginMod))
                    loadFailureReason = e.Message;
                Logger.Error(e, "Could not load beatmap successfully!");
                //couldn't load, hard abort!
                return null;
            }

            return playable;
        }

        /// <summary>
        /// Attempts to complete a user request to exit gameplay, with confirmation.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>This should only be called in response to a user interaction. Exiting is not guaranteed.</item>
        /// <item>This will interrupt any pending progression to the results screen, even if the transition has begun.</item>
        /// </list>
        ///
        /// This method will show the pause or fail dialog before performing an exit.
        /// If a dialog is not yet displayed, the exit will be blocked and the relevant dialog will display instead.
        /// </remarks>
        /// <returns>Whether this call resulted in a final exit.</returns>
        protected bool PerformExitWithConfirmation()
        {
            bool pauseOrFailDialogVisible =
                PauseOverlay.State.Value == Visibility.Visible || FailOverlay.State.Value == Visibility.Visible;

            if (!pauseOrFailDialogVisible)
            {
                // if the fail animation is currently in progress, accelerate it (it will show the pause dialog on completion).
                if (ValidForResume && GameplayState.HasFailed)
                {
                    failAnimationContainer.FinishTransforms(true);
                    return false;
                }

                // even if this call has requested a dialog, there is a chance the current player mode doesn't support pausing.
                if (pausingSupportedByCurrentState)
                {
                    // in the case a dialog needs to be shown, attempt to pause and show it.
                    // this may fail (see internal checks in Pause()) but the fail cases are temporary, so don't fall through to Exit().
                    Pause();
                    return false;
                }
            }

            return PerformExit();
        }

        /// <summary>
        /// Attempts to complete a user request to exit gameplay.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>This should only be called in response to a user interaction. Exiting is not guaranteed.</item>
        /// <item>This will interrupt any pending progression to the results screen, even if the transition has begun.</item>
        /// </list>
        /// </remarks>
        /// <param name="skipTransition">Whether the exit should perform without a transition, because the screen had faded to black already.</param>
        /// <returns>Whether this call resulted in a final exit.</returns>
        protected bool PerformExit(bool skipTransition = false)
        {
            cancelPendingBreakSkip();

            // Matching osu!stable behaviour, if the results screen is pending and the user requests an exit,
            // show the results instead.
            if (GameplayState.HasPassed && !isRestarting)
            {
                progressToResults(false);
                return false;
            }

            // import current score if possible.
            prepareAndImportScoreAsync();

            if (this.IsCurrentScreen())
            {
                skipExitTransition = skipTransition;

                // The actual exit is performed if
                // - the pause / fail dialog was not requested
                // - the pause / fail dialog was requested but is already displayed (user showing intention to exit).
                // - the pause / fail dialog was requested but couldn't be displayed due to the type or state of this Player instance.
                this.Exit();
            }
            else
            {
                // May be restarting from results screen.
                if (this.GetChildScreen() != null)
                    this.MakeCurrent();
            }

            return true;
        }

        protected virtual void RequestIntroSkip()
        {
            PerformIntroSkip();
        }

        /// <summary>
        /// Skip forward to the next valid skip point.
        /// </summary>
        /// <param name="fullLength"><c>true</c> to skip as close to gameplay as possible, or <c>false</c> to skip only to the next valid skip point.</param>
        protected void PerformIntroSkip(bool fullLength = false)
        {
            // user requested skip
            // disable sample playback to stop currently playing samples and perform skip
            samplePlaybackDisabled.Value = true;

            (GameplayClockContainer as MasterGameplayClockContainer)?.Skip(fullLength);

            // return samplePlaybackDisabled.Value to what is defined by the beatmap's current state
            updateSampleDisabledState();
        }

        /// <summary>
        /// Seek to a specific time in gameplay.
        /// </summary>
        /// <param name="time">The destination time to seek to.</param>
        public void Seek(double time) => GameplayClockContainer.Seek(time);

        private ScheduledDelegate frameStablePlaybackResetDelegate;

        /// <summary>
        /// Specify and seek to a custom start time from which gameplay should be observed.
        /// </summary>
        /// <remarks>
        /// This performs a non-frame-stable seek. Intermediate hitobject judgements may not be applied or reverted correctly during this seek.
        /// </remarks>
        /// <param name="time">The destination time to seek to.</param>
        protected void SetGameplayStartTime(double time)
        {
            if (frameStablePlaybackResetDelegate?.Cancelled == false && !frameStablePlaybackResetDelegate.Completed)
                frameStablePlaybackResetDelegate.RunTask();

            bool wasFrameStable = DrawableRuleset.FrameStablePlayback;
            DrawableRuleset.FrameStablePlayback = false;

            GameplayClockContainer.Reset(time);

            // Delay resetting frame-stable playback for one frame to give the FrameStabilityContainer a chance to seek.
            frameStablePlaybackResetDelegate = ScheduleAfterChildren(() => DrawableRuleset.FrameStablePlayback = wasFrameStable);
        }

        /// <summary>
        /// Restart gameplay via a parent <see cref="PlayerLoader"/>.
        /// <remarks>This can be called from a child screen in order to trigger the restart process.</remarks>
        /// </summary>
        /// <param name="quickRestart">Whether a quick restart was requested (skipping intro etc.).</param>
        /// <returns>Whether this call resulted in a restart.</returns>
        public bool Restart(bool quickRestart = false)
        {
            if (!Configuration.AllowRestart)
                return false;

            isRestarting = true;

            // at the point of restarting the track should either already be paused or the volume should be zero.
            // stopping here is to ensure music doesn't become audible after exiting back to PlayerLoader.
            musicController.Stop();

            skipExitTransition = quickRestart;
            PrepareLoaderForRestart?.Invoke(quickRestart);

            events.Publish(new GameplayRestartedEvent(this) { UI = this });

            return PerformExit(quickRestart);
        }

        /// <summary>
        /// This delegate, when set, means the results screen has been queued to appear.
        /// The display of the results screen may be delayed by any work being done in <see cref="PrepareScoreForResultsAsync"/>.
        /// </summary>
        /// <remarks>
        /// Once set, this can *only* be cancelled by rewinding, ie. if <see cref="JudgementProcessor.HasCompleted">ScoreProcessor.HasCompleted</see> becomes <see langword="false"/>.
        /// Even if the user requests an exit, it will forcefully proceed to the results screen (see special case in <see cref="OnExiting"/>).
        /// </remarks>
        private ScheduledDelegate resultsDisplayDelegate;

        /// <summary>
        /// A task which asynchronously prepares a completed score for display at results.
        /// This may include performing net requests or importing the score into the database, generally to ensure things are in a sane state for the play session.
        /// </summary>
        private Task<ScoreInfo> prepareScoreForDisplayTask;

        /// <summary>
        /// Handles changes in player state which may progress the completion of gameplay / this screen's lifetime.
        /// </summary>
        private void checkScoreCompleted()
        {
            // If this player instance is in the middle of an exit, don't attempt any kind of state update.
            if (!this.IsCurrentScreen())
                return;

            // Handle cases of arriving at this method when not in a completed state.
            // - When a storyboard completion triggered this call earlier than gameplay finishes.
            // - When a replay has been rewound before a queued resultsDisplayDelegate has run.
            //
            // Currently, even if this scenario is hit, prepareAndImportScoreAsync has already been queued (and potentially run).
            // In the scenarios above, this is a non-issue, but it still feels a bit convoluted to have to cancel in this method.
            // Maybe this can be improved with further refactoring.
            if (!ScoreProcessor.HasCompleted.Value)
            {
                resultsDisplayDelegate?.Cancel();
                resultsDisplayDelegate = null;

                GameplayState.HasPassed = false;
                ValidForResume = true;
                outroSkipPending = false;
                skipOutroOverlay.Hide();
                return;
            }

            // Only show the completion screen if the player hasn't failed
            if (GameplayState.HasFailed)
                return;

            bool wasAlreadyPassed = GameplayState.HasPassed;

            GameplayState.HasPassed = true;

            if (!wasAlreadyPassed)
                events.Publish(new GameplayPassedEvent(this, Score.ScoreInfo) { UI = this });

            // Setting this early in the process means that even if something were to go wrong in the order of events following, there
            // is no chance that a user could return to the (already completed) Player instance from a child screen.
            ValidForResume = false;

            bool storyboardStillRunning = DimmableStoryboard.ContentDisplayed && !DimmableStoryboard.HasStoryboardEnded.Value;

            // If the current beatmap has a storyboard, this method will be called again on storyboard completion.
            // Alternatively, the user may press the outro skip button, forcing immediate display of the results screen.
            if (storyboardStillRunning)
            {
                if (autoSkipIntroOutro && isLocalGameplay)
                {
                    outroSkipPending = false;
                    progressToResults(false);
                }
                else
                {
                    outroSkipPending = true;
                    skipOutroOverlay.Show();
                }

                return;
            }

            progressToResults(true);
        }

        /// <summary>
        /// Queue the results screen for display.
        /// </summary>
        /// <remarks>
        /// A final display will only occur once all work is completed in <see cref="PrepareScoreForResultsAsync"/>. This means that even after calling this method, the results screen will never be shown until <see cref="JudgementProcessor.HasCompleted">ScoreProcessor.HasCompleted</see> becomes <see langword="true"/>.
        /// </remarks>
        /// <param name="withDelay">Whether a minimum delay (<see cref="RESULTS_DISPLAY_DELAY"/>) should be added before the screen is displayed.</param>
        private void progressToResults(bool withDelay)
        {
            if (!Configuration.ShowResults)
                return;

            outroSkipPending = false;

            // Setting this early in the process means that even if something were to go wrong in the order of events following, there
            // is no chance that a user could return to the (already completed) Player instance from a child screen.
            ValidForResume = false;

            double delay = withDelay ? RESULTS_DISPLAY_DELAY : 0;

            resultsDisplayDelegate?.Cancel();
            resultsDisplayDelegate = new ScheduledDelegate(() =>
            {
                if (prepareScoreForDisplayTask == null)
                {
                    // Try importing score since the task hasn't been invoked yet.
                    prepareAndImportScoreAsync();
                    return;
                }

                if (!prepareScoreForDisplayTask.IsCompleted)
                    // If the asynchronous preparation has not completed, keep repeating this delegate.
                    return;

                resultsDisplayDelegate?.Cancel();

                if (prepareScoreForDisplayTask.GetResultSafely() == null)
                {
                    // If score import did not occur, we do not want to show the results screen.
                    return;
                }

                if (!this.IsCurrentScreen())
                    // This player instance may already be in the process of exiting.
                    return;

                OnShowingResults?.Invoke();
                this.Push(CreateResults(prepareScoreForDisplayTask.GetResultSafely()));
            }, Time.Current + delay, 50);

            Scheduler.Add(resultsDisplayDelegate);
        }

        /// <summary>
        /// Asynchronously run score preparation operations (database import, online submission etc.).
        /// </summary>
        /// <param name="forceImport">Whether the score should be imported even if non-passing (or the current configuration doesn't allow for it).</param>
        /// <returns>The final score.</returns>
        [ItemCanBeNull]
        private Task<ScoreInfo> prepareAndImportScoreAsync(bool forceImport = false)
        {
            // Ensure we are not writing to the replay any more, as we are about to consume and store the score.
            DrawableRuleset.SetRecordTarget(null);

            if (prepareScoreForDisplayTask != null)
                return prepareScoreForDisplayTask;

            // We do not want to import the score in cases where we don't show results
            bool canShowResults = Configuration.ShowResults && ScoreProcessor.HasCompleted.Value && GameplayState.HasPassed;
            if (!canShowResults && !forceImport)
                return Task.FromResult<ScoreInfo>(null);

            // Clone score before beginning any async processing.
            // - Must be run synchronously as the score may potentially be mutated in the background.
            // - Must be cloned for the same reason.
            Score scoreCopy = Score.DeepClone();

            return prepareScoreForDisplayTask = Task.Run(async () =>
            {
                try
                {
                    await PrepareScoreForResultsAsync(scoreCopy).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, @"Score preparation failed!");
                }

                try
                {
                    await ImportScore(scoreCopy).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, @"Score import failed!");
                }

                return scoreCopy.ScoreInfo;
            });
        }

        #region Fail Logic

        protected FailOverlay FailOverlay { get; private set; }

        private FailAnimationContainer failAnimationContainer;

        private bool onFail()
        {
            // Failing after the quit sequence has started may cause weird side effects with the fail animation / effects.
            if (GameplayState.HasQuit)
                return false;

            if (!CheckModsAllowFailure())
                return false;

            PerformFail();
            return true;
        }

        /// <summary>
        /// Called when the player is determined to have failed.
        /// </summary>
        protected virtual void PerformFail()
        {
            Debug.Assert(!GameplayState.HasFailed);
            Debug.Assert(!GameplayState.HasPassed);
            Debug.Assert(!GameplayState.HasQuit);

            GameplayState.HasFailed = true;

            events.Publish(new GameplayFailedEvent(this, Score.ScoreInfo) { UI = this });

            updateGameplayState();

            // There is a chance that we could be in a paused state as the ruleset's internal clock (see FrameStabilityContainer)
            // could process an extra frame after the GameplayClock is stopped.
            // In such cases we want the fail state to precede a user triggered pause.
            if (PauseOverlay.State.Value == Visibility.Visible)
                PauseOverlay.Hide();

            bool restartOnFail = GameplayState.Mods.OfType<IApplicableFailOverride>().Any(mod => PluginModRegistry.InvokeOrDefault((Mod)mod, () => mod.RestartOnFail, false));
            if (!restartOnFail)
                failAnimationContainer.Start();

            // Failures can be triggered either by a judgement, or by a mod.
            //
            // For the case of a judgement, due to ordering considerations, ScoreProcessor will not have received
            // the final judgement which triggered the failure yet (see DrawableRuleset.NewResult handling above).
            //
            // A schedule here ensures that any lingering judgements from the current frame are applied before we
            // finalise the score as "failed".
            Schedule(() =>
            {
                ConcludeFailedScore(Score);

                if (restartOnFail)
                    Restart(true);
            });
        }

        /// <summary>
        /// Performs last operations on the supplied <paramref name="score"/> before this <see cref="Player"/> is definitively exited due to failing.
        /// </summary>
        protected virtual void ConcludeFailedScore(Score score)
        {
            ScoreProcessor.FailScore(score.ScoreInfo);
        }

        /// <summary>
        /// Invoked when the fail animation has finished.
        /// </summary>
        private void onFailComplete()
        {
            GameplayClockContainer.Stop();

            FailOverlay.Retries = RestartCount;
            FailOverlay.Show();
        }

        #endregion

        #region Pause Logic

        public bool IsResuming { get; private set; }

        /// <summary>
        /// The amount of gameplay time after which a second pause is allowed.
        /// </summary>
        protected virtual double PauseCooldownDuration => 1000;

        protected PauseOverlay PauseOverlay { get; private set; }

        private double? lastPauseActionTime;

        private HotkeyRetryOverlay retryOverlay;
        private HotkeyExitOverlay exitOverlay;

        protected bool PauseCooldownActive =>
            PlayingState.Value == LocalUserPlayingState.Playing && lastPauseActionTime.HasValue && GameplayClockContainer.CurrentTime < lastPauseActionTime + PauseCooldownDuration;

        /// <summary>
        /// A set of conditionals which defines whether the current game state and configuration allows for
        /// pausing to be attempted via <see cref="Pause"/>. If false, the game should generally exit if a user pause
        /// is attempted.
        /// </summary>
        private bool pausingSupportedByCurrentState =>
            // must pass basic screen conditions (beatmap loaded, instance allows pause)
            LoadedBeatmapSuccessfully && Configuration.AllowPause && ValidForResume
            // replays cannot be paused and exit immediately
            && !DrawableRuleset.HasReplayLoaded.Value
            // cannot pause if we are already in a fail state
            && !GameplayState.HasFailed;

        private bool canResume =>
            // cannot resume from a non-paused state
            GameplayClockContainer.IsPaused.Value
            // cannot resume if we are already in a fail state
            && !GameplayState.HasFailed
            // already resuming
            && !IsResuming;

        public virtual bool Pause()
        {
            if (!pausingSupportedByCurrentState) return false;

            if (!IsResuming && PauseCooldownActive)
                return false;

            if (IsResuming)
            {
                DrawableRuleset.CancelResume();
                IsResuming = false;
            }

            cancelPendingBreakSkip();

            GameplayClockContainer.Stop();
            PauseOverlay.Show();
            lastPauseActionTime = GameplayClockContainer.CurrentTime;

            events.Publish(new GameplayPausedEvent(this) { UI = this });
            return true;
        }

        public void Resume()
        {
            if (!canResume) return;

            IsResuming = true;
            PauseOverlay.Hide();

            // breaks and time-based conditions may allow instant resume.
            if (breakTracker.IsBreakTime.Value)
                completeResume();
            else
                DrawableRuleset.RequestResume(completeResume);

            void completeResume()
            {
                GameplayClockContainer.Start();
                IsResuming = false;

                events.Publish(new GameplayResumedEvent(this) { UI = this });
            }
        }

        #endregion

        #region Screen Logic

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);

            if (!LoadedBeatmapSuccessfully)
                return;

            Alpha = 0;
            this
                .ScaleTo(0.7f)
                .ScaleTo(1, 750, Easing.OutQuint)
                .Delay(250)
                .FadeIn(250);

            ApplyToBackground(b =>
            {
                b.IgnoreUserSettings.Value = false;
                b.BlurAmount.Value = 0;
                b.FadeColour(Color4.White, 250);

                // bind component bindables.
                ((IBindable<bool>)b.IsBreakTime).BindTo(breakTracker.IsBreakTime);

                b.StoryboardReplacesBackground.BindTo(storyboardReplacesBackground);

                if (gameplayBackgroundFlash != null)
                    gameplayBackgroundFlash.IgnoreUserSettings.BindTo(b.IgnoreUserSettings);

                failAnimationContainer.Background = b;
            });

            HUDOverlay.IsPlaying.BindTo(localUserPlaying);
            ShowingOverlayComponents.BindTo(HUDOverlay.ShowHud);

            DimmableStoryboard.IsBreakTime.BindTo(breakTracker.IsBreakTime);

            if (gameplayBackgroundFlash != null)
                gameplayBackgroundFlash.IsBreakTime.BindTo(breakTracker.IsBreakTime);

            storyboardReplacesBackground.Value = GameplayState.Storyboard.ReplacesBackground && GameplayState.Storyboard.HasDrawable;

            foreach (var mod in GameplayState.Mods.OfType<IApplicableToPlayer>())
            {
                if (!PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToPlayer(this)))
                    return;
            }

            foreach (var mod in GameplayState.Mods.OfType<IApplicableToBreakTime>())
            {
                if (!PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToBreakTime(breakTracker.IsBreakTime)))
                    return;
            }

            foreach (var mod in GameplayState.Mods.OfType<IApplicableToHUD>())
            {
                if (!PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToHUD(HUDOverlay)))
                    return;
            }

            foreach (var mod in GameplayState.Mods.OfType<IApplicableToTrack>())
            {
                if (!PluginModRegistry.TryInvoke((Mod)mod, () => mod.ApplyToTrack(GameplayClockContainer.AdjustmentsFromMods)))
                    return;
            }

            updateGameplayState();

            GameplayClockContainer.FadeInFromZero(750, Easing.OutQuint);

            StartGameplay();
            OnGameplayStarted?.Invoke();

            events.Publish(new GameplayLoadedEvent(this) { UI = this });
        }

        /// <summary>
        /// Called to trigger the starting of the gameplay clock and underlying gameplay.
        /// This will be called on entering the player screen once. A derived class may block the first call to this to delay the start of gameplay.
        /// </summary>
        protected virtual void StartGameplay()
        {
            if (GameplayClockContainer.IsRunning)
                Logger.Error(new InvalidOperationException($"{nameof(StartGameplay)} should not be called when the gameplay clock is already running"), "Clock failure");

            GameplayClockContainer.Reset(startClock: true);

            if (Configuration.AutomaticallySkipIntro || AutoSkipIntroEnabled)
                SkipIntroOverlay.SkipWhenReady();
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            Debug.Assert(!ValidForResume);

            screenSuspension?.RemoveAndDisposeImmediately();

            // If these are not disposed, audio volume dimming can get stuck.
            retryOverlay?.RemoveAndDisposeImmediately();
            exitOverlay?.RemoveAndDisposeImmediately();

            fadeOut();
            base.OnSuspending(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            if (isDisposing)
                pluginModUsage?.Dispose();
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            screenSuspension?.RemoveAndDisposeImmediately();

            // Eagerly clean these up as disposal of child components is asynchronous and may leave sounds playing beyond user expectations.
            failAnimationContainer?.Stop();
            PauseOverlay?.StopAllSamples();
            FailOverlay?.StopAllSamples();

            if (LoadedBeatmapSuccessfully && !GameplayState.HasPassed)
            {
                Debug.Assert(resultsDisplayDelegate == null);

                if (!GameplayState.HasFailed)
                    GameplayState.HasQuit = true;

                if (DrawableRuleset.ReplayScore == null)
                    ScoreProcessor.FailScore(Score.ScoreInfo);
            }

            // A restart also routes through exit; in that case the dedicated restart event covers it.
            if (GameplayState?.HasQuit == true && !isRestarting)
                events.Publish(new GameplayExitedEvent(this) { UI = this });

            // GameplayClockContainer performs seeks / start / stop operations on the beatmap's track.
            // as we are no longer the current screen, we cannot guarantee the track is still usable.
            (GameplayClockContainer as MasterGameplayClockContainer)?.StopUsingBeatmapClock();

            musicController.ResetTrackAdjustments();

            fadeOut();

            return base.OnExiting(e);
        }

        /// <summary>
        /// Creates the player's <see cref="Scoring.Score"/>.
        /// </summary>
        /// <param name="beatmap"></param>
        /// <returns>The <see cref="Scoring.Score"/>.</returns>
        protected virtual Score CreateScore(IBeatmap beatmap) => new Score
        {
            ScoreInfo = new ScoreInfo
            {
                User = api.LocalUser.Value,
                ClientVersion = game.Version,
            },
        };

        /// <summary>
        /// Imports the player's <see cref="Scoring.Score"/> to the local database.
        /// </summary>
        /// <param name="score">The <see cref="Scoring.Score"/> to import.</param>
        /// <returns>The imported score.</returns>
        protected virtual Task ImportScore(Score score)
        {
            // Replays are already populated and present in the game's database, so should not be re-imported.
            if (DrawableRuleset.ReplayScore != null)
                return Task.CompletedTask;

            ByteArrayArchiveReader replayReader = null;

            if (score.ScoreInfo.Ruleset.IsLegacyRuleset())
            {
                using (var stream = new MemoryStream())
                {
                    new LegacyScoreEncoder(score, GameplayState.Beatmap).Encode(stream);
                    replayReader = new ByteArrayArchiveReader(stream.ToArray(), "replay.osr");
                }
            }

            else if (GameplayState.Ruleset.ReplayFormat is { } replayFormat && score.Replay.Frames.Count > 0)
            {
                using (var stream = new MemoryStream())
                {
                    replayFormat.Write(score, stream);
                    replayReader = new ByteArrayArchiveReader(stream.ToArray(), "replay.osr");
                }
            }

            // the import process will re-attach managed beatmap/rulesets to this score. we don't want this for now, so create a temporary copy to import.
            var importableScore = score.ScoreInfo.DeepClone();

            var imported = scoreManager.Import(importableScore, replayReader);
            Debug.Assert(imported != null);

            imported.PerformRead(s =>
            {
                // because of the clone above, it's required that we copy back the post-import hash/ID to use for availability matching.
                score.ScoreInfo.Hash = s.Hash;
                score.ScoreInfo.ID = s.ID;
                score.ScoreInfo.Files.AddRange(s.Files.Detach());
            });

            return Task.CompletedTask;
        }

        /// <summary>
        /// Prepare the <see cref="Scoring.Score"/> for display at results.
        /// </summary>
        /// <param name="score">The <see cref="Scoring.Score"/> to prepare.</param>
        /// <returns>A task that prepares the provided score. On completion, the score is assumed to be ready for display.</returns>
        protected virtual Task PrepareScoreForResultsAsync(Score score) => Task.CompletedTask;

        /// <summary>
        /// Creates the results screen for a <see cref="ScoreInfo"/>.
        /// </summary>
        /// <param name="score">The <see cref="ScoreInfo"/> to be displayed in the results screen.</param>
        protected abstract IOsuScreen CreateResults(ScoreInfo score);

        private void fadeOut()
        {
            if (!skipExitTransition)
                this.FadeOut(250);

            if (this.IsCurrentScreen())
            {
                ApplyToBackground(b =>
                {
                    b.IgnoreUserSettings.Value = true;

                    // May be null if the load never completed.
                    if (breakTracker != null)
                    {
                        b.IsBreakTime.UnbindFrom(breakTracker.IsBreakTime);
                        b.IsBreakTime.Value = false;
                    }
                });

                storyboardReplacesBackground.Value = false;
            }
        }

        #endregion

        IBindable<bool> ISamplePlaybackDisabler.SamplePlaybackDisabled => samplePlaybackDisabled;

        public IBindable<LocalUserPlayingState> PlayingState => playingState;
    }
}
