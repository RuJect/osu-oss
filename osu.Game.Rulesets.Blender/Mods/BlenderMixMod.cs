// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender.Mods
{
    /// <summary>
    /// Carries the <see cref="BlenderConfiguration"/> into gameplay.
    /// </summary>
    /// <remarks>
    /// The mod select overlay presents per-ruleset slots and mod groups as subclasses of this mod so that the
    /// selected mods still belong to the Blender ruleset. Every selected instance shares the same configuration.
    /// </remarks>
    public class BlenderMixMod : Mod, IApplicableToBeatmapConverter, IApplicableToRate, IApplicableToAudio
    {
        public override string Name => "Blender";
        public override string Acronym => "BL";
        public override LocalisableString Description => "Play several rulesets at the same time.";
        public override ModType Type => ModType.Conversion;
        public override bool HasImplementation => true;

        /// <summary>
        /// The selected layers. All selected instances share the same configuration.
        /// </summary>
        public virtual BlenderConfiguration Configuration
        {
            get => configuration;
            set
            {
                writingSettings = true;
                try
                {
                    mixSettings.Value = value.HasLayers && value.Layers.All(layer => BlenderReplayFormat.GetStockLayer(layer.Ruleset.ShortName) != null)
                        ? JsonConvert.SerializeObject(new MixSettings(value.AllowIncompatibleMods, BlenderReplayFormat.GetLayerSettings(value)), BlenderReplayFormat.JsonSettings)
                        : string.Empty;
                    configuration = value;
                }
                finally
                {
                    writingSettings = false;
                }
            }
        }

        private bool writingSettings;
        private BlenderConfiguration configuration = BlenderConfiguration.Empty;

        // This is the score/preset representation. The overlay supplies its own controls.
        [SettingSource("Mix configuration")]
        public Bindable<string> MixSettingsData => mixSettings;

        private readonly Bindable<string> mixSettings = new Bindable<string>(string.Empty);

        public BlenderMixMod()
        {
            mixSettings.ValueChanged += change =>
            {
                if (writingSettings)
                    return;

                // A plain BlenderMixMod loaded from score metadata starts with no in-memory configuration.
                configuration = BlenderConfiguration.Empty;
                if (string.IsNullOrEmpty(change.NewValue))
                    return;

                if (change.NewValue.Length > 128 * 1024)
                    throw new InvalidDataException("Blender mix settings are too large.");

                var settings = JsonConvert.DeserializeObject<MixSettings>(change.NewValue, BlenderReplayFormat.JsonSettings)
                               ?? throw new InvalidDataException("Invalid Blender mix settings.");
                configuration = BlenderReplayFormat.ReadConfiguration(settings.Layers, settings.AllowIncompatibleMods,
                    name => BlenderReplayFormat.GetStockLayer(name) ?? throw new InvalidDataException($"Unsupported layer '{name}'."));
            };
        }

        private sealed record MixSettings(bool AllowIncompatibleMods, BlenderReplayFormat.LayerSettings[] Layers);

        public void ApplyToBeatmapConverter(IBeatmapConverter beatmapConverter)
        {
            if (beatmapConverter is BlenderBeatmapConverter blenderConverter)
                blenderConverter.Configuration = Configuration;
        }

        public double ApplyToRate(double time, double rate = 1) => rate * Configuration.Rate;

        private static readonly ConditionalWeakTable<IAdjustableAudioComponent, object> applied_tracks = new ConditionalWeakTable<IAdjustableAudioComponent, object>();
        private static readonly ConditionalWeakTable<IAdjustableAudioComponent, object> applied_samples = new ConditionalWeakTable<IAdjustableAudioComponent, object>();

        public void ApplyToTrack(IAdjustableAudioComponent track)
        {
            // Every selected pseudo-mod shares this implementation, so only apply the layer rate mods once per track.
            if (applied_tracks.TryGetValue(track, out _))
                return;

            applied_tracks.Add(track, new object());

            // All layers run at the same validated rate, so applying one layer's rate mods is sufficient.
            foreach (var mod in representativeLayerMods.OfType<IApplicableToTrack>())
                mod.ApplyToTrack(track);
        }

        public void ApplyToSample(IAdjustableAudioComponent sample)
        {
            if (applied_samples.TryGetValue(sample, out _))
                return;

            applied_samples.Add(sample, new object());

            foreach (var mod in representativeLayerMods.OfType<IApplicableToSample>())
                mod.ApplyToSample(sample);
        }

        private IReadOnlyList<Mod> representativeLayerMods => Configuration.Layers.Count > 0 ? Configuration.Layers[0].Mods : Array.Empty<Mod>();

        public override Mod DeepClone()
        {
            var clone = (BlenderMixMod)base.DeepClone();
            clone.Configuration = Configuration;
            return clone;
        }
    }
}
