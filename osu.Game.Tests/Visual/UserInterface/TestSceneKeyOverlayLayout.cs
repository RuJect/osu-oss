// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins.KeyOverlay;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Graphics.Sprites;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneKeyOverlayLayout : OsuTestScene
    {
        private PluginConfigManager<KeyOverlaySetting>? config;

        [Test]
        public void TestLongerEntriesDoNotMoveExistingRows()
        {
            var model = new KeyOverlayModel();
            KeyOverlayDrawable overlay = null!;
            float originalWidth = 0;
            float originalRight = 0;

            AddStep("create overlay", () =>
            {
                config = new PluginConfigManager<KeyOverlaySetting>(LocalStorage, new PluginLogger("layout-test"), KeyOverlaySettings.SetDefaults);
                Child = overlay = new KeyOverlayDrawable();
                model.Observe(new RootKeyChanged(Key.A, true), 0, true, true, true, true);
                overlay.Refresh(model, config, 0);
            });
            AddUntilStep("short row loaded", () => overlay.ChildrenOfType<TruncatingSpriteText>().Any(text => text.IsLoaded));
            AddStep("record row width and alignment", () =>
            {
                var text = overlay.ChildrenOfType<TruncatingSpriteText>().Single();
                originalWidth = text.DrawWidth;
                originalRight = text.ScreenSpaceDrawQuad.TopRight.X;
            });
            AddStep("add wider key label", () =>
            {
                model.Observe(new RootKeyChanged(Key.KeypadMultiply, true), 10, true, true, true, true);
                overlay.Refresh(model, config!, 10);
            });
            AddUntilStep("two rows loaded", () => overlay.ChildrenOfType<TruncatingSpriteText>().Count(text => text.IsLoaded) == 2);
            AddAssert("original width preserved", () => overlay.ChildrenOfType<TruncatingSpriteText>().All(text => System.Math.Abs(text.DrawWidth - originalWidth) < 0.1f));
            AddAssert("right alignment preserved", () => overlay.ChildrenOfType<TruncatingSpriteText>().All(text => System.Math.Abs(text.ScreenSpaceDrawQuad.TopRight.X - originalRight) < 0.1f));
        }

        [TearDownSteps]
        public void TearDownSteps() => AddStep("dispose config", () =>
        {
            config?.Dispose();
            config = null;
        });
    }
}
