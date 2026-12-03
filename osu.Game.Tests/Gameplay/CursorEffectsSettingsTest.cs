// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Tests.Gameplay
{
    [TestFixture]
    public class CursorEffectsSettingsTest
    {
        [Test]
        public void TestForkDefaultsAndBounds()
        {
            using var storage = new TemporaryNativeStorage($"cursor-effects-{Guid.NewGuid():N}");
            using var config = new SpecialConfigManager(storage);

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
            string? original = Environment.GetEnvironmentVariable(SpecialConfigManager.DISABLE_FORK_DEFAULTS_ENV);

            try
            {
                Environment.SetEnvironmentVariable(SpecialConfigManager.DISABLE_FORK_DEFAULTS_ENV, "1");
                using var storage = new TemporaryNativeStorage($"cursor-effects-{Guid.NewGuid():N}");
                using var config = new SpecialConfigManager(storage);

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
            finally
            {
                Environment.SetEnvironmentVariable(SpecialConfigManager.DISABLE_FORK_DEFAULTS_ENV, original);
            }
        }
    }
}
