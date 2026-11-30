// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Framework.Utils;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Screens.Play;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.Background
{
    [TestFixture]
    public partial class TestSceneBackgroundFlash : OsuTestScene
    {
        private BackgroundFlash flash;
        private TestBeatSyncProvider beatSyncProvider;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create flash", () =>
            {
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.DarkSlateGray,
                    },
                    beatSyncProvider = new TestBeatSyncProvider
                    {
                        Child = flash = new BackgroundFlash(),
                    },
                };
            });
        }

        [Test]
        public void TestFlashAppearsAndFades()
        {
            Drawable flashLayer = null;

            AddStep("locate flash layer", () => flashLayer = flash.ChildrenOfType<Container>().Single(c => c.Name == @"flash"));

            AddUntilStep("flash appears", () => flashLayer.Alpha > 0);
            AddUntilStep("flash fades out", () => flashLayer.Alpha == 0);
        }

        [Test]
        public void TestFlashIsCentred()
        {
            Drawable flashLayer = null;
            Drawable core = null;
            Drawable halo = null;

            AddStep("locate flash layers", () =>
            {
                flashLayer = flash.ChildrenOfType<Container>().Single(c => c.Name == @"flash");
                core = flash.ChildrenOfType<Sprite>().Single(s => s.Name == @"core");
                halo = flash.ChildrenOfType<Sprite>().Single(s => s.Name == @"halo");
            });

            AddUntilStep("flash appears", () => flashLayer.Alpha > 0);
            AddAssert("core is centred", () => Precision.AlmostEquals(core.ScreenSpaceDrawQuad.Centre, flashLayer.ScreenSpaceDrawQuad.Centre));
            AddAssert("halo is centred", () => Precision.AlmostEquals(halo.ScreenSpaceDrawQuad.Centre, flashLayer.ScreenSpaceDrawQuad.Centre));
        }

        [Test]
        public void TestKiaiTint()
        {
            Drawable flashLayer = null;
            Drawable core = null;

            AddStep("locate flash layers", () =>
            {
                flashLayer = flash.ChildrenOfType<Container>().Single(c => c.Name == @"flash");
                core = flash.ChildrenOfType<Sprite>().Single(s => s.Name == @"core");
            });

            AddStep("enable kiai", () => beatSyncProvider.ControlPoints.Add(0, new EffectControlPoint { KiaiMode = true }));

            AddUntilStep("flash appears", () => flashLayer.Alpha > 0);
            AddAssert("core uses warm kiai tint", () => core.Colour.AverageColour.SRGB.R > core.Colour.AverageColour.SRGB.B);
        }

        [Test]
        public void TestGameplayFlashIsDimmed()
        {
            TestGameplayBackgroundFlash gameplayFlash = null;

            AddStep("create gameplay flash", () => Children = new Drawable[]
            {
                new TestBeatSyncProvider
                {
                    Child = gameplayFlash = new TestGameplayBackgroundFlash(),
                },
            });

            AddStep("set user dim", () => gameplayFlash.TestUserDimLevel.Value = 0.6);
            AddUntilStep("flash is dimmed", () => gameplayFlash.ContentColour.AverageColour.SRGB.R < 0.5f);

            AddStep("set full dim", () => gameplayFlash.TestUserDimLevel.Value = 1);
            AddUntilStep("flash hidden at full dim", () => !gameplayFlash.ContentDisplayed);
        }

        [Test]
        public void TestDisabledDoesNotFlash()
        {
            Drawable flashLayer = null;
            double disabledTime = 0;

            AddStep("locate flash layer", () => flashLayer = flash.ChildrenOfType<Container>().Single(c => c.Name == @"flash"));
            AddUntilStep("flash appears", () => flashLayer.Alpha > 0);

            AddStep("disable flash", () =>
            {
                flash.Enabled.Value = false;
                disabledTime = Time.Current;
            });

            AddUntilStep("flash fades out", () => flashLayer.Alpha == 0);
            AddUntilStep("wait a second", () => Time.Current - disabledTime > 1000);

            AddAssert("flash stayed hidden", () => flashLayer.Alpha == 0);
        }

        private partial class TestGameplayBackgroundFlash : GameplayBackgroundFlash
        {
            public ColourInfo ContentColour => Content.Colour;

            public Bindable<double> TestUserDimLevel => UserDimLevel;
        }

        private partial class TestBeatSyncProvider : Container, IBeatSyncProvider
        {
            public ChannelAmplitudes CurrentAmplitudes { get; } = new ChannelAmplitudes();

            public ControlPointInfo ControlPoints { get; } = new ControlPointInfo();

            IClock IBeatSyncProvider.Clock { get; } = new StopwatchClock(true);

            public TestBeatSyncProvider()
            {
                RelativeSizeAxes = Axes.Both;

                ControlPoints.Add(0, new TimingControlPoint { BeatLength = 400 });
            }

            protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            {
                var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
                dependencies.CacheAs<IBeatSyncProvider>(this);
                return dependencies;
            }
        }
    }
}
