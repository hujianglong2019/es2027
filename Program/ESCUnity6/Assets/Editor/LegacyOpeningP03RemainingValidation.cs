using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateP03Remaining()
        {
            ValidateContractRemindersAndFreePool();
            ValidateListingWarning();
            Debug.Log("P03 renewal reminder, released free-agent pool and listing warning validation passed.");
        }

        private static void ValidateContractRemindersAndFreePool()
        {
            var league = CreateLeague();
            SettleControlledRegularSeason(league, runnerUp: false);
            SettleControlledSeason(league, league.GetNextSeasonFixtures(league.NextSeasonStartDate), 1);
            var member = RetirementLineup(league)[0];
            DateTime end = member.Contract.EndDate;
            var before = end.AddDays(-90);
            InvokeRetirement(league, "ProcessContractDepartures", before.AddDays(-1));
            Require(ReminderCount(league) == 0, "Renewal reminders cannot arrive before the 90-day mark.");
            InvokeRetirement(league, "ProcessContractDepartures", before);
            InvokeRetirement(league, "ProcessContractDepartures", before);
            int due = RetirementLineup(league).Length;
            Require(ReminderCount(league) == due && (int)RetireProperty(league, "UnconfirmedContractReminders") == due,
                "Each player requires a single response on the exact 90-day mark.");
            ConfirmReminderInMailbox(league, member, before);
            league.Settings.SetEmailAutoConfirmed(Email.PlayerRenewal, true);
            InvokeRetirement(league, "ProcessContractDepartures", end.AddDays(-1));
            Require(ReminderCount(league) == due * 2 && (int)RetireProperty(league, "UnconfirmedContractReminders") == due - 1,
                "The day-before reminder uses its own date and honors automatic confirmation.");
            InvokeRetirement(league, "ReplaceTrainingMember", member, member.Experience, member.Draft.Abilities, 1);
            InvokeRetirement(league, "ProcessContractDepartures", end);
            (league, _) = Reload(league, end);
            Require(ReminderCount(league) == due * 2 && (int)RetireProperty(league, "UnconfirmedContractReminders") == due - 1,
                "The two daily journals and confirmed responses must survive JSON restoration.");

            var agents = ((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", end)).Cast<object>().ToArray();
            var archived = agents.Single(item => ((Member)item.GetType().GetField("Member", Internal).GetValue(item)).Id == member.Id);
            var agent = (Member)archived.GetType().GetField("Member", Internal).GetValue(archived);
            DateTime recycle = (DateTime)archived.GetType().GetField("RecyclesOn", Internal).GetValue(archived);
            Require(agents.Length == due && agent.Id == member.Id && agent.TeamId == 0 &&
                agent.Draft.PlayerIdentity.Nickname == member.Draft.PlayerIdentity.Nickname && agent.Draft.Endurance == agent.Draft.Growth.Endurance &&
                agent.Draft.Abilities.SequenceEqual(member.Draft.Abilities) && (recycle - end).Days is >= 29 and <= 88,
                "Expiry returns the same player to the free pool with original stamina reset and lifetime.");
            bool IsInPool(DateTime day) => ((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", day)).Cast<object>().Contains(archived);
            Require(IsInPool(recycle.AddDays(-1)) && !IsInPool(recycle), "The former player recycles on the assigned original free-agent day.");
            var market = RetireProperty(league, "Recruitment");
            Require(((IEnumerable)InvokeRetirement(market, "Market", end)).Cast<object>().Count() == 5,
                "The released club players do not become publicly scouted special signings.");
        }

        private static int ReminderCount(LegacyOpeningLeague league) =>
            ((IEnumerable)RetireProperty(league, "ContractReminders")).Cast<object>().Count();

        private static void ConfirmReminderInMailbox(LegacyOpeningLeague league, Member player, DateTime before)
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var host = new GameObject("Renewal Reminder Validation", typeof(Canvas));
            try
            {
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), host.transform, false);
                InvokeRetirement(mailbox, "Awake");
                mailbox.Show(league, before);
                var sources = (IDictionary)mailbox.GetType().GetField("contractReminderGroups", Internal).GetValue(mailbox);
                var group = (LegacyOpeningMailGroup)sources[(player.Id, before.Ticks)];
                void CheckReminder(bool english, bool confirmed)
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    mailbox.Show(league, before);
                    ((RectTransform)RetireProperty(group, "Row")).GetComponent<Button>().onClick.Invoke();
                    string Label(string field) => ((Text)mailbox.GetType().GetField(field, Internal).GetValue(mailbox)).text;
                    var renew = (Button)mailbox.GetType().GetField("renewReminder", Internal).GetValue(mailbox);
                    string subject = english ? "Player contract expiring soon" : "选手合同即将结束";
                    Require((string)RetireProperty(group, "Subject") == subject &&
                        Label("reminderDetails") == subject + (english ? ". Renew it before it expires." : "，请及时完成续约。") &&
                        Label("reminderName") == player.Draft.PlayerIdentity.Nickname &&
                        Label("reminderConfirmLabel") == (confirmed ? (english ? "Confirmed" : "已确认") : (english ? "Confirm" : "确认")) &&
                        renew.GetComponentInChildren<Text>(true).text == (english ? "Renew contract" : "续签合同"),
                        "Reopening cached renewal mail must refresh the language, retaining player and acknowledgement.");
                }
                CheckReminder(true, false);
                CheckReminder(false, false);
                var paper = (RectTransform)mailbox.GetType().GetField("contractReminderPaper", Internal).GetValue(mailbox);
                int selected = 0;
                Action<Member> open = value => selected = value.Id;
                mailbox.GetType().GetEvent("ReminderRenewalRequested", Internal).GetAddMethod(true).Invoke(mailbox, new object[] { open });
                SaleButton(paper, "ButtonRenewal").onClick.Invoke();
                Require(selected == player.Id && (int)RetireProperty(league, "UnconfirmedContractReminders") == ReminderCount(league),
                    "The native renewal row must open the right player while acknowledgement remains a separate action.");
                var confirm = (Button)mailbox.GetType().GetField("confirmReminder", Internal).GetValue(mailbox);
                confirm.onClick.Invoke();
                CheckReminder(true, true);
                CheckReminder(false, true);
                Require(!confirm.interactable && (int)RetireProperty(league, "UnconfirmedContractReminders") == ReminderCount(league) - 1,
                    "Clicking confirm must acknowledge only the selected notice.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(language, previous);
                else
                    PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(host);
            }
        }

        private static void ValidateListingWarning()
        {
            var league = CreateLeague();
            SettleControlledRegularSeason(league, runnerUp: false);
            var players = RetirementLineup(league);
            string[] positions = { "Top", "Jungle", "Mid", "Adc", "Support" };
            var candidate = players.First(member => positions.Contains(member.Draft.Positions[0]) &&
                players.Count(other => other.Draft.Positions[0] == member.Draft.Positions[0]) == 1);
            float requiredAbility = 60f / (float)RetireProperty(league, "RatingMagnification");
            InvokeRetirement(league, "ReplaceTrainingMember", candidate, candidate.Experience,
                Enumerable.Repeat(requiredAbility, candidate.Draft.Abilities.Count).ToArray(), candidate.Draft.Endurance);
            var seller = RetirementLineup(league).Single(member => member.Id == candidate.Id);
            var teammate = players.First(member => member.Id != seller.Id);
            int claim = 100005 + Array.IndexOf(positions, seller.Draft.Positions[0]);
            typeof(Member).GetField("TeamClaims").SetValue(teammate, new[] { claim });
            var host = new GameObject("Listing Warning Validation", typeof(Canvas));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
                InvokeRetirement(home, "Awake");
                InvokeRetirement(home, "Show", league, league.NextSeasonStartDate);
                InvokeRetirement(home, "OpenRecruitment");
                SaleButton(home, "Open Contract Renewals").onClick.Invoke();
                var view = home.GetType().GetField("contractMarketView", Internal).GetValue(home);
                InvokeRetirement(view, "SelectRenewalMember", seller);
                SaleButton(home, "Manage Player Listing").onClick.Invoke();
                var warning = (GameObject)view.GetType().GetField("listingWarning", Internal).GetValue(view);
                var priceDialog = view.GetType().GetField("listingDialog", Internal);
                var actual = warning.transform.Find("Panel/Scroll View/Viewport/Content").GetChild(1);
                Require(warning.activeInHierarchy && priceDialog.GetValue(view) == null &&
                    actual.Find("ItemPlayer/person/nickname").GetComponent<Text>().text == teammate.Draft.PlayerIdentity.Nickname,
                    "The original warning must list the teammate whose currently satisfied primary-position claim would fail.");
                warning.transform.Find("Panel/btn/BtnCancel").GetComponent<Button>().onClick.Invoke();
                Require(!warning.activeSelf && priceDialog.GetValue(view) == null,
                    "Cancel must stop before choosing a price.");
                SaleButton(home, "Manage Player Listing").onClick.Invoke();
                warning.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
                Require(!warning.activeSelf && ((GameObject)priceDialog.GetValue(view)).activeInHierarchy,
                    "Confirm must open the native four-tier listing dialog.");

                InvokeRetirement(home, "CloseRecruitment");
                InvokeRetirement(home, "OpenRoster");
                var roster = (LegacyTeamInitView)home.GetType().GetField("roster", Internal).GetValue(home);
                InvokeRetirement(roster, "Awake");
                int slot = Array.FindIndex(RetirementLineup(league), player => player.Id == seller.Id);
                InvokeRetirement(roster, "ShowMemberDetail", slot);
                var detail = roster.GetType().GetField("playerDetail", Internal).GetValue(roster);
                var listingButton = (Button)detail.GetType().GetField("contractListingButton", Internal).GetValue(detail);
                var tip = (Text)detail.GetType().GetField("contractListingTip", Internal).GetValue(detail);
                Require(listingButton.gameObject.activeInHierarchy && listingButton.IsInteractable() && !tip.gameObject.activeSelf,
                    "The original contract section must offer the listing action for this player.");
                listingButton.onClick.Invoke();
                var marketPanel = (RectTransform)view.GetType().GetField("panel", Internal).GetValue(view);
                Require(!marketPanel.gameObject.activeSelf && warning.activeInHierarchy,
                    "The roster button opens the warning and dialog without showing the market overview.");
                warning.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
                var nativeDialog = (GameObject)priceDialog.GetValue(view);
                nativeDialog.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
                Require(tip.gameObject.activeInHierarchy && !nativeDialog.activeInHierarchy,
                    "Completing the native dialog returns to the dossier with the listing badge active.");
                listingButton.onClick.Invoke();
                var withdrawal = (GameObject)priceDialog.GetValue(view);
                withdrawal.transform.Find("Animation/btn/btnConfirm").GetComponent<Button>().onClick.Invoke();
                Require(!tip.gameObject.activeSelf, "Withdrawing the listing removes its native status badge immediately.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static void ValidateFpsSummerSales(LegacyOpeningLeague league, DateTime retirementReport)
        {
            DateTime window = league.NextSeasonStartDate;
            DateTime close = window.AddDays(30);
            Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", retirementReport) == window &&
                league.GetEnrolledLeagueId(window) == 21,
                "The managed FPS club must enter the promoted summer transfer window after retirement.");
            var schedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)InvokeRetirement(league,
                "GetDomesticFixturesOn", 21, window);
            var eligibleBuyers = schedule.SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id })
                .Select(id => league.ResolveFixtureClub(id).Id).ToHashSet();
            var roster = RetirementLineup(league);
            foreach (var member in roster.Take(4))
                Require(PostSale(league, member, window, 0), "FPS summer listings must accept an eligible signed player.");
            (league, _) = Reload(league, window);
            bool reviewed = false;
            for (DateTime day = window.AddDays(1); day <= close; day = day.AddDays(1))
            {
                InvokeRetirement(league, "AdvanceOutgoingSales", day);
                if (!reviewed)
                    reviewed = LegacyOpeningContractMarketValidation.ValidatePendingSale(league, day);
            }
            Require(reviewed, "The first FPS buyer must be visible before settlement.");
            var sold = ((IEnumerable)RetireProperty(league, "OutgoingSaleReceipts")).Cast<IEnumerable>()
                .SelectMany(batch => batch.Cast<object>()).ToArray();
            Require(sold.Length > 0 && sold.All(item => eligibleBuyers.Contains((int)SaleField(item, "buyerId"))),
                "FPS players must move to buyers in the club's registered summer league.");
            (league, _) = Reload(league, close);
            Require((int)RetireProperty(league, "UnpaidOutgoingSaleReceipts") > 0 &&
                RetirementLineup(league).All(member => sold.All(item => (int)SaleField(item, "memberId") != member.Id)),
                "Completed FPS outgoing sales and pending receipts must restore.");
            ValidateFpsSummerSeason(league, window);
        }
    }
}
