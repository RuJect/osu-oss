// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Blender
{
    internal sealed record BlenderLayer(RulesetInfo Ruleset, IReadOnlyList<Mod> Mods)
    {
        public const int MAX_LAYERS = 4;

        public static double Validate(IReadOnlyList<BlenderLayer> layers)
        {
            if (layers.Count > MAX_LAYERS || layers.Select(layer => layer.Ruleset.ShortName).Distinct().Count() != layers.Count)
                throw new InvalidOperationException("Select up to four distinct rulesets.");

            if (layers.Count == 0)
                return 1;

            foreach (var layer in layers)
            {
                foreach (var mod in layer.Mods)
                {
                    if (BlenderModCatalog.GetUnavailableReason(layer.Ruleset, mod) is string reason)
                        throw new InvalidOperationException(reason);
                }

                if (!ModUtils.CheckCompatibleSet(layer.Mods, out var invalid))
                    throw new InvalidOperationException($"{layer.Ruleset.Name} has incompatible mods: {string.Join(", ", invalid.Select(mod => mod.Name))}.");
            }

            var rates = layers.Select(layer => ModUtils.CalculateRateWithMods(layer.Mods)).ToArray();
            if (rates.Any(rate => !double.IsFinite(rate) || rate <= 0 || Math.Abs(rate - rates[0]) > 0.00001))
            {
                var layerRates = layers.Zip(rates, (layer, rate) => $"{layer.Ruleset.Name}: {rate:0.#####}x");
                throw new InvalidOperationException($"Blender layers must run at the same speed ({string.Join(", ", layerRates)}).");
            }

            return rates[0];
        }

        public IBeatmap Prepare(WorkingBeatmap beatmap, CancellationToken cancellationToken)
        {
            try
            {
                var playable = beatmap.GetPlayableBeatmap(Ruleset, Mods, cancellationToken);

                if (playable.HitObjects.Count == 0)
                    throw new InvalidOperationException("The converted beatmap has no hit objects.");

                return playable;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new InvalidOperationException($"Could not prepare {Ruleset.Name}: {ex.Message}", ex);
            }
        }
    }
}
