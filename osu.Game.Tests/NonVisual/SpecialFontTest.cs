// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics.Rendering.Dummy;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Text;
using osu.Framework.Threading;
using osu.Game.Configuration;
using osu.Game.Graphics.Fonts;
using osu.Game.Tests.Resources;
using SharpFNT;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using osu.Game.Testing;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SpecialFontTest
    {
        private const string font_definition = """
                                              info face="Test Font" size=16 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=1,1 outline=0
                                              common lineHeight=16 base=12 scaleW=1 scaleH=1 pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4
                                              page id=0 file="Test Font.png"
                                              chars count=1
                                              char id=65 x=0 y=0 width=1 height=1 xoffset=0 yoffset=0 xadvance=1 page=0 chnl=15
                                              """;

        [Test]
        public void TestTextFntWithDetachedPageIsRegistered()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();

            Assert.That(manager.Fonts, Has.Count.EqualTo(1));

            SpecialFontInfo info = manager.Fonts.Single();

            Assert.That(info.DisplayName, Is.EqualTo("Test Font"));
            Assert.That(info.PageCount, Is.EqualTo(1));
            Assert.That(info.FileName, Is.EqualTo("Test Font.fnt"));
            Assert.That(manager.IsAvailable(info.Id), Is.True);
            Assert.That(manager.IsAvailable(SpecialFontConfiguration.DEFAULT_FONT), Is.True);
            Assert.That(manager.IsAvailable("missing"), Is.False);
            Assert.That(manager.GetPreviewFont(info.Id).Family, Is.EqualTo(info.RenderFamily));

            Assert.That(storage.Exists("Test Font_0.png"), Is.True, "page should be copied to the canonical name");

            // The framework parses .fnt assets as binary by default, so text-based definitions rely on the
            // manager priming its static cache. Verify the registered stores can actually load the font.
            IGlyphStore store = getRegisteredStores(fontStore).Single(s => s.FontName == info.RenderFamily);
            store.LoadFontAsync().GetAwaiter().GetResult();

            Assert.That(store.Baseline, Is.Not.Null);
            Assert.That(store.HasGlyph('A'), Is.True);
        }

        [Test]
        public void TestFontWithoutTexturePageIsSkipped()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            writeDefinition(storage, "Broken.fnt");

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();

            Assert.That(manager.Fonts, Is.Empty);
        }

        [Test]
        public void TestImporterCopiesFilesAndRefreshes()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var source = new TemporarySpecialStorage($"osu-font-source-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            writeDefinition(source, "Imported.fnt");
            writePage(source, "Imported.png");

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            var scheduler = new Scheduler();
            var importer = new SpecialFontImporter(storage, manager, scheduler);

            importer.Import(source.GetFullPath(string.Empty));
            scheduler.Update();

            Assert.That(storage.Exists("Imported.fnt"), Is.True);
            Assert.That(storage.Exists("Imported_0.png"), Is.True);
            Assert.That(manager.Fonts, Has.Count.EqualTo(1));
            Assert.That(manager.Fonts.Single().DisplayName, Is.EqualTo("Test Font"));
        }

        [Test]
        public void TestReimportUpdatesDetachedPageAndKeepsSelection()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var source = new TemporarySpecialStorage($"osu-font-source-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);
            var manager = new SpecialFontManager(storage, fontStore, renderer);
            var scheduler = new Scheduler();
            var importer = new SpecialFontImporter(storage, manager, scheduler);

            writeDefinition(source, "Detached.fnt");
            writePage(source, "Test Font.png");
            string descriptor = source.GetFullPath("Detached.fnt");
            importer.Import(descriptor);
            scheduler.Update();
            var initial = manager.Fonts.Single();

            using (var updated = new Image<Rgba32>(1, 1, new Rgba32(100, 50, 25, 255)))
            using (var stream = source.CreateFileSafely("Test Font.png"))
                updated.SaveAsPng(stream);

            importer.Import(descriptor);
            scheduler.Update();
            var refreshed = manager.Fonts.Single();
            Assert.That(refreshed.Id, Is.EqualTo(initial.Id));
            Assert.That(refreshed.RenderFamily, Is.Not.EqualTo(initial.RenderFamily));

            using (var canonicalPage = storage.GetStream("Detached_0.png")!)
            using (var atlas = Image.Load<Rgba32>(canonicalPage))
                Assert.That(atlas[0, 0], Is.EqualTo(new Rgba32(100, 50, 25, 255)));
        }

        [Test]
        public void TestRemovedFontDisappearsAfterRefresh()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();

            Assert.That(manager.Fonts, Has.Count.EqualTo(1));

            storage.Delete("Test Font.fnt");
            manager.Refresh();

            Assert.That(manager.Fonts, Is.Empty);
        }

        [Test]
        public void TestConfigurationResolvesFontRoles()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();

            var info = manager.Fonts.Single();
            string id = info.Id;

            var config = new SpecialConfigManager(storage);

            config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles).Value = true;
            config.GetBindable<string>(SpecialSetting.FontMain).Value = id;
            config.GetBindable<string>(SpecialSetting.FontAlternate).Value = id;
            config.GetBindable<string>(SpecialSetting.FontNumeric).Value = id;
            config.GetBindable<string>(SpecialSetting.FontInter).Value = id;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus-Alternate"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Venera"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo(info.RenderFamily));

            config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles).Value = false;
            config.GetBindable<string>(SpecialSetting.FontCommon).Value = id;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus-Alternate"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Venera"), Is.EqualTo(info.RenderFamily));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo(info.RenderFamily));

            // A font which is no longer available falls back to the built-in family.
            config.GetBindable<string>(SpecialSetting.FontCommon).Value = "osuoss-missing";

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo("Torus"));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo("Inter"));
            Assert.That(SpecialFontConfiguration.Resolve(config, null, "Torus"), Is.EqualTo("Torus"));

            config.GetBindable<string>(SpecialSetting.FontCommon).Value = SpecialFontConfiguration.DEFAULT_FONT;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo("Torus"));
        }

        [Test]
        public void TestAtlasLineHeightNormalisesGlyphMetrics()
        {
            using var storage = new TemporarySpecialStorage($"osu-font-scale-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);
            EnableTextureCache(fontStore, storage);

            const string atlas = """
                                 info face="Metric Test" size=72 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=1 aa=1 padding=1,1,1,1 spacing=0,0 outline=0
                                 common lineHeight=72 base=63 scaleW=64 scaleH=72 pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4
                                 page id=0 file="Metrics_0.png"
                                 chars count=2
                                 char id=65 x=0 y=0 width=32 height=65 xoffset=-1 yoffset=-1 xadvance=36 page=0 chnl=15
                                 char id=1046 x=32 y=0 width=32 height=65 xoffset=-1 yoffset=-1 xadvance=36 page=0 chnl=15
                                 """;
            File.WriteAllText(storage.GetFullPath("Metrics.fnt", true), atlas);
            writeAtlasTexture(storage, new Rgba32(255, 255, 255, 255));

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();
            var info = manager.Fonts.Single();
            var builder = new TextBuilder(fontStore, new FontUsage(info.RenderFamily, 16));
            builder.AddText("AЖ");

            Assert.That(builder.Characters.Select(character => character.Character), Is.EqualTo("AЖ".ToCharArray()));
            Assert.That(builder.LineBaseHeight, Is.EqualTo(14).Within(0.001f));
            Assert.That(builder.Characters[0].DrawRectangle.Height, Is.EqualTo(65 * 16f / 72).Within(0.001f));
            Assert.That(builder.Bounds.Y, Is.EqualTo(16).Within(0.001f));

            manager.Refresh();
            Assert.That(manager.Fonts.Single().RenderFamily, Is.EqualTo(info.RenderFamily), "unchanged assets should keep the cached glyphs");

            writeAtlasTexture(storage, new Rgba32(245, 245, 245, 245));
            manager.Refresh();
            var atlasChanged = manager.Fonts.Single();
            Assert.That(atlasChanged.Id, Is.EqualTo(info.Id));
            Assert.That(atlasChanged.RenderFamily, Is.Not.EqualTo(info.RenderFamily));

            File.WriteAllText(storage.GetFullPath("Metrics.fnt"), atlas.Replace("lineHeight=72", "lineHeight=100", StringComparison.Ordinal));
            manager.Refresh();
            var metricsChanged = manager.Fonts.Single();
            Assert.That(metricsChanged.Id, Is.EqualTo(info.Id));
            Assert.That(metricsChanged.RenderFamily, Is.Not.EqualTo(atlasChanged.RenderFamily));
            var changed = new TextBuilder(fontStore, new FontUsage(metricsChanged.RenderFamily, 16));
            changed.AddText("A");
            Assert.That(changed.LineBaseHeight, Is.EqualTo(10.08f).Within(0.001f));
        }

        [Test]
        public void TestTallCustomCapitalsFitTheInterfaceLine()
        {
            using var storage = new TemporarySpecialStorage($"osu-font-optical-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);
            EnableTextureCache(fontStore, storage);

            const string atlas = """
                                 info face="Tall Test" size=100 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=0,0 outline=0
                                 common lineHeight=100 base=100 scaleW=64 scaleH=120 pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4
                                 page id=0 file="Tall_0.png"
                                 chars count=2
                                 char id=72 x=0 y=0 width=32 height=100 xoffset=0 yoffset=0 xadvance=36 page=0 chnl=15
                                 char id=103 x=32 y=0 width=32 height=120 xoffset=0 yoffset=-10 xadvance=36 page=0 chnl=15
                                 """;
            File.WriteAllText(storage.GetFullPath("Tall.fnt", true), atlas);
            using (var image = new Image<Rgba32>(64, 120, new Rgba32(255, 255, 255, 255)))
            using (var output = storage.CreateFileSafely("Tall_0.png"))
                image.SaveAsPng(output);

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            manager.Refresh();
            var info = manager.Fonts.Single();
            var builder = new TextBuilder(fontStore, new FontUsage(info.RenderFamily, 16));
            builder.AddText("Hg");

            Assert.That(builder.Characters[0].DrawRectangle.Height, Is.EqualTo(16 * 0.56f).Within(0.01f));
            Assert.That(builder.Characters.All(g => g.DrawRectangle.Top >= 0 && g.DrawRectangle.Bottom <= 16.001f), Is.True);
            Assert.That(builder.Bounds.Y, Is.EqualTo(16).Within(0.001f));
            Assert.That(builder.LineBaseHeight, Is.EqualTo(16 * 0.84f).Within(0.01f));
        }

        [Test]
        public void TestBuiltInFontsLoadOnDemandWithStableIds()
        {
            using var storage = new TemporarySpecialStorage($"osu-font-bundled-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);
            EnableTextureCache(fontStore, storage);

            var manager = new SpecialFontManager(storage, fontStore, renderer, includeBuiltInFonts: true);
            manager.Refresh();

            Assert.That(manager.Fonts, Has.Count.EqualTo(10));
            Assert.That(getRegisteredStores(fontStore), Is.Empty, "browsing the catalog must not rasterize any fonts");

            foreach (var entry in manager.Fonts)
            {
                var info = manager.Get(entry.Id);
                Assert.That(info, Is.Not.Null, entry.DisplayName);
                Assert.That(info!.Id, Is.EqualTo(entry.Id));
                var builder = new TextBuilder(fontStore, new FontUsage(info.RenderFamily, 16, "Regular"));
                builder.AddText("HAG09");
                Assert.That(builder.Characters.Select(g => g.Character), Is.EqualTo("HAG09".ToCharArray()), entry.DisplayName);
                Assert.That(builder.Characters.All(g => g.DrawRectangle.Top >= -0.001f && g.DrawRectangle.Bottom <= 16.001f), Is.True, entry.DisplayName);
                Assert.That(builder.Characters[0].DrawRectangle.Height, Is.LessThanOrEqualTo(16 * 0.56f + 0.01f), entry.DisplayName);
                Assert.That(builder.Characters[0].DrawRectangle.Height, Is.GreaterThan(4), entry.DisplayName);
            }

            string[] ids = manager.Fonts.Select(font => font.Id).ToArray();
            manager.Refresh();
            Assert.That(manager.Fonts.Select(font => font.Id), Is.EqualTo(ids));
            Assert.That(manager.Get(ids[0])!.RenderFamily, Is.Not.Empty);

            using var config = new SpecialConfigManager(storage);
            config.SetValue(SpecialSetting.FontCommon, ids[0]);
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo(manager.Get(ids[0])!.RenderFamily));
            config.SetValue(SpecialSetting.FontCommon, SpecialFontConfiguration.DEFAULT_FONT);
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo("Torus"));
        }

        internal static void EnableTextureCache(FontStore fonts, Storage storage)
        {
            var cacheStorage = typeof(FontStore).GetField("cacheStorage", BindingFlags.NonPublic | BindingFlags.Instance)!;
            cacheStorage.SetValue(fonts, storage);
        }

        private static void writeAtlasTexture(Storage storage, Rgba32 colour)
        {
            using var image = new Image<Rgba32>(64, 72, colour);
            using var stream = storage.CreateFileSafely("Metrics_0.png");
            image.SaveAsPng(stream);
        }

        private static void writeDefinition(Storage storage, string filename)
            => File.WriteAllText(storage.GetFullPath(filename, true), font_definition);

        private static void writeBinaryDefinition(Storage storage, string filename)
        {
            using var definition = new MemoryStream(Encoding.UTF8.GetBytes(font_definition));
            BitmapFont font = BitmapFont.FromStream(definition, false);

            using var output = storage.CreateFileSafely(filename);
            using var writer = new BinaryWriter(output);

            font.WriteBinary(writer);
            writer.Flush();
        }

        [Test]
        public void TestConcurrentFontLoadIsThreadSafe()
        {
            using var storage = new TemporarySpecialStorage($"osu-fonts-{Guid.NewGuid():N}");

            writeBinaryDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font_0.png");

            var resourceStore = new ResourceStore<byte[]>(new StorageBackedResourceStore(storage));
            var store = new AliasedGlyphStore(resourceStore, "Test Font", "alias");

            // FontStore queues a background load as soon as a glyph store is added, while the font manager
            // synchronously waits for the same load. Both paths must share a single load task.
            const int thread_count = 16;

            var loads = new Task[thread_count];
            using var start = new ManualResetEventSlim();
            var threads = new Thread[thread_count];

            for (int i = 0; i < thread_count; i++)
            {
                int index = i;

                threads[i] = new Thread(() =>
                {
                    start.Wait(TimeSpan.FromSeconds(30));
                    loads[index] = index % 2 == 0 ? store.LoadFontAsync() : ((IGlyphStore)store).LoadFontAsync();
                });
            }

            foreach (Thread thread in threads)
                thread.Start();

            start.Set();

            foreach (Thread thread in threads)
                thread.Join();

            Assert.That(loads.All(load => ReferenceEquals(load, loads[0])), Is.True);
            Assert.DoesNotThrow(() => Task.WaitAll(loads));
            Assert.That(store.Baseline, Is.Not.Null);
        }

        private static IGlyphStore[] getRegisteredStores(FontStore store)
        {
            var nested = typeof(FontStore).GetField("nestedFontStores", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var glyphs = typeof(FontStore).GetField("glyphStores", BindingFlags.NonPublic | BindingFlags.Instance)!;
            return ((IEnumerable)nested.GetValue(store)!).OfType<FontStore>()
                                                        .SelectMany(child => ((IEnumerable)glyphs.GetValue(child)!).Cast<IGlyphStore>()).ToArray();
        }

        private static void writePage(Storage storage, string filename)
        {
            using var source = TestResources.OpenResource("Textures/test-image.png");
            using var destination = storage.CreateFileSafely(filename);
            source.CopyTo(destination);
        }
    }
}
