// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Game.Online;
using osu.Game.Rulesets;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Select;
using osu.Game.Tests.Resources;
using osu.Game.Users;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneLegacySongSelect : SongSelectTestScene
    {
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestUserStatisticsProvider statisticsProvider = new TestUserStatisticsProvider();

        private ScreenFrontLayer frontLayer => ScreenFrontLayer;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private void loadLegacySongSelect()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            ImportBeatmapForRuleset(0);
            LoadSongSelect();
            AddUntilStep("a difficulty is selected", () => Carousel.CurrentBeatmap != null);
        }

        [Test]
        public void TestLegacyHudAboveFooter()
        {
            loadLegacySongSelect();
            var hud = new BoxElement
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(260, -25),
                Size = new Vector2(260, 36),
                AccentColour = { Value = Colour4.FromHex("#FF33CC") },
            };

            AddUntilStep("song select HUD loaded", () => SongSelect.ChildrenOfType<SkinnableContainer>().Single().ComponentsLoaded);
            AddStep("place a HUD component over the footer", () => SongSelect.ChildrenOfType<SkinnableContainer>().Single().Add(hud));
            AddUntilStep("HUD drawn above all legacy chrome", () => frontLayer.Children.Count > 2 && frontLayer.Children[^1].Depth == ScreenFrontLayer.Depths.HUD);
            AddAssert("logo stays below the HUD", () => frontLayer.HoldLogoBelow.Value);
            AddStep("disable legacy", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, false));
            AddUntilStep("HUD back in the screen", () => frontLayer.Children.All(c => c.Depth != ScreenFrontLayer.Depths.HUD));
        }

        [Test]
        public void TestLegacyCollectionDialog()
        {
            loadLegacySongSelect();
            AddStep("add collections", () => Realm.Write(r =>
            {
                r.Add(new BeatmapCollection("Favourites", new List<string> { Carousel.CurrentBeatmap!.MD5Hash }));
                r.Add(new BeatmapCollection("Tournament pool"));
            }));
            AddStep("open collections", () => SongSelect.ManageCollections());
            AddUntilStep("dialog shown", () => this.ChildrenOfType<LegacyCollectionDialog>().Single().Alpha == 1);
            AddStep("close collections", () => this.ChildrenOfType<LegacyCollectionDialog>().Single().Hide());
            AddUntilStep("dialog hidden", () => this.ChildrenOfType<LegacyCollectionDialog>().Single().Alpha == 0);
        }

        [Test]
        public void TestLegacyHoldRevealsBackground()
        {
            loadLegacySongSelect();
            AddStep("move to empty space", () =>
            {
                var quad = SongSelect.ScreenSpaceDrawQuad;
                InputManager.MoveMouseTo(quad.TopLeft + new Vector2(quad.Width * 0.35f, quad.Height * 0.75f));
            });
            AddUntilStep("song select receives hover", () => SongSelect.IsHovered);
            AddStep("hold on empty space", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("legacy chrome hidden", () => SongSelect.ChildrenOfType<LegacySongSelectTop>().Single().FindClosestParent<DrawSizePreservingFillContainer>()!.Alpha == 0);
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddUntilStep("legacy chrome restored", () => SongSelect.ChildrenOfType<LegacySongSelectTop>().Single().FindClosestParent<DrawSizePreservingFillContainer>()!.Alpha == 1);
        }

        [Test]
        public void TestLegacyLayout()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            ImportBeatmapForRuleset(0);
            LoadSongSelect();
            AddUntilStep("legacy top loaded", () => SongSelect.ChildrenOfType<LegacySongSelectTop>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("global footer owns legacy presentation", () => SongSelect.FooterContent.Value.Mode == ScreenFooterContent.FooterMode.Argon && SongSelect.AllowLegacyFooterSkinning);
            AddUntilStep("modern filter hidden", () => !SongSelect.ChildrenOfType<FilterControl>().Single().IsPresent);
            AddUntilStep("hidden filter finishes moving", () => SongSelect.ChildrenOfType<FilterControl>().Single().X == 150);
            AddStep("disable legacy and select another difficulty in the same frame", () =>
            {
                var otherBeatmap = Beatmaps.GetAllUsableBeatmapSets().Single().Beatmaps.First(beatmap => beatmap.ID != Beatmap.Value.BeatmapInfo.ID);
                SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, false);
                Beatmap.Value = Beatmaps.GetWorkingBeatmap(otherBeatmap);
            });
            AddUntilStep("modern filter restored", () => SongSelect.ChildrenOfType<FilterControl>().Single().Alpha == 1);
            AddUntilStep("modern filter returns to the screen edge", () => SongSelect.ChildrenOfType<FilterControl>().Single().X == 0);
            AddStep("enable legacy live", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            AddUntilStep("legacy top rebuilt", () => SongSelect.ChildrenOfType<LegacySongSelectTop>().Single().IsLoaded);
            AddUntilStep("modern filter hidden again", () => !SongSelect.ChildrenOfType<FilterControl>().Single().IsPresent);
        }

        [Test]
        public void TestLegacyOptionsWithSkin()
        {
            string? directory = Environment.GetEnvironmentVariable(@"G0V0_PREVIEW_SKIN");

            if (string.IsNullOrEmpty(directory))
                Assert.Ignore(@"Set G0V0_PREVIEW_SKIN to a legacy skin folder to run this test.");

            AddStep("switch skin", () => skins.CurrentSkinInfo.Value = skins.Import(new ImportTask(directory)).GetResultSafely()!);
            loadLegacySongSelect();
            AddStep("open options", () => SongSelect.ToggleLegacyBeatmapOptions());
            AddWaitStep("let it appear", 10);
        }

        [Test]
        public void TestLegacyPanelsWithSkin()
        {
            string? directory = Environment.GetEnvironmentVariable(@"G0V0_PREVIEW_SKIN");

            if (string.IsNullOrEmpty(directory))
                Assert.Ignore(@"Set G0V0_PREVIEW_SKIN to a legacy skin folder to run this test.");

            AddStep("switch skin", () => skins.CurrentSkinInfo.Value = skins.Import(new ImportTask(directory)).GetResultSafely()!);
            BeatmapSetInfo? imported = null;
            AddStep("import real beatmap", () => imported = Beatmaps.Import(new ImportTask(TestResources.GetTestBeatmapForImport())).GetResultSafely()?.Value);
            loadLegacySongSelect();
            AddStep("select it", () => Beatmap.Value = Beatmaps.GetWorkingBeatmap(imported!.Beatmaps.OrderBy(b => b.StarRating).Last()));
            AddStep("fill user statistics", () => statisticsProvider.SetStatistics(new UserStatistics
            {
                PP = 4321,
                Accuracy = 98.76,
                GlobalRank = 12345,
                Level = new UserStatistics.LevelInfo { Current = 100, Progress = 60 },
            }, Ruleset.Value));
            AddWaitStep("let stars settle", 20);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TestLegacyModeMenuWithSkin(int hoveredRow)
        {
            string? directory = Environment.GetEnvironmentVariable(@"G0V0_PREVIEW_SKIN");

            if (string.IsNullOrEmpty(directory))
                Assert.Ignore(@"Set G0V0_PREVIEW_SKIN to a legacy skin folder to run this test.");

            AddStep("switch skin", () => skins.CurrentSkinInfo.Value = skins.Import(new ImportTask(directory)).GetResultSafely()!);
            loadLegacySongSelect();
            AddUntilStep("mode button loaded", () => this.ChildrenOfType<LegacyRulesetFooterButton>().Any(b => b.IsLoaded));
            AddStep("open mode menu", () => this.ChildrenOfType<LegacyRulesetFooterButton>().First(b => b.IsLoaded).TriggerClick());
            AddWaitStep("let it appear", 10);
            AddStep("hover row", () =>
            {
                if (hoveredRow >= 0)
                    InputManager.MoveMouseTo(this.ChildrenOfType<LegacyModeMenu>().Single().ChildrenOfType<ClickableContainer>().ElementAt(hoveredRow));
            });
            AddWaitStep("let it highlight", 10);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TestLegacyFooterHoverWithSkin(int button)
        {
            string? directory = Environment.GetEnvironmentVariable(@"G0V0_PREVIEW_SKIN");

            if (string.IsNullOrEmpty(directory))
                Assert.Ignore(@"Set G0V0_PREVIEW_SKIN to a legacy skin folder to run this test.");

            AddStep("switch skin", () => skins.CurrentSkinInfo.Value = skins.Import(new ImportTask(directory)).GetResultSafely()!);
            loadLegacySongSelect();
            AddUntilStep("buttons loaded", () => this.ChildrenOfType<LegacyFooterButton>().Count(b => b.IsLoaded) >= 4);
            AddStep("hover button", () => InputManager.MoveMouseTo(this.ChildrenOfType<LegacyFooterButton>().Where(b => b.IsLoaded).ElementAt(button)));
            AddWaitStep("let it fade in", 10);
        }

        /// <summary>
        /// Keyboard traversal: Down onto a difficulty of the selected set selects it, Down onto another set only key-hovers it, and
        /// activating that opens the set.
        /// </summary>
        [Test]
        public void TestLegacyKeyboardTraversal()
        {
            ImportBeatmapForRuleset(0);
            loadLegacySongSelect();

            BeatmapInfo? first = null;
            AddStep("select first difficulty", () =>
            {
                first = Carousel.CurrentBeatmap!.BeatmapSet!.Beatmaps.OrderBy(b => b.StarRating).First();
                Beatmap.Value = Beatmaps.GetWorkingBeatmap(first);
            });
            AddUntilStep("first selected", () => Carousel.CurrentBeatmap?.Equals(first) == true);

            AddStep("press down", () => InputManager.Key(Key.Down));
            AddUntilStep("next difficulty selected directly", () => Carousel.CurrentBeatmap?.BeatmapSet?.Equals(first!.BeatmapSet) == true
                                                                  && !Carousel.CurrentBeatmap.Equals(first));

            BeatmapInfo? lastOfSet = null;
            AddStep("select last difficulty", () =>
            {
                lastOfSet = first!.BeatmapSet!.Beatmaps.OrderBy(b => b.StarRating).Last();
                Beatmap.Value = Beatmaps.GetWorkingBeatmap(lastOfSet);
            });
            AddUntilStep("last selected", () => Carousel.CurrentBeatmap?.Equals(lastOfSet) == true);

            AddStep("press down", () => InputManager.Key(Key.Down));
            AddWaitStep("wait", 5);
            AddAssert("another set only key-hovered", () => Carousel.CurrentBeatmap?.Equals(lastOfSet) == true);

            AddStep("press enter", () => InputManager.Key(Key.Enter));
            AddUntilStep("other set opened", () => Carousel.CurrentBeatmap?.BeatmapSet?.Equals(first!.BeatmapSet) == false);
        }

        [Test]
        public void TestLegacyHoverMovesPanels()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            AddStep("no grouping", () => Config.SetValue(OsuSetting.SongSelectGroupMode, GroupMode.None));
            SortBy(SortMode.Title);

            for (int i = 0; i < 4; i++)
                ImportBeatmapForRuleset(0);

            LoadSongSelect();
            AddUntilStep("a difficulty is selected", () => Carousel.CurrentBeatmap != null);
            AddWaitStep("let panels settle", 10);

            Panel hovered = null!;
            float restingX = 0;

            AddStep("hover a collapsed set", () =>
            {
                float middle = Carousel.ScreenSpaceDrawQuad.Centre.Y;
                hovered = Carousel.ChildrenOfType<PanelBeatmapStandalone>().Where(p => !p.Expanded.Value && !p.Selected.Value)
                                  .OrderBy(p => Math.Abs(p.ScreenSpaceDrawQuad.Centre.Y - middle)).First();
                restingX = hovered.X;
                InputManager.MoveMouseTo(hovered.ScreenSpaceDrawQuad.Centre + new Vector2(hovered.ScreenSpaceDrawQuad.Width * 0.3f, 0));
            });
            AddUntilStep("hovered panel moved left", () => hovered.X < restingX - 50);
        }

        [Test]
        public void TestLegacySetsCollapse()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            AddStep("no grouping", () => Config.SetValue(OsuSetting.SongSelectGroupMode, GroupMode.None));
            SortBy(SortMode.Title);

            for (int i = 0; i < 4; i++)
                ImportBeatmapForRuleset(0);

            LoadSongSelect();
            AddUntilStep("a difficulty is selected", () => Carousel.CurrentBeatmap != null);
            AddWaitStep("let panels settle", 10);

            AddAssert("sets collapse", () => Carousel.LegacySetsCollapsed);
            AddAssert("only the selected set shows every difficulty", () =>
            {
                var visible = Carousel.GetCarouselItems()!.Where(i => i.IsVisible).Select(i => ((GroupedBeatmap)i.Model).Beatmap).ToArray();
                var selectedSet = Carousel.CurrentBeatmap!.BeatmapSet!;

                return visible.Count(b => b.BeatmapSet!.Equals(selectedSet)) == selectedSet.Beatmaps.Count
                       && visible.Where(b => !b.BeatmapSet!.Equals(selectedSet)).GroupBy(b => b.BeatmapSet!.ID).All(g => g.Count() == 1);
            });
        }

        [Test]
        public void TestLegacyRightClickPanelAndEmptySpace()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            AddStep("no grouping", () => Config.SetValue(OsuSetting.SongSelectGroupMode, GroupMode.None));
            SortBy(SortMode.Title);

            for (int i = 0; i < 6; i++)
                ImportBeatmapForRuleset(0);

            LoadSongSelect();
            AddUntilStep("a difficulty is selected", () => Carousel.CurrentBeatmap != null);
            AddWaitStep("let panels settle", 10);

            BeatmapSetInfo targetSet = null!;

            AddStep("right-click a collapsed set panel", () =>
            {
                float middle = Carousel.ScreenSpaceDrawQuad.Centre.Y;
                var panel = Carousel.ChildrenOfType<PanelBeatmapStandalone>()
                                    .Where(p => p.Item != null && !p.Expanded.Value && !p.Selected.Value)
                                    .OrderBy(p => Math.Abs(p.ScreenSpaceDrawQuad.Centre.Y - middle))
                                    .First();
                targetSet = ((GroupedBeatmap)panel.Item!.Model).Beatmap.BeatmapSet!;
                InputManager.MoveMouseTo(new Vector2(panel.ScreenSpaceDrawQuad.TopLeft.X + 200, panel.ScreenSpaceDrawQuad.Centre.Y));
                InputManager.Click(MouseButton.Right);
            });
            AddUntilStep("target set selected", () => Beatmap.Value.BeatmapSetInfo.Equals(targetSet));
            AddUntilStep("legacy beatmap options opened", () => this.ChildrenOfType<LegacyBeatmapOptionsOverlay>().Single().State.Value == Visibility.Visible);
            AddAssert("absolute scrolling did not activate", () => !Carousel.AbsoluteScrolling);

            AddStep("close options with Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("legacy beatmap options hidden", () => this.ChildrenOfType<LegacyBeatmapOptionsOverlay>().Single().State.Value == Visibility.Hidden);

            AddStep("right-press in empty space", () =>
            {
                var quad = SongSelect.ScreenSpaceDrawQuad;
                InputManager.MoveMouseTo(quad.TopLeft + new Vector2(quad.Width * 0.35f, quad.Height * 0.75f));
                InputManager.PressButton(MouseButton.Right);
            });
            AddAssert("absolute scrolling activated", () => Carousel.AbsoluteScrolling);

            AddStep("release right button", () => InputManager.ReleaseButton(MouseButton.Right));
            AddAssert("absolute scrolling ended", () => !Carousel.AbsoluteScrolling);
        }

        [Test]
        public void TestLegacyGroupHoverAndOverlapSpacing()
        {
            AddStep("load user statistics", () =>
            {
                if (statisticsProvider.Parent == null)
                    Add(statisticsProvider);
            });
            AddStep("enable legacy song select", () => SpecialConfig.SetValue(SpecialSetting.LegacyFooterUseSkin, true));
            SortBy(SortMode.Title);
            GroupBy(GroupMode.RankedStatus);

            ImportBeatmapForRuleset(s => s.Status = BeatmapOnlineStatus.Ranked, 2, 0);
            ImportBeatmapForRuleset(s => s.Status = BeatmapOnlineStatus.Qualified, 2, 0);
            ImportBeatmapForRuleset(s => s.Status = BeatmapOnlineStatus.Loved, 2, 0);

            LoadSongSelect();
            AddUntilStep("a difficulty is selected", () => Carousel.CurrentBeatmap != null);
            AddStep("select a difficulty in the first group", () =>
            {
                var ranked = Beatmaps.GetAllUsableBeatmapSets().Single(set => set.Status == BeatmapOnlineStatus.Ranked);
                Beatmap.Value = Beatmaps.GetWorkingBeatmap(ranked.Beatmaps.First());
            });
            AddUntilStep("three groups and an expanded difficulty are visible", () =>
                !SongSelect.IsFiltering && Carousel.GetCarouselItems()!.Count(i => i.IsVisible && i.Model is GroupDefinition) == 3
                                        && Carousel.GetCarouselItems()!.Any(i => i.IsVisible && i.Model is GroupedBeatmap beatmap
                                                                                            && beatmap.Beatmap.BeatmapSet!.Status == BeatmapOnlineStatus.Ranked));
            AddUntilStep("first group separates its header from the next", () =>
            {
                var groups = Carousel.GetCarouselItems()!.Where(i => i.IsVisible && i.Model is GroupDefinition).ToArray();
                return groups[1].CarouselYPosition - groups[0].CarouselYPosition >= PanelGroup.HEIGHT;
            });
            AddStep("collapse all groups", () => Carousel.CollapseAllGroups());
            AddAssert("only group headers remain visible", () => Carousel.GetCarouselItems()!.Where(i => i.IsVisible).All(i => i.Model is GroupDefinition));

            AddUntilStep("group headers overlap in legacy mode", () =>
            {
                var groups = Carousel.GetCarouselItems()!.Where(i => i.IsVisible && i.Model is GroupDefinition).ToArray();
                return groups.Length >= 3 && groups[1].CarouselYPosition - groups[0].CarouselYPosition < PanelGroup.HEIGHT;
            });

            Panel hoveredGroup = null!;
            float restingX = 0;

            AddStep("hover a group header", () =>
            {
                float middle = Carousel.ScreenSpaceDrawQuad.Centre.Y;
                hoveredGroup = Carousel.ChildrenOfType<Panel>()
                                       .Where(p => p.Item?.Model is GroupDefinition && p.Alpha == 1)
                                       .OrderBy(p => Math.Abs(p.ScreenSpaceDrawQuad.Centre.Y - middle))
                                       .First();
                restingX = hoveredGroup.X;
                InputManager.MoveMouseTo(new Vector2(hoveredGroup.ScreenSpaceDrawQuad.TopLeft.X + 150, hoveredGroup.ScreenSpaceDrawQuad.Centre.Y));
            });
            AddUntilStep("hovered group moved left", () => hoveredGroup.X < restingX - 50);
        }

        private partial class TestUserStatisticsProvider : LocalUserStatisticsProvider
        {
            public void SetStatistics(UserStatistics statistics, RulesetInfo ruleset) => UpdateStatistics(statistics, ruleset);
        }
    }
}
