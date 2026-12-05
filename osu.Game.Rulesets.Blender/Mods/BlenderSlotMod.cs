// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender.Mods
{
    internal sealed class BlenderSlotMod : Mod, IApplicableToBeatmapConverter, IModSettingsControls
    {
        private readonly IReadOnlyList<RulesetInfo> availableRulesets;

        public readonly int Index;

        public override string Name => $"Ruleset #{Index + 1}";
        public override string Acronym => $"R{Index + 1}";
        protected override string DefinitionVariant => Acronym;
        public override LocalisableString Description => "Choose which ruleset this slot adds to the mix.";
        public override ModType Type => ModType.Conversion;
        public override bool RequiresConfiguration => true;
        public override bool HasImplementation => true;

        [SettingSource("Ruleset")]
        public Bindable<string> RulesetName { get; } = new Bindable<string>(string.Empty);

        [SettingSource("Playfield opacity", SettingControlType = typeof(osu.Game.Overlays.Settings.SettingsPercentageSlider<float>))]
        public BindableFloat Opacity { get; } = new BindableFloat(1) { MinValue = 0, MaxValue = 1, Precision = 0.01f };

        public RulesetInfo? Ruleset => availableRulesets.FirstOrDefault(ruleset => ruleset.ShortName == RulesetName.Value);

        public BlenderSlotMod(int index, IReadOnlyList<RulesetInfo> availableRulesets)
        {
            Index = index;
            this.availableRulesets = availableRulesets;
        }

        internal Func<IEnumerable<Drawable>>? ControlsFactory { get; set; }

        public IEnumerable<Drawable> CreateControls() => ControlsFactory?.Invoke() ?? this.CreateSettingsControls();

        public override Mod CreateInstance() => new BlenderSlotMod(Index, availableRulesets);

        public void ApplyToBeatmapConverter(IBeatmapConverter beatmapConverter)
        {
            if (beatmapConverter is BlenderBeatmapConverter blender)
                blender.AddMod(this);
        }
    }
}
