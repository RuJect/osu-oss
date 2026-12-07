// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Overlays.OsuOssFirstSetup;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class OsuOssFirstSetupTest
    {
        [Test]
        public void TestAuthenticationIsDisabledByDefault()
        {
            using var storage = new TemporaryNativeStorage("osu-oss-first-setup-defaults");
            using var config = new SpecialConfigManager(storage);

            Assert.That(config.Get<AuthMode>(SpecialSetting.AuthMode), Is.EqualTo(AuthMode.Off));
            Assert.That(config.Get<bool>(SpecialSetting.OsuOssFirstSetupCompleted), Is.False);
        }

        [Test]
        public void TestCompletionIsPersisted()
        {
            using var storage = new TemporaryNativeStorage("osu-oss-first-setup-persist");

            using (var config = new SpecialConfigManager(storage))
            {
                config.SetValue(SpecialSetting.AuthMode, AuthMode.Android);
                config.SetValue(SpecialSetting.OsuOssFirstSetupCompleted, true);
            }

            using var reloaded = new SpecialConfigManager(storage);

            Assert.That(reloaded.Get<AuthMode>(SpecialSetting.AuthMode), Is.EqualTo(AuthMode.Android));
            Assert.That(reloaded.Get<bool>(SpecialSetting.OsuOssFirstSetupCompleted), Is.True);
        }

        [TestCase(true, false, false)]
        [TestCase(false, false, true)]
        [TestCase(false, true, false)]
        public void TestShowPolicy(bool lazerFirstRunPending, bool completed, bool expected)
        {
            Assert.That(OsuOssFirstSetupPolicy.ShouldShow(lazerFirstRunPending, completed), Is.EqualTo(expected));
        }
    }
}
