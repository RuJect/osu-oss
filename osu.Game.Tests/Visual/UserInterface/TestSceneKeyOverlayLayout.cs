// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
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
        private OsuConfigManager globalConfig = null!;
        private TemporaryNativeStorage? globalStorage;

        [BackgroundDependencyLoader]
        private void load()
        {
            globalStorage = new TemporaryNativeStorage("key-overlay-ui-scale");
            globalConfig = new OsuConfigManager(globalStorage);
            Dependencies.CacheAs(globalConfig);
        }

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

        [Test]
        public void TestLocalScaleCombinesWithGlobalUiScale()
        {
            var model = new KeyOverlayModel();
            KeyOverlayDrawable overlay = null!;
            float originalWidth = 0;

            float width() => overlay.ChildrenOfType<TruncatingSpriteText>().Single().ScreenSpaceDrawQuad.Width;

            AddStep("create scaled overlay", () =>
            {
                globalConfig.SetValue(OsuSetting.UIScale, 1f);
                config = new PluginConfigManager<KeyOverlaySetting>(LocalStorage, new PluginLogger("layout-test"), KeyOverlaySettings.SetDefaults);
                config.SetValue("Scale", 0.6f);
                Child = new ScalingContainer(ScalingMode.Everything)
                {
                    Child = overlay = new KeyOverlayDrawable(),
                };
                model.Observe(new RootKeyChanged(Key.A, true), 0, true, true, true, true);
                overlay.Refresh(model, config, 0);
            });
            AddUntilStep("row loaded", () => overlay.ChildrenOfType<TruncatingSpriteText>().Any(text => text.IsLoaded && text.ScreenSpaceDrawQuad.Width > 0));
            AddStep("record default width", () => originalWidth = width());
            AddStep("increase overlay scale", () =>
            {
                config!.SetValue("Scale", 1f);
                overlay.Refresh(model, config, 0);
            });
            AddUntilStep("local scale applied once", () => System.Math.Abs(width() / originalWidth - 1f / 0.6f) < 0.01f);
            AddStep("increase global UI scale", () => globalConfig.SetValue(OsuSetting.UIScale, 1.25f));
            AddUntilStep("global and overlay scales compose", () => System.Math.Abs(width() / originalWidth - 1.25f / 0.6f) < 0.01f);
        }

        [TearDownSteps]
        public void TearDownSteps() => AddStep("dispose config", () =>
        {
            config?.Dispose();
            config = null;
            globalConfig.SetValue(OsuSetting.UIScale, 1f);
        });

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                globalConfig?.Dispose();
                globalStorage?.Dispose();
            }

            base.Dispose(isDisposing);
        }
    }
}
