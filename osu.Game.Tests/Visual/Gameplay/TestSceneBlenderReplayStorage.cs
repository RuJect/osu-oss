// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Extensions;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Ranking;
using osu.Game.Tests.Resources;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneBlenderReplayStorage : PlayerTestScene
    {
        private BeatmapManager beatmaps = null!;
        private ScoreManager scores = null!;
        private BeatmapSetInfo? importedSet;
        private RealmRulesetStore rulesets = null!;

        protected override bool HasCustomSteps => true;

        [BackgroundDependencyLoader]
        private void load(GameHost host, AudioManager audio)
        {
            Dependencies.Cache(Realm);
            Dependencies.Cache(rulesets = new RealmRulesetStore(Realm));
            Dependencies.Cache(beatmaps = new BeatmapManager(LocalStorage, Realm, null, audio, Resources, host, Beatmap.Default));
            Dependencies.Cache(scores = new ScoreManager(rulesets, () => beatmaps, LocalStorage, Realm, API));
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("import beatmap", () =>
            {
                beatmaps.Import(TestResources.GetQuickTestBeatmapForImport()).WaitSafely();
                importedSet = beatmaps.GetAllUsableBeatmapSets().First();
            });
        }

        protected override Ruleset CreatePlayerRuleset() => new BlenderRuleset();

        protected override IBeatmap CreateBeatmap(RulesetInfo ruleset) =>
            beatmaps.GetWorkingBeatmap(importedSet?.Beatmaps.First()).Beatmap;

        protected override TestPlayer CreatePlayer(Ruleset ruleset) => new TestPlayer(false);

        [Test]
        public void TestBlenderReplayIsStoredExportedAndImported()
        {
            Score reloaded = null!;
            string? path = null;
            Live<ScoreInfo>? imported = null;

            AddStep("start a mix with two selected slots", () =>
            {
                var mix = new BlenderMixMod
                {
                    Configuration = new BlenderConfiguration(new[]
                    {
                        new BlenderLayer(new OsuRuleset().RulesetInfo, new Mod[] { new OsuModAutoplay() }),
                        new BlenderLayer(new ManiaRuleset().RulesetInfo, new Mod[] { new ManiaModAutoplay() }, 0.4f),
                    }),
                };

                // In the overlay, every selected tile supplies the same mix.
                LoadPlayer(new[] { mix, mix.DeepClone() });
            });

            AddUntilStep("player is loaded", () => Player.IsLoaded && Player.Alpha == 1);
            AddUntilStep("track is running", () => Beatmap.Value.Track.IsRunning);
            AddStep("finish both layers", () => Player.GameplayClockContainer.Seek(Player.DrawableRuleset.Objects.Max(hitObject => hitObject.GetEndTime()) + 500));
            AddUntilStep("score stored with a Blender replay", () => Realm.Run(realm =>
                realm.Find<ScoreInfo>(Player.Score.ScoreInfo.ID)?.Files.Any(file => file.Filename.EndsWith(".osr", StringComparison.Ordinal)) == true));

            AddStep("reload replay from history", () => reloaded = scores.GetScore(scores.Query(info => info.ID == Player.Score.ScoreInfo.ID)!)!);
            AddAssert("one mix mod including the restored layer settings", () =>
            {
                var layers = ((BlenderMixMod)reloaded.ScoreInfo.Mods.Single()).Configuration.Layers;
                return layers.Count == 2 && layers[1].Ruleset.ShortName == "mania" && layers[1].PlayfieldOpacity == 0.4f;
            });

            AddAssert("recording contains both streams", () => ((BlenderReplay)reloaded.Replay).LayerFrames.All(layer => layer.Count > 0));
            AddUntilStep("results export is available", () =>
                (Player.GetChildScreen() as OsuScreen)?.ChildrenOfType<ReplayDownloadButton>()
                                                     .SelectMany(button => button.ChildrenOfType<OsuClickableContainer>())
                                                     .Any(button => button.Enabled.Value) == true);
            AddStep("export replay with F2", () => InputManager.PressKey(Key.F2));
            AddUntilStep("export is an .osr", () =>
                (path = LocalStorage.GetFiles("exports").SingleOrDefault(file => file.EndsWith(".osr", StringComparison.Ordinal) && !Path.GetFileName(file).StartsWith('_'))) != null);

            AddStep("reimport the exported file", () =>
            {
                var task = new ImportTask(LocalStorage.GetStream(path), Path.GetFileName(path)!);
                imported = scores.Import(new ProgressNotification(), new[] { task }).GetResultSafely().Single();
            });

            AddAssert("imported replay has the original score and mixed timeline", () =>
            {
                var roundTrip = imported!.PerformRead(info => scores.GetScore(info))!;
                return roundTrip.ScoreInfo.TotalScore == reloaded.ScoreInfo.TotalScore
                       && roundTrip.Replay.Frames.Select(frame => frame.Time).SequenceEqual(reloaded.Replay.Frames.Select(frame => frame.Time));
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            rulesets?.Dispose();
        }
    }
}
