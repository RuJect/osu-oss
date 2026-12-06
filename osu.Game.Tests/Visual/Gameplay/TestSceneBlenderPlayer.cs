// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.UI;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.UI.Camera;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneBlenderPlayer : PlayerTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        protected override bool HasCustomSteps => true;

        protected override Ruleset CreatePlayerRuleset() => new BlenderRuleset();

        protected override IBeatmap CreateBeatmap(RulesetInfo ruleset) => new Beatmap
        {
            BeatmapInfo =
            {
                Ruleset = new OsuRuleset().RulesetInfo,
                StarRating = 1,
            },
            HitObjects =
            {
                new HitCircle { StartTime = 1000, Position = OsuPlayfield.BASE_SIZE / 2 },
                new HitCircle { StartTime = 4000, Position = OsuPlayfield.BASE_SIZE / 2 },
            },
        };

        [Test]
        public void TestCameraCompositesLayersCursorAndHud()
        {
            AddStep("load two layers with camera disabled", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, false);
                LoadPlayer(createCameraTestMods());
            });
            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);

            var getPasses = () => Player.ChildrenOfType<GameplayCameraPass>().ToArray();
            AddAssert("exactly three passes: layer stack, cursor and HUD", () => getPasses().Length == 3);
            AddAssert("all passes use the same flat camera", () => getPasses().All(p => !p.Camera.Enabled && ReferenceEquals(p.Camera, getPasses()[0].Camera)));
            AddAssert("the layer stack and gameplay cursor are proxied", () =>
                Player.DrawableRuleset.Overlays.HasProxy && Player.ChildrenOfType<OsuCursorContainer>().Single().HasProxy);

            AddStep("enable camera and move the pointer", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, true);
                specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, true);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, true);
                var field = Player.ChildrenOfType<OsuPlayfield>().Single();
                InputManager.MoveMouseTo(field.ToScreenSpace(new Vector2(430, 290)));
            });
            AddUntilStep("camera follows the osu! layer's pointer", () => getPasses()[0].Camera.Follow.LengthSquared > 0.0001f);
            AddAssert("the HUD and cursor use the same projection", () => getPasses().All(p => p.Camera.Fisheye > 0 &&
                p.ScreenSpaceDrawQuad.AABBFloat.Equals(getPasses()[0].ScreenSpaceDrawQuad.AABBFloat)));

            AddStep("disable camera", () =>
            {
                specialConfig.SetValue(SpecialSetting.CameraFollowEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraTiltEnabled, false);
                specialConfig.SetValue(SpecialSetting.CameraFisheyeEnabled, false);
            });
            AddUntilStep("all layers return to flat rendering", () => getPasses().All(p => !p.Camera.Enabled));
        }

        [Test]
        public void TestAutomaticCursorScaleUsesTheLayerDifficulty()
        {
            AddStep("load mix with Hard Rock on the osu! layer", () =>
            {
                LocalConfig.SetValue(OsuSetting.AutoCursorSize, true);
                LocalConfig.SetValue(OsuSetting.GameplayCursorSize, 1f);
                LoadPlayer(createCameraTestMods());
            });
            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);

            var getOsu = () => Player.ChildrenOfType<DrawableOsuRuleset>().Single();
            var getScale = () => ((OsuCursorContainer)getOsu().Cursor).ActiveCursor.CursorScale.Value;
            AddAssert("Hard Rock only changes the layer circle size", () =>
                getOsu().Beatmap.Difficulty.CircleSize != Player.GameplayState.Beatmap.Difficulty.CircleSize);
            AddAssert("cursor is scaled using the layer circle size", () => getScale(),
                () => Is.EqualTo(OsuCursor.GetScaleForCircleSize(getOsu().Beatmap.Difficulty.CircleSize)).Within(0.0001f));

            AddStep("disable automatic scale and set a custom size", () =>
            {
                LocalConfig.SetValue(OsuSetting.AutoCursorSize, false);
                LocalConfig.SetValue(OsuSetting.GameplayCursorSize, 1.5f);
            });
            AddUntilStep("cursor uses the custom size live", () => Math.Abs(getScale() - 1.5f) < 0.0001f);
        }

        private static Mod[] createCameraTestMods() => BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
        {
            new BlenderLayer(new ManiaRuleset().RulesetInfo, Array.Empty<Mod>()),
            new BlenderLayer(new OsuRuleset().RulesetInfo, new Mod[] { new OsuModHardRock() }, 0.5f),
        }));

        [TestCase(0f)]
        [TestCase(0.5f)]
        [TestCase(1f)]
        public void TestAutoplayMixScoresAllLayers(float osuOpacity)
        {
            AddStep("start autoplay mix", () =>
            {
                var osu = new OsuRuleset();
                var mania = new ManiaRuleset();

                Ruleset.Value = CreatePlayerRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(CreateBeatmap(osu.RulesetInfo));

                SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
                        {
                            new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModAutoplay() }, osuOpacity),
                            new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4(), new ManiaModAutoplay() }),
                        }));

                Player = CreatePlayer(CreatePlayerRuleset());
                LoadScreen(Player);
            });

            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            AddAssert("both layers are present", () =>
            {
                var rulesets = Player.ChildrenOfType<BlenderDrawableRuleset>().Single().ChildrenOfType<DrawableRuleset>().ToArray();
                return rulesets.OfType<DrawableOsuRuleset>().Count() == 1 && rulesets.OfType<DrawableManiaRuleset>().Count() == 1;
            });

            AddAssert("only the chosen playfield is faded and still present", () =>
            {
                var osu = Player.ChildrenOfType<DrawableOsuRuleset>().Single().PlayfieldAdjustmentContainer;
                var mania = Player.ChildrenOfType<DrawableManiaRuleset>().Single().PlayfieldAdjustmentContainer;
                return osu.Alpha == osuOpacity && osu.IsPresent && mania.Alpha == 1;
            });

            AddAssert("key counters cover all layers", () =>
            {
                var triggers = Player.ChildrenOfType<HUDOverlay>().Single().InputCountController.Triggers.ToArray();
                return triggers.Any(trigger => trigger.Name.StartsWith("osu", StringComparison.Ordinal))
                       && triggers.Any(trigger => trigger.Name.StartsWith("mania", StringComparison.Ordinal));
            });

            AddStep("advance past the last object", () => Player.GameplayClockContainer.Seek(5000));

            AddUntilStep("combined score is positive", () => Player.ScoreProcessor.TotalScore.Value > 0);
            AddUntilStep("combined score completed", () => Player.ScoreProcessor.HasCompleted.Value);
            AddAssert("both playfields scored all objects", () =>
                Player.ScoreProcessor.Statistics.Values.Sum() == 4);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestPerRulesetSkinDoesNotChangeTheHud(bool useOverride)
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();
            Guid globalSkin = default;
            string originalPreferences = string.Empty;

            AddStep("configure the osu layer skin", () =>
            {
                originalPreferences = specialConfig.Get<string>(SpecialSetting.RulesetSkins);
                skins.CurrentSkinInfo.Value = skins.GetAllUsableSkins().Single(skin => skin.ID == SkinInfo.ARGON_SKIN);
                globalSkin = skins.CurrentSkinInfo.Value.ID;
                specialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, osu.ShortName,
                    useOverride ? skins.DefaultClassicSkin.SkinInfo.ID.ToString() : string.Empty);
                specialConfig.SetRulesetDefault(SpecialSetting.RulesetSkins, mania.ShortName, Guid.NewGuid().ToString());
            });

            AddStep("start a two-layer mix", () =>
            {
                Ruleset.Value = CreatePlayerRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(CreateBeatmap(osu.RulesetInfo));
                SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
                        {
                            new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
                            new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()),
                        }));

                Player = CreatePlayer(CreatePlayerRuleset());
                LoadScreen(Player);
            });

            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);

            AddAssert("only the chosen layer overrides its skin", () =>
            {
                var providers = Player.ChildrenOfType<BlenderLayerSkinProvidingContainer>().ToArray();
                var osuProvider = providers.Single(provider => provider.ChildrenOfType<DrawableOsuRuleset>().Any());
                var maniaProvider = providers.Single(provider => provider.ChildrenOfType<DrawableManiaRuleset>().Any());

                return firstSkinId(osuProvider) == (useOverride ? skins.DefaultClassicSkin.SkinInfo.ID : globalSkin)
                       && firstSkinId(maniaProvider) == globalSkin
                       && (!useOverride || osuProvider.AllSources.OfType<OsuLegacySkinTransformer>().Any());
            });

            AddAssert("HUD still uses the globally selected skin", () =>
            {
                var hudProvider = Player.ChildrenOfType<RulesetSkinProvidingContainer>()
                                        .Single(provider => provider.ChildrenOfType<HUDOverlay>().Any());
                return firstSkinId(hudProvider) == globalSkin && skins.CurrentSkinInfo.Value.ID == globalSkin;
            });

            AddStep("restore skin preferences", () => specialConfig.SetValue(SpecialSetting.RulesetSkins, originalPreferences));
        }

        private static Guid firstSkinId(ISkinSource source)
        {
            return source.AllSources.Select(underlyingSkin).OfType<Skin>().First().SkinInfo.ID;

            static ISkin underlyingSkin(ISkin skin)
            {
                while (skin is ISkinTransformer transformer)
                    skin = transformer.Skin;

                return skin;
            }
        }

        [Test]
        public void TestKeyOverlayShowsEveryLayer()
        {
            AddStep("enable key overlay", () => LocalConfig.SetValue(OsuSetting.KeyOverlay, true));

            AddStep("start autoplay mix", () =>
            {
                var osu = new OsuRuleset();
                var mania = new ManiaRuleset();

                Ruleset.Value = CreatePlayerRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(CreateBeatmap(osu.RulesetInfo));

                SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
                        {
                            new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModAutoplay() }),
                            new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4(), new ManiaModAutoplay() }),
                        }));

                Player = CreatePlayer(CreatePlayerRuleset());
                LoadScreen(Player);
            });

            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            assertKeyOverlayShows();
        }

        [Test]
        public void TestKeyOverlayShowsWithLegacySkin()
        {
            AddStep("use legacy skin", () => skins.CurrentSkinInfo.Value = skins.DefaultClassicSkin.SkinInfo);
            AddUntilStep("legacy skin active", () => skins.CurrentSkin.Value is LegacySkin);
            AddStep("enable key overlay", () => LocalConfig.SetValue(OsuSetting.KeyOverlay, true));

            AddStep("start autoplay mix", () =>
            {
                var osu = new OsuRuleset();
                var mania = new ManiaRuleset();

                Ruleset.Value = CreatePlayerRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(CreateBeatmap(osu.RulesetInfo));

                SelectedMods.Value = BlenderModProvider.CreateMods(new BlenderConfiguration(new[]
                        {
                            new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModAutoplay() }),
                            new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4(), new ManiaModAutoplay() }),
                        }));

                Player = CreatePlayer(CreatePlayerRuleset());
                LoadScreen(Player);
            });

            AddUntilStep("player loaded", () => Player.IsLoaded && Player.Alpha == 1);
            AddAssert("osu layer uses the legacy skin transformer", () =>
                Player.ChildrenOfType<RulesetSkinProvidingContainer>()
                      .Any(provider => provider.ChildrenOfType<DrawableOsuRuleset>().Any()
                                       && provider.AllSources.OfType<OsuLegacySkinTransformer>().Any()));
            assertKeyOverlayShows();
        }

        private void assertKeyOverlayShows()
        {
            AddUntilStep("key counter display exists", () => Player.ChildrenOfType<KeyCounterDisplay>().Any());
            AddUntilStep("key counters are populated", () =>
                Player.ChildrenOfType<KeyCounterDisplay>().Any(display => display.ChildrenOfType<KeyCounter>().Count() >= 2));
            AddUntilStep("key counter content is visible", () =>
                Player.ChildrenOfType<KeyCounterDisplay>()
                      .Any(display => display.ChildrenOfType<Container>().Any(container => container.GetType() == typeof(Container) && container.Alpha == 1)));
            AddUntilStep("key counters are on screen", () =>
            {
                var playerQuad = Player.ScreenSpaceDrawQuad;

                return Player.ChildrenOfType<KeyCounter>().Any(counter =>
                {
                    var quad = counter.ScreenSpaceDrawQuad;
                    var center = (quad.TopLeft + quad.BottomRight) / 2;

                    return quad.Width > 0 && quad.Height > 0
                           && center.X >= playerQuad.TopLeft.X && center.X <= playerQuad.BottomRight.X
                           && center.Y >= playerQuad.TopLeft.Y && center.Y <= playerQuad.BottomRight.Y;
                });
            });
        }
    }
}
