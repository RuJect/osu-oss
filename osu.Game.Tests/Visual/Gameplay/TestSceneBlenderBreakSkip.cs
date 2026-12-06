// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Timing;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.UI;
using osu.Game.Screens.Play;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneBlenderBreakSkip : PlayerTestScene
    {
        private const double break_start = 3000;
        private const double break_end = 8500;
        private const double break_skip_target = break_end - GameplaySkipTiming.MINIMUM_LEAD_IN;
        private const double last_object = 10500;

        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        protected override bool HasCustomSteps => true;

        protected override Ruleset CreatePlayerRuleset() => new BlenderRuleset();

        protected override IBeatmap CreateBeatmap(RulesetInfo ruleset) => new Beatmap
        {
            BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
            Difficulty = { DrainRate = 5 },
            HitObjects =
            {
                new HitCircle { Position = OsuPlayfield.BASE_SIZE / 2, StartTime = 0 },
                new HitCircle { Position = OsuPlayfield.BASE_SIZE / 2, StartTime = 2000 },
                new HitCircle { Position = OsuPlayfield.BASE_SIZE / 2, StartTime = last_object },
            },
            Breaks = { new BreakPeriod(break_start, break_end) },
        };

        [Test]
        public void TestBreakSkipSynchronisesManualAndAutoplayLayers([Values] bool automatic)
        {
            var advancedLayers = new Dictionary<DrawableRuleset, double>();

            AddStep("set break skip mode", () =>
            {
                specialConfig.SetValue(SpecialSetting.AllowBreakSkip, !automatic);
                specialConfig.SetValue(SpecialSetting.AutoSkip, automatic ? AutoSkipMode.Breaks : AutoSkipMode.None);
            });

            AddStep("start manual osu and autoplay mania", () =>
            {
                var configuration = new BlenderConfiguration(new[]
                {
                    new BlenderLayer(new OsuRuleset().RulesetInfo, Array.Empty<Mod>()),
                    new BlenderLayer(new ManiaRuleset().RulesetInfo, new Mod[] { new ManiaModAutoplay() }),
                });

                LoadPlayer(BlenderModProvider.CreateMods(configuration));
            });
            AddUntilStep("player is loaded", () => Player.IsLoaded && Player.Alpha == 1);

            AddStep("observe seek in each layer", () =>
            {
                foreach (var layer in Player.DrawableRuleset.ChildrenOfType<DrawableRuleset>())
                {
                    var probe = new Container { AlwaysPresent = true };
                    probe.OnUpdate += _ =>
                    {
                        // Only the actual discontinuity can exceed a normal frame-stable update. The tests
                        // permit catch-up even in situations in which a release build would reject the jump.
                        if (layer.FrameStableClock.CurrentTime >= break_skip_target && layer.FrameStableClock.ElapsedFrameTime > 500)
                            advancedLayers.TryAdd(layer, layer.FrameStableClock.CurrentTime);
                    };
                    layer.FrameStableComponents.Add(probe);
                }
            });

            if (!automatic)
            {
                OsuClickableContainer skipButton = null!;

                AddUntilStep("wait for a skippable break", () =>
                {
                    if (!Player.IsBreakTime.Value)
                        return false;

                    skipButton = Player.ChildrenOfType<SkipOverlay>().Where(overlay => overlay.IsButtonVisible)
                                       .SelectMany(overlay => overlay.ChildrenOfType<OsuClickableContainer>())
                                       .SingleOrDefault(button => button.Enabled.Value)!;
                    return skipButton != null;
                });
                AddStep("click skip", () => skipButton.TriggerClick());
            }

            AddUntilStep("break skipped", () => Player.GameplayClockContainer.CurrentTime >= break_skip_target);
            AddAssert("safe lead-in remains", () => Player.GameplayClockContainer.CurrentTime < break_end);
            AddAssert("Blender and both layers consume the same clock discontinuity",
                () => advancedLayers.Count == 3 && advancedLayers.Values.Distinct().Count() == 1);
            AddUntilStep("both layers resume after break", () =>
                Player.DrawableRuleset.ChildrenOfType<DrawableRuleset>().All(layer => layer.FrameStableClock.CurrentTime >= last_object));
        }
    }
}
