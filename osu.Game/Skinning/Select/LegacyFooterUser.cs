// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Input.Events;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osuTK.Graphics;

namespace osu.Game.Skinning.Select
{
    /// <summary>
    /// the local user's <see cref="LegacyUserCard"/>, shown in song select's footer, the main menu's top-left corner and the online ranking.
    /// </summary>
    public partial class LegacyFooterUser : LegacyUserCard
    {
        [Resolved]
        private LocalUserStatisticsProvider userStatisticsProvider { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private UserProfileOverlay? profileOverlay { get; set; }

        [Resolved]
        private LoginOverlay? loginOverlay { get; set; }

        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();

        private APIUser? currentUser;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            userStatisticsProvider.StatisticsUpdated += onStatisticsUpdated;
            localUser.BindTo(api.LocalUser);
            localUser.BindValueChanged(_ => Schedule(updateDisplay));
            ruleset.BindValueChanged(_ => updateDisplay(), true);
        }

        private void onStatisticsUpdated(UserStatisticsUpdate statistics)
        {
            if (!ruleset.Value.Equals(statistics.Ruleset))
                return;

            updateDisplay();

            if (statistics.OldStatistics != null && api.IsLoggedIn)
                Schedule(() => ShowStatisticsChange(statistics.OldStatistics, statistics.NewStatistics));
        }

        private void updateDisplay()
        {
            var statistics = userStatisticsProvider.GetStatisticsFor(ruleset.Value);

            // No statistics yet (just logged in / offline but with a session): still show the
            currentUser = statistics?.User ?? (api.IsLoggedIn ? api.LocalUser.Value : null);
            Avatar.User = currentUser;

            if (!api.IsLoggedIn)
            {
                // Guest card (User.UpdateStats): "Guest", with a prompt to sign in in place of the statistics.
                UsernameText.Text = UserInterfaceStrings.LegacyGuest;
                InfoText.Text = UserInterfaceStrings.LegacySignIn;
                RankText.Text = string.Empty;
                RulesetIcon.Hide();
                LevelBar.Hide();
            }
            else if (statistics == null)
            {
                UsernameText.Text = currentUser?.Username ?? string.Empty;
                InfoText.Text = string.Empty;
                RankText.Text = string.Empty;
                RulesetIcon.Hide();
                LevelBar.Hide();
            }
            else
            {
                UsernameText.Text = currentUser?.Username ?? string.Empty;
                SetStatistics(statistics, false);

                SetRank(statistics.GlobalRank);
                SetRuleset(ruleset.Value.ShortName);

                if (statistics.Level.Progress == 0)
                    LevelBar.Hide();
                else
                {
                    LevelBar.Width = (int)(198 * statistics.Level.Progress / 100f);
                    LevelBar.Show();
                }
            }
        }

        protected override bool OnHover(HoverEvent e)
        {
            Background.FadeColour(new Color4(41, 41, 41, 255), 200);
            HoverSound.Play();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            Background.FadeColour(new Color4(1, 1, 1, 255), 200);
            base.OnHoverLost(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (!api.IsLoggedIn)
                loginOverlay?.ToggleVisibility();
            else if (currentUser != null)
                profileOverlay?.ShowUser(currentUser);

            return true;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (userStatisticsProvider.IsNotNull())
                userStatisticsProvider.StatisticsUpdated -= onStatisticsUpdated;

            base.Dispose(isDisposing);
        }
    }
}
