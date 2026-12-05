// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class BlenderConfigurationTest
    {
        [Test]
        public void TestEnabledByDefaultAndCanBeDisabled()
        {
            using var storage = new TemporaryNativeStorage(nameof(BlenderConfigurationTest));
            using (var config = new SpecialConfigManager(storage))
            {
                Assert.That(config.Get<bool>(SpecialSetting.EnableBlender), Is.True);
                config.SetValue(SpecialSetting.EnableBlender, false);
            }

            using var reloaded = new SpecialConfigManager(storage);
            Assert.That(reloaded.Get<bool>(SpecialSetting.EnableBlender), Is.False);
        }
    }
}
