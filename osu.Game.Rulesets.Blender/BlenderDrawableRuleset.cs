// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input;
using osu.Game.Input.Handlers;
using osu.Game.Replays;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Hosts one <see cref="DrawableRuleset"/> per Blender layer and relays their results to the stock player.
    /// </summary>
    internal partial class BlenderDrawableRuleset : DrawableRuleset<HitObject>
    {
        private readonly BlenderConfiguration configuration;
        private readonly IReadOnlyList<BlenderPreparedLayer> layers;
        private Score? recordingTarget;
        private Score[]? layerRecordings;
        private readonly List<DrawableRuleset> childRulesets = new List<DrawableRuleset>();

        [Resolved]
        private Player player { get; set; } = null!;

        [Resolved]
        private ScoreProcessor scoreProcessor { get; set; } = null!;

        [Resolved]
        private HealthProcessor healthProcessor { get; set; } = null!;

        public BlenderDrawableRuleset(BlenderRuleset ruleset, BlenderBeatmap beatmap, IReadOnlyList<Mod>? mods = null)
            : base(ruleset, beatmap, mods)
        {
            configuration = beatmap.Configuration;
            layers = beatmap.PreparedLayers;

            foreach (var layer in layers)
            {
                var child = layer.Ruleset.CreateDrawableRulesetWith(layer.Beatmap, layer.Mods);
                childRulesets.Add(child);

                if (layer.PlayfieldOpacity < 1)
                {
                    // A fully transparent layer must still update and accept input.
                    child.PlayfieldAdjustmentContainer.AlwaysPresent = true;
                    child.PlayfieldAdjustmentContainer.Alpha = layer.PlayfieldOpacity;
                }

                ((IBindable<bool>)child.IsPaused).BindTo(IsPaused);

                child.NewResult += TriggerNewResult;
                child.RevertResult += TriggerRevertResult;

                // Each layer needs its own ruleset skin transformations.
                Overlays.Add(new BlenderLayerSkinProvidingContainer(layer.Ruleset, layer.Beatmap)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = child,
                });
            }
        }

        protected override PassThroughInputManager CreateInputManager() => new BlenderInputManager();

        protected override Playfield CreatePlayfield() => new BlenderPlayfield();

        protected override IEnumerable<Playfield> GameplayPlayfields => childRulesets.Select(child => child.Playfield);

        protected override Drawable GameplayCameraContent => Overlays;

        protected override void AddGameplayCameraContent(Drawable content)
        {
            // Proxy the complete layer stack once. Keep its existing skin, opacity and draw order, and don't
            // render an individual camera pass inside each layer or recurse into the proxied overlay.
            content.Depth = float.MaxValue;
            AddInternal(content);
        }

        public override void Attach(InputCountController inputCountController)
        {
            // The composite input manager has no actions of its own, so collect the key counters from every layer.
            for (int i = 0; i < childRulesets.Count; i++)
            {
                int previousCount = inputCountController.AllTriggers.Count;
                (childRulesets[i] as ICanAttachHUDPieces)?.Attach(inputCountController);

                // Different rulesets reuse the same action names, so prefix each layer's keys to keep them distinct.
                string prefix = layers[i].Ruleset.ShortName;

                for (int j = previousCount; j < inputCountController.AllTriggers.Count; j++)
                    inputCountController.AllTriggers[j].Name = $"{prefix} {inputCountController.AllTriggers[j].Name}";
            }
        }

        public override DrawableHitObject<HitObject>? CreateDrawableRepresentation(HitObject h) => null;

        public override void SetRecordTarget(Score? score)
        {
            if (recordingTarget != null && layerRecordings != null)
            {
                double endTime = FrameStableClock.CurrentTime;
                var frames = layerRecordings.Select(recording => (IReadOnlyList<ReplayFrame>)recording.Replay.Frames
                                                                                                    .TakeWhile(frame => frame.Time <= endTime)
                                                                                                    .ToArray()).ToArray();
                recordingTarget.Replay = new BlenderReplay(configuration, frames, endTime);
            }

            if (score != null && configuration.HasLayers)
            {
                var slots = score.ScoreInfo.Mods.OfType<BlenderSlotMod>().ToArray();
                var prepared = BlenderModProvider.CreateMods(configuration);
                score.ScoreInfo.Mods = slots.Length == 0 ? prepared : slots.Cast<Mod>().Concat(prepared.OfType<BlenderGroupMod>()).ToArray();
            }

            recordingTarget = score != null && layers.Count > 0 && layers.All(layer => BlenderReplayFormat.SupportsLayer(layer.Ruleset))
                ? score
                : null;
            layerRecordings = recordingTarget != null ? new Score[layers.Count] : null;

            for (int i = 0; i < layers.Count; i++)
            {
                var child = childRulesets[i];
                child.SetRecordTarget(null);

                if (score == null)
                    continue;

                var layer = layers[i];
                var autoplay = layer.Mods.OfType<ModAutoplay>().FirstOrDefault();

                if (autoplay != null)
                {
                    var autoplayScore = autoplay.CreateScoreFromReplayData(layer.Beatmap, layer.Mods);
                    child.SetReplayScore(autoplayScore);

                    if (layerRecordings != null)
                        layerRecordings[i] = autoplayScore;

                    continue;
                }

                if (layerRecordings != null)
                {
                    layerRecordings[i] = new Score();
                    child.SetRecordTarget(layerRecordings[i]);
                }
            }
        }

        public override void SetReplayScore(Score? replayScore)
        {
            var replay = replayScore?.Replay as BlenderReplay;

            if (replayScore != null && (replay == null || replay.LayerFrames.Count != layers.Count
                                        || !replay.Configuration.Layers.Select(layer => layer.Ruleset.ShortName)
                                                  .SequenceEqual(layers.Select(layer => layer.Ruleset.ShortName))))
                throw new InvalidDataException("Replay layers do not match the Blender mix.");

            base.SetReplayScore(replayScore!);

            for (int i = 0; i < layers.Count; i++)
            {
                childRulesets[i].SetReplayScore(replay == null ? null! : new Score
                {
                    Replay = new Replay { Frames = replay.LayerFrames[i].ToList() },
                });
            }
        }

        // The child rulesets handle their own input. The outer clock still needs to know that
        // it should allow replay seeks and propagate them to every layer.
        protected override ReplayInputHandler CreateReplayInputHandler(Replay replay) => new BlenderReplayClockHandler();

        private sealed class BlenderReplayClockHandler : ReplayInputHandler
        {
            public override bool IsActive => true;

            public override double? SetFrameFromTime(double time) => time;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The stock player applies mods to the composite processors and player after the whole gameplay
            // hierarchy is loaded. Mirror that behaviour for the per-layer mods once everything is available.
            Schedule(() =>
            {
                HUDOverlay? hudOverlay = null;

                foreach (var layer in layers)
                {
                    foreach (var mod in layer.Mods.OfType<IApplicableToPlayer>())
                        mod.ApplyToPlayer(player);

                    foreach (var mod in layer.Mods.OfType<IApplicableToBreakTime>())
                        mod.ApplyToBreakTime(player.IsBreakTime);

                    foreach (var mod in layer.Mods.OfType<IApplicableToScoreProcessor>())
                        mod.ApplyToScoreProcessor(scoreProcessor);

                    foreach (var mod in layer.Mods.OfType<IApplicableToHealthProcessor>())
                        mod.ApplyToHealthProcessor(healthProcessor);

                    foreach (var mod in layer.Mods.OfType<IApplicableToHUD>())
                        mod.ApplyToHUD(hudOverlay ??= Dependencies.Get<HUDOverlay>());
                }
            });
        }
    }
}
