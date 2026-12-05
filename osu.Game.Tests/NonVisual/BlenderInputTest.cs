// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Game.Rulesets.Blender;
using osuTK.Input;

namespace osu.Game.Tests.NonVisual
{
    [HeadlessTest]
    public partial class BlenderInputTest : TestScene
    {
        [Test]
        public void TestConsumedKeyIsDeliveredToBothLayers()
        {
            var first = new KeyReceiver();
            var second = new KeyReceiver();
            ManualInputManager input = null!;

            AddStep("add overlapping input layers", () => Child = input = new ManualInputManager
            {
                RelativeSizeAxes = Axes.Both,
                Child = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new BlenderInputManager { RelativeSizeAxes = Axes.Both, Child = first },
                        new BlenderInputManager { RelativeSizeAxes = Axes.Both, Child = second },
                    },
                },
            });

            AddStep("press a shared key", () => input.PressKey(Key.Z));
            AddAssert("both layers received press", () => first.Presses == 1 && second.Presses == 1);
            AddStep("release the shared key", () => input.ReleaseKey(Key.Z));
            AddAssert("both layers received release", () => first.Releases == 1 && second.Releases == 1);
        }

        private partial class KeyReceiver : Drawable
        {
            public int Presses { get; private set; }
            public int Releases { get; private set; }

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                Presses++;
                return true;
            }

            protected override void OnKeyUp(KeyUpEvent e) => Releases++;
        }
    }
}
