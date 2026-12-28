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
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.ScreenshotGallery;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Toolbar;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneScreenshotGallery : OsuGameTestScene
    {
        private const string plugin_id = "screenshot_gallery";
        private const string filename = "osu_2026-01-01_12-00-00.png";
        private const string new_filename = "osu_2026-01-01_12-00-01.jpg";

        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        private PluginBootstrap? bootstrap;
        private Storage screenshots = null!;

        private ToolbarOverlayToggleButton galleryButton => Game.Toolbar.ChildrenOfType<ToolbarOverlayToggleButton>().Single(b => b.TooltipMain.ToString() == "Screenshots");

        private ScreenshotGalleryOverlay? overlay => Game.ChildrenOfType<ScreenshotGalleryOverlay>().SingleOrDefault();

        private OsuClickableContainer? card(string name) => overlay?.ChildrenOfType<OsuClickableContainer>().SingleOrDefault(c => c.TooltipText.ToString() == name);

        private static Sprite? screenshotImage(Drawable container) => container.ChildrenOfType<Sprite>().SingleOrDefault(sprite => sprite.Name == "Screenshot image");

        private static bool fitsBounds(Sprite sprite)
        {
            if (sprite.Parent == null)
                return false;

            const float tolerance = 0.01f;

            bool withinBounds = sprite.DrawWidth <= sprite.Parent.DrawWidth + tolerance
                                && sprite.DrawHeight <= sprite.Parent.DrawHeight + tolerance;

            bool fillsAxis = Math.Abs(sprite.DrawWidth - sprite.Parent.DrawWidth) <= tolerance
                             || Math.Abs(sprite.DrawHeight - sprite.Parent.DrawHeight) <= tolerance;

            return withinBounds && fillsAxis;
        }

        [Test]
        public void TestLocalGalleryLifecycle()
        {
            AddUntilStep("screenshot manager loaded", () => Game.Dependencies.Get<ScreenshotManager>().IsLoaded);
            AddStep("create a local screenshot", () =>
            {
                screenshots = Game.Dependencies.Get<ScreenshotManager>().ScreenshotStorage;
                using var image = new Image<Rgba32>(1024, 512);
                image.SaveAsPng(screenshots.GetFullPath(filename));
                File.WriteAllText(screenshots.GetFullPath("ignored.txt"), "not a screenshot");
                File.WriteAllText(screenshots.GetFullPath("broken.png"), "not a PNG");
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create().Where(r => r.Manifest.Id == plugin_id).ToArray());
            });
            AddUntilStep("gallery button registered", () => Game.Toolbar.WidgetLayout.Items.Any(i => i.Id == $"plugin:{plugin_id}:gallery"));
            AddStep("open gallery", () => galleryButton.Action?.Invoke());
            AddUntilStep("local screenshot listed", () => card(filename) != null);
            AddAssert("non-image not listed", () => card("ignored.txt") == null);
            AddUntilStep("thumbnail decoded", () => card(filename)!.ChildrenOfType<Sprite>().Any(sprite => sprite.Name == "Screenshot image" && sprite.Texture?.Width == 384));
            AddUntilStep("thumbnail fits its card", () => screenshotImage(card(filename)!) is { } thumbnail && fitsBounds(thumbnail));
            AddUntilStep("corrupt screenshot handled", () => card("broken.png")!.ChildrenOfType<OsuSpriteText>().Any(text => text.Text.ToString() == "Image unavailable"));
            AddStep("select screenshot", () => card(filename)!.Action?.Invoke());
            AddUntilStep("preview opens", () => overlay!.ChildrenOfType<CompositeDrawable>().Any(d => d.Name == "Screenshot preview" && d.IsPresent));
            AddUntilStep("preview image loaded", () => overlay!.ChildrenOfType<CompositeDrawable>().Single(d => d.Name == "Screenshot preview").ChildrenOfType<Sprite>().Any(sprite => sprite.Name == "Screenshot image" && sprite.Texture?.Width == 1024));
            AddUntilStep("preview image fits its area", () => overlay!.ChildrenOfType<CompositeDrawable>().Single(d => d.Name == "Screenshot preview") is { } preview && screenshotImage(preview) is { } image && fitsBounds(image));
            AddStep("save another screenshot", () =>
            {
                using var image = new Image<Rgba32>(32, 64);
                image.SaveAsJpeg(screenshots.GetFullPath(new_filename));
            });
            AddUntilStep("gallery updates while open", () => card(new_filename) != null);
            AddStep("close and reopen", () =>
            {
                galleryButton.Action?.Invoke();
                galleryButton.Action?.Invoke();
            });
            AddUntilStep("new screenshot listed", () => card(new_filename) != null);
            AddAssert("reopened gallery shows the grid", () => !overlay!.ChildrenOfType<CompositeDrawable>().Single(d => d.Name == "Screenshot preview").IsPresent);
            AddStep("disable plugin", () => bootstrap!.SetEnabled(plugin_id, false));
            AddUntilStep("overlay and button removed", () => overlay == null && !Game.Toolbar.WidgetLayout.Items.Any(i => i.Id == $"plugin:{plugin_id}:gallery"));
            AddAssert("original screenshot files retained", () => screenshots.Exists(filename) && screenshots.Exists(new_filename));
            AddStep("enable plugin", () => bootstrap!.SetEnabled(plugin_id, true));
            AddUntilStep("gallery available again", () => Game.Toolbar.WidgetLayout.Items.Any(i => i.Id == $"plugin:{plugin_id}:gallery"));
            AddStep("open gallery again", () => galleryButton.Action?.Invoke());
            AddUntilStep("existing screenshots listed", () => card(filename) != null && card(new_filename) != null);
        }

        [Test]
        public void TestGalleryPaginates()
        {
            AddUntilStep("screenshot manager loaded", () => Game.Dependencies.Get<ScreenshotManager>().IsLoaded);
            AddStep("create screenshots", () =>
            {
                screenshots = Game.Dependencies.Get<ScreenshotManager>().ScreenshotStorage;
                using var image = new Image<Rgba32>(16, 16);
                for (int i = 0; i < 15; i++)
                {
                    string path = screenshots.GetFullPath($"screenshot-{i:D2}.png");
                    image.SaveAsPng(path);
                    File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, i + 1, 0, 0, 0, DateTimeKind.Utc));
                }
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create().Where(r => r.Manifest.Id == plugin_id).ToArray());
            });
            AddUntilStep("gallery registered", () => Game.Toolbar.WidgetLayout.Items.Any(i => i.Id == $"plugin:{plugin_id}:gallery"));
            AddStep("open gallery", () => galleryButton.Action?.Invoke());
            AddUntilStep("newest screenshots on first page", () => card("screenshot-14.png") != null && card("screenshot-03.png") != null);
            AddAssert("older screenshots not loaded", () => card("screenshot-02.png") == null);
            AddStep("go to next page", () => overlay!.ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == "Next").Action?.Invoke());
            AddAssert("remaining screenshots listed", () => card("screenshot-00.png") != null && card("screenshot-02.png") != null && card("screenshot-14.png") == null);
            AddStep("go to previous page", () => overlay!.ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == "Previous").Action?.Invoke());
            AddAssert("newest screenshots visible again", () => card("screenshot-14.png") != null && card("screenshot-00.png") == null);
        }

        public override void TearDownSteps()
        {
            AddStep("dispose plugins", () =>
            {
                bootstrap?.Dispose();
                bootstrap = null;
            });
            base.TearDownSteps();
        }
    }
}
