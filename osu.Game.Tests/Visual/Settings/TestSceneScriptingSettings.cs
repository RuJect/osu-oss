// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Special;

namespace osu.Game.Tests.Visual.Settings
{
    [TestFixture]
    public partial class TestSceneScriptingSettings : OsuTestScene
    {
        [Cached]
        private readonly SpecialConfigManager specialConfig = new SpecialConfigManager(new TemporaryNativeStorage("osu-oss-scripting-settings-test"));

        [Test]
        public void TestDisabledScriptingShowsOnlyEnableToggle()
        {
            ScriptingSettings settings = null!;

            AddStep("disable scripting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddStep("load scripting settings", () => AddSection(settings = new ScriptingSettings(), integrityMode: false));

            AddUntilStep("settings loaded", () => settings.IsLoaded);
            AddAssert("only enable toggle can be shown", () => settings.ChildrenOfType<SettingsItemV2>().Count(item => item.CanBeShown.Value) == 1);
            AddAssert("secondary buttons hidden", () => settings.ChildrenOfType<SettingsButtonV2>().All(button => !button.CanBeShown.Value));
            AddAssert("clr preference disabled", () => specialConfig.GetBindable<bool>(SpecialConfigManager.AllowClrAccessSetting).Disabled);

            AddStep("enable scripting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddUntilStep("all controls shown", () => settings.ChildrenOfType<SettingsItemV2>().Count(item => item.CanBeShown.Value) == 2
                                                   && settings.ChildrenOfType<SettingsButtonV2>().All(button => button.CanBeShown.Value));
            AddAssert("clr preference enabled", () => !specialConfig.GetBindable<bool>(SpecialConfigManager.AllowClrAccessSetting).Disabled);
        }

        [Test]
        public void TestIntegrityModeOmitsAllScriptingControls()
        {
            ScriptingSettings settings = null!;

            AddStep("enable scripting setting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddStep("load scripting settings", () => AddSection(settings = new ScriptingSettings(), integrityMode: true));

            AddUntilStep("settings loaded", () => settings.IsLoaded);
            AddAssert("no scripting controls", () => !settings.ChildrenOfType<SettingsItemV2>().Any()
                                                     && !settings.ChildrenOfType<SettingsButtonV2>().Any());
        }

        [Test]
        public void TestIntegrityModePluginSettingsShowsOnlyNote()
        {
            PluginSettings settings = null!;

            AddStep("load plugin settings", () => AddSection(settings = new PluginSettings(), integrityMode: true));

            AddUntilStep("settings loaded", () => settings.IsLoaded);
            AddAssert("no buttons", () => !settings.ChildrenOfType<SettingsButtonV2>().Any());
            AddAssert("shows unavailable note", () => settings.ChildrenOfType<SettingsNote>().Single().Current.Value?.Text.ToString() == "Plugins are unavailable in Integrity Mode.");
        }

        [Test]
        public void TestPluginSettingsShowsManagerButtonOutsideIntegrityMode()
        {
            PluginSettings settings = null!;

            AddStep("load plugin settings", () => AddSection(settings = new PluginSettings(), integrityMode: false));

            AddUntilStep("settings loaded", () => settings.IsLoaded);
            AddAssert("manager button shown", () => settings.ChildrenOfType<SettingsButtonV2>().Any(button => button.Text == "Open plugin manager"));
        }

        private void AddSection(Drawable section, bool integrityMode)
        {
            var game = new OsuGame { IntegrityModeActive = integrityMode };
            var dependencies = new List<(Type, object)>
            {
                (typeof(OsuGame), game),
                (typeof(SpecialConfigManager), specialConfig),
                (typeof(Storage), LocalStorage),
                (typeof(OverlayColourProvider), new OverlayColourProvider(OverlayColourScheme.Plum)),
            };

            Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = dependencies.ToArray(),
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Child = section,
                },
            };
        }
    }
}
