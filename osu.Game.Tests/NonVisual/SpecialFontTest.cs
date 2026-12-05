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
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Framework.Threading;
using osu.Game.Configuration;
using osu.Game.Graphics.Fonts;
using osu.Game.Tests.Resources;
using SharpFNT;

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
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var fontStore = new FontStore(null!, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore);
            manager.Refresh();

            Assert.That(manager.Fonts, Has.Count.EqualTo(1));

            SpecialFontInfo info = manager.Fonts.Single();

            Assert.That(info.DisplayName, Is.EqualTo("Test Font"));
            Assert.That(info.PageCount, Is.EqualTo(1));
            Assert.That(info.FileName, Is.EqualTo("Test Font.fnt"));
            Assert.That(manager.IsAvailable(info.Id), Is.True);
            Assert.That(manager.IsAvailable(SpecialFontConfiguration.DEFAULT_FONT), Is.True);
            Assert.That(manager.IsAvailable("missing"), Is.False);
            Assert.That(manager.GetPreviewFont(info.Id).Family, Is.EqualTo(info.Id));

            Assert.That(storage.Exists("Test Font_0.png"), Is.True, "page should be copied to the canonical name");

            // The framework parses .fnt assets as binary by default, so text-based definitions rely on the
            // manager priming its static cache. Verify the registered stores can actually load the font.
            IGlyphStore store = getRegisteredStores(fontStore).Single(s => s.FontName == info.Id);
            store.LoadFontAsync().GetAwaiter().GetResult();

            Assert.That(store.Baseline, Is.Not.Null);
            Assert.That(store.HasGlyph('A'), Is.True);
        }

        [Test]
        public void TestFontWithoutTexturePageIsSkipped()
        {
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var fontStore = new FontStore(null!, null, 100);

            writeDefinition(storage, "Broken.fnt");

            var manager = new SpecialFontManager(storage, fontStore);
            manager.Refresh();

            Assert.That(manager.Fonts, Is.Empty);
        }

        [Test]
        public void TestImporterCopiesFilesAndRefreshes()
        {
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var source = new TemporaryNativeStorage($"osu-font-source-{Guid.NewGuid():N}");
            using var fontStore = new FontStore(null!, null, 100);

            writeDefinition(source, "Imported.fnt");
            writePage(source, "Imported.png");

            var manager = new SpecialFontManager(storage, fontStore);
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
        public void TestRemovedFontDisappearsAfterRefresh()
        {
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var fontStore = new FontStore(null!, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore);
            manager.Refresh();

            Assert.That(manager.Fonts, Has.Count.EqualTo(1));

            storage.Delete("Test Font.fnt");
            manager.Refresh();

            Assert.That(manager.Fonts, Is.Empty);
        }

        [Test]
        public void TestConfigurationResolvesFontRoles()
        {
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");
            using var fontStore = new FontStore(null!, null, 100);

            writeDefinition(storage, "Test Font.fnt");
            writePage(storage, "Test Font.png");

            var manager = new SpecialFontManager(storage, fontStore);
            manager.Refresh();

            string id = manager.Fonts.Single().Id;

            var config = new SpecialConfigManager(storage);

            config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles).Value = true;
            config.GetBindable<string>(SpecialSetting.FontMain).Value = id;
            config.GetBindable<string>(SpecialSetting.FontAlternate).Value = id;
            config.GetBindable<string>(SpecialSetting.FontNumeric).Value = id;
            config.GetBindable<string>(SpecialSetting.FontInter).Value = id;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus-Alternate"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Venera"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo(id));

            config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles).Value = false;
            config.GetBindable<string>(SpecialSetting.FontCommon).Value = id;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus-Alternate"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Venera"), Is.EqualTo(id));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo(id));

            // A font which is no longer available falls back to the built-in family.
            config.GetBindable<string>(SpecialSetting.FontCommon).Value = "osuoss-missing";

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo("Torus"));
            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Inter"), Is.EqualTo("Inter"));
            Assert.That(SpecialFontConfiguration.Resolve(config, null, "Torus"), Is.EqualTo("Torus"));

            config.GetBindable<string>(SpecialSetting.FontCommon).Value = SpecialFontConfiguration.DEFAULT_FONT;

            Assert.That(SpecialFontConfiguration.Resolve(config, manager, "Torus"), Is.EqualTo("Torus"));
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
            using var storage = new TemporaryNativeStorage($"osu-fonts-{Guid.NewGuid():N}");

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
            var field = typeof(FontStore).GetField("glyphStores", BindingFlags.NonPublic | BindingFlags.Instance)!;
            return ((IEnumerable)field.GetValue(store)!).Cast<IGlyphStore>().ToArray();
        }

        private static void writePage(Storage storage, string filename)
        {
            using var source = TestResources.OpenResource("Textures/test-image.png");
            using var destination = storage.CreateFileSafely(filename);
            source.CopyTo(destination);
        }
    }
}
