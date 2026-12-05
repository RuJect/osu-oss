// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.IO.Stores;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.UI;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneToolbarRulesetSelector : OsuTestScene
    {
        private ToolbarRulesetSelector selector = null!;
        private SpecialConfigManager specialConfig = null!;
        private RulesetInfo standard = null!;
        private OsuGameBase game = null!;

        [BackgroundDependencyLoader]
        private void load(RulesetStore rulesets, OsuGameBase game)
        {
            this.game = game;
            standard = rulesets.GetRuleset(0)!;
            Dependencies.CacheAs(specialConfig = new SpecialConfigManager(LocalStorage));
            TestRuleset.Resources = new TestResourceStore(game.Resources);

            Dependencies.CacheAs<RulesetStore>(new TestRulesetStore(rulesets));

            Child = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = Toolbar.HEIGHT,
                Child = selector = new ToolbarRulesetSelector { GameRuleset = new Bindable<RulesetInfo>(standard) },
            };
        }

        [Test]
        public void TestDisableSelectedBlenderRestoresStandard()
        {
            AddStep("enable blender", () => specialConfig.SetValue(SpecialSetting.EnableBlender, true));
            AddStep("select blender", () => selector.Current.Value = BlenderSelection.ToolbarEntry);
            AddAssert("blender is active", () => game.Blender.Active.Value);
            AddStep("disable blender", () => specialConfig.SetValue(SpecialSetting.EnableBlender, false));
            AddAssert("blender is inactive", () => !game.Blender.Active.Value);
            AddAssert("standard is selected", () => selector.Current.Value == standard);
        }

        private class TestRulesetStore : RulesetStore
        {
            public TestRulesetStore(RulesetStore store)
            {
                AvailableRulesets = store.AvailableRulesets.Append(new TestRuleset().RulesetInfo);
            }

            public override IEnumerable<RulesetInfo> AvailableRulesets { get; }
        }

        private class TestRuleset : Ruleset
        {
            public static IResourceStore<byte[]> Resources { get; set; } = null!;

            public override IEnumerable<Mod> GetModsFor(ModType type) => Enumerable.Empty<Mod>();

            public override DrawableRuleset CreateDrawableRulesetWith(IBeatmap beatmap, IReadOnlyList<Mod>? mods = null) => null!;

            public override IBeatmapConverter CreateBeatmapConverter(IBeatmap beatmap) => null!;

            public override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => null!;

            public override IResourceStore<byte[]> CreateResourceStore() => Resources;

            public override string Description => "Test Ruleset";
            public override string ShortName => "test";
        }

        private class TestResourceStore : ResourceStore<byte[]>
        {
            public TestResourceStore(IResourceStore<byte[]> store)
                : base(store)
            {
            }

            protected override IEnumerable<string> GetFilenames(string name) => base.GetFilenames(name)
                                                                                    .Select(s => s.Replace("UI/ruleset-select-test", "Gameplay/failsound"));
        }
    }
}
