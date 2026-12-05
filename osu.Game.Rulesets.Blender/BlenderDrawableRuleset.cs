// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input;
using osu.Game.Overlays;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// Hosts one <see cref="DrawableRuleset"/> per Blender layer and relays their results to the stock player.
    /// </summary>
    internal partial class BlenderDrawableRuleset : DrawableRuleset<HitObject>
    {
        private readonly IReadOnlyList<BlenderPreparedLayer> layers;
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
                Overlays.Add(new RulesetSkinProvidingContainer(layer.Ruleset, layer.Beatmap, null)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = child,
                });
            }
        }

        protected override PassThroughInputManager CreateInputManager() => new BlenderInputManager();

        protected override Playfield CreatePlayfield() => new BlenderPlayfield();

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

            for (int i = 0; i < layers.Count; i++)
            {
                var autoplay = layers[i].Mods.OfType<ModAutoplay>().FirstOrDefault();

                if (autoplay != null)
                    childRulesets[i].SetReplayScore(autoplay.CreateScoreFromReplayData(layers[i].Beatmap, layers[i].Mods));
            }
        }
    }
}
