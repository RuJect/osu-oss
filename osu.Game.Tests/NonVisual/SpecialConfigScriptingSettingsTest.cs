// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Testing;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SpecialConfigScriptingSettingsTest
    {
        [Test]
        public void TestDesktopDefaultsEnableScriptingAndClr()
        {
            using var storage = new TemporarySpecialStorage("scripting-settings-desktop-defaults");
            using var config = storage.CreateConfigManager();

            Assert.That(config.Get<bool>(SpecialConfigManager.ScriptingEnabledSettingFor(false)), Is.True);
            Assert.That(config.Get<bool>(SpecialConfigManager.AllowClrAccessSettingFor(false)), Is.True);
        }

        [Test]
        public void TestAndroidDefaultsDisableScriptingAndClr()
        {
            using var storage = new TemporarySpecialStorage("scripting-settings-android-defaults");
            using var config = storage.CreateConfigManager();

            Assert.That(config.Get<bool>(SpecialConfigManager.ScriptingEnabledSettingFor(true)), Is.False);
            Assert.That(config.Get<bool>(SpecialConfigManager.AllowClrAccessSettingFor(true)), Is.False);
        }

        [Test]
        public void TestPlatformSettingKeysAreDistinct()
        {
            Assert.Multiple(() =>
            {
                Assert.That(SpecialConfigManager.ScriptingEnabledSettingFor(true), Is.EqualTo(SpecialSetting.AndroidScriptingEnabled));
                Assert.That(SpecialConfigManager.AllowClrAccessSettingFor(true), Is.EqualTo(SpecialSetting.AndroidAllowClrAccess));
                Assert.That(SpecialConfigManager.ScriptingEnabledSettingFor(false), Is.EqualTo(SpecialSetting.ScriptingEnabled));
                Assert.That(SpecialConfigManager.AllowClrAccessSettingFor(false), Is.EqualTo(SpecialSetting.AllowClrAccess));
                Assert.That(SpecialConfigManager.ScriptingEnabledSettingFor(true), Is.Not.EqualTo(SpecialConfigManager.ScriptingEnabledSettingFor(false)));
                Assert.That(SpecialConfigManager.AllowClrAccessSettingFor(true), Is.Not.EqualTo(SpecialConfigManager.AllowClrAccessSettingFor(false)));
            });
        }

        [Test]
        public void TestPlatformConsentIsNeverShared()
        {
            using var storage = new TemporarySpecialStorage("scripting-settings-platform-consent");

            using (var config = storage.CreateConfigManager())
            {
                config.SetValue(SpecialConfigManager.ScriptingEnabledSettingFor(false), true);
                config.SetValue(SpecialConfigManager.AllowClrAccessSettingFor(false), true);
                config.Save();
            }

            using (var reloaded = storage.CreateConfigManager())
            {
                Assert.That(reloaded.Get<bool>(SpecialConfigManager.ScriptingEnabledSettingFor(true)), Is.False);
                Assert.That(reloaded.Get<bool>(SpecialConfigManager.AllowClrAccessSettingFor(true)), Is.False);

                reloaded.SetValue(SpecialConfigManager.ScriptingEnabledSettingFor(true), true);
                reloaded.SetValue(SpecialConfigManager.AllowClrAccessSettingFor(true), true);
                reloaded.SetValue(SpecialConfigManager.ScriptingEnabledSettingFor(false), false);
                reloaded.SetValue(SpecialConfigManager.AllowClrAccessSettingFor(false), false);
                reloaded.Save();
            }

            using var final = storage.CreateConfigManager();
            Assert.That(final.Get<bool>(SpecialConfigManager.ScriptingEnabledSettingFor(true)), Is.True);
            Assert.That(final.Get<bool>(SpecialConfigManager.AllowClrAccessSettingFor(true)), Is.True);
            Assert.That(final.Get<bool>(SpecialConfigManager.ScriptingEnabledSettingFor(false)), Is.False);
            Assert.That(final.Get<bool>(SpecialConfigManager.AllowClrAccessSettingFor(false)), Is.False);
        }

        [Test]
        public void TestUpstreamCompatibleDefaultsDisableCurrentPlatformScripting()
        {
            using var storage = new TemporarySpecialStorage("scripting-settings-upstream-defaults");
            using var config = storage.CreateConfigManager(forkDefaultsEnabled: false);

            Assert.That(config.Get<bool>(SpecialConfigManager.ScriptingEnabledSetting), Is.False);
            Assert.That(config.Get<bool>(SpecialConfigManager.AllowClrAccessSetting), Is.False);
        }
    }
}
