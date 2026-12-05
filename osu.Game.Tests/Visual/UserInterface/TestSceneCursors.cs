// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions.IEnumerableExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Testing;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Special;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Configuration;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneCursors : OsuManualInputManagerTestScene
    {
        private readonly GlobalCursorDisplay globalCursorDisplay;
        private readonly CustomCursorBox[] cursorBoxes = new CustomCursorBox[6];

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        [Resolved]
        private SpecialConfigManager specialConfig { get; set; } = null!;

        public TestSceneCursors()
        {
            Child = globalCursorDisplay = new GlobalCursorDisplay
            {
                RelativeSizeAxes = Axes.Both,
                Children = new[]
                {
                    // Middle user
                    cursorBoxes[0] = new CustomCursorBox(Color4.Green)
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.5f),
                    },
                    // Top-left user
                    cursorBoxes[1] = new CustomCursorBox(Color4.Blue)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.4f)
                    },
                    // Bottom-right user
                    cursorBoxes[2] = new CustomCursorBox(Color4.Red)
                    {
                        Anchor = Anchor.BottomRight,
                        Origin = Anchor.BottomRight,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.4f)
                    },
                    // Bottom-left local
                    cursorBoxes[3] = new CustomCursorBox(Color4.Magenta, false)
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.4f)
                    },
                    // Top-right local
                    cursorBoxes[4] = new CustomCursorBox(Color4.Cyan, false)
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.4f)
                    },
                    // Left-local
                    cursorBoxes[5] = new CustomCursorBox(Color4.Yellow, false)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.2f, 1),
                    },
                }
            };

            AddToggleStep("Smooth transitions", b => cursorBoxes.ForEach(box => box.SmoothTransition = b));
        }

        [SetUp]
        public void SetUp()
        {
            Schedule(() =>
            {
                specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = false;

                osuConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, true);
                specialConfig.SetValue(SpecialSetting.CursorTrailEnabled, true);
                specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.SKIN);
                specialConfig.SetValue(SpecialSetting.CursorTrailColourMode, CursorTrailColourMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailGradientMode, CursorTrailGradientMode.PerPart);
                specialConfig.SetValue(SpecialSetting.CursorTrailOpacity, 1f);
                specialConfig.SetValue(SpecialSetting.CursorTrailLength, 1f);
                specialConfig.SetValue(SpecialSetting.CursorTrailDensity, 1f);
                specialConfig.SetValue(SpecialSetting.CursorTrailPartScale, 1f);
                specialConfig.SetValue(SpecialSetting.CursorTrailFadeExponent, 1f);
                specialConfig.SetValue(SpecialSetting.CursorTrailBlendMode, CursorTrailBlendMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailRotationMode, CursorTrailOverrideMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailOrigin, CursorTrailOriginMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailInterpolateMovements, CursorTrailOverrideMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailAvoidNearCursor, CursorTrailOverrideMode.Skin);

                specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, false);
                specialConfig.SetValue(SpecialSetting.CursorTrailMotionBlurEnabled, false);

                moveOut();
            });
        }

        /// <summary>
        /// -- Green Box --
        /// Tests whether hovering in and out of a drawable that provides the user cursor (green)
        /// results in the correct visibility state for that cursor.
        /// </summary>
        [Test]
        public void TestUserCursor()
        {
            AddStep("Move to green area", () => InputManager.MoveMouseTo(cursorBoxes[0]));
            AddAssert("Check green cursor visible", () => checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check green cursor at mouse", () => checkAtMouse(cursorBoxes[0].Cursor));
            AddStep("Move out", moveOut);
            AddAssert("Check green cursor invisible", () => !checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check global cursor visible", () => checkVisible(globalCursorDisplay.MenuCursor));
        }

        /// <summary>
        /// -- Purple Box --
        /// Tests whether hovering in and out of a drawable that provides a local cursor (purple)
        /// results in the correct visibility and state for that cursor.
        /// </summary>
        [Test]
        public void TestLocalCursor()
        {
            AddStep("Move to purple area", () => InputManager.MoveMouseTo(cursorBoxes[3]));
            AddAssert("Check purple cursor visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddAssert("Check purple cursor at mouse", () => checkAtMouse(cursorBoxes[3].Cursor));
            AddAssert("Check global cursor visible", () => checkVisible(globalCursorDisplay.MenuCursor));
            AddAssert("Check global cursor at mouse", () => checkAtMouse(globalCursorDisplay.MenuCursor));
            AddStep("Move out", moveOut);
            AddAssert("Check purple cursor visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddAssert("Check global cursor visible", () => checkVisible(globalCursorDisplay.MenuCursor));
        }

        /// <summary>
        /// -- Blue-Green Box Boundary --
        /// Tests whether overriding a user cursor (green) with another user cursor (blue)
        /// results in the correct visibility and states for the cursors.
        /// </summary>
        [Test]
        public void TestUserCursorOverride()
        {
            AddStep("Move to blue-green boundary", () => InputManager.MoveMouseTo(cursorBoxes[1].ScreenSpaceDrawQuad.BottomRight - new Vector2(10)));
            AddAssert("Check blue cursor visible", () => checkVisible(cursorBoxes[1].Cursor));
            AddAssert("Check green cursor invisible", () => !checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check blue cursor at mouse", () => checkAtMouse(cursorBoxes[1].Cursor));
            AddStep("Move out", moveOut);
            AddAssert("Check blue cursor not visible", () => !checkVisible(cursorBoxes[1].Cursor));
            AddAssert("Check green cursor not visible", () => !checkVisible(cursorBoxes[0].Cursor));
        }

        /// <summary>
        /// -- Yellow-Purple Box Boundary --
        /// Tests whether multiple local cursors (purple + yellow) may be visible and at the mouse position at the same time.
        /// </summary>
        [Test]
        public void TestMultipleLocalCursors()
        {
            AddStep("Move to yellow-purple boundary", () => InputManager.MoveMouseTo(cursorBoxes[5].ScreenSpaceDrawQuad.BottomRight - new Vector2(10)));
            AddAssert("Check purple cursor visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddAssert("Check purple cursor at mouse", () => checkAtMouse(cursorBoxes[3].Cursor));
            AddAssert("Check yellow cursor visible", () => checkVisible(cursorBoxes[5].Cursor));
            AddAssert("Check yellow cursor at mouse", () => checkAtMouse(cursorBoxes[5].Cursor));
            AddStep("Move out", moveOut);
            AddAssert("Check purple cursor visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddAssert("Check yellow cursor visible", () => checkVisible(cursorBoxes[5].Cursor));
        }

        /// <summary>
        /// -- Yellow-Blue Box Boundary --
        /// Tests whether a local cursor (yellow) may be displayed along with a user cursor override (blue).
        /// </summary>
        [Test]
        public void TestUserOverrideWithLocal()
        {
            AddStep("Move to yellow-blue boundary", () => InputManager.MoveMouseTo(cursorBoxes[5].ScreenSpaceDrawQuad.TopRight - new Vector2(10, 0)));
            AddAssert("Check blue cursor visible", () => checkVisible(cursorBoxes[1].Cursor));
            AddAssert("Check blue cursor at mouse", () => checkAtMouse(cursorBoxes[1].Cursor));
            AddAssert("Check yellow cursor visible", () => checkVisible(cursorBoxes[5].Cursor));
            AddAssert("Check yellow cursor at mouse", () => checkAtMouse(cursorBoxes[5].Cursor));
            AddStep("Move out", moveOut);
            AddAssert("Check blue cursor invisible", () => !checkVisible(cursorBoxes[1].Cursor));
            AddAssert("Check yellow cursor visible", () => checkVisible(cursorBoxes[5].Cursor));
        }

        /// <summary>
        /// Ensures non-mouse input hides global cursor on a "local cursor" area (which doesn't hide global cursor).
        /// </summary>
        [Test]
        public void TestKeyboardLocalCursor([Values] bool clickToShow)
        {
            AddStep("Enable cursor hiding", () => globalCursorDisplay.MenuCursor.HideCursorOnNonMouseInput = true);
            AddStep("Move to purple area", () => InputManager.MoveMouseTo(cursorBoxes[3].ScreenSpaceDrawQuad.Centre + new Vector2(10, 0)));
            AddAssert("Check purple cursor visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddAssert("Check global cursor alpha is 1", () => globalCursorDisplay.MenuCursor.Alpha == 1);

            AddStep("Press key", () => InputManager.Key(Key.A));
            AddAssert("Check purple cursor still visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddUntilStep("Check global cursor alpha is 0", () => globalCursorDisplay.MenuCursor.ActiveCursor.Alpha == 0);

            if (clickToShow)
                AddStep("Click mouse", () => InputManager.Click(MouseButton.Left));
            else
                AddStep("Move mouse", () => InputManager.MoveMouseTo(InputManager.CurrentState.Mouse.Position + Vector2.One));

            AddAssert("Check purple cursor still visible", () => checkVisible(cursorBoxes[3].Cursor));
            AddUntilStep("Check global cursor alpha is 1", () => globalCursorDisplay.MenuCursor.ActiveCursor.Alpha == 1);
        }

        /// <summary>
        /// Ensures mouse input after non-mouse input doesn't show global cursor on a "user cursor" area (which hides global cursor).
        /// </summary>
        [Test]
        public void TestKeyboardUserCursor([Values] bool clickToShow)
        {
            AddStep("Enable cursor hiding", () => globalCursorDisplay.MenuCursor.HideCursorOnNonMouseInput = true);
            AddStep("Move to green area", () => InputManager.MoveMouseTo(cursorBoxes[0]));
            AddAssert("Check green cursor visible", () => checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check global cursor alpha is 0", () => !checkVisible(globalCursorDisplay.MenuCursor) && globalCursorDisplay.MenuCursor.ActiveCursor.Alpha == 0);

            AddStep("Press key", () => InputManager.Key(Key.A));
            AddAssert("Check green cursor still visible", () => checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check global cursor alpha is still 0", () => !checkVisible(globalCursorDisplay.MenuCursor) && globalCursorDisplay.MenuCursor.ActiveCursor.Alpha == 0);

            if (clickToShow)
                AddStep("Click mouse", () => InputManager.Click(MouseButton.Left));
            else
                AddStep("Move mouse", () => InputManager.MoveMouseTo(InputManager.CurrentState.Mouse.Position + Vector2.One));

            AddAssert("Check green cursor still visible", () => checkVisible(cursorBoxes[0].Cursor));
            AddAssert("Check global cursor alpha is still 0", () => !checkVisible(globalCursorDisplay.MenuCursor) && globalCursorDisplay.MenuCursor.ActiveCursor.Alpha == 0);
        }

        [Test]
        public void TestSkinCursor()
        {
            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddUntilStep("skin cursor displayed", () => globalCursorDisplay.MenuCursor.ActiveCursor.ChildrenOfType<SkinnableGameplayCursor>().Any());

            AddStep("disable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = false);
            AddUntilStep("menu cursor displayed", () => !globalCursorDisplay.MenuCursor.ActiveCursor.ChildrenOfType<SkinnableGameplayCursor>().Any());
        }

        [Test]
        public void TestSkinCursorTrail()
        {
            AddStep("move mouse out", moveOut);
            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddUntilStep("skin cursor displayed", () => globalCursorDisplay.MenuCursor.ActiveCursor.ChildrenOfType<SkinnableGameplayCursor>().Any());
            AddUntilStep("trail displayed", () => menuTrail.Alpha > 0);

            AddStep("disable stock cursor trail", () => osuConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, false));
            AddUntilStep("trail hidden by stock option", () => menuTrail.Alpha == 0);

            AddStep("enable stock cursor trail", () => osuConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, true));
            AddUntilStep("trail displayed with stock option", () => menuTrail.Alpha > 0);

            AddStep("disable cursor trail", () => specialConfig.SetValue(SpecialSetting.CursorTrailEnabled, false));
            AddUntilStep("trail hidden", () => menuTrail.Alpha == 0);

            AddStep("enable cursor trail", () => specialConfig.SetValue(SpecialSetting.CursorTrailEnabled, true));
            AddUntilStep("trail displayed again", () => menuTrail.Alpha > 0);

            AddStep("disable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = false);
            AddUntilStep("trail hidden again", () => menuTrail.Alpha == 0);
        }

        [Test]
        public void TestCursorTrailEffectSelection()
        {
            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddUntilStep("trail displayed", () => menuTrail.Alpha > 0);

            AddStep("select glow", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.GLOW));
            AddUntilStep("glow trail created", () => menuTrail.ChildrenOfType<GlowCursorTrail>().Any());

            AddStep("select rainbow", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.RAINBOW));
            AddUntilStep("rainbow trail created", () => menuTrail.ChildrenOfType<RainbowCursorTrail>().Any());

            AddStep("select pulse", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.PULSE));
            AddUntilStep("pulse ring texture created", () => menuTrail.ChildrenOfType<PulseCursorTrail>().SingleOrDefault()?.Texture.Width == 48);

            AddStep("select comet", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.COMET));
            AddUntilStep("comet trail created", () => menuTrail.ChildrenOfType<CometCursorTrail>().Any());

            AddStep("select unknown effect", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, "does-not-exist"));
            AddUntilStep("known trail created", () => menuTrail.ChildrenOfType<ArgonCursorTrail>().Any() || menuTrail.ChildrenOfType<DefaultCursorTrail>().Any() || menuTrail.ChildrenOfType<LegacyCursorTrail>().Any());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestChangingTrailLengthOrDensityClearsPulseHistory(bool changeLength)
        {
            PulseCursorTrail trail = null!;
            var addTrail = typeof(CursorTrail).GetMethod("AddTrail", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var currentIndex = typeof(CursorTrail).GetField("currentIndex", BindingFlags.Instance | BindingFlags.NonPublic)!;

            AddStep("select Pulse and emit a ring", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.PULSE);
                trail = menuTrail.ChildrenOfType<PulseCursorTrail>().Single();
                addTrail.Invoke(trail, new object[] { Vector2.One });
            });
            AddAssert("ring recorded", () => currentIndex.GetValue(trail), () => Is.EqualTo(1));
            AddStep("change trail settings", () =>
            {
                specialConfig.SetValue(changeLength ? SpecialSetting.CursorTrailLength : SpecialSetting.CursorTrailDensity, 2f);
            });
            AddAssert("trail instance kept", () => menuTrail.ChildrenOfType<PulseCursorTrail>().Single(), () => Is.SameAs(trail));
            AddAssert("old history cleared", () => currentIndex.GetValue(trail), () => Is.EqualTo(0));
        }

        [Test]
        public void TestCursorTrailUsesMenuCursorVisual()
        {
            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddStep("select cursor effect", () => specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.CURSOR));
            AddAssert("trail drawn behind cursor", () => menuTrail.Depth > globalCursorDisplay.MenuCursor.ActiveCursor.Depth);
            AddAssert("trail uses a skinnable cursor snapshot",
                () => menuTrail.ChildrenOfType<CursorAssetCursorTrail>().Single().Snapshot?.Child is SkinnableGameplayCursor);
        }

        [TestCase(CursorTrailEffectRegistry.CURSOR)]
        [TestCase(CursorTrailEffectRegistry.COMET)]
        [TestCase("test-plugin-effect")]
        public void TestResetCursorTrailEffect(string effectId)
        {
            CursorTrailSettingsSubsection subsection = null!;
            SettingsItemV2 effectSetting = null!;
            FormDropdown<CursorTrailEffect> dropdown = null!;
            IDisposable? pluginEffect = null;

            AddStep("select effect and load settings", () =>
            {
                if (effectId == "test-plugin-effect")
                    pluginEffect = Dependencies.Get<CursorTrailEffectRegistry>().Register(new CursorTrailEffect(effectId, "Plugin effect", () => new DefaultCursorTrail()));

                specialConfig.SetValue(SpecialSetting.CursorTrailEffect, effectId);
                Add(subsection = new CursorTrailSettingsSubsection());
                effectSetting = subsection.ChildrenOfType<SettingsItemV2>().Single(item => item.Control is FormDropdown<CursorTrailEffect>);
                dropdown = (FormDropdown<CursorTrailEffect>)effectSetting.Control;
            });
            AddAssert("effect selected", () => dropdown.Current.Value.Id, () => Is.EqualTo(effectId));
            AddStep("reset effect", () => effectSetting.ApplyDefault());
            AddAssert("Skin displayed", () => dropdown.Current.Value?.Id, () => Is.EqualTo(CursorTrailEffectRegistry.SKIN));
            AddAssert("Skin saved", () => specialConfig.Get<string>(SpecialSetting.CursorTrailEffect), () => Is.EqualTo(CursorTrailEffectRegistry.SKIN));
            AddStep("remove settings", () =>
            {
                Remove(subsection, true);
                pluginEffect?.Dispose();
            });
        }

        [Test]
        public void TestCursorTrailAppearanceSettings()
        {
            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddUntilStep("trail displayed", () => menuTrail.Alpha > 0);

            AddStep("apply along-trail gradient", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorTrailColourMode, CursorTrailColourMode.Gradient);
                specialConfig.SetValue(SpecialSetting.CursorTrailGradientMode, CursorTrailGradientMode.AlongTrail);
                specialConfig.SetValue(SpecialSetting.CursorTrailPrimaryColour, Colour4.Red);
                specialConfig.SetValue(SpecialSetting.CursorTrailSecondaryColour, Colour4.Blue);
                specialConfig.SetValue(SpecialSetting.CursorTrailOpacity, 0.5f);
            });

            AddUntilStep("gradient applied", () =>
            {
                var trail = menuTrail.ChildrenOfType<CursorTrail>().Single();
                return trail.GradientStart == Colour4.Red && trail.GradientEnd == Colour4.Blue && trail.Opacity == 0.5f;
            });

            AddStep("revert appearance", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorTrailColourMode, CursorTrailColourMode.Skin);
                specialConfig.SetValue(SpecialSetting.CursorTrailOpacity, 1f);
            });

            AddUntilStep("appearance reverted", () =>
            {
                var trail = menuTrail.ChildrenOfType<CursorTrail>().Single();
                return trail.GradientStart == null && trail.GradientEnd == null && trail.Opacity == 1f;
            });
        }

        [Test]
        public void TestMenuGhostingRequiresSkinCursor()
        {
            AddStep("enable ghosting", () => specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, true));

            AddUntilStep("ghosting inactive without skin cursor", () => !menuGhosting.Active);

            AddStep("enable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true);
            AddUntilStep("ghosting active with skin cursor", () => menuGhosting.Active);

            AddStep("disable skin cursor", () => specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = false);
            AddUntilStep("ghosting inactive again", () => !menuGhosting.Active);

            AddStep("disable ghosting", () => specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, false));
        }

        [Test]
        public void TestMenuGhostingDrawsSamples()
        {
            AddStep("enable ghosting and skin cursor", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, true);
                specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true;
            });

            AddUntilStep("ghosting active", () => menuGhosting.Active);

            // Stay in the top-centre gap between the custom cursor boxes. Hovering one of those boxes
            // would switch the active cursor provider and hide (and reset) the menu cursor.
            AddStep("move 1", () => moveAcrossTopCentre(0.44f));
            AddStep("move 2", () => moveAcrossTopCentre(0.5f));
            AddStep("move 3", () => moveAcrossTopCentre(0.56f));

            AddAssert("ghost samples generated", () => menuGhosting.GhostCount > 1);
            AddAssert("ghost layer visible", () => menuGhosting.GhostOpacity > 0);

            AddStep("disable ghosting", () => specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, false));

            void moveAcrossTopCentre(float x)
            {
                var quad = globalCursorDisplay.ScreenSpaceDrawQuad;
                InputManager.MoveMouseTo(quad.TopLeft + new Vector2(quad.Width * x, quad.Height * 0.1f));
            }
        }

        [Test]
        public void TestMenuGhostingIgnoresCursorTrailVisibility()
        {
            AddStep("enable ghosting and skin cursor", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, true);
                specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true;
            });

            AddUntilStep("ghosting active", () => menuGhosting.Active);
            AddUntilStep("trail displayed", () => menuTrail.Alpha > 0);

            AddStep("disable stock cursor trail", () => osuConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, false));
            AddUntilStep("trail hidden", () => menuTrail.Alpha == 0);
            AddAssert("ghosting still active", () => menuGhosting.Active);

            AddStep("restore", () =>
            {
                osuConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, true);
                specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, false);
            });
        }

        [Test]
        public void TestMenuTrailMotionBlur()
        {
            AddStep("enable trail motion blur and skin cursor", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorTrailMotionBlurEnabled, true);
                specialConfig.GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = true;
            });

            AddUntilStep("trail displayed", () => menuTrail.Alpha > 0);
            AddUntilStep("blur container loaded", () => menuTrail.ChildrenOfType<TrailMotionBlurContainer>().Any());
            AddAssert("trail wrapped by blur", () => menuTrail.ChildrenOfType<TrailMotionBlurContainer>().Single().ChildrenOfType<CursorTrail>().Any());

            AddStep("disable trail motion blur", () => specialConfig.SetValue(SpecialSetting.CursorTrailMotionBlurEnabled, false));

            AddUntilStep("blur container removed", () => !menuTrail.ChildrenOfType<TrailMotionBlurContainer>().Any());
            AddAssert("trail still present", () => menuTrail.ChildrenOfType<CursorTrail>().Any());
        }

        private MenuCursorTrail menuTrail => globalCursorDisplay.MenuCursor.ChildrenOfType<MenuCursorTrail>().Single();

        private CursorGhosting menuGhosting => globalCursorDisplay.MenuCursor.ChildrenOfType<CursorGhosting>().Single();

        private OsuRulesetConfigManager osuConfig => (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;

        /// <summary>
        /// Moves the cursor to a point not covered by any cursor containers.
        /// </summary>
        private void moveOut()
            => InputManager.MoveMouseTo(new Vector2(InputManager.ScreenSpaceDrawQuad.Centre.X, InputManager.ScreenSpaceDrawQuad.TopLeft.Y));

        /// <summary>
        /// Checks if a cursor is visible.
        /// </summary>
        /// <param name="cursorContainer">The cursor to check.</param>
        private bool checkVisible(CursorContainer cursorContainer) => cursorContainer.State.Value == Visibility.Visible;

        /// <summary>
        /// Checks if a cursor is at the current inputmanager screen position.
        /// </summary>
        /// <param name="cursorContainer">The cursor to check.</param>
        private bool checkAtMouse(CursorContainer cursorContainer)
            => Precision.AlmostEquals(InputManager.CurrentState.Mouse.Position, cursorContainer.ToScreenSpace(cursorContainer.ActiveCursor.DrawPosition));

        private partial class CustomCursorBox : Container, IProvideCursor
        {
            public bool SmoothTransition;

            public CursorContainer Cursor { get; }
            public bool ProvidingUserCursor { get; }

            public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => base.ReceivePositionalInputAt(screenSpacePos) || (SmoothTransition && !ProvidingUserCursor);

            private readonly Box background;

            public CustomCursorBox(Color4 cursorColour, bool providesUserCursor = true)
            {
                ProvidingUserCursor = providesUserCursor;

                Colour = cursorColour;
                Masking = true;

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.1f
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = providesUserCursor ? "User cursor" : "Local cursor"
                    },
                    Cursor = new TestCursorContainer
                    {
                        State = { Value = providesUserCursor ? Visibility.Hidden : Visibility.Visible },
                    }
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                background.FadeTo(0.4f, 250, Easing.OutQuint);
                return false;
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                background.FadeTo(0.1f, 250);
                base.OnHoverLost(e);
            }
        }

        private partial class TestCursorContainer : CursorContainer
        {
            protected override Drawable CreateCursor() => new TestCursor();

            private partial class TestCursor : CircularContainer
            {
                public TestCursor()
                {
                    Origin = Anchor.Centre;

                    Size = new Vector2(50);
                    Masking = true;

                    Blending = BlendingParameters.Additive;
                    Alpha = 0.5f;

                    Child = new Box { RelativeSizeAxes = Axes.Both };
                }
            }
        }
    }
}
