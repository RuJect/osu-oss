// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;

namespace osu.Game.Rulesets.Blender
{
    internal static class BlenderModProvider
    {
        private static readonly IReadOnlyList<RulesetInfo> stock_rulesets = new Ruleset[]
        {
            new OsuRuleset(),
            new TaikoRuleset(),
            new CatchRuleset(),
            new ManiaRuleset(),
        }.Select(ruleset => ruleset.RulesetInfo).ToArray();

        private static readonly ILookup<ModType, Mod> stock_catalog =
            CreateSlots(stock_rulesets).Cast<Mod>().Concat(CreateGroups(stock_rulesets)).ToLookup(mod => mod.Type);

        public static IEnumerable<Mod> CreateCatalog(ModType type) => stock_catalog[type].Select(mod => mod.CreateInstance());

        public static BlenderSlotMod[] CreateSlots(IReadOnlyList<RulesetInfo> rulesets) =>
            Enumerable.Range(0, BlenderConfiguration.MAX_LAYERS).Select(index => new BlenderSlotMod(index, rulesets)).ToArray();

        public static IEnumerable<BlenderGroupMod> CreateGroups(IEnumerable<RulesetInfo> layers) =>
            BlenderModCatalog.Create(layers.Select(ruleset => ruleset.CreateInstance())).Select(group => new BlenderGroupMod(group));

        public static Mod[] CreateMods(BlenderConfiguration configuration)
        {
            var layers = configuration.Layers.Select(layer => layer.Ruleset).ToArray();
            var slots = CreateSlots(layers).Take(layers.Length).ToArray();

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].RulesetName.Value = layers[i].ShortName;
                slots[i].Opacity.Value = configuration.Layers[i].PlayfieldOpacity;
            }

            var members = configuration.Layers.SelectMany(layer => layer.Mods.Select(mod => new BlenderModCatalog.Member(layer.Ruleset, mod.DeepClone())));
            var groups = BlenderModCatalog.GroupMembers(members).Select(group => new BlenderGroupMod(group));

            return slots.Cast<Mod>().Concat(groups).ToArray();
        }

        public static Mod[] BindToLayers(IReadOnlyList<Mod> mods)
        {
            var slots = mods.OfType<BlenderSlotMod>().ToArray();
            if (slots.Length == 0)
                return mods.Select(mod => mod.DeepClone()).ToArray();

            var rulesets = slots.Select(slot => slot.Ruleset).OfType<RulesetInfo>().ToArray();
            var activeGroups = CreateGroups(rulesets).ToDictionary(group => group.SerializationAcronym);
            return mods.Select(mod =>
            {
                if (mod is not BlenderGroupMod || !activeGroups.TryGetValue(mod.SerializationAcronym, out var group))
                    return mod.DeepClone();

                group.CopyFrom(mod);
                return group;
            }).ToArray();
        }

        public static BlenderConfiguration Describe(IEnumerable<Mod> mods, bool allowIncompatibleMods = false)
        {
            var selected = mods.ToArray();
            var groups = selected.OfType<BlenderGroupMod>().ToArray();
            var layers = selected.OfType<BlenderSlotMod>().OrderBy(slot => slot.Index)
                                 .Where(slot => slot.Ruleset != null)
                                 .Select(slot => new BlenderLayer(slot.Ruleset!, groups.SelectMany(group => group.Group.Members)
                                                                                       .Where(member => member.Ruleset.Equals(slot.Ruleset))
                                                                                       .Select(member => member.Mod.DeepClone())
                                                                                       .ToArray(), slot.Opacity.Value))
                                 .ToArray();
            return new BlenderConfiguration(layers, allowIncompatibleMods);
        }
    }
}
