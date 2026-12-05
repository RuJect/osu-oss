// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender.Mods
{
    /// <summary>
    /// A provided mod composed of the native mods for each applicable layer.
    /// </summary>
    internal sealed class BlenderGroupMod : Mod, IApplicableToBeatmapConverter, IApplicableToRate, IModSettingsControls
    {
        public readonly BlenderModCatalog.Group Group;

        private Mod representative => Group.Members[0].Mod;

        public override string Acronym => Group.Acronym;
        public override string SerializationAcronym => Group.Key;
        protected override string DefinitionVariant => SerializationAcronym;
        public override string Name => Group.Name;
        public override LocalisableString Description => Group.UnavailableReason is string reason ? reason : representative.Description;
        public override string ExtendedIconInformation => representative.ExtendedIconInformation;
        public override IEnumerable<(LocalisableString setting, LocalisableString value)> SettingDescription =>
            Group.Members.SelectMany(member => member.Mod.SettingDescription.Select(setting =>
                (LocalisableString.Interpolate($"{member.Ruleset.Name}: {setting.setting}"), setting.value)));
        public override IconUsage? Icon => representative.Icon;
        public override ModType Type => representative.Type;
        public override bool HasImplementation => Group.UnavailableReason == null;
        public override bool UserPlayable => Group.Members.All(member => member.Mod.UserPlayable);
        public override bool ValidForMultiplayer => false;

        public BlenderGroupMod(BlenderModCatalog.Group group)
        {
            Group = group;
        }

        public override Mod CreateInstance() => new BlenderGroupMod(Group with
        {
            Members = Group.Members.Select(member => member with { Mod = member.Mod.CreateInstance() }).ToArray(),
        });

        protected override IReadOnlyDictionary<string, IBindable> CreateSettingsMap() =>
            Group.Members.SelectMany(member => member.Mod.SettingsMap
                                                     .Select(setting => new KeyValuePair<string, IBindable>($"{member.Ruleset.ShortName}_{setting.Key}", setting.Value)))
                 .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                 .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        protected override bool IsIncompatibleWithCore(Mod other)
        {
            if (other is BlenderGroupMod group)
            {
                return Group.Members.Any(left => group.Group.Members.Any(right => left.Ruleset.Equals(right.Ruleset)
                                                                                  && left.Mod.IsIncompatibleWith(right.Mod)));
            }

            return base.IsIncompatibleWithCore(other);
        }

        public IEnumerable<Drawable> CreateControls()
        {
            foreach (var member in Group.Members)
            {
                var controls = member.Mod.CreateSettingsControls().ToArray();
                if (controls.Length == 0)
                    continue;

                if (Group.Members.Count > 1)
                    yield return new OsuSpriteText { Text = member.Ruleset.Name };

                foreach (var control in controls)
                    yield return control;
            }
        }

        public void ApplyToBeatmapConverter(IBeatmapConverter beatmapConverter)
        {
            if (beatmapConverter is BlenderBeatmapConverter blender)
                blender.AddMod(this);
        }

        // All layers of a valid mix have the same playback rate. Apply the native audio adjustments once.
        public double ApplyToRate(double time, double rate = 1) =>
            (representative as IApplicableToRate)?.ApplyToRate(time, rate) ?? rate;

        public void ApplyToTrack(IAdjustableAudioComponent track) => (representative as IApplicableToTrack)?.ApplyToTrack(track);

        public void ApplyToSample(IAdjustableAudioComponent sample) => (representative as IApplicableToSample)?.ApplyToSample(sample);
    }
}
