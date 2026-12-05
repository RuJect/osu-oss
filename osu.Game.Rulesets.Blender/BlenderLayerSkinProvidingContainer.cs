// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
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

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            skins = parent.Get<SkinManager>();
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

        protected override IEnumerable<ISkin> GetParentSkinSources()
        {
            foreach (var source in base.GetParentSkinSources())
            {
                // Keep the beatmap sources ahead of the layer skin, then replace only the global skin stack.
                if (preferredSkin != null && ReferenceEquals(GetUnderlyingSkin(source), skins.CurrentSkin.Value))
                {
                    foreach (var skin in skins.GetSkinSources(preferredSkin))
                        yield return skin;

                    yield break;
                }

                yield return source;
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            preferredSkin?.Dispose();
        }
    }
}
