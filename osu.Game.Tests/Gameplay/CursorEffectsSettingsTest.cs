// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Testing;

namespace osu.Game.Tests.Gameplay
{
    [TestFixture]
    public class CursorEffectsSettingsTest
    {
        [Test]
        public void TestForkDefaultsAndBounds()
        {
            using var storage = new TemporarySpecialStorage("cursor-effects");
            using var config = storage.CreateConfigManager();

            Assert.That(config.Get<bool>(SpecialSetting.CursorDeformationEnabled), Is.True);
            Assert.That(config.Get<bool>(SpecialSetting.CameraSpringEnabled), Is.True);
            Assert.That(config.Get<bool>(SpecialSetting.CameraFollowEnabled), Is.False);
            Assert.That(config.Get<CursorScalingMode>(SpecialSetting.CursorScalingMode),
                Is.EqualTo(CursorScalingMode.Elastic));
            Assert.That(config.Get<CursorRotationMode>(SpecialSetting.CursorRotationMode),
                Is.EqualTo(CursorRotationMode.Movement));
            Assert.That(config.Get<double>(SpecialSetting.CursorRippleDuration), Is.EqualTo(700));
            Assert.That(config.Get<float>(SpecialSetting.CursorRippleOpacity), Is.EqualTo(0.3f));
            config.SetValue(SpecialSetting.CameraTiltLimit, 100f);
            config.SetValue(SpecialSetting.CameraFisheyeStrength, -10f);
            config.SetValue(SpecialSetting.CursorPressedScale, -1f);
            Assert.That(config.Get<float>(SpecialSetting.CameraTiltLimit), Is.EqualTo(15));
            Assert.That(config.Get<float>(SpecialSetting.CameraFisheyeStrength), Is.Zero);
            Assert.That(config.Get<float>(SpecialSetting.CursorPressedScale), Is.EqualTo(1));
        }

        [Test]
        public void TestUpstreamCompatibleDefaults()
        {
            using var storage = new TemporarySpecialStorage("cursor-effects");
            using var config = storage.CreateConfigManager(false);

            Assert.That(config.Get<bool>(SpecialSetting.CursorDeformationEnabled), Is.False);
            Assert.That(config.Get<bool>(SpecialSetting.CameraSpringEnabled), Is.False);
            Assert.That(config.Get<bool>(SpecialSetting.CameraFisheyeEnabled), Is.False);
            Assert.That(config.Get<bool>(SpecialSetting.CameraTiltEnabled), Is.False);
            Assert.That(config.Get<bool>(SpecialSetting.CameraFollowEnabled), Is.False);
            Assert.That(config.Get<CursorScalingMode>(SpecialSetting.CursorScalingMode),
                Is.EqualTo(CursorScalingMode.Skin));
            Assert.That(config.Get<CursorRotationMode>(SpecialSetting.CursorRotationMode),
                Is.EqualTo(CursorRotationMode.Skin));
        }
        [Test]
        public void TestDifferentDefaultModesAreIndependent()
        {
            using var storage = new TemporarySpecialStorage("cursor-effects-modes");
            using var fork = new SpecialConfigManager(storage, forkDefaultsEnabled: true);
            using var upstream = new SpecialConfigManager(storage, forkDefaultsEnabled: false);

            Assert.That(fork.Get<bool>(SpecialSetting.CursorDeformationEnabled), Is.True);
            Assert.That(upstream.Get<bool>(SpecialSetting.CursorDeformationEnabled), Is.False);
        }

        [Test]
        public void TestDefaultModesAreSafeWhenCreatedConcurrently()
        {
            Parallel.For(0, 16, index =>
            {
                using var storage = new TemporarySpecialStorage($"cursor-effects-concurrent-{index}");
                bool fork = index % 2 == 0;
                using var config = storage.CreateConfigManager(fork);
                Assert.That(config.Get<bool>(SpecialSetting.CursorDeformationEnabled), Is.EqualTo(fork));
            });
        }

    }
}
