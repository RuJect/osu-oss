// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Skinning;
using osuTK.Input;

namespace osu.Game.Rulesets.Osu.Tests
{
    public partial class TestSceneDanserCursorEffects : OsuSkinnableTestScene
    {
        [Cached]
        private readonly SpecialConfigManager specialConfig =
            new SpecialConfigManager(new TemporaryNativeStorage($"danser-cursor-{Guid.NewGuid():N}"));

        private OsuCursorContainer cursor = null!;
        private ManualInputManager inputManager = null!;
        private ReloadableSkinProvider skinProvider = null!;

        private CursorEffectContainer effects =>
            cursor.ChildrenOfType<CursorEffectContainer>().Single(e => e.SimulationEnabled);

        private int activeRipples
        {
            get
            {
                CursorRippleVisualiser layer = cursor.ChildrenOfType<CursorRippleVisualiser>().Single();
                return layer.ChildrenOfType<PoolableDrawable>().Count(r => r.Parent == layer && r.IsAlive);
            }
        }

        private void loadCursor()
        {
            Clear();
            specialConfig.SetValue(SpecialSetting.CursorScalingMode, CursorScalingMode.Elastic);
            specialConfig.SetValue(SpecialSetting.CursorRotationMode, CursorRotationMode.Movement);
            specialConfig.SetValue(SpecialSetting.CursorDeformationEnabled, true);

            Add(inputManager = new ManualInputManager
            {
                RelativeSizeAxes = Axes.Both,
                Child = skinProvider = new ReloadableSkinProvider
                {
                    Child = new OsuInputManager(new OsuRuleset().RulesetInfo)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = cursor = new OsuCursorContainer(),
                    },
                },
            });
            cursor.Show();
        }

        // The default pointer can be outside the playfield, where the cursor drawable can stop updating.
        private void moveIntoPlayfield() => AddStep("move cursor inside the playfield", () => inputManager.MoveMouseTo(cursor.ScreenSpaceDrawQuad.Centre));

        [Test]
        public void TestTwoButtonsAndSnapshots()
        {
            AddStep("enable cursor snapshots", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.CURSOR);
                specialConfig.SetValue(SpecialSetting.CursorGhostingEnabled, true);
                loadCursor();
            });
            moveIntoPlayfield();
            AddStep("hold Z", () => inputManager.PressKey(Key.Z));
            AddAssert("cursor accepts key press", () => effects.Pressed);
            AddUntilStep("expanded", () => effects.ExpandedScale > 1.2f);
            AddStep("hold X", () => inputManager.PressKey(Key.X));
            AddStep("release Z", () => inputManager.ReleaseKey(Key.Z));
            AddAssert("still held", () => effects.Pressed);
            AddStep("release X", () => inputManager.ReleaseKey(Key.X));
            AddUntilStep("contracted", () => Math.Abs(effects.ExpandedScale - 1) < 0.001f);
            AddAssert("only live cursor simulates",
                () => cursor.ChildrenOfType<CursorEffectContainer>().Count(e => e.SimulationEnabled) == 1);
        }

        [Test]
        public void TestLiveDisable()
        {
            AddStep("load cursor", loadCursor);
            moveIntoPlayfield();
            AddStep("disable effects", () =>
            {
                specialConfig.SetValue(SpecialSetting.CursorScalingMode, CursorScalingMode.Off);
                specialConfig.SetValue(SpecialSetting.CursorRotationMode, CursorRotationMode.Off);
                specialConfig.SetValue(SpecialSetting.CursorDeformationEnabled, false);
            });
            AddStep("press mouse", () => inputManager.PressButton(MouseButton.Left));
            AddAssert("unit scale", () => effects.ExpandedScale == 1);
            AddAssert("rotation disabled", () => effects.RotationMode, () => Is.EqualTo(CursorRotationMode.Off));
            AddAssert("no rotation", () => effects.EffectRotation, () => Is.Zero);
            AddStep("release mouse", () => inputManager.ReleaseButton(MouseButton.Left));
        }

        [Test]
        public void TestSkinReloadWhileHeld()
        {
            AddStep("load cursor", loadCursor);
            moveIntoPlayfield();
            AddStep("hold Z", () => inputManager.PressKey(Key.Z));
            AddAssert("cursor accepts key press", () => effects.Pressed);
            AddUntilStep("expanded", () => effects.ExpandedScale > 1.2f);
            AddStep("reload skin", () => skinProvider.Reload());
            AddWaitStep("apply skin reload", 3);
            AddAssert("button remains held", () => effects.Pressed);
            AddUntilStep("expanded after reload", () => effects.ExpandedScale > 1.2f);
            AddStep("release Z", () => inputManager.ReleaseKey(Key.Z));
            AddUntilStep("contracted", () => Math.Abs(effects.ExpandedScale - 1) < 0.001f);
        }

        [Test]
        public void TestRipplesDoNotRepeatWhileHeld()
        {
            AddStep("load cursor", loadCursor);
            moveIntoPlayfield();
            AddStep("hold Z", () => inputManager.PressKey(Key.Z));
            AddAssert("one ripple", () => activeRipples == 1);
            AddWaitStep("hold past ripple duration", 5);
            AddAssert("button still held", () => effects.Pressed);
            AddAssert("ripple expired without repeating", () => activeRipples == 0);
            AddStep("press second button", () => inputManager.PressKey(Key.X));
            AddAssert("second press creates one ripple", () => activeRipples == 1);
            AddStep("release both buttons", () =>
            {
                inputManager.ReleaseKey(Key.Z);
                inputManager.ReleaseKey(Key.X);
            });
        }

        [Test]
        public void TestResetReleasesExpandedCursor()
        {
            AddStep("load cursor", loadCursor);
            moveIntoPlayfield();
            AddStep("hold Z", () => inputManager.PressKey(Key.Z));
            AddAssert("cursor accepts key press", () => effects.Pressed);
            AddUntilStep("expanded", () => effects.ExpandedScale > 1.2f);
            AddStep("reset effects", () => cursor.ResetEffects());
            AddUntilStep("contracted", () => Math.Abs(effects.ExpandedScale - 1) < 0.001f);
            AddAssert("rotation reset", () => effects.EffectRotation == 0);
        }

        [Test]
        public void TestRippleFallsBackWithoutSkinRipple()
        {
            AddStep("load ripple without skin source", () => Add(new NoSkinProvider
            {
                Child = new SkinnableCursorRipple(new OsuSkinComponentLookup(OsuSkinComponents.CursorRipple)),
            }));
            AddUntilStep("fallback ripple loaded", () => this.ChildrenOfType<DefaultCursorRipple>().Any());
        }

        private partial class NoSkinProvider : SkinProvidingContainer
        {
            protected override bool AllowFallingBackToParent => false;
        }

        private partial class ReloadableSkinProvider : SkinProvidingContainer
        {
            public ReloadableSkinProvider()
                : base(null)
            {
            }

            public void Reload() => TriggerSourceChanged();
        }

        protected override void Dispose(bool isDisposing)
        {
            specialConfig.Dispose();
            base.Dispose(isDisposing);
        }
    }
}
