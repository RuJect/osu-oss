// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.UI;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// Applies the standard beatmap conversion pipeline for a ruleset and mod set.
    /// </summary>
    /// <remarks>
    /// This is the pipeline used by <see cref="WorkingBeatmap.GetPlayableBeatmap(IRulesetInfo,IReadOnlyList{Mod},CancellationToken)"/>.
    /// It is exposed separately so rulesets which compose multiple playable beatmaps can reuse the same behaviour.
    /// </remarks>
    public static class BeatmapConversion
    {
        /// <summary>
        /// Converts a beatmap for the supplied ruleset and mods.
        /// </summary>
        public static IBeatmap Convert(IBeatmap beatmap, Ruleset ruleset, IReadOnlyList<Mod> mods, CancellationToken token)
            => Convert(beatmap, ruleset, ruleset.CreateBeatmapConverter(beatmap), mods, token);

        /// <summary>
        /// Converts a beatmap using a pre-created converter for the supplied ruleset and mods.
        /// </summary>
        public static IBeatmap Convert(IBeatmap beatmap, Ruleset ruleset, IBeatmapConverter converter, IReadOnlyList<Mod> mods, CancellationToken token)
        {
            using var modUsage = PluginModRegistry.AcquireUsage(mods, ruleset.ShortName);

            // Plugin conversion logic must never run with an incompatible mod set, even when the user has enabled incompatible mods.
            if (mods.OfType<PluginMod>().Any(mod => mods.Any(other => !ReferenceEquals(mod, other) && (mod.IsIncompatibleWith(other) || other.IsIncompatibleWith(mod)))))
                throw new InvalidOperationException("The selected plugin mods are incompatible with the active mod set.");

            // Check if the beatmap can be converted
            if (beatmap.HitObjects.Count > 0 && !converter.CanConvert())
                throw new BeatmapInvalidForRulesetException($"{nameof(Beatmaps.Beatmap)} can not be converted for the ruleset (ruleset: {ruleset.RulesetInfo.InstantiationInfo}, converter: {converter}).");

            // Apply conversion mods
            foreach (var mod in mods.OfType<IApplicableToBeatmapConverter>())
            {
                token.ThrowIfCancellationRequested();
                PluginModRegistry.Invoke((Mod)mod, () => mod.ApplyToBeatmapConverter(converter));
            }

            // Convert
            IBeatmap converted = converter.Convert(token);

            // Apply conversion mods to the result
            var context = new BeatmapConversionContext(mods, token);
            foreach (var mod in mods)
            {
                token.ThrowIfCancellationRequested();
                if (mod is IApplicableAfterBeatmapConversionWithContext contextual)
                    PluginModRegistry.Invoke(mod, () => contextual.ApplyToBeatmap(converted, context));
                else if (mod is IApplicableAfterBeatmapConversion conversion)
                    PluginModRegistry.Invoke(mod, () => conversion.ApplyToBeatmap(converted));
            }

            // Apply difficulty mods
            if (mods.Any(m => m is IApplicableToDifficulty))
            {
                foreach (var mod in mods.OfType<IApplicableToDifficulty>())
                {
                    token.ThrowIfCancellationRequested();
                    PluginModRegistry.Invoke((Mod)mod, () => mod.ApplyToDifficulty(converted.Difficulty));
                }
            }

            var processor = ruleset.CreateBeatmapProcessor(converted);

            if (processor != null)
            {
                foreach (var mod in mods.OfType<IApplicableToBeatmapProcessor>())
                    PluginModRegistry.Invoke((Mod)mod, () => mod.ApplyToBeatmapProcessor(processor));

                processor.PreProcess();
            }

            // Compute default values for hitobjects, including creating nested hitobjects in-case they're needed
            foreach (var obj in converted.HitObjects)
            {
                token.ThrowIfCancellationRequested();
                obj.ApplyDefaults(converted.ControlPointInfo, converted.Difficulty, token);
            }

            foreach (var mod in mods.OfType<IApplicableToHitObject>())
            {
                PluginModRegistry.Invoke((Mod)mod, () =>
                {
                    foreach (var obj in converted.HitObjects)
                    {
                        token.ThrowIfCancellationRequested();
                        mod.ApplyToHitObject(obj);
                    }
                });
            }

            processor?.PostProcess();

            foreach (var mod in mods.OfType<IApplicableToBeatmap>())
            {
                token.ThrowIfCancellationRequested();
                PluginModRegistry.Invoke((Mod)mod, () => mod.ApplyToBeatmap(converted));
            }

            if (modUsage.IsFaulted)
                throw new InvalidOperationException("A required mod plugin failed during beatmap conversion.");

            return converted;
        }
    }
}
