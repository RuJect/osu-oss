// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Newtonsoft.Json;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>A local gameplay modifier registered by a plugin for a specific ruleset.</summary>
    public abstract class PluginMod : Mod
    {
        internal PluginModRegistry.Registration Registration { get; set; } = null!;
        internal PluginModRegistry.Usage? UsagePermit { get; set; }

        [JsonIgnore]
        public string PluginId => Registration.Owner.PluginId;

        /// <summary>The originating plugin's display name, independent of the serialized mod identifier.</summary>
        [JsonIgnore]
        public string PluginName => Registration.Owner.PluginName;

        [JsonIgnore]
        public sealed override string SerializationAcronym => Registration.Identifier;

        protected sealed override string DefinitionVariant => Registration.RuntimeIdentity;

        /// <summary>Whether the player's unrestricted mod settings preference may override the declared setting ranges.</summary>
        [JsonIgnore]
        public virtual bool AllowsUnrestrictedSettings => true;

        public sealed override bool Ranked => false;
        public sealed override bool ValidForMultiplayer => false;
        public sealed override bool ValidForMultiplayerAsFreeMod => false;
        public sealed override bool ValidForFreestyleAsRequiredMod => false;
        public sealed override bool AlwaysValidForSubmission => false;

        public sealed override Mod CreateInstance()
        {
            var mod = (PluginMod)Activator.CreateInstance(GetType())!;
            mod.Registration = Registration;
            mod.UsagePermit = UsagePermit;
            return mod;
        }
    }
}
