// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Skinning;

namespace osu.Game.Rulesets.Blender
{
    internal partial class BlenderLayerSkinProvidingContainer : RulesetSkinProvidingContainer
    {
        private SkinManager skins = null!;
        private Skin? preferredSkin;

        public BlenderLayerSkinProvidingContainer(Ruleset ruleset, IBeatmap beatmap)
            : base(ruleset, beatmap, null)
        {
        }

        protected override Skin? SelectedSkinOverride => preferredSkin;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            skins = parent.Get<SkinManager>();

            // Inherit the working beatmap skin, not the outer provider's already transformed and
            // flattened sources. The normal beatmap skin options must still gate layer lookups.
            BeatmapSkin = parent.Get<IBindable<WorkingBeatmap>>().Value.Skin;
            var config = parent.Get<OsuConfigManager>();
            config.BindWith(OsuSetting.BeatmapSkins, BeatmapSkins);
            config.BindWith(OsuSetting.BeatmapColours, BeatmapColours);
            config.BindWith(OsuSetting.BeatmapHitsounds, BeatmapHitsounds);
            string? preference = parent.Get<SpecialConfigManager>()?.GetRulesetDefault(SpecialSetting.RulesetSkins, Ruleset.ShortName);

            if (Guid.TryParse(preference, out var id))
            {
                preferredSkin = parent.Get<RealmAccess>().Run(realm =>
                {
                    var skin = realm.Find<SkinInfo>(id);
                    return skin is { DeletePending: false } ? skins.GetSkin(skin) : null;
                });
            }

            return base.CreateChildDependencies(parent);
        }

        // A layer's selected skin replaces only the user skin stack. Beatmap sources are
        // provided by the inner BeatmapSkinProvidingContainer with this layer's transformer.
        protected override IEnumerable<ISkin> GetParentSkinSources() => preferredSkin != null ? skins.GetSkinSources(preferredSkin) : skins.AllSources;

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            preferredSkin?.Dispose();
        }
    }
}
