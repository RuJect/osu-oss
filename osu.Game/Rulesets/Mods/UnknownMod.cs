// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Localisation;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Mods
{
    public sealed class UnknownMod : Mod, IConfiguredMod
    {
        /// <summary>
        /// The acronym of the mod which could not be resolved.
        /// </summary>
        public readonly string OriginalAcronym;

        private readonly IReadOnlyDictionary<string, object> settings;

        public override string SerializationAcronym => OriginalAcronym;
        protected override string DefinitionVariant => OriginalAcronym;
        IReadOnlyDictionary<string, object> IConfiguredMod.Settings => settings;
        string IConfiguredMod.Acronym => OriginalAcronym;

        public override string Name => $"Unknown mod ({OriginalAcronym})";
        public override string Acronym => $"{OriginalAcronym}??";
        public override LocalisableString Description => PluginModRegistry.IsPluginIdentifier(OriginalAcronym)
            ? "The required plugin or compatible replay version is unavailable."
            : "This mod could not be resolved by the game.";

        public override bool UserPlayable => false;
        public override bool ValidForMultiplayer => false;
        public override bool ValidForMultiplayerAsFreeMod => false;

        public override ModType Type => ModType.System;

        public UnknownMod(string acronym)
            : this(acronym, null)
        {
        }

        public UnknownMod(string acronym, IReadOnlyDictionary<string, object>? settings)
        {
            OriginalAcronym = acronym;
            this.settings = settings == null ? new Dictionary<string, object>() : new Dictionary<string, object>(settings);
        }

        public override Mod CreateInstance() => new UnknownMod(OriginalAcronym, settings);
        public override Mod DeepClone() => CreateInstance();
    }
}
