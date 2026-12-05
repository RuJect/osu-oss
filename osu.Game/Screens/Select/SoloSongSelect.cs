// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Play;
using osu.Game.Users;
using osu.Game.Utils;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Screens.Select
{
    public partial class SoloSongSelect : SongSelect, BlenderPlayer.IBlenderRestart
    {
        public override bool AllowLegacyFooterSkinning => true;

        protected override UserActivity InitialActivity => new UserActivity.ChoosingBeatmap();

        private PlayerLoader? playerLoader;
        private CancellationTokenSource? blenderPreparation;
        private BlenderModOverlay? blenderModOverlay;
        private IDisposable? blenderModOverlayRegistration;
        private readonly BindableBool blenderActive = new BindableBool();

        [Resolved]
        private IRulesetStore installedRulesets { get; set; } = null!;
        private IReadOnlyList<Mod>? modsAtGameplayStart;

        [Resolved]
        private BeatmapSetOverlay? beatmapOverlay { get; set; }

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private IOverlayManager? blenderOverlayManager { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private Sample? sampleConfirmSelection { get; set; }

        [BackgroundDependencyLoader]
        private void load(AudioManager audio)
        {
            sampleConfirmSelection = audio.Samples.Get(@"SongSelect/confirm-selection");

            AddInternal(new SongSelectTouchInputDetector());

            if (game != null)
            {
                blenderActive.BindTo(game.Blender.Active);
                blenderActive.BindValueChanged(change =>
                {
                    if (!change.NewValue)
                    {
                        blenderPreparation?.Cancel();
                        blenderModOverlay?.Hide();
                    }
                });
            }
        }

        public override IEnumerable<OsuMenuItem> GetForwardActions(BeatmapInfo beatmap)
        {
            yield return new OsuMenuItem(ButtonSystemStrings.Play.ToSentence(), MenuItemType.Highlighted, () => SelectAndRun(beatmap, OnStart)) { Icon = FontAwesome.Solid.Check };
            yield return new OsuMenuItem(ButtonSystemStrings.Edit.ToSentence(), MenuItemType.Standard, () => Edit(beatmap)) { Icon = FontAwesome.Solid.PencilAlt };

            yield return new OsuMenuItemSpacer();

            if (beatmap.OnlineID > 0)
            {
                yield return new OsuMenuItem(LocalisableString.Interpolate($@"{CommonStrings.Details}..."), MenuItemType.Standard, () => beatmapOverlay?.FetchAndShowBeatmap(beatmap.OnlineID));

                if (beatmap.GetOnlineURL(api, Ruleset.Value) is string url)
                    yield return new OsuMenuItem(CommonStrings.CopyLink, MenuItemType.Standard, () => game?.CopyToClipboard(url));

                yield return new OsuMenuItemSpacer();
            }

            foreach (var i in CreateCollectionMenuActions(beatmap))
                yield return i;

            if (beatmap.LastPlayed == null)
                yield return new OsuMenuItem(SongSelectStrings.MarkAsPlayed, MenuItemType.Standard, () => beatmaps.MarkPlayed(beatmap)) { Icon = FontAwesome.Solid.TimesCircle };
            else
                yield return new OsuMenuItem(SongSelectStrings.RemoveFromPlayed, MenuItemType.Standard, () => beatmaps.MarkNotPlayed(beatmap)) { Icon = FontAwesome.Solid.TimesCircle };

            yield return new OsuMenuItem(SongSelectStrings.ClearAllLocalScores, MenuItemType.Destructive, () => ClearLocalScores(beatmap))
            {
                Icon = FontAwesome.Solid.Eraser
            };

            if (beatmaps.CanHide(beatmap))
                yield return new OsuMenuItem(WebCommonStrings.ButtonsHide.ToSentence(), MenuItemType.Standard, () => beatmaps.Hide(beatmap));
        }

        public override void ToggleModSelection()
        {
            if (game?.Blender.Active.Value != true)
            {
                base.ToggleModSelection();
                return;
            }

            if (blenderModOverlay == null)
            {
                blenderModOverlay = new BlenderModOverlay(game.Blender, installedRulesets);
                blenderModOverlay.Ruleset.BindTo(Ruleset);
                blenderModOverlay.Beatmap.BindTo(Beatmap);
                blenderModOverlayRegistration = blenderOverlayManager?.RegisterBlockingOverlay(blenderModOverlay);
                if (blenderModOverlayRegistration == null)
                    AddInternal(blenderModOverlay);
                blenderModOverlay.State.BindValueChanged(change =>
                {
                    if (change.NewValue != Visibility.Hidden)
                        return;

                    var previous = blenderModOverlay;
                    blenderModOverlay = null;
                    if (blenderModOverlayRegistration != null)
                        blenderModOverlayRegistration.Dispose();
                    else
                        previous?.Expire();

                    blenderModOverlayRegistration = null;
                });
            }

            blenderModOverlay?.ToggleVisibility();
        }

        public override bool OnBackButton()
        {
            if (blenderModOverlay?.State.Value != Visibility.Visible)
                return base.OnBackButton();

            blenderModOverlay.Hide();
            return true;
        }

        protected override void OnStart()
        {
            if (playerLoader != null || blenderPreparation != null) return;

            bool autoplayRequested = GetContainingInputManager()?.CurrentState?.Keyboard.ControlPressed == true;
            bool blenderSelected = game?.Blender.Active.Value == true;
            if (blenderSelected)
            {
                if (blenderModOverlay?.State.Value == Visibility.Visible)
                    return;

                var layers = game!.Blender.Snapshot();
                if (layers.Length > 0)
                {
                    startBlender(Beatmap.Value, layers, autoplayRequested: autoplayRequested);
                    return;
                }
            }

            modsAtGameplayStart = Mods.Value.Select(m => m.DeepClone()).ToArray();

            if (blenderSelected)
                Mods.Value = Array.Empty<Mod>();

            // Ctrl+Enter should start map with autoplay enabled.
            if (autoplayRequested)
            {
                var autoInstance = getAutoplayMod();

                if (autoInstance == null)
                {
                    notifications?.Post(new SimpleNotification
                    {
                        Text = NotificationsStrings.NoAutoplayMod
                    });
                    return;
                }

                var mods = Mods.Value.Append(autoInstance).ToArray();

                if (!ModUtils.CheckCompatibleSet(mods, out var invalid))
                    mods = mods.Except(invalid).Append(autoInstance).ToArray();

                Mods.Value = mods;
            }

            sampleConfirmSelection?.Play();

            this.Push(playerLoader = new PlayerLoader(createPlayer));

            Player createPlayer()
            {
                Player player;

                var replayGeneratingMod = Mods.Value.OfType<ICreateReplayData>().FirstOrDefault();

                if (replayGeneratingMod != null)
                {
                    player = new ReplayPlayer(replayGeneratingMod.CreateScoreFromReplayData);
                }
                else
                {
                    player = new SoloPlayer();
                }

                return player;
            }
        }

        void BlenderPlayer.IBlenderRestart.RestartBlender(WorkingBeatmap beatmap, IReadOnlyList<BlenderLayer> layers, int retries) =>
            Schedule(() => startBlender(beatmap, layers, retries));

        private void startBlender(WorkingBeatmap beatmap, IReadOnlyList<BlenderLayer> layers, int retries = 0, bool autoplayRequested = false)
        {
            if (blenderPreparation != null || !this.IsCurrentScreen())
                return;

            var preparation = blenderPreparation = new CancellationTokenSource();
            _ = prepareAndPushBlender();

            async Task prepareAndPushBlender()
            {
                BlenderPlayer? player = null;
                Exception? failure = null;

                try
                {
                    player = await Task.Run(() =>
                    {
                        var gameplayLayers = autoplayRequested ? layers.Select(layer => layer.WithAutoplay()).ToArray() : layers;
                        return new BlenderPlayer(beatmap, gameplayLayers, preparation.Token, retries);
                    }, preparation.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (preparation.IsCancellationRequested)
                {
                }
                catch (Exception ex)
                {
                    failure = ex;
                }

                Schedule(() =>
                {
                    bool cancelled = preparation.IsCancellationRequested;
                    blenderPreparation = null;
                    preparation.Dispose();

                    if (cancelled || !this.IsCurrentScreen() || !blenderActive.Value || !ReferenceEquals(Beatmap.Value, beatmap))
                    {
                        player?.Dispose();
                        return;
                    }

                    if (failure != null)
                    {
                        Logger.Error(failure, "Could not start osu!blender.");
                        notifications?.Post(new SimpleNotification { Text = failure.Message });
                        return;
                    }

                    if (player != null)
                    {
                        sampleConfirmSelection?.Play();
                        this.Push(player);
                    }
                });
            }
        }

        internal void RemoveFromUnplayed(BeatmapInfo beatmap)
        {
            if (beatmap.LastPlayed == null)
                beatmaps.MarkPlayed(beatmap);
        }

        internal void ClearLocalScores(BeatmapInfo beatmap) => dialogOverlay?.Push(new BeatmapClearScoresDialog(beatmap));

        public void Edit(BeatmapInfo beatmap)
        {
            if (!this.IsCurrentScreen())
                return;

            SelectAndRun(beatmap, () => this.Push(new EditorLoader()));
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            revertMods();
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            if (base.OnExiting(e))
                return true;

            blenderPreparation?.Cancel();
            revertMods();
            return false;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                blenderPreparation?.Cancel();
                blenderModOverlayRegistration?.Dispose();
            }

            base.Dispose(isDisposing);
        }

        private ModAutoplay? getAutoplayMod() => Ruleset.Value.CreateInstance().GetAutoplayMod();

        private void revertMods()
        {
            if (playerLoader == null) return;

            Mods.Value = modsAtGameplayStart;
            playerLoader = null;
        }

        private partial class PlayerLoader : Play.PlayerLoader
        {
            public PlayerLoader(Func<Player> createPlayer)
                : base(createPlayer)
            {
                FooterContent.Value = ScreenFooterContent.Argon();
            }
        }
    }
}
