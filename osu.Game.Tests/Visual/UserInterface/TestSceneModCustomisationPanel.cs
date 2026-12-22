// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input;
using osu.Framework.Testing;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneModCustomisationPanel : OsuManualInputManagerTestScene
    {
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private ModCustomisationPanel panel = null!;
        private ModCustomisationHeader header = null!;
        private Container content = null!;

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            SelectedMods.Value = Array.Empty<Mod>();
            InputManager.MoveMouseTo(Vector2.One);

            Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding(20f),
                Child = panel = new ModCustomisationPanel
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Width = 400f,
                    State = { Value = Visibility.Visible },
                    SelectedMods = { BindTarget = SelectedMods },
                }
            };

            header = panel.Children.OfType<ModCustomisationHeader>().First();
            content = panel.Children.OfType<Container>().First();
        });

        [Test]
        public void TestExactInput()
        {
            var mod = new OsuModDoubleTime();
            AddStep("open double time settings with exact input off", () =>
            {
                SelectedMods.Value = new[] { mod };
                panel.Enabled.Value = true;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod;
            });
            AddAssert("exact field initially hidden", () => !panel.ChildrenOfType<OsuTextBox>().Any());
            AddStep("enable exact input while the panel is open", () => panel.AllowExactInput.Value = true);
            AddAssert("panel remains open", () => panel.ExpandedState.Value, () => Is.EqualTo(ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod));
            AddStep("enter speed outside the slider range", () =>
            {
                var field = panel.ChildrenOfType<OsuTextBox>().Single();
                InputManager.MoveMouseTo(field);
                InputManager.Click(MouseButton.Left);
                field.Text = "3.125";
                InputManager.Key(Key.Enter);
            });
            AddAssert("actual speed retains the exact value", () => mod.SpeedChange.Value, () => Is.EqualTo(3.125));
            AddStep("disable exact input", () => panel.AllowExactInput.Value = false);
            AddAssert("stock range restored", () => mod.SpeedChange.Value, () => Is.EqualTo(mod.SpeedChange.MaxValue).And.LessThan(3.125));
            AddAssert("panel remains open after disabling", () => panel.ExpandedState.Value, () => Is.EqualTo(ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod));
            AddAssert("exact field removed", () => !panel.ChildrenOfType<OsuTextBox>().Any());
        }

        [Test]
        public void TestExactInputDifficultyAdjustCommit()
        {
            var mod = new OsuModDifficultyAdjust();

            AddStep("open difficulty adjust settings with exact input off", () =>
            {
                SelectedMods.Value = new[] { mod };
                panel.Enabled.Value = true;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod;
            });
            AddAssert("exact field initially hidden", () => !panel.ChildrenOfType<OsuTextBox>().Any());
            AddStep("enable exact input", () => panel.AllowExactInput.Value = true);
            AddWaitStep("wait for layout", 2);

            AddStep("focus circle size exact input", () => focusExactInput("Circle Size"));
            AddAssert("circle size exact input has focus", () => getExactInput("Circle Size").HasFocus);
            AddStep("enter reformatted circle size outside the slider range", () =>
            {
                getExactInput("Circle Size").Text = "12.50";
                InputManager.Key(Key.Enter);
            });
            AddAssert("circle size retains the exact value", () => mod.CircleSize.Value, () => Is.EqualTo(12.5f));
            AddUntilStep("displayed value is reformatted", () => getExactInput("Circle Size").Text, () => Is.EqualTo("12.5"));

            AddStep("focus circle size exact input again", () => focusExactInput("Circle Size"));
            AddAssert("circle size exact input has focus after refocus", () => getExactInput("Circle Size").HasFocus);
            AddStep("enter another reformatted value without committing", () => getExactInput("Circle Size").Text = "9.50");
            AddStep("drop focus from exact input", () => ((IFocusManager)InputManager).ChangeFocus(null));
            AddAssert("circle size committed on focus loss", () => mod.CircleSize.Value, () => Is.EqualTo(9.5f));
            AddUntilStep("displayed value reformatted after focus loss", () => getExactInput("Circle Size").Text, () => Is.EqualTo("9.5"));

            AddStep("focus circle size exact input for invalid input", () => focusExactInput("Circle Size"));
            AddAssert("circle size exact input has focus for invalid input", () => getExactInput("Circle Size").HasFocus);
            AddStep("enter invalid circle size", () =>
            {
                getExactInput("Circle Size").Text = "not a number";
                InputManager.Key(Key.Enter);
            });
            AddAssert("circle size unchanged after invalid input", () => mod.CircleSize.Value, () => Is.EqualTo(9.5f));
            AddUntilStep("displayed value reverted after invalid input", () => getExactInput("Circle Size").Text, () => Is.EqualTo("9.5"));

            AddStep("change circle size externally", () => mod.CircleSize.Value = 7.5f);
            AddUntilStep("displayed value follows external change", () => getExactInput("Circle Size").Text, () => Is.EqualTo("7.5"));

            AddStep("disable exact input", () => panel.AllowExactInput.Value = false);
            AddAssert("exact field removed", () => !panel.ChildrenOfType<OsuTextBox>().Any());
        }

        private void focusExactInput(string label)
        {
            OsuTextBox field = getExactInput(label);
            InputManager.MoveMouseTo(field);
            InputManager.Click(MouseButton.Left);
        }

        private OsuTextBox getExactInput(string label)
            => panel.ChildrenOfType<DifficultyAdjustSettingsControl>()
                    .Single(control => control.LabelText.ToString() == label)
                    .ChildrenOfType<OsuTextBox>()
                    .Single();

        [Test]
        public void TestDisplay()
        {
            AddStep("set DT", () =>
            {
                SelectedMods.Value = new[] { new OsuModDoubleTime() };
                panel.Enabled.Value = true;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod;
            });
            AddStep("set DA", () =>
            {
                SelectedMods.Value = new Mod[] { new OsuModDifficultyAdjust() };
                panel.Enabled.Value = true;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod;
            });
            AddStep("set FL+WU+DA+AD", () =>
            {
                SelectedMods.Value = new Mod[] { new OsuModFlashlight(), new ModWindUp(), new OsuModDifficultyAdjust(), new OsuModApproachDifferent() };
                panel.Enabled.Value = true;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.ExpandedByMod;
            });
            AddStep("set empty", () =>
            {
                SelectedMods.Value = Array.Empty<Mod>();
                panel.Enabled.Value = false;
                panel.ExpandedState.Value = ModCustomisationPanel.ModCustomisationPanelState.Collapsed;
            });
        }

        [Test]
        public void TestHoverDoesNotExpandWhenNoCustomisableMods()
        {
            AddStep("hover header", () => InputManager.MoveMouseTo(header));

            checkExpanded(false);

            AddStep("hover content", () => InputManager.MoveMouseTo(content));

            checkExpanded(false);

            AddStep("left from content", () => InputManager.MoveMouseTo(Vector2.One));
        }

        [Test]
        public void TestHoverExpandsWithCustomisableMods()
        {
            AddStep("add customisable mod", () =>
            {
                SelectedMods.Value = new[] { new OsuModDoubleTime() };
                panel.Enabled.Value = true;
            });

            AddStep("hover header", () => InputManager.MoveMouseTo(header));
            checkExpanded(true);

            AddStep("move to content", () => InputManager.MoveMouseTo(content));
            checkExpanded(true);

            AddStep("move away", () => InputManager.MoveMouseTo(Vector2.One));
            checkExpanded(false);

            AddStep("hover header", () => InputManager.MoveMouseTo(header));
            checkExpanded(true);

            AddStep("move away", () => InputManager.MoveMouseTo(Vector2.One));
            checkExpanded(false);
        }

        [Test]
        public void TestHoverExpandsAndCollapsesWhenHeaderTouched()
        {
            AddStep("add customisable mod", () =>
            {
                SelectedMods.Value = new[] { new OsuModDoubleTime() };
                panel.Enabled.Value = true;
            });

            AddStep("touch header", () =>
            {
                var touch = new Touch(TouchSource.Touch1, header.ScreenSpaceDrawQuad.Centre);
                InputManager.BeginTouch(touch);
                Schedule(() => InputManager.EndTouch(touch));
            });
            checkExpanded(true);

            AddStep("touch away from header", () =>
            {
                var touch = new Touch(TouchSource.Touch1, header.ScreenSpaceDrawQuad.TopLeft - new Vector2(10));
                InputManager.BeginTouch(touch);
                Schedule(() => InputManager.EndTouch(touch));
            });
            checkExpanded(false);
        }

        [Test]
        public void TestDraggingKeepsPanelExpanded()
        {
            AddStep("add customisable mod", () =>
            {
                SelectedMods.Value = new[] { new OsuModDoubleTime() };
                panel.Enabled.Value = true;
            });

            AddStep("hover header", () => InputManager.MoveMouseTo(header));
            checkExpanded(true);

            AddStep("hover slider bar nub", () => InputManager.MoveMouseTo(panel.ChildrenOfType<OsuSliderBar<double>>().First().ChildrenOfType<Nub>().Single()));
            AddStep("hold", () => InputManager.PressButton(MouseButton.Left));
            AddStep("drag outside", () => InputManager.MoveMouseTo(Vector2.Zero));
            checkExpanded(true);

            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            checkExpanded(false);
        }

        private void checkExpanded(bool expanded)
        {
            AddUntilStep(expanded ? "is expanded" : "not expanded", () => panel.ExpandedState.Value,
                () => expanded ? Is.Not.EqualTo(ModCustomisationPanel.ModCustomisationPanelState.Collapsed) : Is.EqualTo(ModCustomisationPanel.ModCustomisationPanelState.Collapsed));
        }
    }
}
