// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics.Rendering.Dummy;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Testing;
using osu.Framework.Text;
using osu.Framework.Threading;
using osu.Game.Graphics.Fonts;
using osu.Game.Tests.Resources;
using SharpFNT;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class VectorFontImporterTest
    {
        [TestCase("ttf", false)]
        [TestCase("ttf", true)]
        [TestCase("otf", false)]
        [TestCase("otf", true)]
        public async Task TestImportBmpGlyphsFromVectorFace(string extension, bool copyToFontFolder)
        {
            using var storage = new TemporaryNativeStorage($"osu-vector-fonts-{Guid.NewGuid():N}");
            using var source = new TemporaryNativeStorage($"osu-vector-source-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);
            SpecialFontTest.EnableTextureCache(fontStore, storage);

            // The fixtures are original synthetic fonts with a space, a Latin triangle and a
            // Cyrillic rectangle extending beneath the baseline; the OTF uses CFF outlines.
            string inputDirectory = (copyToFontFolder ? storage : source).GetFullPath(string.Empty);
            string inputPath = Path.Combine(inputDirectory, $"fixture.{extension.ToUpperInvariant()}");
            using (var fixture = TestResources.OpenResource($"Fonts/vector-fixture.{extension}"))
            using (var output = File.Create(inputPath))
                fixture.CopyTo(output);

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            var scheduler = new Scheduler();
            var importer = new SpecialFontImporter(storage, manager, scheduler);

            if (copyToFontFolder)
            {
                importer.ImportInstalledVectorFonts();
                manager.Refresh();
            }
            else
            {
                await importer.Import(inputPath);
                scheduler.Update();
            }

            var info = manager.Fonts.Single();
            BitmapFont bitmap;
            using (Stream descriptor = storage.GetStream(info.FileName)!)
                bitmap = BitmapFont.FromStream(descriptor, true);
            Assert.That(info.DisplayName, Is.EqualTo("Vector Fixture"));
            Assert.That(bitmap.Common.LineHeight, Is.EqualTo(100));
            Assert.That(bitmap.Common.Base, Is.EqualTo(80).Within(1));
            Assert.That(bitmap.Characters.Keys, Is.EquivalentTo(new int[] { ' ', 'A', 'Я' }));
            Assert.That(bitmap.Characters[' '].Width, Is.Zero);
            Assert.That(bitmap.Characters[' '].Height, Is.Zero);
            Assert.That(bitmap.Characters[' '].XAdvance, Is.EqualTo(25).Within(1));
            Assert.That(bitmap.Characters['Я'].XOffset, Is.LessThan(0));
            Assert.That(bitmap.Characters['Я'].YOffset + bitmap.Characters['Я'].Height, Is.GreaterThan(bitmap.Common.Base));

            string page = bitmap.Pages.Single().Value;
            using (Stream texture = storage.GetStream(page)!)
            using (var atlas = Image.Load<Rgba32>(texture))
            {
                var latin = bitmap.Characters['A'];
                Assert.That(atlas[latin.X + latin.Width / 2, latin.Y + latin.Height / 2].A, Is.GreaterThan(0));
            }

            // Look up textured glyphs through the same aliases and layout path used by UI text.
            var builder = new TextBuilder(fontStore, new FontUsage(info.RenderFamily, 20, "Bold"));
            builder.AddText("A Я");
            Assert.That(builder.Characters.Select(glyph => glyph.Character), Is.EqualTo("A Я".ToCharArray()));
            Assert.That(builder.Characters.All(glyph => glyph.Texture != null), Is.True);
            Assert.That(builder.LineBaseHeight, Is.EqualTo(16).Within(0.2f));
            Assert.That(builder.Bounds.Y, Is.GreaterThanOrEqualTo(20));

            // Re-importing identical source bytes must not publish a second font.
            await importer.Import(inputPath);
            scheduler.Update();
            Assert.That(manager.Fonts.Select(font => font.Id), Is.EqualTo(new[] { info.Id }));

            // Missing PNGs should be rebuilt from the same source, not treated as a finished import.
            storage.Delete(page);
            await importer.Import(inputPath);
            scheduler.Update();
            Assert.That(storage.Exists(page), Is.True);
            Assert.That(manager.Fonts.Select(font => font.Id), Is.EqualTo(new[] { info.Id }));
        }

        [Test]
        public async Task TestCorruptVectorFileDoesNotPublishAnAtlas()
        {
            using var storage = new TemporaryNativeStorage($"osu-invalid-vector-{Guid.NewGuid():N}");
            using var source = new TemporaryNativeStorage($"osu-invalid-source-{Guid.NewGuid():N}");
            var renderer = new DummyRenderer();
            using var fontStore = new FontStore(renderer, null, 100);

            string inputPath = source.GetFullPath("broken.otf");
            File.WriteAllBytes(inputPath, "OTTO\0\0\0\0\0\0\0\0"u8.ToArray());

            var manager = new SpecialFontManager(storage, fontStore, renderer);
            var scheduler = new Scheduler();
            await new SpecialFontImporter(storage, manager, scheduler).Import(inputPath);
            scheduler.Update();

            Assert.That(manager.Fonts, Is.Empty);
            Assert.That(storage.GetFiles(string.Empty, "*"), Is.Empty);
            Assert.That(storage.GetDirectories(string.Empty), Is.Empty);
        }
    }
}
