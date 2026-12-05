// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.UI;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// The ruleset layers and per-layer mods selected for a Blender play.
    /// </summary>
    public sealed record BlenderConfiguration(IReadOnlyList<BlenderLayer> Layers, bool AllowIncompatibleMods = false)
    {
        public const int MAX_LAYERS = 4;

        public static BlenderConfiguration Empty { get; } = new(Array.Empty<BlenderLayer>());

        /// <summary>
        /// Whether any layers have been selected.
        /// </summary>
        public bool HasLayers => Layers.Count > 0;

        /// <summary>
        /// The playback rate shared by all layers.
        /// </summary>
        public double Rate => Layers.Count == 0 ? 1 : ModUtils.CalculateRateWithMods(Layers[0].Mods);

        /// <summary>
        /// Validates this configuration and returns the shared playback rate.
        /// </summary>
        public double Validate()
        {
            if (Layers.Count > MAX_LAYERS)
                throw new InvalidOperationException($"Select up to {MAX_LAYERS} rulesets.");

            if (Layers.Select(layer => layer.Ruleset.ShortName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Layers.Count)
                throw new InvalidOperationException("Each Blender layer must use a different ruleset.");

            foreach (var layer in Layers)
            {
                if (layer.Ruleset.ShortName.Equals(BlenderRuleset.SHORT_NAME, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Blender cannot contain itself.");

                if (!AllowIncompatibleMods && !ModUtils.CheckCompatibleSet(layer.Mods, out var invalid))
                    throw new InvalidOperationException($"{layer.Ruleset.Name} has incompatible mods: {string.Join(", ", invalid.Select(mod => mod.Name))}.");
            }

            double[] rates = Layers.Select(layer => ModUtils.CalculateRateWithMods(layer.Mods)).ToArray();

            if (rates.Any(rate => !double.IsFinite(rate) || rate <= 0) || rates.Distinct().Count() > 1)
            {
                var layerRates = Layers.Zip(rates, (layer, rate) => $"{layer.Ruleset.Name}: {rate:0.#####}x");
                throw new InvalidOperationException($"Blender layers must run at the same speed ({string.Join(", ", layerRates)}).");
            }

            return rates.Length == 0 ? 1 : rates[0];
        }

        /// <summary>
        /// Converts <paramref name="source"/> for every selected layer.
        /// </summary>
        public IReadOnlyList<BlenderPreparedLayer> Prepare(IBeatmap source, CancellationToken cancellationToken)
        {
            Validate();

            if (Layers.Count == 0)
            {
                // An empty beatmap (as used by ruleset compatibility checks) can be converted without layers.
                if (source.HitObjects.Count == 0)
                    return Array.Empty<BlenderPreparedLayer>();

                throw new BeatmapInvalidForRulesetException("No Blender layers were selected.");
            }

            var result = new List<BlenderPreparedLayer>(Layers.Count);

            foreach (var layer in Layers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var ruleset = layer.Ruleset.CreateInstance()
                               ?? throw new InvalidOperationException($"Could not create ruleset {layer.Ruleset.Name}.");

                // Each play receives its own mod instances so that stateful mods can be applied safely.
                var mods = layer.Mods.Select(mod => mod.DeepClone()).ToArray();
                IBeatmap beatmap = BeatmapConversion.Convert(source, ruleset, mods, cancellationToken);

                if (beatmap.HitObjects.Count == 0)
                    throw new InvalidOperationException($"{layer.Ruleset.Name} produced no hit objects.");

                result.Add(new BlenderPreparedLayer(ruleset, beatmap, mods, layer.PlayfieldOpacity));
            }

            return result;
        }

        /// <summary>
        /// Returns the configuration selected by <paramref name="mods"/>, falling back to the source beatmap's ruleset.
        /// </summary>
        public static BlenderConfiguration FromMods(IReadOnlyList<Mod> mods, IBeatmap source)
        {
            // Compatibility is resolved at selection time by the regular mod checks.
            var configured = BlenderModProvider.Describe(mods);
            if (configured.HasLayers)
                return configured with { AllowIncompatibleMods = configured.Layers.Any(layer => !ModUtils.CheckCompatibleSet(layer.Mods)) };

            RulesetInfo? sourceRuleset = source.BeatmapInfo.Ruleset;

            if (sourceRuleset == null || !sourceRuleset.Available || sourceRuleset.ShortName.Equals(BlenderRuleset.SHORT_NAME, StringComparison.OrdinalIgnoreCase))
                return Empty;

            return new BlenderConfiguration(new[] { new BlenderLayer(sourceRuleset, Array.Empty<Mod>()) });
        }
    }

    /// <summary>
    /// A layer beatmap which has been converted and is ready for gameplay.
    /// </summary>
    public sealed record BlenderPreparedLayer(Ruleset Ruleset, IBeatmap Beatmap, IReadOnlyList<Mod> Mods, float PlayfieldOpacity = 1);
}
