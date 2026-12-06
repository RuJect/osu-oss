// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Catch.UI;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneBlenderPlayer
    {
        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void TestPerRulesetSkinDoesNotChangeTheHud(bool useOverride, bool osuFirst)
        {
            var osu = new OsuRuleset();
            var catchRuleset = new CatchRuleset();
            Guid globalSkin = default;
            string originalPreferences = string.Empty;
            bool originalBeatmapSkins = true;
            bool originalBeatmapColours = true;
            SkinTestWorkingBeatmap workingBeatmap = null!;
            BlenderLayerSkinProvidingContainer osuProvider = null!;
            BlenderLayerSkinProvidingContainer catchProvider = null!;
            BeatmapSkinProvidingContainer osuSource = null!;
            BeatmapSkinProvidingContainer catchSource = null!;

            AddStep("configure the layer skins and disable beatmap resources", () =>
            {
                originalPreferences = specialConfig.Get<string>(SpecialSetting.RulesetSkins);
                originalBeatmapSkins = LocalConfig.Get<bool>(OsuSetting.BeatmapSkins);
                originalBeatmapColours = LocalConfig.Get<bool>(OsuSetting.BeatmapColours);
                LocalConfig.SetValue(OsuSetting.BeatmapSkins, false);
                LocalConfig.SetValue(OsuSetting.BeatmapColours, false);
                skins.CurrentSkinInfo.Value = skins.GetAllUsableSkins().Single(skin => skin.ID == SkinInfo.ARGON_SKIN);
                globalSkin = skins.CurrentSkinInfo.Value.ID;
                specialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, osu.ShortName,
                    useOverride ? SkinInfo.RETRO_SKIN.ToString() : string.Empty);
                specialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, catchRuleset.ShortName,
                    useOverride ? SkinInfo.ARGON_PRO_SKIN.ToString() : Guid.NewGuid().ToString());
            });

            AddStep("start a two-layer mix on a map with a legacy skin", () =>
            {
                Ruleset.Value = CreatePlayerRuleset().RulesetInfo;
                Beatmap.Value = workingBeatmap = new SkinTestWorkingBeatmap(this, CreateBeatmap(osu.RulesetInfo));
                var layers = new[]
                {
                    new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
                    new BlenderLayer(catchRuleset.RulesetInfo, Array.Empty<Mod>()),
                };
                SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(osuFirst ? layers : layers.Reverse().ToArray()));

                Player = CreatePlayer(CreatePlayerRuleset());
                LoadScreen(Player);
            });

            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);

            AddStep("get the skin sources consumed by each layer", () =>
            {
                var providers = Player.ChildrenOfType<BlenderLayerSkinProvidingContainer>().ToArray();
                osuProvider = providers.Single(provider => provider.ChildrenOfType<DrawableOsuRuleset>().Any());
                catchProvider = providers.Single(provider => provider.ChildrenOfType<DrawableCatchRuleset>().Any());
                osuSource = osuProvider.ChildrenOfType<BeatmapSkinProvidingContainer>().Single();
                catchSource = catchProvider.ChildrenOfType<BeatmapSkinProvidingContainer>().Single();
            });

            AddAssert("each layer selects its own skin or falls back to the global choice", () =>
            {
                var osuSkin = (Skin?)underlyingSkin(osuSource.FindProvider(skin => skin.GetTexture("hitcircle") != null));

                return (!useOverride || osuSkin?.SkinInfo.ID == SkinInfo.RETRO_SKIN)
                       && osuProvider.AllSources.Select(underlyingSkin).OfType<Skin>().First().SkinInfo.ID == (useOverride ? SkinInfo.RETRO_SKIN : globalSkin)
                       && catchProvider.AllSources.Select(underlyingSkin).OfType<Skin>().First().SkinInfo.ID == (useOverride ? SkinInfo.ARGON_PRO_SKIN : globalSkin);
            });

            AddAssert("disabled beatmap skin and colours are not used in either layer", () => !usesBeatmapTexture(osuSource) && !usesBeatmapTexture(catchSource)
                                                                                            && !usesBeatmapColours(osuSource) && !usesBeatmapColours(catchSource));

            AddStep("enable beatmap skin and colours", () =>
            {
                LocalConfig.SetValue(OsuSetting.BeatmapSkins, true);
                LocalConfig.SetValue(OsuSetting.BeatmapColours, true);
            });

            AddAssert("the beatmap skin and colours take priority in both layers", () => usesBeatmapTexture(osuSource) && usesBeatmapTexture(catchSource)
                                                                                       && usesBeatmapColours(osuSource) && usesBeatmapColours(catchSource));

            AddAssert("HUD still uses the globally selected skin", () =>
            {
                var hudProvider = Player.ChildrenOfType<RulesetSkinProvidingContainer>()
                                        .Single(provider => provider.ChildrenOfType<HUDOverlay>().Any());
                return hudProvider.AllSources.Select(underlyingSkin).OfType<Skin>().First().SkinInfo.ID == globalSkin
                       && skins.CurrentSkinInfo.Value.ID == globalSkin;
            });

            AddStep("restore skin preferences", () =>
            {
                specialConfig.SetValue(SpecialSetting.RulesetSkins, originalPreferences);
                LocalConfig.SetValue(OsuSetting.BeatmapSkins, originalBeatmapSkins);
                LocalConfig.SetValue(OsuSetting.BeatmapColours, originalBeatmapColours);
            });

            bool usesBeatmapTexture(ISkinSource source) =>
                ReferenceEquals(underlyingSkin(source.FindProvider(skin => skin.GetTexture("score-0") != null)), workingBeatmap.Skin);

            static bool usesBeatmapColours(ISkinSource source) =>
                source.GetConfig<GlobalSkinColours, IReadOnlyList<Color4>>(GlobalSkinColours.ComboColours)?.Value.Contains(SkinTestBeatmapSkin.COMBO_COLOUR) == true;
        }

        private static ISkin? underlyingSkin(ISkin? skin)
        {
            while (skin is ISkinTransformer transformer)
                skin = transformer.Skin;

            return skin;
        }

        private class SkinTestWorkingBeatmap : ClockBackedTestWorkingBeatmap
        {
            private readonly IRenderer renderer;

            public SkinTestWorkingBeatmap(TestSceneBlenderPlayer scene, IBeatmap beatmap)
                : base(beatmap, null, scene.Clock, scene.Audio)
            {
                renderer = scene.Dependencies.Get<IRenderer>();
            }

            protected internal override ISkin GetSkin() => new SkinTestBeatmapSkin(BeatmapInfo, renderer);
        }

        private class SkinTestBeatmapSkin : LegacyBeatmapSkin
        {
            public static readonly Color4 COMBO_COLOUR = new Color4(17, 103, 163, 255);

            private readonly IRenderer renderer;

            public SkinTestBeatmapSkin(BeatmapInfo beatmap, IRenderer renderer)
                : base(beatmap, null)
            {
                this.renderer = renderer;
                Configuration.CustomComboColours.Add(COMBO_COLOUR);
            }

            public override Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) =>
                componentName is "score-0" or "hitcircle" ? renderer.WhitePixel : base.GetTexture(componentName, wrapModeS, wrapModeT);
        }
    }
}
