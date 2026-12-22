// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Framework.Utils;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Utils;

namespace osu.Game.API.BuiltInPlugins.GameplayMods
{
    internal sealed class BpmLimiterMod : PluginMod, IApplicableToBeatmapConverter, IApplicableAfterBeatmapConversionWithContext
    {
        public override string Name => "BPM Limiter";
        public override string Acronym => "BPM";
        public override LocalisableString Description => "Limits maximum stream BPM.";
        public override ModType Type => ModType.Conversion;
        public override bool AllowsUnrestrictedSettings => false;

        public override Type[] IncompatibleMods => new[] { typeof(ModTimeRamp), typeof(ModAdaptiveSpeed), typeof(OsuModTargetPractice) };

        protected override bool IsIncompatibleWithCore(Mod other) => other is IApplicableToRate and not ModRateAdjust;

        [SettingSource("Maximum stream BPM", "Maximum tapping speed for a 1/4 stream.")]
        public BindableInt MaximumStreamBpm { get; } = new BindableInt(180)
        {
            MinValue = 60,
            MaxValue = 360,
            Precision = 5,
        };

        public void ApplyToBeatmapConverter(IBeatmapConverter beatmapConverter)
        {
            // The converter normally reuses already-typed objects. Always create independent osu! objects for thinning.
            ((BeatmapConverter<OsuHitObject>)beatmapConverter).ConvertExistingHitObjects = true;
        }

        public void ApplyToBeatmap(IBeatmap beatmap, BeatmapConversionContext context)
        {
            var osuBeatmap = (OsuBeatmap)beatmap;
            const double milliseconds_per_minute = 60_000;
            const int taps_per_beat = 4;
            double rate = ModUtils.CalculateRateWithMods(context.Mods);
            double minimumInterval = milliseconds_per_minute / (MaximumStreamBpm.Value * taps_per_beat) * rate;

            var retained = new List<OsuHitObject>(osuBeatmap.HitObjects.Count);
            double? lastStartTime = null;
            int skippedComboAdvance = 0;

            foreach (var hitObject in osuBeatmap.HitObjects.OrderBy(obj => obj.StartTime))
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                if (hitObject is Spinner)
                {
                    retained.Add(hitObject);
                    lastStartTime = null;
                    continue;
                }

                if (lastStartTime.HasValue && Precision.DefinitelyBigger(minimumInterval, hitObject.StartTime - lastStartTime.Value))
                {
                    if (hitObject.NewCombo)
                        skippedComboAdvance += hitObject.ComboOffset + 1;
                    continue;
                }

                if (skippedComboAdvance > 0)
                {
                    // Preserve the combo colour progression, even when several entire combos were removed.
                    // Spinners do not advance combo colours, so carry any pending boundaries past them.
                    bool startsCombo = hitObject.NewCombo || lastStartTime == null;
                    hitObject.ComboOffset = (startsCombo ? hitObject.ComboOffset : -1) + skippedComboAdvance;
                    hitObject.NewCombo = true;
                    skippedComboAdvance = 0;
                }

                retained.Add(hitObject);
                lastStartTime = hitObject.StartTime;
            }

            osuBeatmap.HitObjects = retained;
        }
    }
}
