// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Moq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.OsuOssFirstSetup;
using osu.Game.Screens;
using osu.Game.Screens.Footer;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneOsuOssFirstSetupOverlay : ScreenTestScene
    {
        private TestOsuOssFirstSetupOverlayScreen screen = null!;

        private OsuOssFirstSetupOverlay overlay => screen.Overlay;

        private readonly Mock<TestPerformerFromScreenRunner> performer = new Mock<TestPerformerFromScreenRunner>();
        private readonly Mock<TestNotificationOverlay> notificationOverlay = new Mock<TestNotificationOverlay>();

        private SpecialConfigManager specialConfig = null!;
        private OsuConfigManager localConfig = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            Dependencies.Cache(localConfig = new OsuConfigManager(LocalStorage));
            Dependencies.Cache(specialConfig = new SpecialConfigManager(LocalStorage));
            Dependencies.CacheAs<IPerformFromScreenRunner>(performer.Object);
            Dependencies.CacheAs<INotificationOverlay>(notificationOverlay.Object);
        }

        [SetUpSteps]
        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("reset dependencies", () =>
            {
                performer.Reset();
                notificationOverlay.Reset();

                performer.Setup(g => g.PerformFromScreen(It.IsAny<Action<IScreen>>(), It.IsAny<IEnumerable<Type>>()))
                         .Callback((Action<IScreen> action, IEnumerable<Type> _) => action(null));
            });

            AddStep("reset config", () =>
            {
                localConfig.SetValue(OsuSetting.ShowFirstRunSetup, false);
                specialConfig.SetValue(SpecialSetting.OsuOssFirstSetupCompleted, false);
                specialConfig.SetValue(SpecialSetting.AuthMode, AuthMode.Off);
            });

            createScreen();

            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("overlay visible", () => overlay.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestBasic()
        {
            AddAssert("footer visible", () => ScreenFooter.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestSelectingAndroidCompletesSetup()
        {
            AddStep("choose Android", () => findCardButton(OsuOssFirstSetupStrings.AndroidSpoofingButton).TriggerClick());

            AddAssert("auth enabled", () => specialConfig.Get<AuthMode>(SpecialSetting.AuthMode), () => Is.EqualTo(AuthMode.Android));
            AddAssert("setup completed", () => specialConfig.Get<bool>(SpecialSetting.OsuOssFirstSetupCompleted));
            AddAssert("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
            AddStep("notification posted", () => notificationOverlay.Verify(n => n.Post(It.IsAny<Notification>()), Times.Once));
        }

        [Test]
        public void TestKeepingDisabledCompletesSetup()
        {
            AddStep("keep disabled", () => ScreenFooter.ChildrenOfType<ShearedButton>()
                                                        .Single(b => b.Text == OsuOssFirstSetupStrings.KeepDisabled)
                                                        .TriggerClick());

            AddAssert("auth disabled", () => specialConfig.Get<AuthMode>(SpecialSetting.AuthMode), () => Is.EqualTo(AuthMode.Off));
            AddAssert("setup completed", () => specialConfig.Get<bool>(SpecialSetting.OsuOssFirstSetupCompleted));
            AddAssert("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
            AddStep("no notification", () => notificationOverlay.Verify(n => n.Post(It.IsAny<Notification>()), Times.Never));
        }

        private RoundedButton findCardButton(LocalisableString text)
            => overlay.ChildrenOfType<RoundedButton>().Single(b => b.Text == text);

        private void createScreen()
        {
            AddStep("push screen", () => LoadScreen(screen = new TestOsuOssFirstSetupOverlayScreen()));
            AddUntilStep("wait until screen is loaded", () => screen.IsLoaded, () => Is.True);
        }

        private partial class TestOsuOssFirstSetupOverlayScreen : OsuScreen
        {
            public OsuOssFirstSetupOverlay Overlay = null!;

            [CanBeNull]
            private IDisposable overlayRegistration;

            [CanBeNull]
            [Resolved]
            private IOverlayManager overlayManager { get; set; }

            [Cached]
            private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

            public TestOsuOssFirstSetupOverlayScreen()
            {
                FooterContent.Value = ScreenFooterContent.Argon();
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                LoadComponent(Overlay = new OsuOssFirstSetupOverlay());
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                overlayRegistration = overlayManager?.RegisterBlockingOverlay(Overlay);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                overlayRegistration?.Dispose();
            }
        }

        // interface mocks break hot reload, mocking this stub implementation instead works around it.
        // see: https://github.com/moq/moq4/issues/1252
        [UsedImplicitly]
        public class TestNotificationOverlay : INotificationOverlay
        {
            public virtual void Post(Notification notification)
            {
            }

            public virtual void Hide()
            {
            }

            public virtual IBindable<int> UnreadCount { get; } = new Bindable<int>();

            public IEnumerable<Notification> AllNotifications => Enumerable.Empty<Notification>();
        }

        // interface mocks break hot reload, mocking this stub implementation instead works around it.
        // see: https://github.com/moq/moq4/issues/1252
        [UsedImplicitly]
        public class TestPerformerFromScreenRunner : IPerformFromScreenRunner
        {
            public virtual void PerformFromScreen(Action<IScreen> action, IEnumerable<Type> validScreens = null)
            {
            }
        }
    }
}
