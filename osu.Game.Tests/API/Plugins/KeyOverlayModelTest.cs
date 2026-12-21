// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Framework.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.API.Plugins;
using osu.Game.API.BuiltInPlugins.KeyOverlay;
using osu.Game.API.Services;
using osuTK.Input;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    public class KeyOverlayModelTest
    {
        private KeyOverlayModel model = null!;

        [SetUp]
        public void SetUp() => model = new KeyOverlayModel();

        [Test]
        public void TestRapidPressReleaseAndRepeat()
        {
            observe(new RootKeyChanged(Key.Z, true));
            observe(new RootKeyChanged(Key.Z, true));
            observe(new RootKeyChanged(Key.Z, false));
            observe(new RootKeyChanged(Key.Z, false));

            Assert.That(model.Entries.Select(e => e.Pressed), Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public void TestSimultaneousKeysAndMouse()
        {
            observe(new RootKeyChanged(Key.Z, true));
            observe(new RootKeyChanged(Key.X, true));
            observe(new RootMouseButtonChanged(MouseButton.Left, true));
            observe(new RootKeyChanged(Key.Z, false));

            Assert.That(model.Entries.Select(e => e.Label), Is.EqualTo(new[] { "Z", "M1", "X", "Z" }));
        }

        [Test]
        public void TestReleaseOnlyAndFilters()
        {
            model.Observe(new RootKeyChanged(Key.Z, true), 0, false, true, false, false);
            model.Observe(new RootKeyChanged(Key.Z, false), 0, false, true, false, false);
            model.Observe(new RootKeyChanged(Key.LShift, true), 0, true, true, false, false);
            model.Observe(new RootMouseButtonChanged(MouseButton.Left, true), 0, true, true, false, false);

            Assert.That(model.Entries.Count, Is.EqualTo(1));
            Assert.That(model.Entries[0].Pressed, Is.False);
        }

        [Test]
        public void TestResetIgnoresUnmatchedRelease()
        {
            observe(new RootKeyChanged(Key.Z, true));
            observe(new RootInputReset());
            observe(new RootKeyChanged(Key.Z, false));

            Assert.That(model.Entries, Is.Empty);
        }

        [Test]
        public void TestFadeAndBound()
        {
            observe(new RootKeyChanged(Key.Z, true));
            observe(new RootKeyChanged(Key.Z, false));
            model.Prune(0, 1000, 400, 1);

            Assert.That(model.Entries.Count, Is.EqualTo(1));
            Assert.That(KeyOverlayModel.Alpha(model.Entries[0], 1200, 1000, 400), Is.EqualTo(0.5f));
            model.Prune(1400, 1000, 400, 1);
            Assert.That(model.Entries, Is.Empty);
        }

        [Test]
        public void TestSettingsPersist()
        {
            using var storage = new TemporaryNativeStorage("key-overlay-settings");
            var logger = new PluginLogger("key_overlay");

            using (var config = new PluginConfigManager<KeyOverlaySetting>(storage, logger, KeyOverlaySettings.SetDefaults))
            {
                Assert.That(config.Get<KeyOverlayPosition>(KeyOverlaySetting.Position), Is.EqualTo(KeyOverlayPosition.RightTop));
                Assert.That(config.Get<float>(KeyOverlaySetting.Scale), Is.EqualTo(0.6f));
                Assert.That(config.Get<bool>(KeyOverlaySetting.UseCustomColours), Is.False);
                Assert.That(config.Get<bool>(KeyOverlaySetting.DeduplicateFastPairs), Is.True);
                Assert.That(config.Get<int>(KeyOverlaySetting.DeduplicationWindow), Is.EqualTo(80));
                config.SetValue("Position", "LeftBottom");
                config.SetValue("Scale", 0.8f);
                config.SetValue("VisibleDuration", 2400);
                config.SetValue("LogRelease", false);
                config.SetValue("KeyColour", "112233");
                config.SetValue("UseCustomColours", true);
                config.SetValue("DeduplicationWindow", 125);
                config.Save();
            }

            using var reloaded = new PluginConfigManager<KeyOverlaySetting>(storage, logger, KeyOverlaySettings.SetDefaults);
            Assert.That(reloaded.Get<KeyOverlayPosition>(KeyOverlaySetting.Position), Is.EqualTo(KeyOverlayPosition.LeftBottom));
            Assert.That(reloaded.Get<float>(KeyOverlaySetting.Scale), Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(reloaded.Get<int>(KeyOverlaySetting.VisibleDuration), Is.EqualTo(2400));
            Assert.That(reloaded.Get<bool>(KeyOverlaySetting.LogRelease), Is.False);
            Assert.That(reloaded.Get<string>(KeyOverlaySetting.KeyColour), Is.EqualTo("112233"));
            Assert.That(reloaded.Get<bool>(KeyOverlaySetting.UseCustomColours), Is.True);
            Assert.That(reloaded.Get<int>(KeyOverlaySetting.DeduplicationWindow), Is.EqualTo(125));
        }

        [TestCase((int)KeyOverlayPosition.LeftTop, Anchor.TopLeft)]
        [TestCase((int)KeyOverlayPosition.RightTop, Anchor.TopRight)]
        [TestCase((int)KeyOverlayPosition.LeftBottom, Anchor.BottomLeft)]
        [TestCase((int)KeyOverlayPosition.RightBottom, Anchor.BottomRight)]
        public void TestPosition(int position, Anchor expected)
            => Assert.That(KeyOverlayDrawable.GetAnchor((KeyOverlayPosition)position), Is.EqualTo(expected));

        [Test]
        public void TestPasswordFieldsAreRecognised()
        {
            using var password = new OsuPasswordTextBox();
            using var formPassword = new FormPasswordTextBox();
            using var ordinary = new OsuTextBox();

            Assert.That(KeyOverlayPlugin.IsPasswordField(password), Is.True);
            Assert.That(KeyOverlayPlugin.IsPasswordField(formPassword), Is.True);
            Assert.That(KeyOverlayPlugin.IsPasswordField(ordinary), Is.False);
        }

        [Test]
        public void TestRapidPairsMergeOnlyTheirOwnPress()
        {
            model.Observe(new RootKeyChanged(Key.Z, true), 0, true, true, true, true, 80);
            long sequence = model.Entries[0].Sequence;
            model.Observe(new RootKeyChanged(Key.X, true), 20, true, true, true, true, 80);
            model.Observe(new RootKeyChanged(Key.Z, false), 40, true, true, true, true, 80);
            model.Observe(new RootKeyChanged(Key.X, false), 120, true, true, true, true, 80);

            Assert.That(model.Entries.Count, Is.EqualTo(3));
            Assert.That(model.Entries.Single(entry => entry.Label == "Z").IsTap, Is.True);
            Assert.That(model.Entries.Single(entry => entry.Label == "Z").Sequence, Is.EqualTo(sequence));
            Assert.That(model.Entries.Where(entry => entry.Label == "X").All(entry => !entry.IsTap), Is.True);
        }

        [Test]
        public void TestDeduplicationRespectsDisabledPressLogging()
        {
            model.Observe(new RootKeyChanged(Key.Z, true), 0, true, false, true, true, 80);
            model.Observe(new RootKeyChanged(Key.Z, false), 10, true, false, true, true, 80);
            model.Observe(new RootKeyChanged(Key.Z, true), 20, false, true, true, true, 80);
            model.Observe(new RootKeyChanged(Key.Z, false), 30, true, true, true, true, 80);

            Assert.That(model.Entries.Count, Is.EqualTo(2));
            Assert.That(model.Entries.All(entry => !entry.IsTap), Is.True);
        }

        private void observe(RootInputEvent change) => model.Observe(change, 0, true, true, true, true);
    }
}
