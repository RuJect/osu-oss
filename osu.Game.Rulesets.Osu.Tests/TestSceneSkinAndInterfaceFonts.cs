// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Fonts;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public partial class TestSceneSkinAndInterfaceFonts : OsuSkinnableTestScene
    {
        private TemporaryNativeStorage fontStorage = null!;
        private SpecialConfigManager fontConfig = null!;
        private SpecialFontManager fontManager = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            fontStorage = new TemporaryNativeStorage($"osu-gameplay-fonts-{Guid.NewGuid():N}");
            fontConfig = new SpecialConfigManager(fontStorage);
            fontManager = new SpecialFontManager(fontStorage, parent.Get<FontStore>(), parent.Get<GameHost>().Renderer);
            dependencies.CacheAs(fontConfig);
            dependencies.CacheAs(fontManager);
            return dependencies;
        }

        [Test]
        public void TestSkinGlyphsAreIndependentOfInterfaceFont()
        {
            AddStep("install an interface font", () =>
            {
                const string definition = """
                                          info face="Interface Fixture" size=16 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=1,1 outline=0
                                          common lineHeight=16 base=12 scaleW=8 scaleH=8 pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4
                                          page id=0 file="InterfaceFixture_0.png"
                                          chars count=1
                                          char id=65 x=0 y=0 width=8 height=8 xoffset=0 yoffset=0 xadvance=8 page=0 chnl=15
                                          """;
                File.WriteAllText(fontStorage.GetFullPath("InterfaceFixture.fnt", true), definition);

                using var image = new Image<Rgba32>(8, 8, new Rgba32(255, 255, 255, 255));
                using (var stream = fontStorage.CreateFileSafely("InterfaceFixture_0.png"))
                    image.SaveAsPng(stream);

                fontManager.Refresh();
                fontConfig.SetValue(SpecialSetting.FontCommon, fontManager.Fonts.Single().Id);
            });

            AddStep("create circles, score counters and interface labels", () => SetContents(_ =>
            {
                var circle = new HitCircle { StartTime = Time.Current + 1000, IndexInCurrentCombo = 11 };
                circle.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
                var playfield = new OsuPlayfield { RelativeSizeAxes = Axes.Both };
                playfield.Add(new DrawableHitCircle(circle));

                return new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        playfield,
                        new ArgonCounterTextComponent(Anchor.BottomCentre) { Text = "12", WireframeTemplate = "00" },
                        new OsuSpriteText { Anchor = Anchor.TopCentre, Text = "A" },
                    },
                };
            }));

            AddAssert("interface labels use the selected font",
                () => labels().All(label => label.Font.Family == fontManager.Fonts.Single().RenderFamily && label.Width == 8));
            assertSkinGlyphs();

            AddStep("turn off the interface replacement", () => fontConfig.SetValue(SpecialSetting.FontCommon, SpecialFontConfiguration.DEFAULT_FONT));
            AddAssert("interface labels return to the stock font", () => labels().All(label => label.Font.Family == OsuFont.Default.Family));
            assertSkinGlyphs();

            AddStep("restore the font, then remove its atlas", () =>
            {
                fontConfig.SetValue(SpecialSetting.FontCommon, fontManager.Fonts.Single().Id);
                fontStorage.Delete("InterfaceFixture_0.png");
                fontManager.Refresh();
            });
            AddAssert("interface labels fall back when the atlas is removed", () => labels().All(label => label.Font.Family == OsuFont.Default.Family));
            assertSkinGlyphs();

            OsuSpriteText[] labels() => CreatedDrawables.Select(drawable => drawable.ChildrenOfType<OsuSpriteText>().Single(text => text.Text == "A")).ToArray();

            void assertSkinGlyphs()
            {
                AddAssert("legacy skin draws both combo digits", () =>
                {
                    var legacyNumbers = CreatedDrawables.SelectMany(drawable => drawable.ChildrenOfType<LegacySpriteText>())
                                                        .Where(text => text.Text == "12").ToArray();
                    return legacyNumbers.Length > 0 && legacyNumbers.All(text => text.Width > 0 && text.Height > 0);
                });
                AddAssert("both Argon counter layers draw their glyphs",
                    () => CreatedDrawables.Select(drawable => drawable.ChildrenOfType<ArgonCounterTextComponent>().Single())
                                          .All(counter => counter.NumberContainer.Children.OfType<SpriteText>().All(text => text.Width > 0 && text.Height > 0)));
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (isDisposing)
            {
                fontConfig?.Dispose();
                fontStorage?.Dispose();
            }
        }
    }
}
