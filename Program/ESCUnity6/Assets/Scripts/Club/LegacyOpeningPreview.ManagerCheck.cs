#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        // Isolated roster for scrolling. Never persist invented appointments in a manager save.
        internal void CheckFiveAnalysts(DateTime date)
        {
            if (!league.Scouting.TrySeek(0, date))
                throw new InvalidOperationException("The starting analyst must be able to search.");
            foreach (int id in Methods.Where(m => m.Role == LegacyOpeningStaff.Role.Observer)
                         .SelectMany(m => m.Pool).Distinct())
            {
                if (IsHired(id, date))
                    continue;
                var person = Candidate(id);
                hires.Add(new LegacyOpeningStaff.Appointment(person, league.PlayerTeam.Id, date, 1, 350, 1000, 0));
                if (!league.Scouting.TrySeek(id, date))
                {
                    hires.RemoveAt(hires.Count - 1);
                    continue;
                }
                if (league.ObserversOn(date).Count() == 5)
                {
                    person.ApplyIdentity(new LegacyOpeningStaff.IdentityEdit(id, LegacyOpeningStaff.Role.Observer,
                        "Alexandria Montgomery", person.Nation, person.Portrait));
                    return;
                }
            }
            throw new InvalidOperationException("Five separate analysts are needed for both scrolling lists.");
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal void CheckRenewalMail(DateTime day)
        {
            Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.PlayerRenewal, true);
            Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.PlayerRenewal, false);
            ProcessContractReminders(day);
        }
    }
    public sealed partial class LegacyOpeningHomeView
    {
        internal Button CheckContinueButton => continueButton;

        internal Transform CheckFpsIntermission(LegacyOpeningFpsMatchResult game)
        {
            if (fpsResult != null || fpsSpectator != null || league.NextFpsSeriesMap(game.Fixture) == null)
                throw new InvalidOperationException("Expected an open series without a report.");
            LockFpsHome();
            ShowFpsMapResult(game, live: true);
            return fpsResult.transform;
        }
        internal string CheckCurrentPage => VisiblePage().ToString();

        internal void CheckHomeCounters()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var amount in new[] { cupPoints, funds, credit })
            {
                var caption = amount.transform.parent.Find("name").GetComponent<Text>();
                var a = caption.rectTransform;
                var b = amount.rectTransform;
                if (a.anchoredPosition.x + a.rect.xMax + 4 > b.anchoredPosition.x + b.rect.xMin)
                    throw new InvalidOperationException("Overlapping counter: " + caption.text);
                foreach (var label in new[] { caption, amount })
                {
                    var cached = label.cachedTextGenerator;
                    if (cached.lineCount != 1 || cached.characterCountVisible < label.text.Length)
                        throw new InvalidOperationException("Incomplete counter: " + label.text);
                }
            }
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private static void ScrollTo(RectTransform item)
        {
            var scroll = item.GetComponentInParent<ScrollRect>();
            if (scroll == null || !scroll.vertical)
                return;
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float range = scroll.content.rect.height - viewport.rect.height;
            if (range <= 0)
                return;
            var local = viewport.InverseTransformPoint(item.TransformPoint(item.rect.center));
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                (local.y - viewport.rect.center.y) / range);
        }

        private IEnumerator InspectCupClaims(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Reward Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            source.ConfirmTeam();
            var day = new DateTime(2017, 2, 17);
            require(source.QueueCupRewards(501, 1, day) && source.QueueCupRewards(14, 1, day),
                "Expected two independent settlements on the same day.");
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            yield return null;
            const string claim = "Confirm Cup Reward", next = "Next Unclaimed Cup Reward";
            require(league != null && home != null && league.CupPoints == 0 && button(claim) != null && button(next) == null,
                "The first manual settlement must open without crediting either award.");
            long balance = league.Balance;
            foreach (var wait in WaitForScreen(snapshot("FirstCupPending"))) yield return wait;
            press(claim);
            yield return null;
            require(league.CupPoints == 10 && button(claim) == null && button(next) != null,
                "Only one settled cup should expose the next letter.");
            long first = league.Balance;
            foreach (var wait in WaitForScreen(snapshot("FirstCupClaimed"))) yield return wait;
            press(next);
            yield return null;
            require(league.CupPoints == 10 && league.Balance == first && button(claim) != null && button(next) == null,
                "Opening the next statement must not pay a manual award.");
            foreach (var wait in WaitForScreen(snapshot("SecondCupPending"))) yield return wait;
            press(claim);
            yield return null;
            require(league.CupPoints == 20 && league.Balance == balance + 58000 &&
                button(claim) == null && button(next) == null, "The two statements must settle once each.");
            foreach (var wait in WaitForScreen(snapshot("BothCupsClaimed"))) yield return wait;
            press("Close Mailbox");
            yield return null;
            // Continue reads the recovery file. Only the explicit Save action may replace the manual slot.
            var latest = ReadLatestRecovery();
            require(recoverySave != null && latest?.FileName == recoverySave.FileName &&
                save.Load().Restore().League.CupPoints == 0, "Expected recovery progress beside an unchanged manual slot.");
            var (restored, savedDay) = recoverySave.Load().Restore();
            require(savedDay == day && restored.CupPoints == league.CupPoints && restored.Balance == league.Balance,
                "Both settlements must persist in the Continue slot.");
            Debug.Log("Standalone consecutive cup claims passed: paid twice, 58000 cash and 20 points after reload.");
        }

        private static LegacyOpeningLeague CreateRenewalClub(LegacyOpeningConfig config,
            LegacyOpeningLeague.ClubIdentity club, out DateTime day)
        {
            for (int seed = 1729; seed < 1745; seed++)
            {
                var state = new LegacyOpeningLeague(config, club, gameSeed: seed, unitySeed: 1729);
                state.SelectLeague(config.LeagueId);
                state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                state.ConfirmTeam();
                DateTime start = state.OpeningDate;
                if (!state.Scouting.TrySeek(0, start)) continue;
                var due = start.AddDays(state.Scouting.SeekDays);
                while (start < due)
                {
                    start = start.AddDays(1);
                    state.AdvanceManagementDay(start);
                }
                var recruitment = state.Recruitment;
                var initial = new LegacyOpeningRecruitment.Choice(3, 0, 0, 1, 1, false);
                var basic = new LegacyOpeningRecruitment.Choice(0, 0, 0, 0, 0, false);
                var candidate = recruitment.Market(start).FirstOrDefault(c =>
                    !recruitment.Quote(c, start, basic).Accepted && recruitment.Quote(c, start, initial).Accepted);
                if (candidate == null || !recruitment.TrySign(candidate, start, initial))
                    continue;
                var reserve = state.Reserves.Single();
                day = reserve.Contract.RenewalWindowStart;
                // Deliver the bids posted on the scout report day before jumping to the renewal window.
                state.SettleDueAiReserveDeals(day);
                var market = state.ContractMarket;
                if (market.RenewalBlock(reserve, day).Length != 0 || market.PatienceRemaining(reserve, day) < 2)
                    continue;
                var improved = market.QuoteRenewal(reserve, day, new LegacyOpeningRecruitment.Choice(3, 0, 0, 1, 1, true), true);
                var low = market.QuoteRenewal(reserve, day, new LegacyOpeningRecruitment.Choice(0, 0, 0, 0, 0, false), false);
                if (improved.Accepted && improved.SigningFee > 0 && state.Recruitment.CanAfford(improved) && !low.Accepted)
                    return state;
            }
            throw new InvalidOperationException("No negotiable reserve found.");
        }

        private static Button PregameListingButton(Transform card) =>
            card.GetComponentsInChildren<Button>().SingleOrDefault(b =>
                b.name == "btnSell" && b.transform.parent.name == "contractSelf");

        private IEnumerable InspectPregameListing(LegacyOpeningLeague state, DateTime negotiated,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var player = state.Reserves.Single();
            var current = state.ContractAt(player, negotiated);
            var contract = state.ContractMarket.PendingContract(player, negotiated).Value;
            var effective = contract.PayrollStartAfter(current);
            var window = state.ContractMarket.WindowsInYear(effective.Year)
                .Concat(state.ContractMarket.WindowsInYear(effective.Year + 1)).First(period => period.End >= effective);
            var day = effective < window.Start ? window.Start : effective;
            // Between seasons there is no FPS opponent to inspect. Use the starter's
            // tactical card and test the renewed player in his new role.
            if (state.GameType == LegacyOpeningConfig.Game.FPS)
                require(state.TryStartReserve(player, 2), "Register the renewed player for the summer lineup.");
            var sample = Instantiate(homePrefab, transform, false);
            sample.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            if (button("Close FPS Pregame") == null && sample.GetComponentInChildren<LegacyOpeningMobaOverview>() == null)
            {
                var nav = sample.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "pergame");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            Transform card;
            if (state.GameType == LegacyOpeningConfig.Game.MOBA)
            {
                var page = sample.GetComponentInChildren<LegacyOpeningMobaOverview>();
                ClickStandalone(page.transform.Find("UICenter/TabsBg/1 (1)").GetComponent<Button>());
                yield return null;
                var tactics = page.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Last().GetComponent<Button>();
                ScrollTo((RectTransform)row.transform);
                yield return null;
                ClickStandalone(row);
                yield return null;
                card = tactics.transform.Find("MOBA Lineup Profile");
            }
            else
            {
                press("FPS Tactic Tab");
                yield return null;
                press("FPS Starter Card 2");
                yield return null;
                card = sample.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
            }
            var roster = state.AllPlayerMembers.Select(m => m.Id).ToArray();
            int changes = 0;
            sample.CheckpointChanged += _ => changes++;
            long balance = state.Balance;
            var action = PregameListingButton(card);
            require(action != null && action.IsInteractable() && state.ActiveListing(player.Id) == null,
                "The renewed reserve can be listed when the summer window opens.");
            ScrollTo((RectTransform)action.transform);
            yield return null;
            ClickStandalone(action);
            yield return null;
            var warning = sample.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("team_member_listing_warning"));
            if (warning != null)
            {
                ClickStandalone(warning.Find("Panel/btn/BtnOK").GetComponent<Button>());
                yield return null;
            }
            var price = GameObject.Find("List Player For Transfer").transform.Find("Panel");
            ClickStandalone(price.Find("content/Buttons/2").GetComponent<Button>());
            foreach (var step in capture("PregameListing")) yield return step;
            ClickStandalone(price.Find("btn/BtnOK").GetComponent<Button>());
            yield return null;
            action = PregameListingButton(card);
            require(action != null && action.IsInteractable() && changes == 1 &&
                state.ActiveListing(player.Id)?.price == state.OutgoingListingPrice(player, 2) &&
                action.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("撤销挂牌", "Withdraw listing"),
                "Listing should return to the same player with the chosen price.");
            ScrollTo((RectTransform)action.transform);
            yield return null;
            ClickStandalone(action);
            foreach (var step in capture("PregameWithdrawal")) yield return step;
            var withdraw = GameObject.Find("Withdraw Player Listing").transform;
            ClickStandalone(withdraw.Find("Animation/btn/btnConfirm").GetComponent<Button>());
            yield return null;
            require(card.gameObject.activeInHierarchy && changes == 2 && state.ActiveListing(player.Id) == null &&
                state.Balance == balance && state.AllPlayerMembers.Select(m => m.Id).SequenceEqual(roster) &&
                state.ContractAt(player, day).Equals(contract) && !state.MobaLineupLocked,
                "A listing and withdrawal leave the signed agreement, starting five, balance and draft untouched.");

            foreach (var step in InspectPregameRelease(state, sample, day, card, player, press, button, capture, require))
                yield return step;
            Destroy(sample.gameObject);
            yield return null;
        }

        private static IEnumerable InspectPregameRelease(LegacyOpeningLeague state, LegacyOpeningHomeView sample,
            DateTime day, Transform card, LegacyOpeningLeague.LeagueMember player, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            int changes = 0;
            sample.CheckpointChanged += _ => changes++;
            for (int index = 0; index < 2; index++)
            {
                long balance = state.Balance;
                long fee = state.ContractAt(player, day).Penalty;
                int before = changes;
                var survivors = state.AllPlayerMembers.Where(member => member.Id != player.Id).Select(m => m.Id).ToArray();
                require(state.TerminationBlock(player, day).Length == 0,
                    "The selected player must have an active agreement with affordable compensation.");
                // Back out once before committing on the original confirmation panel.
                for (int attempt = index; attempt < 2; attempt++)
                {
                    var action = card.GetComponentsInChildren<Button>().Single(b =>
                        b.name == "btnTerminate" && b.transform.parent.name == "contractSelf");
                    ScrollTo((RectTransform)action.transform);
                    yield return null;
                    ClickStandalone(action);
                    yield return null;
                    var warning = sample.GetComponentsInChildren<Transform>().FirstOrDefault(t =>
                        t.name.StartsWith("team_member_listing_warning", StringComparison.Ordinal));
                    if (warning != null)
                    {
                        ClickStandalone(warning.Find("Panel/btn/BtnOK").GetComponent<Button>());
                        yield return null;
                    }
                    if (attempt == 0)
                    {
                        foreach (var frame in capture("PregameRelease")) yield return frame;
                        press("Cancel Player Termination");
                        yield return null;
                        require(card.gameObject.activeInHierarchy && state.Balance == balance && before == changes &&
                            state.AllPlayerMembers.Contains(player), "Cancelling must keep the same player and balance.");
                    }
                }
                press("Confirm Player Termination");
                yield return null;
                require(button("Confirm Player Termination") == null && changes == before + 1 &&
                    state.Balance == balance - fee && state.RecentlyTerminated(player.Id, day) &&
                    state.AllPlayerMembers.Select(m => m.Id).SequenceEqual(survivors),
                    "A confirmed termination must charge and checkpoint exactly once.");
                press("Cancel Player Termination");
                yield return null;
                require(card == null || !card.gameObject.activeInHierarchy, "Do not leave an ex-player's profile active.");
                if (index == 1)
                {
                    foreach (var frame in capture("PregameVacancy")) yield return frame;
                    require(state.NeedsStartingPlayers && button("Close Free Market") != null &&
                        button("Btn_StartMatch") == null, "Fill the missing slot before playing a match.");
                    break;
                }

                int slot = state.PlayerTeam.Members.ToList().FindIndex(m => state.TerminationBlock(m, day).Length == 0);
                require(!state.NeedsStartingPlayers && slot >= 0 && state.Reserves.Count == 0,
                    "A five-player lineup can still prepare the next game.");
                player = state.PlayerTeam.Members[slot];
                if (state.GameType == LegacyOpeningConfig.Game.FPS)
                {
                    press("FPS Tactic Tab");
                    yield return null;
                    press("FPS Starter Card " + slot);
                    yield return null;
                    card = sample.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
                }
                else
                {
                    var page = sample.GetComponentInChildren<LegacyOpeningMobaOverview>();
                    ClickStandalone(page.transform.Find("UICenter/TabsBg/1 (1)").GetComponent<Button>());
                    yield return null;
                    var tactics = page.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                    var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>()[slot].GetComponent<Button>();
                    ScrollTo((RectTransform)row.transform);
                    yield return null;
                    ClickStandalone(row);
                    yield return null;
                    card = tactics.transform.Find("MOBA Lineup Profile");
                }
                require(card.Find("Title/Text").GetComponent<Text>().text == player.Draft.PlayerIdentity.Nickname,
                    "Rebuild the lineup using current roster slots after a departure.");
            }
        }

        private static bool MatchesSignedTerms(Button manage, LegacyOpeningContracts.Terms agreement)
        {
            if (manage == null || !manage.IsInteractable()) return false;
            var readOnly = manage.transform.parent.GetComponentsInChildren<Dropdown>(true)
                .Where(menu => menu.name.StartsWith("Player Clause ", StringComparison.Ordinal)).OrderBy(menu => menu.name).ToArray();
            return readOnly.Length == 7 && readOnly.All(menu => !menu.IsInteractable() && menu.options.Count == 1) &&
                readOnly[0].captionText.text == (agreement.IsStarting ? LegacyTitleGameSettings.Localize("首发", "Starter") :
                    LegacyTitleGameSettings.Localize("替补", "Bench")) &&
                readOnly[1].captionText.text == LegacyTitleGameSettings.FormatMoney(agreement.MonthlySalary) &&
                readOnly[2].captionText.text == LegacyTitleGameSettings.FormatContractSeasons(agreement.Seasons) &&
                readOnly[3].captionText.text == LegacyTitleGameSettings.FormatMoney(agreement.Penalty) &&
                readOnly[4].captionText.text == LegacyTitleGameSettings.FormatDate(agreement.StartDate) &&
                readOnly[5].captionText.text == LegacyTitleGameSettings.FormatMoney(agreement.MatchBonus) &&
                readOnly[6].captionText.text == LegacyTitleGameSettings.FormatMoney(agreement.SeasonBonus);
        }

        private static IEnumerable InspectContractHelp(Dropdown field, Action<bool, string> require, Func<string, IEnumerable> capture)
        {
            var icon = field.GetComponentInParent<ScrollRect>().transform.Find("salaryterm/i").GetComponent<LegacyOpeningTrainingHint>();
            var pointer = LetterPointer(icon, require);
            ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("ContractHelp")) yield return step;
            var popup = GameObject.Find("Player Contract Hint");
            var text = popup.transform.Find("content/content").GetComponent<Text>();
            require(text.text.Contains(LegacyTitleGameSettings.English ? "After a refusal" : "报价被拒") &&
                text.cachedTextGenerator.characterCountVisible >= text.text.Length && !text.canvasRenderer.cull,
                "The contract terms hint must explain how to compare refused options.");
            ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!popup.activeSelf, "The terms hint must close on exit.");
        }

        private static void CheckPlayerReactions(Func<int, Dropdown> menu, Action<bool, string> require,
            LegacyOpeningRecruitment.Choice? refused)
        {
            for (int i = 0; i < 7; i++)
            {
                var field = menu(i);
                int tried = refused?.Option(i) ?? -1;
                var face = field.transform.Find("Image (1)").GetComponent<Image>();
                require(field.options.Select((option, index) => (option.image != null) == (index == tried)).All(ok => ok) &&
                    face.gameObject.activeSelf == (field.value == tried) && face.sprite == field.options[field.value].image,
                    $"Clause {i} must keep feedback only beside previously offered options.");
            }
        }

        private IEnumerator InspectRenewalTerms(string phase, Action<string> press, Func<string, Button> button,
            Action<bool, string> require, Func<string, IEnumerable> capture, Func<int, Dropdown> menu, Func<int, int, IEnumerable> set)
        {
            var reserve = league.Reserves.Single();
            var day = home.CurrentDate;
            long cash = league.Balance;
            var market = league.ContractMarket;
            int attempts = market.PatienceRemaining(reserve, day);
            var previous = league.ContractAt(reserve, day);
            bool fromRelations = phase is "MobaRelationRenew" or "FpsRelationRenew";
            IEnumerable OpenFromRelations()
            {
                var side = GameObject.Find("Relation Sidebar");
                require(side != null && side.transform.Find("Title/Relation Member Name").GetComponent<Text>().text ==
                    LegacyOpeningCommunicationView.MemberName(reserve), "Renewal must preserve the same profile.");
                var action = side.GetComponentsInChildren<Button>().Single(b =>
                    b.name == "btnRenewal" && b.transform.parent.name == "contractSelf");
                ScrollTo((RectTransform)action.transform);
                yield return null;
                ClickStandalone(action);
            }
            Text ReminderMessage() => button("ButtonRenewal").transform.parent.parent.parent.Find("msg").GetComponent<Text>();
            if (fromRelations)
            {
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                    n.name == "teamrelationmanager").GetComponentInChildren<Button>());
                yield return null;
                int index = league.AllPlayerMembers.Select(member => member.Id).ToList().IndexOf(reserve.Id);
                press("Team Relation Member " + index);
                foreach (var step in capture("Reserve")) yield return step;
                foreach (var step in OpenFromRelations()) yield return step;
            }
            else if (phase == "PlayerRenew")
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                // The inbox reparents visible rows under a shared date group, leaving their original owners inactive.
                var notice = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .SingleOrDefault(group => group.name == "Contract Renewal Reminder" &&
                        group.Row != null && group.Row.gameObject.activeInHierarchy);
                require(notice != null, "The 90-day renewal reminder must be visible in today's mail.");
                ScrollTo(notice.Row);
                yield return null;
                ClickStandalone(notice.Row.GetComponent<Button>());
                foreach (var step in capture("Reminder")) yield return step;
                press("ButtonRenewal");
            }
            else
            {
                foreach (string step in new[] { "Browse Rival Clubs", "Open Free Market", "Open Contract Renewals", "Next Expiring Contract" })
                {
                    press(step);
                    yield return null;
                }
                foreach (var step in capture("Reserve")) yield return step;
                press("Submit Renewal Offer");
            }
            foreach (var step in capture("Opened")) yield return step;
            if (phase == "PlayerRenew")
            {
                press("Open Renewal Management");
                yield return null;
                require(button("Cancel Player Contract") == null && button("Submit Renewal Offer").IsInteractable(),
                    "The reminder can explicitly open renewal management.");
                press("Close Contract Market");
                yield return null;
                press("ButtonRenewal");
                yield return null;
            }
            var claims = home.GetComponentsInChildren<RectTransform>()
                .Where(r => r.name.StartsWith("Player Claim ")).ToArray();
            for (int i = 0; i < claims.Length; i++)
                for (int j = 0; j < i; j++)
                    require(!RectTransformUtility.CalculateRelativeRectTransformBounds(claims[i].parent, claims[i])
                        .Intersects(RectTransformUtility.CalculateRelativeRectTransformBounds(claims[i].parent, claims[j])),
                        "Translated renewal requirements overlap.");
            press("Renewal Player Ability");
            foreach (var step in capture("Ability")) yield return step;
            press("Renewal Player Overview");
            yield return null;
            press("Hide Contract Profile");
            yield return null;
            press("Show Contract Profile");
            yield return null;
            press("Toggle Player Claims");
            yield return null;
            foreach (var step in InspectContractHelp(menu(0), require, capture)) yield return step;
            CheckPlayerReactions(menu, require, null);
            var low = new LegacyOpeningRecruitment.Choice(0, 0, 0, 0, 0, false);
            for (int i = 0; i < 7; i++)
                foreach (var step in set(i, low.Option(i))) yield return step;
            press("Send Player Terms");
            foreach (var step in capture("Refused")) yield return step;
            require(market.PatienceRemaining(reserve, day) == attempts - 1 && league.Balance == cash &&
                !market.PendingContract(reserve, day).HasValue, "Renewal refusal must only use one attempt.");
            press("Review Player Refusal");
            foreach (var step in capture("Opinions")) yield return step;
            CheckPlayerReactions(menu, require, low);
            press("Cancel Player Contract");
            yield return null;
            var rejected = recoverySave.Load().Restore().League;
            var other = rejected.Reserves.Single();
            require(rejected.ContractMarket.PatienceRemaining(other, day) == attempts - 1 &&
                rejected.ContractMarket.LastRefusal(other, day).HasValue && rejected.Balance == cash,
                "Recovery lost a renewal refusal.");
            if (fromRelations || phase == "PlayerRenew")
            {
                require(button("Close Contract Market") == null, "Closing renewal must return directly to its source.");
                if (fromRelations)
                {
                    foreach (var step in OpenFromRelations()) yield return step;
                }
                else press("ButtonRenewal");
            }
            else press("Submit Renewal Offer");
            yield return null;
            press("Toggle Player Claims");
            yield return null;
            require(Enumerable.Range(0, 7).All(i => menu(i).value == low.Option(i)), "Reopening lost the refused renewal.");
            var improved = new LegacyOpeningRecruitment.Choice(3, 0, 0, 1, 1, true);
            var quote = market.QuoteRenewal(reserve, day, improved, true);
            for (int i = 0; i < 7; i++)
                foreach (var step in set(i, improved.Option(i))) yield return step;
            CheckPlayerReactions(menu, require, low);
            foreach (var step in capture("Terms")) yield return step;
            var sidebar = button("Renewal Player Ability").GetComponentInParent<ScrollRect>();
            var club = sidebar.content.Find("contract/contractSelf/clubicon/Name").GetComponent<Graphic>();
            ScrollTo(club.rectTransform);
            yield return null;
            float position = sidebar.verticalNormalizedPosition;
            foreach (var step in InspectClubLink(club, league.PlayerTeam.Id, press, button, capture, require, "RenewalClub"))
                yield return step;
            foreach (var step in capture("RenewalClubReturn")) yield return step;
            require(Mathf.Abs(sidebar.verticalNormalizedPosition - position) < .01f &&
                Enumerable.Range(0, 7).All(i => menu(i).value == improved.Option(i)) &&
                market.PatienceRemaining(reserve, day) == attempts - 1 && !market.PendingContract(reserve, day).HasValue &&
                league.Balance == cash && button("Send Player Terms").IsInteractable(),
                "Returning from the current club must preserve the edited offer, scroll position, patience and balance.");
            CheckPlayerReactions(menu, require, low);
            press("Send Player Terms");
            foreach (var step in capture("Accepted")) yield return step;
            var clubLink = club.GetComponent<Button>();
            clubLink.onClick.Invoke(); // A queued click must not replace the decision with the team page.
            require(button("Confirm Player Terms")?.IsInteractable() == true && league.Balance == cash &&
                button("Close Team Home") == null && !market.PendingContract(reserve, day).HasValue,
                "An accepted renewal needs a final signature.");
            press("Confirm Player Terms");
            foreach (var step in capture("Payment")) yield return step;
            var pane = button("Confirm Renewal Payment").transform.parent;
            var charges = pane.Find("detailMultiple/Scroll View/Viewport/Content");
            var warning = charges.Find("Renewal Cancellation Warning").GetComponent<Text>();
            var debit = LegacyTitleGameSettings.FormatMoney(-quote.SigningFee);
            require(league.Balance == cash && !market.PendingContract(reserve, day).HasValue &&
                button("Confirm Player Terms") == null && !button("Cancel Player Contract").IsInteractable() &&
                !clubLink.IsInteractable() && !button("Renewal Player Ability").IsInteractable() &&
                !button("Close Contract Market").IsInteractable() &&
                charges.Find("detailDouble/cost").GetComponent<Text>().text == debit &&
                charges.Find("Renewal Transfer Fee/cost").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(0) &&
                pane.Find("total/cost").GetComponent<Text>().text == debit &&
                pane.Find("current/finance").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(cash) &&
                warning.text.Contains("15") && warning.cachedTextGenerator.characterCountVisible >= warning.text.Length &&
                !warning.canvasRenderer.cull, "Check the fee, zero transfer cost, available cash and cancellation warning before signing.");
            press("Confirm Renewal Payment");
            foreach (var step in capture("Signed")) yield return step;
            bool Valid(LegacyOpeningLeague state)
            {
                var player = state.Reserves.Single();
                var active = state.ContractAt(player, day);
                var deal = state.ContractMarket.PendingContract(player, day);
                return player.Id == reserve.Id && state.Balance == cash - quote.SigningFee && deal.HasValue &&
                    !active.IsStarting && active.EndDate == previous.EndDate && active.MonthlySalary == previous.MonthlySalary &&
                    deal.Value.IsStarting && deal.Value.StartDate == quote.Terms.StartDate &&
                    deal.Value.EndDate == quote.Terms.EndDate && deal.Value.MonthlySalary == quote.Terms.MonthlySalary &&
                    deal.Value.MatchBonus == quote.Terms.MatchBonus && deal.Value.SeasonBonus == quote.Terms.SeasonBonus;
            }
            var (restored, savedDay) = recoverySave.Load().Restore();
            require(savedDay == day && Valid(league) && Valid(restored),
                "Renewal must retain the current bench and contract, charge once and save the next starter deal.");
            if (fromRelations)
            {
                require(button("Close Contract Market") == null, "Signing must return directly to the relationship graph.");
                foreach (var step in capture("Return")) yield return step;
                var side = GameObject.Find("Relation Sidebar");
                require(side != null && side.transform.Find("Title/Relation Member Name").GetComponent<Text>().text ==
                    LegacyOpeningCommunicationView.MemberName(reserve) && button("Close Team Relations") != null &&
                    Valid(league), "Return to the same player with one signed renewal.");
                foreach (var step in OpenFromRelations()) yield return step;
                foreach (var step in capture("NextDeal")) yield return step;
                var next = market.PendingContract(reserve, day).Value;
                require(MatchesSignedTerms(button("Manage Signed Contract"), next) &&
                    button("Send Player Terms") == null && !button("Close Contract Market").IsInteractable() &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Renewal Schedule").text.Contains(
                        LegacyTitleGameSettings.FormatDate(next.PayrollStartAfter(previous))) && Valid(league),
                    "Check the newly signed deal and actual payroll date without replacing the current contract.");
                press("Manage Signed Contract");
                yield return null;
                press("Toggle Current Contract");
                foreach (var step in capture("CurrentRow")) yield return step;
                press("Review Signed Contract");
                foreach (var step in capture("CurrentDeal")) yield return step;
                require(MatchesSignedTerms(button("Manage Signed Contract"), previous) &&
                    button("Send Player Terms") == null && Valid(league),
                    "The existing bench deal must still be available from its portrait.");
                press("Cancel Player Contract");
                yield return null;
                press("Toggle Current Contract");
                yield return null;
                press("Review Signed Contract");
                foreach (var step in capture("NextAgain")) yield return step;
                require(MatchesSignedTerms(button("Manage Signed Contract"), next) && Valid(league),
                    "Return to the future deal with no second fee or change to the active roster.");
                press("Cancel Player Contract");
                yield return null;
                press("Close Contract Market");
                foreach (var step in capture("Reviewed")) yield return step;
                require(button("Close Contract Market") == null && button("Close Team Relations") != null &&
                    side.transform.Find("Title/Relation Member Name").GetComponent<Text>().text ==
                    LegacyOpeningCommunicationView.MemberName(reserve) && Valid(league) && Valid(recoverySave.Load().Restore().League),
                    "Reading both signed agreements should return to the same reserve and keep a single renewal.");
            }
            if (phase == "PlayerRenew")
            {
                require(button("Close Contract Market") == null && button("ButtonRenewal") != null &&
                    ReminderMessage().text.Contains(LegacyTitleGameSettings.FormatDate(quote.Terms.EndDate)),
                    "Signing must refresh the same reminder and show the new expiry.");
                press("ButtonRenewal");
                yield return null;
                require(button("Cancel Player Contract") == null && !button("Submit Renewal Offer").IsInteractable() &&
                    Valid(league), "A signed reminder may be inspected but cannot offer or charge twice.");
                // Use the earlier refusal checkpoint for an independent cancellation in the market.
                press("Close Contract Market");
                yield return null;
                league = rejected;
                home.Show(league, day);
                yield return null;
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "scouting")
                    .GetComponentInChildren<Button>());
                yield return null;
                foreach (var step in new[] { "Browse Rival Clubs", "Open Free Market", "Open Contract Renewals", "Next Expiring Contract",
                    "Next Renewal Clause 0", "Next Renewal Clause 1", "Next Renewal Clause 1", "Next Renewal Clause 1",
                    "Next Renewal Clause 4", "Next Renewal Clause 5", "Submit Renewal Offer", "Send Player Terms",
                    "Confirm Player Terms" })
                {
                    press(step);
                    yield return null;
                }
                press("Cancel Renewal Payment");
                foreach (var step in capture("Cancelled")) yield return step;
                press("Acknowledge Cancelled Renewal");
                foreach (var step in capture("Paused")) yield return step;
                var cancelled = recoverySave.Load().Restore().League;
                var player = cancelled.Reserves.Single();
                var reopen = day.AddDays(15);
                var form = button("Send Player Terms").transform.parent;
                var status = form.Find("Player/attitude/communicate/msg").GetComponent<Text>();
                var opinions = cancelled.Recruitment.Rules.KnownReactions(player.Draft, improved, new[] { improved });
                require(cancelled.Balance == cash && cancelled.ContractMarket.PendingContract(player, day) == null &&
                    cancelled.ContractMarket.PatienceRemaining(player, day) == attempts - 1 &&
                    cancelled.ContractMarket.RenewalPausedUntil(player, day.AddDays(14)) == reopen &&
                    !cancelled.ContractMarket.RenewalPausedUntil(player, reopen).HasValue &&
                    !button("Submit Renewal Offer").IsInteractable() && !button("Send Player Terms").IsInteractable() &&
                    status.text.Contains(LegacyTitleGameSettings.FormatDate(reopen)) &&
                    status.cachedTextGenerator.characterCountVisible >= status.text.Length && !status.canvasRenderer.cull &&
                    form.Find("Fee/TotalFee").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(quote.SigningFee) &&
                    Enumerable.Range(0, 7).All(i => !menu(i).IsInteractable() && menu(i).value == improved.Option(i) &&
                        menu(i).transform.Find("Image (1)").gameObject.activeInHierarchy &&
                        menu(i).transform.Find("Image (1)").GetComponent<Image>().sprite == LegacyPlayerOfferReactions.Face(opinions[i].Value)),
                    "Declining payment must preserve the original offer, every reaction and the exact 15-day pause.");
                press("Renewal Player Ability");
                foreach (var step in capture("PausedAbility")) yield return step;
                press("Renewal Player Overview");
                yield return null;
                press("Cancel Player Contract");
                yield return null;
                require(button("Cancel Player Contract") == null && button("Close Contract Market").IsInteractable() &&
                    !button("Submit Renewal Offer").IsInteractable() && league.Balance == cash,
                    "Market renewals return to the selected player, still paused and unpaid.");
            }
            Debug.Log($"Standalone renewal passed: {phase}, {reserve.Draft.PlayerIdentity.Nickname}, patience {attempts}, fee {quote.SigningFee}.");
        }
        private IEnumerator InspectPlayerTerms(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var market = league.Recruitment;
            long cash = league.Balance;
            var day = home.CurrentDate;
            int roster = league.AllPlayerMembers.Count();
            LegacyOpeningRecruitment.Candidate candidate = null;
            string nickname = "";
            bool fromLetter = phase is "MobaScoutMail" or "FpsScoutMail";
            Button OfferButton() => fromLetter
                ? GameObject.Find("Scout Mail Candidate " + candidate.Sequence).transform.Find("signbtn").GetComponent<Button>()
                : home.GetComponentsInChildren<Button>().Single(b =>
                    b.name == "Negotiate Free Agent" && b.transform.parent.Find("nickName").GetComponent<Text>().text == nickname);
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            Dropdown Menu(int index) => home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Player Clause " + index);
            IEnumerable Set(int index, int value)
            {
                var field = Menu(index);
                if (field.value == value) yield break;
                ClickStandalone(field);
                yield return null;
                foreach (var step in Capture("Field" + index + "Option" + value)) yield return step;
                var rows = field.GetComponentsInChildren<Toggle>();
                require(rows.Length == field.options.Count && rows.Select((row, option) =>
                {
                    var icon = row.transform.Find("Player Option Reaction").GetComponent<Image>();
                    return !icon.raycastTarget && icon.sprite == field.options[option].image &&
                        icon.isActiveAndEnabled == (icon.sprite != null);
                }).All(ok => ok), $"Clause {index} must show each tried option in the open menu.");
                ClickStandalone(rows[value]);
                for (int i = 0; i < 40 && field.transform.Find("Dropdown List") != null; i++) yield return null;
                require(field.value == value, $"Clause {index} should be at {value}.");
            }

            if (phase is "PlayerRenew" or "FpsRenew" or "MobaRelationRenew" or "FpsRelationRenew")
            {
                var renewal = InspectRenewalTerms(phase, press, button, require, Capture, Menu, Set);
                while (renewal.MoveNext()) yield return renewal.Current;
                yield break;
            }
            if (!fromLetter)
            {
                var beforePlan = league.PlayerTeam.Members.ToArray();
                int planPoints = league.CupPoints;
                var freeRow = home.GetComponentsInChildren<Button>().First(b => b.name == "Free Agent");
                var freeScroll = freeRow.GetComponentInParent<ScrollRect>();
                freeScroll.StopMovement();
                freeScroll.verticalNormalizedPosition = 1;
                yield return null;
                var agentName = freeRow.transform.Find("nickName").GetComponent<Text>().text;
                ClickStandalone(freeRow);
                foreach (var step in Capture("Options")) yield return step;
                press("Free Agent Squad Options");
                foreach (var step in Capture("Squad")) yield return step;
                var teamPanel = GameObject.Find("Signed Reserves").transform;
                var portraits = teamPanel.GetComponentsInChildren<LegacyRosterFaceView>();
                require(portraits.Length == beforePlan.Length && portraits.All(p =>
                {
                    var rowRect = (RectTransform)p.transform.parent;
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rowRect, p.transform);
                    return bounds.min.y >= rowRect.rect.yMin - 1 && bounds.max.y <= rowRect.rect.yMax + 1 &&
                        bounds.max.x < rowRect.rect.xMin + 45;
                }), "Starter portraits must stay inside their own rows and clear the nation flags.");
                var salaryMenu = home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Squad Clause 0");
                var salaryText = salaryMenu.captionText.text;
                int nextSalary = (salaryMenu.value + 1) % salaryMenu.options.Count;
                ClickStandalone(salaryMenu);
                foreach (var step in Capture("SquadSalary")) yield return step;
                ClickStandalone(salaryMenu.GetComponentsInChildren<Toggle>().ElementAt(nextSalary));
                for (int i = 0; i < 40 && salaryMenu.transform.Find("Dropdown List") != null; i++) yield return null;
                require(salaryMenu.value == nextSalary && salaryMenu.captionText.text != salaryText &&
                    !button("Confirm Free Agent Signing").IsInteractable() && league.Balance == cash,
                    "Choosing the next salary must update the offer without signing it.");
                press("Previous Clause 0");
                yield return null;
                require(salaryMenu.captionText.text == salaryText, "The menu and its step buttons must edit one offer.");
                press("Plan Free Agent Placement");
                foreach (var step in Capture("Plan")) yield return step;
                var incoming = GameObject.Find("Incoming Reserve Card").transform;
                require(incoming.Find("Name").GetComponent<Text>().text == agentName &&
                    !incoming.Find("Overall").gameObject.activeSelf && button("Compare Reserve Slot 0") == null,
                    "A free agent can plan a position without a contracted player's rating or comparison controls.");
                press("Plan Free Agent Slot 2");
                foreach (var step in Capture("Planned")) yield return step;
                string Summary() => home.GetComponentsInChildren<Text>().Single(t => t.name == "Signing Summary").text;
                string replaced = beforePlan[2].Draft.PlayerIdentity.Nickname;
                require(Summary().Contains(replaced), "Show the outgoing starter before signing.");
                press("Plan Free Agent Placement");
                yield return null;
                press("Plan Free Agent Bench");
                foreach (var step in Capture("Bench")) yield return step;
                require(!Summary().Contains(replaced) && beforePlan.SequenceEqual(league.PlayerTeam.Members) &&
                    league.Balance == cash && league.CupPoints == planPoints &&
                    league.AllPlayerMembers.Count() == roster,
                    "Returning to the bench must clear the plan without signing, charging or changing the team.");
                press("Free Market Tab");
                yield return null;
                if (phase == "PlayerTerms")
                {
                    var unpaid = new LegacyOpeningRecruitment.Choice(0, 0, 0, 1, 0, false, 0);
                    candidate = market.Market(day).First(c => !c.ScoutKnowledge.HasValue && market.Quote(c, day, unpaid).Accepted);
                    nickname = candidate.Player.PlayerIdentity.Nickname;
                    int chances = market.OffersLeft(candidate, day);
                    ScrollTo((RectTransform)OfferButton().transform.parent);
                    yield return null;
                    ClickStandalone(OfferButton());
                    yield return null;
                    press("Toggle Player Claims");
                    yield return null;
                    for (int i = 0; i < 7; i++)
                        foreach (var step in Set(i, unpaid.Option(i))) yield return step;
                    press("Send Player Terms");
                    yield return null;
                    press("Confirm Player Terms");
                    yield return null;
                    var stalePayment = button("Confirm Free Signing Payment");
                    press("Cancel Free Signing Payment");
                    foreach (var step in Capture("CancelledPayment")) yield return step;
                    stalePayment.onClick.Invoke();
                    require(button("Acknowledge Cancelled Signing") != null && league.Balance == cash &&
                        !market.WasSigned(candidate) && market.OffersLeft(candidate, day) == chances &&
                        !market.TrySubmitOffer(candidate, day, unpaid) && !market.TrySign(candidate, day, unpaid),
                        "Cancelling payment blocks another negotiation without charging, hiring or consuming patience.");
                    press("Acknowledge Cancelled Signing");
                    yield return null;
                    press("Cancel Player Contract");
                    yield return null;
                    ClickStandalone(OfferButton());
                    foreach (var step in Capture("PausedSigning")) yield return step;
                    require(!button("Send Player Terms").IsInteractable() && Enumerable.Range(0, 7).All(i =>
                        !Menu(i).IsInteractable() && Menu(i).value == unpaid.Option(i)),
                        "Keep the cancelled offer visible without reopening negotiations.");
                    press("Cancel Player Contract");
                    yield return null;
                    var paused = recoverySave.Load().Restore().League;
                    var saved = paused.Recruitment.Market(day).Single(c => c.Sequence == candidate.Sequence);
                    require(paused.Balance == cash && !paused.Recruitment.WasSigned(saved) &&
                        paused.Recruitment.OffersLeft(saved, day) == chances &&
                        paused.ContractMarket.PausedSigning(saved, day.AddDays(14))?.Resume == day.AddDays(15) &&
                        !paused.ContractMarket.PausedSigning(saved, day.AddDays(15)).HasValue,
                        "The original fifteen daily ticks survive reload independently of refusal patience.");
                }
                press("Toggle Scout Candidates");
                yield return null;
            }
            var sizes = market.Rules.Choices;
            var options = new int[7];
            LegacyOpeningRecruitment.Choice? refused = null, accepted = null;
            long fee = 0;
            bool FindExamples(int clause)
            {
                if (clause < options.Length)
                {
                    int length = clause == 0 ? 2 : sizes[clause - 1].Length;
                    for (int option = 0; option < length; option++)
                    {
                        options[clause] = option;
                        if (FindExamples(clause + 1)) return true;
                    }
                    return false;
                }
                var choice = new LegacyOpeningRecruitment.Choice(options[1], options[2], options[3],
                    options[4], options[5], options[0] == 0, options[6]);
                var quote = market.Quote(candidate, day, choice);
                if (market.CanAfford(quote))
                {
                    if (!quote.Accepted) refused ??= choice;
                    else if (quote.SigningFee > 0)
                    {
                        accepted = choice;
                        fee = quote.SigningFee;
                    }
                }
                return accepted.HasValue && refused.HasValue;
            }
            var candidates = fromLetter
                ? league.Scouting.SeekResults(league.Scouting.VisibleSeeks(day).Single())
                : market.Market(day).AsEnumerable();
            void SelectNegotiable()
            {
                accepted = refused = null;
                foreach (var prospect in candidates.Where(c => c.ScoutKnowledge.HasValue && market.OffersLeft(c, day) > 0)
                    .OrderBy(c => phase == "FpsTerms" ? market.OffersLeft(c, day) : -market.OffersLeft(c, day)))
                {
                    candidate = prospect;
                    refused = accepted = null;
                    if (FindExamples(0)) break;
                }
                require(candidate != null && accepted.HasValue && refused.HasValue,
                    "The scouting report needs a player with affordable terms for both outcomes.");
                nickname = candidate.Player.PlayerIdentity.Nickname;
            }
            SelectNegotiable();
            int patience = market.OffersLeft(candidate, day);
            ClickStandalone(OfferButton());
            foreach (var step in Capture("Opened")) yield return step;
            foreach (var step in InspectContractHelp(Menu(0), require, Capture)) yield return step;
            CheckPlayerReactions(Menu, require, null);
            press("Toggle Player Claims");
            yield return null;
            for (int i = 0; i < 7; i++)
                foreach (var step in Set(i, refused.Value.Option(i))) yield return step;
            press("Send Player Terms");
            foreach (var step in Capture("Refused")) yield return step;
            require(market.OffersLeft(candidate, day) == patience - 1 && league.Balance == cash &&
                league.AllPlayerMembers.Count() == roster, "A refusal spends exactly one chance and no money.");
            press("Review Player Refusal");
            foreach (var step in Capture("Opinions")) yield return step;
            CheckPlayerReactions(Menu, require, refused);
            press("Cancel Player Contract");
            yield return null;
            bool exhausted = patience == 1;
            if (exhausted)
            {
                require(!OfferButton().IsInteractable(), "An exhausted candidate must not accept a second offer.");
                foreach (var step in Capture("NoChances")) yield return step;
                var rejected = candidate;
                var afterRefusal = recoverySave.Load().Restore().League;
                var savedCandidate = afterRefusal.Recruitment.Market(day).Single(c => c.Sequence == rejected.Sequence);
                require(afterRefusal.Recruitment.OffersLeft(savedCandidate, day) == 0 && afterRefusal.Balance == cash,
                    "An exhausted prospect must stay exhausted after loading.");
                if (fromLetter)
                {
                    SelectNegotiable();
                    require(candidate != rejected, "A second contract must come from a different row in this letter.");
                }
                else
                {
                    press("Compare Free Agents");
                    yield return null;
                    var exhaustedRow = button("Compare Candidate " + rejected.Sequence);
                    ClickStandalone(exhaustedRow.transform.Find("signbtn").GetComponent<Button>());
                    foreach (var step in Capture("CompareExhausted")) yield return step;
                    require(!button("Send Player Terms").IsInteractable() &&
                        Enumerable.Range(0, 7).All(i => !Menu(i).IsInteractable()),
                        "An exhausted comparison opens the contract for review only.");
                    press("Cancel Player Contract");
                    yield return null;
                    require(market.OffersLeft(rejected, day) == 0 && league.Balance == cash &&
                        !OfferButton().IsInteractable(), "Reviewing a refusal cannot restore a chance.");
                    press("Toggle Scout Candidates");
                    yield return null;
                    candidate = market.Market(day).First(c => !c.ScoutKnowledge.HasValue &&
                        !league.ContractMarket.PausedSigning(c, day).HasValue);
                    nickname = candidate.Player.PlayerIdentity.Nickname;
                    accepted = new LegacyOpeningRecruitment.Choice(0, 0, 0, 1, 0, false, 0);
                    var signing = market.Quote(candidate, day, accepted.Value);
                    fee = signing.SigningFee;
                    require(signing.Accepted && fee > 0 && market.CanAfford(signing),
                        "The next player needs a payable signing fee.");
                }
            }
            ClickStandalone(OfferButton());
            yield return null;
            press("Toggle Player Claims");
            yield return null;
            require(exhausted || Enumerable.Range(0, 7).All(i => Menu(i).value == refused.Value.Option(i)),
                "Reopening must restore the seven last refused terms.");
            for (int i = 0; i < 7; i++)
                foreach (var step in Set(i, accepted.Value.Option(i))) yield return step;
            CheckPlayerReactions(Menu, require, exhausted ? null : refused);
            press("Send Player Terms");
            foreach (var step in Capture("Accepted")) yield return step;
            require(button("Confirm Player Terms")?.IsInteractable() == true && league.Balance == cash &&
                !market.WasSigned(candidate), "An accepted offer still requires confirmation.");
            bool replyRequired = league.MandatoryClubMailPending;
            int unreadBeforeSigning = league.UnreadMailCount;
            press("Confirm Player Terms");
            foreach (var step in Capture("Payment")) yield return step;
            var pay = button("Confirm Free Signing Payment");
            var pane = pay.transform.parent;
            var charges = pane.Find("detailMultiple/Scroll View/Viewport/Content");
            var warning = charges.Find("Free Signing Cancellation Warning").GetComponent<Text>();
            string signingDebit = LegacyTitleGameSettings.FormatMoney(-fee);
            require(league.Balance == cash && !market.WasSigned(candidate) && button("Confirm Player Terms") == null &&
                !button("Cancel Player Contract").IsInteractable() && button("Cancel Free Signing Payment").IsInteractable() &&
                charges.Find("detailDouble/cost").GetComponent<Text>().text == signingDebit &&
                charges.Find("Free Signing Transfer Fee/cost").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(0) &&
                pane.Find("total/cost").GetComponent<Text>().text == signingDebit &&
                pane.Find("current/finance").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(cash) &&
                warning.text.Contains("15") && warning.cachedTextGenerator.characterCountVisible >= warning.text.Length &&
                !warning.canvasRenderer.cull, "Review both fees and the cancellation delay before paying.");
            press("Confirm Free Signing Payment");
            pay.onClick.Invoke();
            foreach (var step in Capture("Signed")) yield return step;
            int id = league.RecruitedMemberId(candidate.Sequence);
            var signed = league.AllPlayerMembers.Single(m => m.Id == id);
            var quote = market.Quote(candidate, day, accepted.Value);
            require(market.WasSigned(candidate) && league.AllPlayerMembers.Count() == roster + 1 &&
                signed.Contract.MonthlySalary == quote.Terms.MonthlySalary && signed.Contract.EndDate == quote.Terms.EndDate &&
                signed.Contract.MatchBonus == quote.Terms.MatchBonus && signed.Contract.SeasonBonus == quote.Terms.SeasonBonus &&
                signed.Contract.IsStarting == accepted.Value.Starter && signed.Contract.Penalty == quote.Terms.Penalty &&
                league.Balance == cash - fee && button("Send Player Terms") == null,
                "Confirm once, charge once, respect all seven clauses and close.");
            var (restored, savedDay) = recoverySave.Load().Restore();
            require(savedDay == day && restored.Balance == league.Balance &&
                restored.AllPlayerMembers.Count(m => m.Id == id) == 1 && restored.Recruitment.WasSigned(candidate),
                "Recovery must contain the paid contract exactly once.");
            if (phase == "PlayerTerms")
            {
                // Rebuild a pre-cancellation checkpoint in memory. Its refusal and paid signing
                // must still replay independently, without introducing a pause or another debit.
                var oldLog = recoverySave.Load();
                var cancellation = oldLog.contractMarket.Single(entry => (int)entry.operation == 5);
                oldLog.contractMarket = oldLog.contractMarket.Where(entry => (int)entry.operation < 5).ToArray();
                var original = oldLog.Restore().League;
                var applicant = original.Recruitment.Market(day).Single(c => original.RecruitedMemberId(c.Sequence) == cancellation.memberId);
                require(!original.ContractMarket.PausedSigning(applicant, day).HasValue &&
                    restored.ContractMarket.PausedSigning(applicant, day)?.Resume == day.AddDays(15) &&
                    original.Balance == cash - fee && original.Recruitment.WasSigned(candidate) &&
                    original.AllPlayerMembers.Count(m => m.Id == id) == 1,
                    "Old journals retain exactly one paid signing without inventing a cancellation.");
            }
            if (fromLetter && nickname == "Scout27")
            {
                var older = recoverySave.Load();
                int slot = Array.FindIndex(older.recruitment, e => e.candidate == candidate.Sequence && !e.refused);
                require(slot >= 0 && older.recruitment[slot].hasReceiptName && older.recruitment[slot].receiptName == nickname &&
                    older.financeLedger.entries.Any(e => e.title == "签约自由选手 · " + nickname && e.amount == -fee),
                    "Keep the name on the actual signing receipt.");
                older.recruitment[slot].hasReceiptName = false;
                older.recruitment[slot].receiptName = null;
                var migrated = older.Restore().League;
                require(migrated.Balance == cash - fee && migrated.AllPlayerMembers.Single(m => m.Id == id)
                    .Draft.PlayerIdentity.Nickname == nickname, "Read an older edited signing without duplicating the fee.");
                var people = migrated.EditableRoster(null, null).ToArray();
                var edits = people.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
                int position = Array.FindIndex(people, m => m.Id == id);
                var before = people[position].Draft.PlayerIdentity;
                edits[position] = new LegacyOpeningLeague.PlayerEdit("Pro27", before.FirstName, before.LastName,
                    before.Nation, before.CustomFigure);
                require(migrated.ApplyCurrentPlayerEdits(people, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                    "Rename the signed member independently of the receipt.");
                var next = migrated.CaptureCheckpoint(day);
                var twice = next.Restore().League;
                require(twice.AllPlayerMembers.Single(m => m.Id == id).Draft.PlayerIdentity.Nickname == "Pro27" &&
                    next.recruitment[slot].receiptName == nickname && twice.Balance == cash - fee,
                    "Keep the original charge after a second rename.");
                int receipt = Array.FindIndex(next.financeLedger.entries, e => e.title == "签约自由选手 · " + nickname);
                next.financeLedger.entries[receipt].amount--;
                bool rejected = false;
                try { next.Restore(); }
                catch (InvalidDataException) { rejected = true; }
                require(rejected, "An edited transfer debit must still fail ledger validation.");
                Debug.Log("Standalone renamed signing and legacy receipt verified.");
            }
            if (fromLetter)
            {
                require(button("Scout Report Options") != null && button("Start Signed Player")?.IsInteractable() == true &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Paid Contract").text.Contains(nickname),
                    "Show the original free agent list and the new signing on returning from the contract.");
                press("Close Signed Player");
                foreach (var step in Capture("SignedRow")) yield return step;
                require(button("Review Past Signing")?.IsInteractable() == true &&
                    home.GetComponentsInChildren<Button>().Count(b => b.name == "Negotiate Free Agent") == candidates.Count() - 1,
                    "Keep the signed row out of the remaining negotiations without removing its contract.");
                press("Review Past Signing");
                foreach (var step in Capture("Contract")) yield return step;
                require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Contract Details").text.Contains(nickname),
                    "Review the exact player signed from the report.");
                press("Close Contract Market");
                yield return null;
                press("Close Free Market");
                foreach (var step in Capture("SignedMail")) yield return step;
                require(button("View Scout Report From Mail") != null && !OfferButton().IsInteractable() &&
                    OfferButton().transform.Find("gray").gameObject.activeSelf &&
                    league.Balance == cash - fee && league.AllPlayerMembers.Count(m => m.Id == id) == 1,
                    "Disable the signed row in the same report and keep the signing fee single.");
                ClickStandalone(OfferButton().transform.parent.GetComponent<Button>());
                foreach (var step in Capture("SignedProfile")) yield return step;
                var profile = GameObject.Find("Scout Mail Profile").transform.Find("Player Contract Profile");
                require(profile != null && profile.Find("Title/Text").GetComponent<Text>().text == nickname &&
                    button("Contract Scout Player") == null, "The signed player is now a club member, not a free agent.");
                press("Close Scout Mail Profile");
                yield return null;
                yield break;
            }
            require(button("Market Scout Search") != null && button("Start Signed Player")?.IsInteractable() == true &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Paid Contract").text.Contains(nickname),
                "Signing must return to the market with the paid player, receipt and a working bench action.");
            press("Review Signed Contract");
            foreach (var step in Capture("Contract")) yield return step;
            require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Contract Details").text.Contains(nickname),
                "The signed player's actual contract must open, not the next candidate's.");
            var initialStarters = league.PlayerTeam.Members.ToArray();
            press("Adjust Renewed Lineup");
            foreach (var step in Capture("ContractLineup")) yield return step;
            var sheet = GameObject.Find("Contract Lineup Sheet").transform;
            require(sheet.Find("Incoming Reserve Card/Name").GetComponent<Text>().text == nickname &&
                sheet.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Length == initialStarters.Length &&
                sheet.GetComponentsInChildren<LegacyOpeningRoleTags>().Length == 1 + initialStarters.Length &&
                !button("Close Contract Market").IsInteractable() && button("Compare Renewal Swap 2").IsInteractable(),
                "The contract picker should show the reserve and the real starting five, blocking the offer underneath.");
            ClickStandalone(sheet.Find("Lineup Candidate 2").GetComponent<Button>());
            foreach (var step in Capture("ContractComparison")) yield return step;
            require(!button("Renewal Swap 2").IsInteractable() && button("Apply Compared Lineup").IsInteractable() &&
                GameObject.Find("Proposed Lineup").GetComponent<Text>().text ==
                    button("Renewal Swap 2").GetComponentInChildren<Text>().text, "Compare the same move without applying it.");
            press("Back To Substitutions");
            yield return null;
            require(button("Renewal Swap 2").IsInteractable(), "Comparison must restore the same contract options.");
            press("Dismiss Contract Lineup");
            yield return null;
            require(league.PlayerTeam.Members.SequenceEqual(initialStarters) && league.Reserves.Contains(signed) &&
                league.Balance == cash - fee && button("Close Contract Market").IsInteractable(),
                "Cancelling a proposed move must preserve the signed agreement and the whole roster.");
            press("Close Contract Market");
            yield return null;
            press("Start Signed Player");
            foreach (var step in Capture("ChooseSlot")) yield return step;
            var lineup = GameObject.Find("Original Reserve Lineup").transform;
            require(lineup.Find("Incoming Reserve Card/Name").GetComponent<Text>().text == nickname &&
                lineup.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Length == league.PlayerTeam.Members.Count &&
                button("Replace Starter 0").IsInteractable() && button("Compare Reserve Slot 2").IsInteractable(),
                "Use the signed reserve's card and the actual starters in the original lineup rows.");
            var lineupTags = lineup.GetComponentsInChildren<LegacyOpeningRoleTags>();
            require(lineupTags.Length == 1 + league.PlayerTeam.Members.Count, "Show the role of each starter and the reserve.");
            foreach (var tags in lineupTags)
            {
                var role = tags.transform.Find("Position1/Text").GetComponent<Text>();
                var layout = role.cachedTextGenerator;
                require(layout.lineCount == 1 && layout.characterCountVisible >= role.text.Length,
                    "The lineup badge must fit its full role on one line: " + role.text);
            }
            press("Dismiss Reserve Slot");
            yield return null;
            require(league.Reserves.Contains(signed) && league.Balance == cash - fee,
                "Closing the lineup by its title must keep the bench receipt and the paid amount.");
            press("Start Signed Player");
            yield return null;
            press("Compare Reserve Slot 2");
            foreach (var step in Capture("Compare")) yield return step;
            press("Back To Substitutions");
            yield return null;
            require(league.Reserves.Contains(signed) && league.Balance == cash - fee,
                "Previewing a replacement must leave the roster and cash untouched.");
            var outgoing = league.PlayerTeam.Members[1];
            press("Compare Reserve Slot 1");
            yield return null;
            press("Apply Compared Lineup");
            foreach (var step in Capture("Started")) yield return step;
            var updated = recoverySave.Load().Restore().League;
            require(league.PlayerTeam.Members[1] == signed && league.Reserves.Contains(outgoing) &&
                updated.PlayerTeam.Members[1].Id == signed.Id && updated.Reserves.Single().Id == outgoing.Id &&
                updated.Balance == cash - fee && league.Balance == cash - fee && button("Start Signed Player") == null,
                "The chosen swap must survive reload without charging a second time.");
            press("Close Signed Player");
            foreach (var step in Capture("Returned")) yield return step;
            press("Close Free Market");
            yield return null;
            var joined = league.ArrivalLettersOn(day).Single(entry => entry.Player.Id == signed.Id);
            int unread = league.UnreadMailCount;
            require(!joined.Read && unread == unreadBeforeSigning + 1 &&
                !updated.ArrivalLettersOn(day).Single(entry => entry.Player.Id == signed.Id).Read,
                "A new player sends exactly one unread letter before and after reload.");
            // Other notices (including sponsor offers) can already require a reply in this fixture.
            require(league.MandatoryClubMailPending == replyRequired && updated.MandatoryClubMailPending == replyRequired,
                "An arrival must neither impose nor clear an existing mandatory response.");
            var mailNav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
            ClickStandalone(mailNav.GetComponentInChildren<Button>());
            yield return null;
            var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            foreach (var step in Capture("ArrivalOpen")) yield return step;
            bool readOnOpen = joined.Read;
            if (readOnOpen)
                require(button("Close Arrival Sidebar") != null && league.UnreadMailCount == unread - 1,
                    "The newest unread signing can open immediately, with a single decrement.");
            var filter = inbox.GetComponentsInChildren<Dropdown>().Single();
            ClickStandalone(filter);
            yield return null;
            var transfers = filter.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>()[5];
            ScrollTo((RectTransform)transfers.transform);
            yield return null;
            ClickStandalone(transfers);
            for (int i = 0; i < 60 && filter.transform.Find("Dropdown List") != null; i++)
                yield return null;
            // Mail records are inactive owners. Click only the row reparented into the visible date group.
            var greeting = inbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(group =>
                group.name == "Player Joined Mail " + signed.Id && group.Row != null && group.Row.gameObject.activeInHierarchy);
            ScrollTo(greeting.Row);
            foreach (var step in Capture("ArrivalInbox")) yield return step;
            require(greeting.Subject == LegacyTitleGameSettings.Localize("新选手加入", "New Player Joined"),
                "Keep the original arrival subject in Transfers.");
            require(greeting.From == signed.Draft.PlayerIdentity.Name, "Show the signed player as the sender in Transfers.");
            require(greeting.Read == joined.Read && (!readOnOpen || greeting.Read),
                "Switching filters must preserve a previously opened arrival.");
            int beforeReading = league.UnreadMailCount;
            int debit = greeting.Read ? 0 : 1;
            ClickStandalone(greeting.Row.GetComponent<Button>());
            foreach (var step in Capture("Arrival")) yield return step;
            require(greeting.Read && joined.Read && button("Close Arrival Sidebar").transform.parent
                .Find("Title/Arrival Member Name").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(signed) &&
                inbox.GetComponentsInChildren<Text>().Any(t => t.text.Contains(
                    LegacyTitleGameSettings.Localize("我是", "I'm ") + signed.Draft.PlayerIdentity.Name)),
                "The opened welcome letter and player card must refer to this signing.");
            var arrival = button("Close Arrival Sidebar").transform.parent;
            Button ArrivalAction(string name) => arrival.GetComponentsInChildren<Button>()
                .Single(control => control.name == name && (name == "editBtn" || control.transform.parent.name == "contractSelf"));
            require(ArrivalAction("btnSell") != null && ArrivalAction("btnRenewal").IsInteractable() &&
                    ArrivalAction("btnTerminate").IsInteractable(), "Show all three squad contract actions.");
            ClickStandalone(ArrivalAction("editBtn"));
            foreach (var step in Capture("ArrivalEdit")) yield return step;
            var identity = button("Cancel Player Identity").GetComponentInParent<LegacyOpeningPlayerEditView>();
            var nicknameInput = identity.GetComponentsInChildren<TMPro.TMP_InputField>().Single(t => t.name == "NickNameInput");
            require(nicknameInput.text == signed.Draft.PlayerIdentity.Nickname && !ArrivalAction("editBtn").IsInteractable(),
                "Open the signed player and block the arrival card while the editor is visible.");
            nicknameInput.text = "Discard7";
            press("Cancel Player Identity");
            yield return null;
            require(ArrivalAction("editBtn").IsInteractable() &&
                    arrival.Find("Title/Arrival Member Name").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(signed),
                "Return to the same player and discard unsaved edits.");
            press("Close Arrival Sidebar");
            foreach (var step in Capture("ArrivalText")) yield return step;
            press("Open Departure Player");
            yield return null;
            var terms = ArrivalAction("btnRenewal");
            ScrollTo((RectTransform)terms.transform);
            yield return null;
            ClickStandalone(terms);
            foreach (var step in Capture("ArrivalContract")) yield return step;
            var agreement = league.ContractAt(signed, day);
            require(!inbox.gameObject.activeInHierarchy && button("Cancel Player Contract").IsInteractable() &&
                    !button("Close Contract Market").IsInteractable() && button("Send Player Terms") == null &&
                    MatchesSignedTerms(button("Manage Signed Contract"), agreement),
                "Inspect all signed terms with no new offer, speculative signing fee or active market underneath.");
            if (phase == "FpsTerms")
            {
                press("Manage Signed Contract");
                foreach (var step in Capture("ArrivalManagement")) yield return step;
                require(button("Manage Signed Contract") == null && button("Close Contract Market").IsInteractable() &&
                        button("Review Signed Contract").IsInteractable() &&
                        home.GetComponentsInChildren<Button>().Any(b => b.name == "Contract Candidate" &&
                            b.transform.Find("Contract Row Portrait") != null && b.transform.Find("nickName") != null),
                    "Return to the same contract with original roster rows and a selected player portrait.");
                press("Adjust Renewed Lineup");
                foreach (var step in Capture("ArrivalLineup")) yield return step;
                var exchange = GameObject.Find("Contract Lineup Sheet").transform;
                require(exchange.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Length ==
                    league.AllPlayerMembers.Count() - 1 && button("Renewal Exchange 0").IsInteractable() &&
                    button("Compare Renewal Swap 0").IsInteractable(), "A starter can exchange roles or move to the bench.");
                press("Compare Renewal Exchange 0");
                foreach (var step in Capture("ArrivalExchange")) yield return step;
                press("Back To Substitutions");
                yield return null;
                press("Adjust Renewed Lineup");
                yield return null;
                require(league.PlayerTeam.Members[1] == signed && league.Reserves.Contains(outgoing) &&
                    league.Balance == cash - fee, "Cancelling a role exchange must leave both players in place.");
                press("Review Signed Contract");
                foreach (var step in Capture("ArrivalReview")) yield return step;
                require(button("Manage Signed Contract").IsInteractable() &&
                        !button("Close Contract Market").IsInteractable() && button("Send Player Terms") == null,
                    "Open a read-only agreement from the selected portrait.");
                press("Cancel Player Contract");
                yield return null;
                require(button("Close Contract Market").IsInteractable(),
                    "Closing a second review restores the squad management window.");
                press("Close Contract Market");
            }
            else
                press("Cancel Player Contract");
            yield return null;
            var reopened = recoverySave.Load().Restore().League;
            require(reopened.ArrivalLettersOn(day).Single(entry => entry.Player.Id == signed.Id).Read &&
                reopened.UnreadMailCount == beforeReading - debit && reopened.UnreadMailCount == league.UnreadMailCount &&
                reopened.UnreadMailCount <= unread - 1 && reopened.Balance == cash - fee &&
                reopened.PlayerTeam.Members[1].Id == signed.Id && home.CurrentDate == day,
                "Reading once must persist without a second debit, roster change or advance.");
            Debug.Log($"Standalone player terms passed: {phase}, {nickname}, patience {patience}, fee {fee}.");
        }

        private IEnumerable InspectFreeComparison(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            long money = league.Balance;
            var day = home.CurrentDate;
            var prospects = league.Recruitment.Market(day).ToArray();
            int[] attempts = prospects.Select(p => league.Recruitment.OffersLeft(p, day)).ToArray();
            Button[] Entries() => home.GetComponentsInChildren<Button>()
                .Where(item => item.name.StartsWith("Compare Candidate ", StringComparison.Ordinal)).ToArray();
            Button[] MarketRows() => home.GetComponentsInChildren<Button>().Where(item => item.name == "Free Agent").ToArray();
            string Name(Button row) => row.transform.Find("nickName").GetComponent<Text>().text;
            Button Column(string field) => Entries()[0].transform.parent.parent.parent.parent
                .Find("title/" + field).GetComponent<Button>();
            press("Sort Free Agent age");
            yield return null;
            press("Compare Free Agents");
            foreach (var frame in capture("Table")) yield return frame;
            ClickStandalone(Column("id"));
            foreach (var frame in capture("Names")) yield return frame;
            string[] names = Entries().Select(Name).ToArray();
            require(names.Length > 1 && names.SequenceEqual(names.OrderBy(n => n)),
                "Rank available players by nickname.");
            press("Apply Free Agent Order");
            foreach (var frame in capture("Applied")) yield return frame;
            bool ActiveArrow(string field) => button("Sort Free Agent " + field).transform.Find("Image").gameObject.activeInHierarchy;
            require(MarketRows().Select(Name).SequenceEqual(names) && ActiveArrow("id") && !ActiveArrow("age"),
                "Show the selected comparison order and clear the previous header arrow.");
            press("Compare Free Agents");
            yield return null;
            var row = Entries()[1];
            string name = Name(row);
            string salary = row.transform.Find("salary").GetComponent<Text>().text;
            ClickStandalone(row.transform.Find("signbtn").GetComponent<Button>());
            foreach (var frame in capture("Terms")) yield return frame;
            require(button("Cancel Player Contract") != null &&
                home.GetComponentsInChildren<Dropdown>().Count(d => d.name.StartsWith("Player Clause ")) == 7 &&
                home.GetComponentsInChildren<Text>().Any(t => t.text == name) &&
                home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Player Clause 1").captionText.text.Contains(salary),
                "Open the original contract with seven terms for the chosen comparison row.");
            press("Cancel Player Contract");
            foreach (var frame in capture("Back")) yield return frame;
            press("Compare Free Agents");
            yield return null;
            ClickStandalone(Entries()[1]);
            foreach (var frame in capture("Profile")) yield return frame;
            press("Review Profile Offer");
            foreach (var frame in capture("FromProfile")) yield return frame;
            require(button("Cancel Player Contract") != null &&
                home.GetComponentsInChildren<Text>().Any(t => t.text == name), "Route the profile to the same contract.");
            press("Cancel Player Contract");
            yield return null;
            require(league.Balance == money && MarketRows().Select(Name).SequenceEqual(names) &&
                prospects.Select(p => league.Recruitment.OffersLeft(p, day)).SequenceEqual(attempts),
                "Cancelling must retain the market order, all offers and the balance.");
        }

        private IEnumerable InspectMarketMenus(Action<string> press, Func<string, IEnumerable> Capture,
            Action<bool, string> require)
        {
            Dropdown RuleList() => home.GetComponentsInChildren<Dropdown>().Single(d =>
                d.name == "string_Dropdown1" && d.transform.parent.parent.name == "Market Rule 0");
            foreach (var kind in new[] { "League", "Nation" })
            {
                press("Market Conditions");
                yield return null;
                press("Choose Market " + kind);
                yield return null;
                var list = RuleList();
                var labels = list.options.Select(option => option.text).ToArray();
                Debug.Log("Standalone market " + kind + " " + string.Join("|", labels));
                if (kind == "League")
                {
                    var selected = list.value;
                    var first = home.GetComponentsInChildren<Button>().First(b => b.name == "Contract Candidate");
                    foreach (var (trigger, choice) in new[] {
                        ("Market Conditions", "Choose Market Age"), ("Market Abilities", "Choose Ability 0") })
                    {
                        press(trigger);
                        yield return null;
                        var choiceButton = home.GetComponentsInChildren<Button>().Single(b => b.name == choice);
                        var menu = choiceButton.GetComponentInParent<ScrollRect>();
                        var rect = (RectTransform)menu.transform;
                        var camera = rect.GetComponentInParent<Canvas>().worldCamera;
                        var pointer = new PointerEventData(EventSystem.current)
                        {
                            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
                        };
                        ExecuteEvents.Execute(menu.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        require(choiceButton.isActiveAndEnabled, "Moving between choices keeps the market menu open.");
                        pointer.position = new Vector2(-10, -10);
                        ExecuteEvents.Execute(menu.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        yield return null;
                        require(!menu.isActiveAndEnabled && list == RuleList() && list.value == selected &&
                            !home.GetComponentsInChildren<Button>().Any(b => b.name == "Dismiss Market Menu"),
                            "Leaving the scroll list dismisses it and keeps the drafted rule.");
                    }
                    foreach (var control in new[] { first.transform, list.transform })
                    {
                        press("Market Conditions");
                        yield return null;
                        press("Market Abilities");
                        yield return null;
                        require(home.GetComponentsInChildren<Button>().Any(b => b.name == "Choose Ability 0") &&
                            !home.GetComponentsInChildren<Button>().Any(b => b.name == "Choose Market Age"),
                            "Switch filter menus in one click without stacking them.");
                        var rect = (RectTransform)control;
                        var camera = rect.GetComponentInParent<Canvas>().worldCamera;
                        var pointer = new PointerEventData(EventSystem.current)
                        {
                            button = PointerEventData.InputButton.Left,
                            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
                        };
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(pointer, hits);
                        require(hits.Count > 0 && hits[0].gameObject.name == "Dismiss Market Menu",
                            "The first click above the player or the league field must only close the menu.");
                        ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        yield return null;
                        require(list == RuleList() && list.value == selected && list.transform.Find("Dropdown List") == null &&
                            !home.GetComponentsInChildren<Button>().Any(b => b.name is "Choose Ability 0" or
                                "Dismiss Market Menu" or "Close Listed Profile") && first.isActiveAndEnabled,
                            "Keep the drafted rule and player list unchanged until the second click.");
                    }
                    foreach (var step in Capture("MenuDismissed")) yield return step;
                    var divisions = league.TransferDivisions().ToDictionary(d => d.LeagueId);
                    Debug.Log("Standalone market IDs " + string.Join(",", league.MarketLeagueIds));
                    require(labels.Length == (league.GameType == LegacyOpeningConfig.Game.FPS ? 16 : 20) &&
                        labels.SequenceEqual(league.MarketLeagueIds.Select(id => divisions[id].LeagueDisplayName)),
                        "Every league, including leagues without offers, has its full localized name.");
                }
                else require(labels.Length >= 58 && labels.SequenceEqual(labels.OrderBy(label => label, StringComparer.Ordinal)),
                    "Sort nationalities by their labels in the active language.");
                ClickStandalone(list);
                yield return new WaitForSecondsRealtime(0.3f);
                foreach (var step in Capture(kind + "Options")) yield return step;
                ClickStandalone(list.GetComponentsInChildren<Toggle>().ElementAt(1));
                for (int frame = 0; frame < 60 && list.transform.Find("Dropdown List") != null; frame++)
                    yield return null;
                require(list.value == 1 && list.captionText.text == labels[1], "The selected filter must match the menu.");
                press("Search Market Rules");
                foreach (var step in Capture(kind + "Filtered")) yield return step;
                var applied = league.ContractMarket.CaptureFilters().Single();
                require(applied.Kind.ToString() == kind && (kind != "League" ||
                    applied.Option == league.MarketLeagueIds[1].ToString()), "Apply the selected ID to the market.");
                press("Open Listed Transfer Filters");
                yield return null;
                press("Edit Listed Filter 0");
                yield return null;
                var advanced = home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Listed Filter Option");
                require(advanced.value == 1 && advanced.options.Select(item => item.text).SequenceEqual(labels),
                    "Reopening advanced filters must retain the same selection and catalog.");
                ClickStandalone(advanced);
                yield return new WaitForSecondsRealtime(0.3f);
                var scroll = advanced.GetComponentInChildren<ScrollRect>();
                scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -3000) });
                yield return null;
                foreach (var step in Capture(kind + "Last")) yield return step;
                ClickStandalone(advanced.GetComponentsInChildren<Toggle>().Last());
                for (int frame = 0; frame < 60 && advanced.transform.Find("Dropdown List") != null; frame++)
                    yield return null;
                require(advanced.value == labels.Length - 1 && advanced.captionText.text == labels[^1],
                    "Make the last row reachable with a pointer.");
                press("Save Listed Transfer Condition");
                foreach (var step in Capture(kind + "Updated")) yield return step;
                press("Apply Listed Transfer Filters");
                yield return null;
                var final = league.ContractMarket.CaptureFilters().Single();
                require(final.Kind == applied.Kind && final.Option != applied.Option && (kind != "League" ||
                    final.Option == league.MarketLeagueIds[^1].ToString()), "Apply the final selection by ID.");
                press("Reset Market Rules");
                yield return null;
            }
        }

        private IEnumerable InspectRivalLeague(LegacyOpeningLeague.TransferDivision current,
            LegacyOpeningLeague.LeagueMember rival, string stage, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> Capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            long cash = league.Balance;
            int points = league.CupPoints;
            var market = league.ContractMarket;
            var profile = button("Close Listed Profile");
            var side = home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name");
            var sheet = side.transform.parent.parent.Find("Free Agent Information/Scroll View").GetComponent<ScrollRect>();
            var name = sheet.content.Find("person/competition/Name").GetComponent<Text>();
            var link = name.GetComponent<Button>();
            var definition = current.Definition;
            require(side.text == rival.Draft.PlayerIdentity.Nickname && link != null && link.IsInteractable() &&
                name.text == definition.LeagueDisplayName && name.raycastTarget, "Link the registered division of this rival.");
            ScrollTo(name.rectTransform);
            foreach (var step in Capture(stage + "Player")) yield return step;
            float position = sheet.verticalNormalizedPosition;
            ClickStandalone(link);
            foreach (var step in Capture(stage + "League")) yield return step;
            var frame = home.transform.Find("Player League Details/Player Competition");
            var page = frame.Find("League Standings");
            var table = page.Find("Home/TeamRank/Rank").GetComponent<ScrollRect>().content;
            var names = current.Table.Rows.Select((row, i) => table.Find("Standing " + (i + 1) + "/clubicon/Team")
                .GetComponent<Text>().text == row.TeamName);
            require(!link.IsInteractable() && !profile.IsInteractable() && names.All(matches => matches) &&
                frame.Find("UICenter/Title/Player League Title").GetComponent<Text>().text == definition.LeagueAbbreviation &&
                !current.Table.Rows.Any(row => row.IsPlayer) && current.Table.Rows.Any(row => row.TeamId == rival.TeamId),
                "Show this league's full table and block the market while it is displayed.");
            int place = current.Table.Rows.Single(row => row.TeamId == rival.TeamId).Rank;
            var club = table.Find($"Standing {place}/clubicon/Team").GetComponent<Button>();
            var selectedClub = current.Teams.Single(item => item.Id == rival.TeamId);
            ClickStandalone(club);
            foreach (var step in Capture(stage + "Team")) yield return step;
            require(!frame.gameObject.activeInHierarchy && !profile.IsInteractable() &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Team Home Title").text
                    .Contains(LegacyTitleGameSettings.FormatDate(day)) &&
                selectedClub.Members.Select((player, i) => button("Team Member " + i).transform.Find("person/nickname")
                    .GetComponent<Text>().text == player.Draft.PlayerIdentity.Nickname).All(matches => matches),
                "The registered team link must open today's roster instead of reporting an unregistered club.");
            press("Close Team Home");
            yield return null;
            require(club.IsInteractable() && frame.gameObject.activeInHierarchy && !link.IsInteractable() &&
                button("Close Team Home") == null, "Return to the selected league before returning to the market.");
            if (current.Table.SettledMatches > 0)
            {
                require(current.Table.SettledMatches == current.Fixtures.Count &&
                    current.Table.Rows.All(row => row.Wins + row.Losses == current.Fixtures.Count * 2 / current.Teams.Length),
                    "Both completed companion and world schedules must contain every result.");
                int kills = current.DivisionResults.Values.SelectMany(game => game.Team1Players.Concat(game.Team2Players))
                    .GroupBy(line => line.MemberId).Max(lines => lines.Sum(player => player.Kills));
                require(kills > 0 && page.Find("Home/StatsKill/Stats/Viewport/Content/Top 1/value")
                    .GetComponent<Text>().text == kills.ToString(), "The kill leader must use this division's own games.");
            }
            foreach (string tab in new[] { "Schedule", "Stat", "About", "Home" })
            {
                press("Competition " + tab);
                yield return null;
                require(page.Find(tab).gameObject.activeInHierarchy, "Rival league page " + tab);
                if (tab == "Schedule")
                {
                    var rows = page.Find("Schedule/Scroll View").GetComponent<ScrollRect>().content;
                    var clubs = rows.Cast<Transform>().Where(row => row.gameObject.activeInHierarchy)
                        .SelectMany(row => new[] { row.Find("Team/teamname"), row.Find("Team2/teamname") })
                        .Select(label => label.GetComponent<Text>().text).OrderBy(team => team);
                    require(clubs.SequenceEqual(current.Table.Rows.Select(row => row.TeamName).OrderBy(team => team)),
                        "Every team on the scheduled round must belong to this division.");
                    if (current.Table.SettledMatches > 0)
                    {
                        var round = current.Fixtures.Where(f => f.RoundIndex == current.Fixtures[^1].RoundIndex)
                            .OrderBy(f => f.Date).ToArray();
                        for (int i = 0; i < round.Length; i++)
                        {
                            var game = current.DivisionResults[round[i].MatchId];
                            int wins = game.Fixture.MatchType / 2 + 1;
                            string score = game.WinnerSide == 0 ? $"{wins}-{game.LosingWins}" : $"{game.LosingWins}-{wins}";
                            var row = rows.Find("League Fixture " + (i + 1));
                            require(row.Find("VS/score").GetComponent<Text>().text == score &&
                                row.Find("Team/teamname").GetComponent<Text>().text == current.Teams
                                    .Single(t => t.OriginalSlotClubId == game.Fixture.ScheduledClub1Id).Name,
                                "Keep the score attached to the home and away slots of the signed division.");
                        }
                    }
                }
                if (tab != "Home") foreach (var step in Capture(stage + tab)) yield return step;
            }
            press("Close Team Member League");
            yield return null;
            require(button("Close Listed Profile") == profile && link.IsInteractable() && profile.IsInteractable() &&
                Mathf.Abs(sheet.verticalNormalizedPosition - position) < .01f && market.IsFollowed(rival.Id) &&
                market.FindOffer(rival.TeamId, rival.Id, day) == null && home.CurrentDate == day &&
                league.Balance == cash && league.CupPoints == points,
                "Return to the filtered profile without settling or creating a bid.");
        }

        private IEnumerator InspectTransferMarket(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fullPreview = phase is "MobaRelationFull" or "FpsRelationFull";
            var game = phase is "FpsCompare" or "FpsMarket" or "FpsRelationRenew" or "FpsRelationFull" or "FpsScoutMove" or "FpsScoutHistory" or "FpsTerms" or "FpsRenew" or "FpsClosed" or "FpsFreeScout" or "FpsScoutMail"
                ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2,
                fullPreview ? LegacyOpeningConfig.Finance.Rich : LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, gameSeed: fullPreview ? 17729 : 1729, unitySeed: 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            if (fullPreview)
            {
                source.ManagerTutorial.SetEnabled(false);
                var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
                for (int i = source.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                    require(source.Recruitment.Market(source.OpeningDate).Any(c =>
                        source.Recruitment.TrySign(c, source.OpeningDate, terms)), "Sign five real reserves for the preview.");
            }
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            bool closed = phase is "MobaClosed" or "FpsClosed";
            bool scout = phase is "MobaFreeScout" or "FpsFreeScout";
            bool letter = phase is "MobaScoutMail" or "FpsScoutMail";
            if (letter)
            {
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.PlayerMarket, true);
                source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.PlayerMarket, false);
            }
            bool testTerms = phase is "PlayerTerms" or "FpsTerms" || scout || letter;
            var fixtureDay = source.OpeningDate;
            if (fullPreview && !source.Recruitment.Market(fixtureDay).Any())
            {
                // The five signings consumed the opening pool. Use the next public market refill.
                fixtureDay = fixtureDay.AddDays(1);
                source.AdvanceManagementDay(fixtureDay);
            }
            bool history = phase is "MobaScoutHistory" or "FpsScoutHistory";
            if (history) fixtureDay = PrepareReportHistory(source, require);
            var moved = phase is "MobaScoutMove" or "FpsScoutMove"
                ? PrepareScoutMove(source, out fixtureDay, require) : null;
            bool renewal = phase is "PlayerRenew" or "FpsRenew" or "MobaRelationRenew" or "FpsRelationRenew";
            if (renewal)
                source = CreateRenewalClub(config, club, out fixtureDay);
            if (phase == "PlayerRenew")
                source.CheckRenewalMail(fixtureDay);
            if (closed)
                while (source.ContractMarket.WindowOpen(fixtureDay))
                {
                    fixtureDay = fixtureDay.AddDays(1);
                    source.AdvanceManagementDay(fixtureDay);
                }
            if (testTerms)
            {
                require(source.Scouting.TrySeek(0, fixtureDay), "A starting analyst must be able to find free agents.");
                var due = fixtureDay.AddDays(source.Scouting.SeekDays);
                while (fixtureDay < due)
                {
                    fixtureDay = fixtureDay.AddDays(1);
                    source.AdvanceManagementDay(fixtureDay);
                }
            }
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(fixtureDay)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && league.GameType == game, "Load the transfer test club.");
            if (!letter && phase != "PlayerRenew" && button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            long cash = league.Balance;
            var day = home.CurrentDate;
            var market = league.ContractMarket;
            int points = league.CupPoints;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }

            if (history)
            {
                foreach (var step in InspectReportHistory(press, button, Capture, require)) yield return step;
                yield break;
            }

            IEnumerable InspectSeller(int teamId, bool reviewing)
            {
                var seller = league.DirectTransferSellers(day).Single(entry => entry.Team.Id == teamId);
                var link = button("Open Transfer Seller");
                var original = home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name");
                var sheet = link.GetComponentInParent<ScrollRect>();
                float position = sheet.verticalNormalizedPosition;
                require(link.GetComponent<Text>().text == seller.Team.Name, "Link the displayed seller's name.");
                ScrollTo((RectTransform)link.transform);
                yield return null;
                ClickStandalone(link);
                foreach (var step in Capture(reviewing ? "TermsSeller" : "Seller")) yield return step;
                var page = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Transfer Seller")
                    .Find("Club Team Home/UITeam/Home");
                require(!original.gameObject.activeInHierarchy && button("Accept Listed Transfer") == null &&
                    page.Find("Profile/league/leagueIcon/name").GetComponent<Text>().text == seller.Division.LeagueDisplayName &&
                    seller.Team.Members.Select((player, i) => button("Team Member " + i).transform.Find("person/nickname")
                        .GetComponent<Text>().text == player.Draft.PlayerIdentity.Nickname).All(matches => matches),
                    "The linked screen must show this season's actual seller and block the underlying contract.");
                if (!reviewing)
                {
                    press("Team Member 0");
                    foreach (var step in Capture("SellerMember")) yield return step;
                    var player = seller.Team.Members[0];
                    require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text ==
                        player.Draft.PlayerIdentity.Nickname && button("Review Rival Offer").IsInteractable() ==
                        (market.FindOffer(teamId, player.Id, day) != null), "Respect the teammate's live transfer window.");
                    press("Close Rival Member");
                    yield return null;
                }
                press("Close Team Home");
                yield return null;
                require(button("Open Transfer Seller") == link && original.gameObject.activeInHierarchy &&
                    (button("Accept Listed Transfer") != null) == reviewing && league.Balance == cash && league.CupPoints == points,
                    "Return to the original player and quote without charging or changing the selection.");
                sheet.verticalNormalizedPosition = position;
                yield return null;
            }

            IEnumerable EditMarketIdentity(bool free, string original, string rename, string stage = null)
            {
                string action = stage == null && free ? "Edit Free Agent" : "Edit Market Player";
                stage ??= free ? "Prospect" : "Rival";
                LegacyOpeningPlayerEditView Editor() => button("Apply Player Identity")
                    .GetComponentInParent<LegacyOpeningPlayerEditView>();
                TMPro.TMP_InputField Nickname() => Editor().GetComponentsInChildren<TMPro.TMP_InputField>()
                    .Single(field => field.name == "NickNameInput");
                press(action);
                foreach (var step in Capture(stage + "Editor")) yield return step;
                require(Nickname().text == original && !button(action).IsInteractable(),
                    "Open the selected player and block the underlying transfer profile.");
                if (free)
                    require(button("Edit Player Slot 1") == null, "A free agent has no squad to edit.");
                Nickname().text = "Discard7";
                press("Cancel Player Identity");
                yield return null;
                require(button(action).IsInteractable(), "Restore the original player after cancelling.");
                press(action);
                yield return new WaitForSecondsRealtime(.25f);
                require(Nickname().text == original, "Cancelled edits cannot change the market player.");
                Nickname().text = rename;
                var portraits = Editor().GetComponentsInChildren<LegacyOpeningEditPortrait>();
                ClickStandalone(portraits[3].GetComponent<Button>());
                foreach (var step in Capture(stage + "Portrait")) yield return step;
                press("Apply Player Identity");
                foreach (var step in Capture(stage + "Changed")) yield return step;
                require(button(action).IsInteractable() && button("Apply Player Identity") == null &&
                    league.Balance == cash && league.CupPoints == points, "Apply without changing funds or leaving the list.");
            }

            IEnumerable InspectAbilities(string sample, LegacyOpeningScouting.Report? report)
            {
                press("Contract Profile Ability");
                yield return null;
                var scroll = button("Contract Profile Overview").GetComponentInParent<ScrollRect>();
                var content = scroll.content;
                bool moba = game == LegacyOpeningConfig.Game.MOBA;
                require(content.Find("experience").gameObject.activeInHierarchy &&
                    !content.Find("claim").gameObject.activeInHierarchy &&
                    content.Find("heroPool").gameObject.activeInHierarchy == moba, "Restore the sport-specific sections.");
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 0;
                foreach (var step in Capture(sample + "Chart")) yield return step;
                var chart = content.Find("abilitiesandstates/content/attribute/ability");
                if (report is { } data)
                {
                    bool revealed = data.Current >= 1;
                    var stars = content.Find("abilitiesandstates/content/rating/overall");
                    require((chart.GetComponentInChildren<LegacyRosterAbilityPolygon>() != null) == revealed &&
                        stars.gameObject.activeInHierarchy == (data.Knowledge > 0), "Do not reveal a concealed polygon or rating.");
                    var values = Enumerable.Range(1, 5).Select(i =>
                        chart.Find($"txt_abilityName{i}/txt_ability{i}").GetComponent<Text>()).ToArray();
                    require(values.All(v => v.cachedTextGenerator.characterCountVisible >= v.text.Length &&
                        !string.IsNullOrWhiteSpace(v.text)) && (revealed ? values.All(v => int.TryParse(v.text, out _)) :
                        data.Knowledge == 0 ? values.All(v => v.text == LegacyTitleGameSettings.Localize("未知", "Unknown")) :
                        values.Any(v => v.text.Contains("–"))), "Show all five values without exposing hidden estimates.");
                }
                if (moba && sample != "Hidden")
                {
                    var originalPicks = league.PlayerTeam.MobaTactics.GetPickPreferences(0).ToArray();
                    float before = scroll.verticalNormalizedPosition;
                    press("Inspect Scouted Heroes");
                    foreach (var step in Capture(sample + "Pool")) yield return step;
                    var selector = button("Close Scouted Hero Pool").GetComponentInParent<LegacyOpeningMobaPickSelector>();
                    var cards = selector.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
                    require(cards.Count(item => item.HeroId == 0) == 6 && cards.Any(item => item.HeroId > 0) &&
                        !selector.transform.Find("Select").gameObject.activeInHierarchy, "Open the pool without priority editing.");
                    ClickStandalone(cards.First(item => item.HeroId > 0).GetComponentInChildren<Button>());
                    foreach (var step in Capture(sample + "Hero")) yield return step;
                    press("Close Scouted Hero Pool");
                    yield return null;
                    require(button("Close Scouted Hero Pool") == null && button("Inspect Scouted Heroes").IsInteractable() &&
                        Mathf.Abs(before - scroll.verticalNormalizedPosition) < .02f &&
                        originalPicks.SequenceEqual(league.PlayerTeam.MobaTactics.GetPickPreferences(0)),
                        "Inspecting a prospect must preserve team picks and the transfer profile.");
                }
                scroll.verticalNormalizedPosition = 1;
                yield return null;
                press("Contract Profile Overview");
                yield return null;
                require(content.Find("claim").gameObject.activeInHierarchy, "Return to the same overview.");
            }

            IEnumerable InspectOverview(string sample, LegacyOpeningScouting.Report? knowledge)
            {
                var scroll = button("Contract Profile Ability").GetComponentInParent<ScrollRect>();
                var icon = scroll.content.Find("person/gameType").GetComponent<Image>();
                require(icon.gameObject.activeInHierarchy && icon.sprite != null && icon.sprite.name == league.GameType.ToString(),
                    "Show the original game icon beside the player.");
                var status = scroll.content.Find("status/content");
                var face = status.Find("emotion").GetComponent<Image>();
                var direction = status.Find("status").GetComponent<Image>();
                var reference = Resources.Load<GameObject>("UI/Club/team_init").transform.Find("Detail")
                    .GetComponentInChildren<LegacyOpeningPlayerStatus>(true);
                require(direction.sprite == reference.MoraleArrow, "Do not tint the old green placeholder arrow.");
                require(face.sprite != null && face.sprite == LegacyOpeningPlayerCardArt.EmotionIcon(
                    LegacyOpeningTeamRelations.EmotionState.Calm, false, false) && direction.sprite != null &&
                    direction.color == new Color(1f, 1f, 0f) && Mathf.Approximately(direction.rectTransform.localEulerAngles.z, 270f),
                    "Other clubs need the original neutral face and morale arrow, even without a scouting report.");
                var traits = scroll.content.Find("characteristic/content");
                var claims = (RectTransform)scroll.content.Find("claim");
                require(traits.gameObject.activeInHierarchy && claims.gameObject.activeInHierarchy,
                    "Show characteristics and team requirements in the market profile.");
                if (knowledge is { } report)
                {
                    require(status.Find("endurance").gameObject.activeInHierarchy == report.CanViewEndurance &&
                        status.Find("enduranceUnknown").gameObject.activeInHierarchy != report.CanViewEndurance &&
                        traits.Find("unknown").gameObject.activeInHierarchy != report.CanViewTraits,
                        "Stamina and traits must follow the original 30% and 50% thresholds.");
                    var below = new LegacyOpeningScouting.Report(.499f, .5f, 0, 0);
                    var half = new LegacyOpeningScouting.Report(.65f, .35f, 0, 0);
                    require(!below.CanViewTraits && !below.CanViewRelations && half.CanViewTraits && half.CanViewRelations,
                        "Do not round knowledge up to 50%.");
                }
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 0;
                foreach (var step in Capture(sample + "Overview")) yield return step;
                var heading = claims.Find("Title").GetComponent<Text>();
                require(heading.text == LegacyTitleGameSettings.Localize("战队要求", "Team requirements") &&
                    heading.cachedTextGenerator.characterCountVisible >= heading.text.Length &&
                    heading.cachedTextGenerator.vertexCount > 4, "Render the team requirements heading at the current scale.");
                var claim = claims.Find("content/Item/content").GetComponent<Text>();
                require(!string.IsNullOrEmpty(claim.text) && claim.cachedTextGenerator.characterCountVisible >= claim.text.Length &&
                    claim.transform.Find("icon").GetComponent<Image>().sprite.name is "face_1" or "face_3",
                    "Visible requirements need complete text and their own decision.");
                float height = scroll.content.rect.height;
                var toggle = claims.Find("Title/Button").GetComponent<Button>();
                ClickStandalone(toggle);
                for (int frame = 0; frame < 20 && claims.rect.height > 36; frame++) yield return null;
                foreach (var step in Capture(sample + "Fold")) yield return step;
                require(Mathf.Approximately(claims.rect.height, 36) && scroll.content.rect.height < height,
                    "The market profile must shrink with the folded section.");
                ClickStandalone(toggle);
                for (int frame = 0; frame < 20 && scroll.content.rect.height < height - .01f; frame++) yield return null;
                require(Mathf.Approximately(scroll.content.rect.height, height), "Restore the full market overview.");
                scroll.verticalNormalizedPosition = 1;
                yield return null;
            }

            if (letter)
            {
                foreach (var step in InspectScoutMail(press, button, Capture, require,
                    () => InspectPlayerTerms(phase, press, button, snapshot, require))) yield return step;
                yield break;
            }
            Button Row(string name) => home.GetComponentsInChildren<Button>().First(b => b.name == name);
            string PlayerName() => Row("Contract Candidate").transform.Find("nickName").GetComponent<Text>().text;
            IEnumerable CheckGreyOffer(string name, string reason, string stage, bool preview = false)
            {
                var offer = Row(name);
                require(offer.IsInteractable() == preview && offer.transform.Find("gray").gameObject.activeInHierarchy &&
                    !offer.transform.Find("green").gameObject.activeSelf && !offer.transform.Find("yellow").gameObject.activeSelf,
                    $"Only a full squad can still inspect terms through a grey action on {name}.");
                var pointer = LetterPointer(offer, require);
                ExecuteEvents.Execute(offer.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in Capture(stage + "Hint")) yield return step;
                var popup = GameObject.Find("Market Negotiation Hint");
                var label = popup?.transform.Find("content/content").GetComponent<Text>();
                require(label && label.text == reason && label.cachedTextGenerator.characterCountVisible >=
                    reason.Replace("\n", "").Length && popup.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                    $"Show the complete reason on {name} without blocking the row.");
                if (preview)
                {
                    string Player(Button action) => action.transform.parent.Find("nickName").GetComponent<Text>().text;
                    string nickname = Player(offer);
                    var roster = league.AllPlayerMembers.Select(m => m.Id).ToArray();
                    int[] Patience() => league.Recruitment.Market(day).Select(agent =>
                        league.Recruitment.OffersLeft(agent, day)).ToArray();
                    var before = Patience();
                    bool transfer = name == "Negotiate Transfer";
                    string send = transfer ? "Accept Listed Transfer" : "Send Player Terms";
                    string cancel = transfer ? "Cancel Transfer Review" : "Cancel Player Contract";
                    ClickStandalone(offer);
                    foreach (var step in Capture(stage + "Terms")) yield return step;
                    var submit = button(send);
                    require(submit && !submit.IsInteractable() && button(cancel)?.IsInteractable() == true &&
                        (!popup || !popup.activeInHierarchy) && submit.transform.parent.Find(transfer ? "Member/Head/name" :
                            "Player/Show Contract Profile/name")?.GetComponent<Text>()?.text == nickname,
                        $"Open the original contract for {nickname} from the full squad list.");
                    var caption = submit.transform.Find("Text").GetComponent<Text>();
                    require(caption.text == (transfer ? LegacyTitleGameSettings.Localize("队伍已满员", "Squad full") :
                            LegacyTitleGameSettings.Localize("队伍已满（10 人）", "Squad full (10/10)")) &&
                        caption.cachedTextGenerator.characterCountVisible == caption.text.Length,
                        "The disabled submit button must explain that the squad is full.");
                    ClickStandalone(submit);
                    yield return null;
                    require(button(send) == submit && !submit.IsInteractable() && button("Confirm Player Terms") == null,
                        "Clicking submit on a full squad must leave the review open.");
                    press(cancel);
                    foreach (var step in Capture(stage + "Return")) yield return step;
                    require(button(send) == null && Row(name).IsInteractable() && Player(Row(name)) == nickname &&
                        roster.SequenceEqual(league.AllPlayerMembers.Select(m => m.Id)) && before.SequenceEqual(Patience()) &&
                        league.Balance == cash && league.CupPoints == points,
                        "Return directly to the same player list without charging, signing or using a negotiation attempt.");
                    yield break;
                }
                ClickStandalone(offer);
                yield return null;
                require(offer.isActiveAndEnabled && button("Close Listed Profile") == null &&
                    button("Close Free Player Side") == null && button("Cancel Player Contract") == null &&
                    button("Accept Listed Transfer") == null && league.Balance == cash && league.CupPoints == points,
                    $"A blocked click on {name} must not open an offer, click through or incur a charge.");
                ExecuteEvents.Execute(offer.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!popup.activeSelf, "Hide the negotiation reason when leaving the button.");
            }
            IEnumerable CheckDispatch(int player, string nickname, bool registered)
            {
                string rowName = registered ? "Registered Rival" : "Contract Candidate";
                string action = registered ? "Investigate Registered Rival" : "Investigate Transfer Player";
                Button Scout() => Row(rowName).transform.Find("value/" + action).GetComponent<Button>();
                bool Assigned(LegacyOpeningLeague state) => state.Scouting.ActiveInvestigator(player, day).HasValue;
                var list = Row(rowName).GetComponentInParent<ScrollRect>();
                var offset = list.content.anchoredPosition;
                var previous = league.Scouting.ActiveCount(day);
                require(!Assigned(league) && Scout().IsInteractable(), "Start with an available analyst action.");
                ClickStandalone(Scout());
                foreach (var step in Capture("PickAnalyst")) yield return step;
                require(home.GetComponentsInChildren<Transform>().Single(t => t.name == "UIObserverTaskPanel")
                        .Find("Investigate/TargetPlayer/Name").GetComponent<Text>().text == nickname &&
                    !Row(rowName).IsInteractable(), "Cover the roster and show the clicked opponent.");
                press("Back From Scout Search");
                yield return null;
                require(!Assigned(league) && Scout().IsInteractable() && list.content.anchoredPosition == offset,
                    "Returning from the picker must keep the same roster without spending a slot.");
                ClickStandalone(Scout());
                yield return null;
                press("Confirm Scout Search");
                foreach (var step in Capture("Scouting")) yield return step;
                require(Assigned(league) && Assigned(recoverySave.Load().Restore().League) &&
                    league.Scouting.ActiveCount(day) == previous + 1 && !Scout().IsInteractable() &&
                    Scout().GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("考察中", "Scouting") &&
                    list.content.anchoredPosition == offset && (!registered || market.IsFollowed(player)),
                    "Dispatch exactly once and keep selection, follow filter, page and offset.");
                ClickStandalone(Row(rowName));
                foreach (var step in Capture("ScoutProgress")) yield return step;
                press("Scout Listed Profile");
                yield return null;
                press("Confirm Scout Search");
                foreach (var step in Capture("StopScouting")) yield return step;
                press("Keep Scout Search");
                yield return null;
                require(Assigned(league), "Dismissing the stop prompt must preserve the assignment.");
                press("Confirm Scout Search");
                yield return null;
                press("Stop Scout Search");
                foreach (var step in Capture("ScoutReturned")) yield return step;
                require(!Assigned(league) && !Assigned(recoverySave.Load().Restore().League) &&
                    league.Scouting.ActiveCount(day) == previous && Scout().IsInteractable() &&
                    league.Balance == cash && league.CupPoints == points && (!registered || market.IsFollowed(player)),
                    "Stop without creating an offer, losing the followed player or charging the club.");
            }
            if (phase is not ("PlayerRenew" or "MobaRelationRenew" or "FpsRelationRenew"))
            {
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                    .Single(n => n.name == "scouting").GetComponentInChildren<Button>());
                yield return null;
                require(button("Close Scouting") == null && button("Browse Rival Clubs") != null,
                    "The scouting icon must enter the original free market directly.");
            if (phase is "MobaCompare" or "FpsCompare")
            {
                foreach (var step in InspectFreeComparison(press, button, Capture, require)) yield return step;
                yield break;
            }
            }
            if (fullPreview)
            {
                string full = LegacyTitleGameSettings.Localize("队伍已满员", "Your squad is full.");
                foreach (var step in CheckGreyOffer("Negotiate Free Agent", full, "FullFree", true)) yield return step;
                CheckMarketAnalystSeats(button("Market Scout Search").transform.parent, day, require);
                // Follow this visible free agent before scrolling to the player whose relationships are known.
                ClickStandalone(Row("Follow Free Agent"));
                yield return null;
                var rows = home.GetComponentsInChildren<Button>().Where(b => b.name == "Free Agent").ToArray();
                var known = league.Recruitment.Market(day).Where(c => league.Scouting.ProspectReport(c, day).CanViewRelations)
                    .Select(c => c.Player.PlayerIdentity.Nickname).ToArray();
                var candidate = rows.First(r => known.Contains(r.transform.Find("nickName").GetComponent<Text>().text));
                var candidates = candidate.GetComponentInParent<ScrollRect>();
                candidates.StopMovement();
                candidates.content.anchoredPosition = Vector2.up * Mathf.Clamp(
                    -((RectTransform)candidate.transform).anchoredPosition.y - 90, 0,
                    Mathf.Max(0, candidates.content.rect.height - candidates.viewport.rect.height));
                yield return null;
                ClickStandalone(candidate);
                foreach (var step in Capture("Before")) yield return step;
                bool canNegotiate = button("Open Side Contract").IsInteractable();
                press("Open Free Player Relationships");
                foreach (var step in Capture("Full")) yield return step;
                foreach (var step in CheckMarketRelationships(press, button, Capture, require, "Full")) yield return step;
                press("Close Candidate Relationships");
                foreach (var step in Capture("Back")) yield return step;
                require(league.AllPlayerMembers.Count() == 10 && button("Open Free Player Relationships").IsInteractable() &&
                    button("Open Side Contract").IsInteractable() == canNegotiate && cash == league.Balance && points == league.CupPoints,
                    "Return to the candidate on a full roster without offering a contract.");
                var priorStarters = league.PlayerTeam.Members.ToArray();
                var priorBench = league.Reserves.ToArray();
                press("Free Agent Squad Options");
                yield return null;
                if (button("Review Market Starter 0") == null)
                {
                    press("Switch Market Roster");
                    yield return null;
                }
                press("Review Market Starter 0");
                yield return null;
                press("Adjust Renewed Lineup");
                foreach (var step in Capture("FullLineup")) yield return step;
                var sheet = GameObject.Find("Contract Lineup Sheet").transform;
                var lineupRows = sheet.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>();
                require(lineupRows.Length == 9 && sheet.GetComponentsInChildren<LegacyOpeningRoleTags>().Length == 10 &&
                    button("Compare Renewal Swap 4").IsInteractable() && !button("Close Contract Market").IsInteractable(),
                    "A full club must have four role exchanges and five bench options.");
                foreach (var move in sheet.GetComponentsInChildren<Button>().Where(b =>
                    b.name.StartsWith("Renewal Exchange ") || b.name.StartsWith("Renewal Swap ")))
                {
                    var label = move.GetComponentInChildren<Text>();
                    var layout = label.cachedTextGenerator;
                    require(layout.lineCount == 2 && layout.characterCountVisible >= label.text.Length,
                        "Display each player's destination on its own line: " + label.text);
                }
                press("Compare Renewal Swap 4");
                foreach (var step in Capture("LastBench")) yield return step;
                require(GameObject.Find("Proposed Lineup").GetComponent<Text>().text.Contains(
                    priorBench[4].Draft.PlayerIdentity.Nickname), "The bottom row must compare the fifth reserve.");
                press("Back To Substitutions");
                yield return null;
                press("Adjust Renewed Lineup");
                yield return null;
                press("Dismiss Contract Market");
                yield return null;
                require(priorStarters.SequenceEqual(league.PlayerTeam.Members) && priorBench.SequenceEqual(league.Reserves) &&
                    cash == league.Balance && points == league.CupPoints, "Preview and cancel preserve both rosters and funds.");
                press("Free Market Tab");
                yield return null;
                press("Open Listed Transfers");
                yield return null;
                foreach (var step in CheckGreyOffer("Negotiate Transfer", full, "FullTransfer", true)) yield return step;
                ClickStandalone(Row("Contract Candidate"));
                yield return null;
                require(button("Close Listed Profile")?.IsInteractable() == true && league.Balance == cash,
                    "The full squad must still be able to open a listed player's profile.");
                press("Close Listed Profile");
                yield return null;
                press("Toggle Followed Listings");
                yield return null;
                foreach (var step in CheckGreyOffer("Negotiate Market Agent", full, "FullAgent", true)) yield return step;
                yield break;
            }
            if (moved != null)
            {
                foreach (var step in InspectScoutMove(moved, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (renewal)
            {
                var check = InspectPlayerTerms(phase, press, button, snapshot, require);
                while (check.MoveNext()) yield return check.Current;
                yield break;
            }
            if (closed)
            {
                require(!market.WindowOpen(day) && market.AllListings(day).Count == 0 &&
                    market.DirectOffers(day).Count == 0, "No seller quotes outside a window.");
                press("Open Listed Transfers");
                foreach (var step in Capture("NoOffers")) yield return step;
                require(button("Contract Candidate") == null, "The closed transfer centre has no offers.");
                press("All Transfer Players");
                foreach (var step in Capture("Roster")) yield return step;
                var rivals = league.DirectTransferSellers(day).SelectMany(t => t.Team.Members).ToArray();
                var abroad = league.DirectTransferSellers(day).First(entry => entry.Division.Division != config.Division);
                var field = league.GetTransferDivision(abroad.Division.LeagueId, day);
                require(field.DivisionResults != null && field.Table.Rows.Any(row => row.TeamId == abroad.Team.Id) &&
                    field.Teams.Single(team => team.Id == abroad.Team.Id).Members.Select(member => member.Id)
                        .SequenceEqual(abroad.Team.Members.Select(member => member.Id)),
                    "The seller lookup must use the current overseas registration even when bidding is closed.");
                int total = rivals.Length + league.AllPlayerMembers.Count() + league.Recruitment.Market(day).Count;
                require(rivals.Length > 1500 && rivals.Select(player => player.Id).Distinct().Count() == rivals.Length &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Transfer Filter Result").text.Contains(total.ToString()) &&
                    home.GetComponentsInChildren<Button>().Where(b => b.name == "Closed Transfer").Count(b => !b.IsInteractable()) == 10 &&
                    button("Negotiate Transfer") == null, "Browse the whole roster without opening an offer.");
                string windows = string.Join(" · ", market.WindowsInYear(day.Year).Select(period =>
                    LegacyTitleGameSettings.FormatShortDate(period.Start) + "–" + LegacyTitleGameSettings.FormatShortDate(period.End)));
                foreach (var step in CheckGreyOffer("Closed Transfer", LegacyTitleGameSettings.Localize(
                    "转会窗口已关闭。本年转会期", "Window closed. This year's transfer periods") + "\n" + windows, "Closed"))
                    yield return step;
                // Limit the real list to a single named player without inventing an offer.
                var domestic = league.DirectTransferSellers(day).First(entry =>
                    entry.Division.Division == config.Division && entry.Division.LeagueId != league.GetEnrolledLeagueId(day));
                foreach (var entry in new[] { domestic, abroad })
                {
                    var inspected = entry.Team.Members[0];
                    market.ToggleFollow(inspected.Id);
                    press("Toggle Followed Listings");
                    yield return null;
                    press("Registered Rival");
                    yield return null;
                    var current = league.GetTransferDivision(entry.Division.LeagueId, day);
                    var stage = entry.Division.Division == config.Division ? "Domestic" : "World";
                    foreach (var step in InspectRivalLeague(current, inspected, stage, press, button, Capture, require)) yield return step;
                    press("Close Listed Profile");
                    yield return null;
                    market.ToggleFollow(inspected.Id);
                    press("Toggle Followed Listings");
                    yield return null;
                }
                var target = rivals[0];
                ClickStandalone(Row("Follow Registered Rival"));
                yield return null;
                press("Toggle Followed Listings");
                foreach (var step in Capture("Followed")) yield return step;
                require(market.IsFollowed(target.Id) && !button("Closed Transfer").IsInteractable() &&
                    market.FindOffer(target.TeamId, target.Id, day) == null, "Following a rival does not create a quote.");
                foreach (var step in CheckDispatch(target.Id, target.Draft.PlayerIdentity.Nickname, true)) yield return step;
                press("Registered Rival");
                foreach (var step in Capture("Side")) yield return step;
                require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text ==
                    target.Draft.PlayerIdentity.Nickname && button("Back To Listing") == null, "No bid outside the window.");
                foreach (var step in EditMarketIdentity(false, target.Draft.PlayerIdentity.Nickname, "Closed52", "Closed"))
                    yield return step;
                var savedClosed = recoverySave.Load().Restore().League;
                require(savedClosed.DirectTransferSellers(day).Single(t => t.Team.Id == target.TeamId).Team.Members
                        .Single(p => p.Id == target.Id).Draft.PlayerIdentity.Nickname == "Closed52" &&
                    savedClosed.ContractMarket.IsFollowed(target.Id) && savedClosed.ContractMarket.FindOffer(target.TeamId, target.Id, day) == null &&
                    !button("Closed Transfer").IsInteractable() && button("Back To Listing") == null,
                    "An off-window identity edit must not create an offer or lose the favourite.");
                foreach (var step in InspectSeller(target.TeamId, false)) yield return step;
                press("Scout Listed Profile");
                foreach (var step in Capture("Research")) yield return step;
                press("Close Scout Search");
                yield return null;
                press("Toggle Followed Listings");
                yield return null;
                press("Sort Listings Club");
                foreach (var step in Capture("Club")) yield return step;
                require(Row("Market Free Agent") != null && Row("Negotiate Market Agent").IsInteractable(),
                    "Free agents remain available in the combined list.");
                ClickStandalone(Row("Negotiate Market Agent"));
                foreach (var step in Capture("Terms")) yield return step;
                press("Cancel Player Contract");
                foreach (var step in Capture("Return")) yield return step;
                require(home.CurrentDate == day && league.Balance == cash && league.CupPoints == points &&
                    Row("Market Free Agent") != null && button("Contract Candidate") == null,
                    "Contract cancellation must keep the sorted roster, date, funds and cup points.");
                yield break;
            }
            foreach (var step in Capture("Free")) yield return step;
            require(button("Market Scout Search") != null &&
                home.GetComponentsInChildren<Button>().Count(b => b.name == "Free Agent") ==
                (testTerms ? league.Recruitment.Market(day).Count : 5), "The initial free player pool and analyst desk.");
            if (scout)
            {
                var pool = league.Recruitment.Market(day);
                var target = pool.First(c => !league.ContractMarket.KnownFreeAgentValue(c, day).HasValue);
                string targetName = target.Player.PlayerIdentity.Nickname;
                Button TargetRow() => home.GetComponentsInChildren<Button>().Single(b => b.name == "Free Agent" &&
                    b.transform.Find("nickName").GetComponent<Text>().text == targetName);
                Button ScoutButton() => TargetRow().transform.Find("value/Investigate Free Agent").GetComponent<Button>();
                bool Assigned(LegacyOpeningLeague state) => state.Scouting.Investigator(
                    state.Recruitment.Market(day).Single(c => c.Sequence == target.Sequence), day).HasValue;
                var list = TargetRow().GetComponentInParent<ScrollRect>();
                list.StopMovement();
                list.content.anchoredPosition = Vector2.up * Mathf.Clamp(
                    -((RectTransform)TargetRow().transform).anchoredPosition.y - 90, 0,
                    Mathf.Max(0, list.content.rect.height - list.viewport.rect.height));
                foreach (var step in Capture("Partial")) yield return step;
                require(ScoutButton().IsInteractable() && TargetRow().transform.Find("value").GetComponent<Text>().text == "" &&
                    home.GetComponentsInChildren<Button>().Count(b => b.name == "Investigate Free Agent") ==
                    pool.Count(c => !market.KnownFreeAgentValue(c, day).HasValue), "Only unknown values offer a scout.");
                var roleTag = TargetRow().transform.Find("Position/Position1").GetComponent<LegacyOpeningTrainingHint>();
                require(roleTag != null && roleTag.GetComponent<Image>().raycastTarget, "The role badge needs a pointer target.");
                var rolePointer = LetterPointer(roleTag, require);
                ExecuteEvents.Execute(roleTag.gameObject, rolePointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in Capture("PartialRole")) yield return step;
                var roleHint = GameObject.Find("Market Negotiation Hint");
                require(roleHint != null && roleHint.transform.Find("content/content").GetComponent<Text>().text ==
                    LegacyOpeningRoleTags.Description(target.Player.Positions[0], game == LegacyOpeningConfig.Game.FPS),
                    "The badge must describe the actual role in the active project.");
                ExecuteEvents.Execute(roleTag.gameObject, rolePointer, ExecuteEvents.pointerExitHandler);
                require(!roleHint.activeSelf, "A hidden hint cannot cover the next role.");
                ExecuteEvents.Execute(roleTag.gameObject, rolePointer, ExecuteEvents.pointerClickHandler);
                foreach (var step in Capture("PartialSide")) yield return step;
                require(button("Close Free Player Side") != null, "The role badge must open the same profile as its row.");
                var knowledge = league.Scouting.ProspectReport(target, day);
                require(button("Open Free Player Relationships").IsInteractable() == knowledge.CanViewRelations,
                    "Only show relationship previews at 50% knowledge.");
                foreach (var step in EditMarketIdentity(true, targetName, "Scout93")) yield return step;
                targetName = "Scout93";
                var savedScout = recoverySave.Load().Restore().League;
                var restoredProspect = savedScout.Recruitment.Market(day).Single(item => item.Sequence == target.Sequence);
                require(TargetRow() != null && target.Player.PlayerIdentity.Nickname == targetName &&
                    restoredProspect.Player.PlayerIdentity.Nickname == targetName &&
                    !string.IsNullOrEmpty(restoredProspect.Player.PlayerIdentity.CustomFigure) &&
                    savedScout.Scouting.ProspectReport(restoredProspect, day).Knowledge == knowledge.Knowledge,
                    "A scouted free agent should retain identity and knowledge after reloading.");
                foreach (var step in InspectOverview("Partial", knowledge)) yield return step;
                foreach (var step in InspectAbilities("Partial", knowledge)) yield return step;
                // Exercise the original two-target evaluation at disclosure boundaries without changing the pool.
                var existing = (RectTransform)button("Contract Profile Ability").GetComponentInParent<ScrollRect>()
                    .transform.parent.parent;
                var font = existing.Find("Title/Text").GetComponent<Text>().font;
                existing.gameObject.SetActive(false);
                var panel = (RectTransform)existing.parent;
                var basis = target.Player;
                var info = basis.Growth;
                var fixtureGrowth = new LegacyStarterRoster.Growth(info.ExperienceMax, info.Endurance, info.Personality,
                    info.Patience, info.ContractAttitudeId, info.ConversationPoolId, info.TeamClaims.ToArray(), info.Traits.ToArray(),
                    new[] { new LegacyStarterRoster.PotentialGoal(210006, 245), new LegacyStarterRoster.PotentialGoal(230004, 385) });
                var tags = game == LegacyOpeningConfig.Game.FPS ? new[] { "EntryFragger", "Support", "Sniper" }
                    : new[] { "Top", "Jungle", "Mid" };
                var withGoals = new LegacyStarterRoster.Starter(basis.PlayerIdentity, basis.TemplateId, tags,
                    basis.Abilities.ToArray(), basis.Potential, basis.Fans, basis.BodyEndurance, basis.MentalEndurance,
                    fixtureGrowth, basis.Development);
                foreach (int percent in new[] { 0, 9, 10, 50, 100 })
                {
                    float gain = percent / 100f;
                    var sample = new LegacyOpeningRecruitment.Candidate(target.Sequence, withGoals,
                        target.AvailableSince, target.Expires, (gain, gain));
                    var other = (RectTransform)LegacyOpeningFreeMarketView.AgentProfile(panel, panel, font, league, day,
                        sample, LegacyOpeningCoachView.TrainingPositionName(tags[0]), null, out _);
                    other.anchoredPosition = existing.anchoredPosition;
                    yield return null;
                    var viewport = button("Contract Profile Ability").GetComponentInParent<ScrollRect>();
                    var evaluation = viewport.content.Find("evaluation/content");
                    var goals = evaluation.Find("upgrade/futureContent");
                    var unknown = LegacyTitleGameSettings.Localize("未知", "Unknown");
                    require(evaluation.Find("current/overall").gameObject.activeInHierarchy == (percent > 0) &&
                        (percent > 0 || evaluation.Find("current/Unknown Rating").GetComponent<Text>().text == unknown) &&
                        !evaluation.Find("upgrade/futureText/NoEvaluation").gameObject.activeInHierarchy &&
                        goals.Cast<Transform>().Count(t => t.gameObject.activeInHierarchy) == 2,
                        "Show the original goals without exposing a zero-knowledge rating.");
                    for (int i = 0; i < 2; i++)
                    {
                        var goal = goals.GetChild(i).Find("main");
                        var revealed = percent >= (i + 1) * 50;
                        require(goal.Find("overall").gameObject.activeInHierarchy == (percent >= 10) &&
                            (percent >= 10 || goal.Find("Unknown Rating").GetComponent<Text>().text == unknown) &&
                            (goal.Find("type").GetComponent<Text>().text != unknown) == revealed &&
                            (goal.Find("difficulty").GetComponent<Text>().text != unknown) == revealed &&
                            !goals.GetChild(i).Find("request").gameObject.activeInHierarchy,
                            $"Show goal {i} value and condition independently at {percent}%.");
                    }
                    if (percent == 50)
                    {
                        var group = viewport.content.Find("person/Position/Position");
                        var front = (RectTransform)group.Find("Position1");
                        var second = (RectTransform)group.Find("Position2");
                        var third = (RectTransform)group.Find("Position3");
                        var resting = (second.anchoredPosition, third.anchoredPosition);
                        var pointer = new PointerEventData(EventSystem.current)
                        {
                            position = RectTransformUtility.WorldToScreenPoint(null, front.TransformPoint(front.rect.center))
                        };
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(pointer, hits);
                        require(hits.Count != 0 && hits[0].gameObject.transform.IsChildOf(group),
                            "The front role must receive the pointer on the scouted side.");
                        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        foreach (var step in Capture("ExpandedRoles")) yield return step;
                        var caption = viewport.content.Find("person/competition").GetComponent<CanvasGroup>();
                        require(caption != null && caption.alpha == 0 &&
                            second.anchoredPosition.x >= front.anchoredPosition.x + front.rect.width - .1f &&
                            third.anchoredPosition.x <= front.anchoredPosition.x - front.rect.width + .1f &&
                            new[] { front, second, third }.All(t => t.gameObject.activeInHierarchy &&
                                !string.IsNullOrEmpty(t.Find("Text").GetComponent<Text>().text)),
                            "Reveal all three positions without overlaying each other.");
                        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        foreach (var step in Capture("CollapsedRoles")) yield return step;
                        require(caption.alpha == 1 && (second.anchoredPosition, third.anchoredPosition).Equals(resting),
                            "Restore the original position stack on pointer exit.");
                    }
                    viewport.verticalNormalizedPosition = .53f;
                    foreach (var step in Capture("Goals" + percent)) yield return step;
                    if (percent == 0)
                        foreach (var step in InspectAbilities("Hidden", new LegacyOpeningScouting.Report(0, 0, 0, 0)))
                            yield return step;
                    other.gameObject.SetActive(false);
                    Destroy(other.gameObject);
                }
                existing.gameObject.SetActive(true);
                yield return null;
                press("Close Free Player Side");
                yield return null;
                ClickStandalone(ScoutButton());
                foreach (var step in Capture("Scout")) yield return step;
                var feedback = home.GetComponentsInChildren<Text>().Single(item => item.name == "Search Feedback");
                var bounds = new Vector3[4];
                var back = new Vector3[4];
                feedback.rectTransform.GetWorldCorners(bounds);
                ((RectTransform)button("Back From Scout Search").transform).GetWorldCorners(back);
                require(bounds[2].x < back[0].x && feedback.cachedTextGenerator.characterCountVisible > 0 &&
                    TargetRow().GetComponentInParent<CanvasGroup>().alpha == 0, "Isolate the task page and keep feedback clear of Back.");
                require(button("Confirm Scout Search").IsInteractable() && !TargetRow().IsInteractable() &&
                    home.GetComponentsInChildren<Transform>().Single(t => t.name == "UIObserverTaskPanel")
                        .Find("Investigate/TargetPlayer/Name").GetComponent<Text>().text == targetName, "The clicked player is the target.");
                press("Back From Scout Search");
                yield return null;
                require(!Assigned(league) && ScoutButton().IsInteractable(), "Cancel does not dispatch an analyst.");
                ClickStandalone(ScoutButton());
                yield return null;
                press("Confirm Scout Search");
                foreach (var step in Capture("Assigned")) yield return step;
                require(!ScoutButton().IsInteractable() && Assigned(league) && Assigned(recoverySave.Load().Restore().League),
                    "The saved investigation prevents duplicate assignments.");
                ClickStandalone(TargetRow());
                yield return null;
                press("Contract Scout Player");
                foreach (var step in Capture("Progress")) yield return step;
                press("Confirm Scout Search");
                foreach (var step in Capture("Stop")) yield return step;
                press("Keep Scout Search");
                yield return null;
                require(Assigned(league), "Stay on the assignment when dismissal is cancelled.");
                press("Confirm Scout Search");
                yield return null;
                press("Stop Scout Search");
                foreach (var step in Capture("Back")) yield return step;
                require(!Assigned(league) && !Assigned(recoverySave.Load().Restore().League) && ScoutButton().IsInteractable() &&
                    league.Balance == cash && league.CupPoints == points, "Stop once, recover the button and preserve funds.");
                press("Market Analyst Tasks");
                foreach (var step in Capture("TasksIdle")) yield return step;
                require(button("Manage Market Search 0") == null && button("Market Investigations 0") == null,
                    "Do not mix idle analysts into the active task lists.");
                press("Toggle Market Task History");
                yield return null;
                press("Manage Market Search 0");
                yield return null;
                press("Confirm Scout Search");
                yield return null;
                var scouting = league.Scouting;
                var search = scouting.CurrentSeek(0);
                require(search != null && recoverySave.Load().Restore().League.Scouting.CurrentSeek(0) != null,
                    "The idle analyst can start a persistent search from the expanded desk.");
                press("Toggle Market Task History");
                foreach (var step in Capture("SearchOnly")) yield return step;
                require(button("Cancel Market Search 0") != null && button("Market Investigations 0") == null,
                    "The two columns must have independent empty states.");
                press("Cancel Market Search 0");
                yield return null;
                press("Keep Scout Search");
                yield return null;
                require(scouting.CurrentSeek(0) == search, "Keep the same search after dismissing the prompt.");

                press("Return to Market Offer");
                yield return null;
                var opponents = scouting.OpponentsOn(day).SelectMany(t => t.Members).Take(2).ToArray();
                require(scouting.Investigate(target, day, 0) && opponents.Length == 2 &&
                    opponents.All(rival => scouting.TryAssign(rival.Id, day)), "Prepare three parallel assignments.");
                press("Market Analyst Tasks");
                foreach (var step in Capture("Tasks3")) yield return step;
                for (int index = 0; index < 3; index++)
                {
                    var title = button("Market Investigations 0" + (index == 0 ? "" : " " + index))
                        .GetComponent<Text>();
                    var remaining = home.GetComponentsInChildren<Text>().Single(t => t.name ==
                        "Market Investigation Deadline 0 " + index);
                    require(title.text.Length > 0 && title.cachedTextGenerator.characterCountVisible == title.text.Length &&
                        remaining.text.Contains("7") && remaining.cachedTextGenerator.lineCount == 2 &&
                        button("Cancel Market Investigation 0 " + index).IsInteractable(),
                        "Every task has a readable linked player, countdown, date and separate cancellation.");
                }
                press("Market Investigations 0 1");
                foreach (var step in Capture("TasksProfile")) yield return step;
                require(!button("Cancel Market Search 0").IsInteractable() &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Investigation Name").text ==
                    opponents[0].Draft.PlayerIdentity.Nickname, "Open the exact assignment and lock the tasks below it.");
                press("Close Investigation Profile");
                yield return null;
                press("Cancel Market Investigation 0 1");
                yield return null;
                press("Keep Scout Search");
                yield return null;
                require(scouting.ActiveCount(day) == 3, "Dismissal preserves all three investigations.");
                for (int count = 2; count >= 1; count--)
                {
                    press("Cancel Market Investigation 0 1");
                    yield return null;
                    press("Stop Scout Search");
                    foreach (var step in Capture("Tasks" + count)) yield return step;
                    var restoredTasks = recoverySave.Load().Restore().League;
                    require(scouting.ActiveCount(day) == count && scouting.CurrentSeek(0) == search &&
                        restoredTasks.Scouting.ActiveCount(day) == count && Assigned(restoredTasks) &&
                        !restoredTasks.Scouting.ActiveInvestigator(opponents[0].Id, day).HasValue &&
                        restoredTasks.Scouting.ActiveInvestigator(opponents[1].Id, day).HasValue == (count == 2),
                        "Removing a middle row keeps the other assignments and search after reload.");
                }
                press("Cancel Market Search 0");
                foreach (var step in Capture("TasksStop")) yield return step;
                press("Stop Scout Search");
                foreach (var step in Capture("InvestigationsOnly")) yield return step;
                var saved = recoverySave.Load().Restore().League;
                require(scouting.CurrentSeek(0) == null && saved.Scouting.CurrentSeek(0) == null &&
                    button("Manage Market Search 0") == null && button("Market Investigations 0") != null &&
                    Assigned(saved) && saved.Balance == cash && saved.CupPoints == points,
                    "Stopping just the search must leave the free-agent assignment and funds intact.");
                press("Toggle Market Task History");
                foreach (var step in Capture("AllAnalysts")) yield return step;
                press("Return to Market Offer");
                yield return null;
                require(button("Market Scout Search") != null, "Return from the task desk to free agents.");

                // Use an unconnected market for the full-roster check. The real slot still has one analyst.
                source.StaffRecruitment.CheckFiveAnalysts(day);
                var deskIds = source.ObserversOn(day).Select(a => a.Staff.Id).ToArray();
                var deskModel = source.Scouting;
                var deskRivals = deskModel.OpponentsOn(day).SelectMany(t => t.Members).Take(5).ToArray();
                require(deskIds.Length == 5 && deskRivals.Length == 5 &&
                    Enumerable.Range(0, 5).All(i => deskModel.TryAssignTo(deskRivals[i].Id, day, deskIds[i])),
                    "Prepare distinct searches and investigations for all five analysts.");
                var originalMarket = button("Market Analyst Tasks").transform;
                while (originalMarket.name != "Club Free Market")
                    originalMarket = originalMarket.parent;
                originalMarket.gameObject.SetActive(false);
                int writes = 0;
                var desk = new LegacyOpeningFreeMarketView(originalMarket.parent, font, () => writes++, () => { },
                    () => { }, () => { });
                desk.Show(source, day);
                yield return null;
                Canvas.ForceUpdateCanvases();
                press("Market Analyst Tasks");
                yield return null;
                Canvas.ForceUpdateCanvases();
                ScrollRect SeekList() => button("Manage Market Search 0").GetComponentInParent<ScrollRect>();
                ScrollRect InvestigationList() => button("Market Investigations 0").GetComponentInParent<ScrollRect>();
                RollScoutingList(SeekList(), -1);
                RollScoutingList(InvestigationList(), -1);
                foreach (var step in Capture("FiveAnalysts")) yield return step;
                float seekY = SeekList().content.anchoredPosition.y;
                float investigateY = InvestigationList().content.anchoredPosition.y;
                require(seekY > 0 && investigateY > 0 &&
                    button("Market Investigations 4").GetComponent<Text>().text == deskRivals[4].Draft.PlayerIdentity.Nickname,
                    "Both views must reach the last analyst and the correct fifth player.");
                press("Market Investigations 4");
                foreach (var step in Capture("FifthProfile")) yield return step;
                press("Close Investigation Profile");
                yield return null;
                press("Cancel Market Investigation 4 0");
                yield return null;
                press("Stop Scout Search");
                foreach (var step in Capture("FourInvestigations")) yield return step;
                float remainingY = InvestigationList().content.anchoredPosition.y;
                require(writes == 1 && button("Market Investigations 4") == null &&
                    Mathf.Abs(SeekList().content.anchoredPosition.y - seekY) < 1 &&
                    remainingY > 0 && remainingY < investigateY &&
                    deskModel.ActiveInvestigator(deskRivals[4].Id, day) == null &&
                    deskModel.ActiveInvestigator(deskRivals[3].Id, day) == deskIds[3],
                    "Only the investigation list shortens, with analyst four still at the bottom.");
                press("Cancel Market Search 4");
                yield return null;
                press("Stop Scout Search");
                foreach (var step in Capture("FourSearches")) yield return step;
                require(writes == 2 && deskModel.CurrentSeek(deskIds[4]) == null &&
                    deskModel.CurrentSeek(deskIds[3]) != null &&
                    Mathf.Abs(InvestigationList().content.anchoredPosition.y - remainingY) < 1 &&
                    SeekList().content.anchoredPosition.y > 0 && SeekList().content.anchoredPosition.y < seekY &&
                    recoverySave.Load().Restore().League.ObserversOn(day).Count() == 1,
                    "Stopping the last search preserves the other column and never writes test appointments.");

                press("Return to Market Offer");
                yield return null;
                var deskTarget = source.Recruitment.Market(day).Single(c => c.Sequence == target.Sequence);
                targetName = deskTarget.Player.PlayerIdentity.Nickname;
                int Load(int analyst) => deskModel.ActiveCountFor(day, analyst);
                void Fill(int analyst)
                {
                    for (int count = Load(analyst); count < LegacyOpeningScouting.Capacity; count++)
                    {
                        var opponent = deskModel.OpponentsOn(day).SelectMany(team => team.Members)
                            .First(m => deskModel.CanAssignTo(m.Id, day, analyst));
                        require(deskModel.TryAssignTo(opponent.Id, day, analyst), "Fill the analyst's next investigation slot.");
                    }
                }
                bool Picked(int i) => button("Select Search Analyst " + i).transform.parent.Find("SelectBtn").gameObject.activeSelf;
                IEnumerable CheckLimit(bool allBusy)
                {
                    var loads = deskIds.Select(Load).ToArray();
                    int before = writes;
                    press("Confirm Scout Search");
                    foreach (var step in Capture(allBusy ? "AllInvestigatorsFull" : "InvestigatorFull")) yield return step;
                    var ok = button("Dismiss Investigation Capacity Notice");
                    require(ok != null && ok.IsInteractable() && !button("Confirm Scout Search").IsInteractable(),
                        "A full analyst must open a notice and block the task picker.");
                    var box = ok.transform.parent.parent;
                    var message = box.Find("content").GetComponent<Text>();
                    string expected = allBusy ? LegacyTitleGameSettings.Localize("等待考察完成", "Wait for one") :
                        LegacyTitleGameSettings.Localize("改选其他分析师", "Choose another analyst");
                    require(box.GetComponentsInChildren<Button>().Length == 1 && message.text.Contains(expected) &&
                        message.cachedTextGenerator.characterCountVisible >= message.text.Length,
                        "Offer a switch only when another analyst has room.");
                    press("Dismiss Investigation Capacity Notice");
                    yield return null;
                    require(Picked(0) && button("Confirm Scout Search").IsInteractable() && writes == before &&
                        deskModel.Investigator(deskTarget, day) == null && loads.SequenceEqual(deskIds.Select(Load)) &&
                        !deskModel.Investigate(deskTarget, day, deskIds[0]) &&
                        GameObject.Find("UIObserverTaskPanel").transform.Find("Investigate/TargetPlayer/Name").GetComponent<Text>().text == targetName,
                        "Keep the selected analyst, original target and every existing assignment. Never start a fourth.");
                }
                foreach (var analyst in deskIds.Take(3)) Fill(analyst);
                ScrollTo((RectTransform)TargetRow().transform);
                yield return null;
                ClickStandalone(ScoutButton());
                yield return null;
                require(Picked(3), "Skip three full analysts when preselecting an investigator.");
                press("Select Search Analyst 0");
                yield return null;
                press("Close Staff Contract Profile");
                yield return null;
                foreach (var step in CheckLimit(false)) yield return step;
                press("Select Search Analyst 3");
                yield return null;
                press("Close Staff Contract Profile");
                yield return null;
                press("Confirm Scout Search");
                yield return null;
                require(writes == 3 && deskModel.Investigator(deskTarget, day) == deskIds[3],
                    "Switch to an available analyst and dispatch the same target exactly once.");
                foreach (var analyst in deskIds.Skip(3)) Fill(analyst);
                ScrollTo((RectTransform)TargetRow().transform);
                yield return null;
                ClickStandalone(TargetRow());
                yield return null;
                press("Contract Scout Player");
                yield return null;
                require(Picked(3), "Keep the assigned analyst selected even when everyone is full.");
                press("Confirm Scout Search");
                yield return null;
                press("Stop Scout Search");
                yield return null;
                require(writes == 4 && Load(deskIds[3]) == 2 && deskModel.Investigator(deskTarget, day) == null,
                    "An existing investigation can still be cancelled at full capacity.");
                Fill(deskIds[3]);
                ScrollTo((RectTransform)TargetRow().transform);
                yield return null;
                ClickStandalone(ScoutButton());
                yield return null;
                foreach (var step in CheckLimit(true)) yield return step;
                press("Back From Scout Search");
                yield return null;
                require(ScoutButton().IsInteractable() && recoverySave.Load().Restore().League.ObserversOn(day).Count() == 1,
                    "Return to the same target without writing the isolated desk to the career save.");
                yield break;
            }
            if (phase is "PlayerTerms" or "FpsTerms")
            {
                var check = InspectPlayerTerms(phase, press, button, snapshot, require);
                while (check.MoveNext()) yield return check.Current;
                yield break;
            }
            // This untouched in-memory copy exercises a public signing, independent of the on-screen bids.
            var bid = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            var publicMarket = source.Recruitment;
            var recruit = publicMarket.Market(day).First(candidate =>
            {
                var offer = publicMarket.Quote(candidate, day, bid);
                return offer.Accepted && publicMarket.CanAfford(offer);
            });
            var old = recruit.Player.PlayerIdentity;
            var appearance = new LegacyOpeningLeague.PlayerEdit("NewFace8", old.FirstName, old.LastName, old.Nation, "11.png");
            require(source.ApplyProspectEdit(recruit, day, appearance) == LegacyOpeningLeague.PlayerEditRejection.None,
                "Edit the chosen public prospect before signing.");
            LegacyOpeningLeague ReloadProspect(LegacyOpeningLeague state) =>
                JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(JsonUtility.ToJson(state.CaptureCheckpoint(day))).Restore().League;
            var signing = ReloadProspect(source);
            var listedRecruit = signing.Recruitment.Market(day).Single(candidate => candidate.Sequence == recruit.Sequence);
            int signedId = signing.RecruitedMemberId(listedRecruit.Sequence);
            require(listedRecruit.Player.PlayerIdentity.Nickname == "NewFace8" && signing.Recruitment.TrySign(listedRecruit, day, bid),
                "The free agent must remain negotiable after the first save.");
            var hiredClub = ReloadProspect(signing);
            var hired = hiredClub.AllPlayerMembers.Single(member => member.Id == signedId);
            require(hired.Draft.PlayerIdentity.Nickname == "NewFace8" && hired.Draft.PlayerIdentity.CustomFigure == "11.png" &&
                !hiredClub.Recruitment.Market(day).Any(candidate => candidate.Sequence == recruit.Sequence) &&
                hiredClub.CaptureRosterIdentities(day).Count(row => row.memberId == signedId && !row.freeAgent) == 1,
                "Persist the signed identity exactly once and retire its old offer.");

            press("Sort Free Agent age");
            yield return null;
            ClickStandalone(Row("Free Agent"));
            foreach (var step in Capture("PlayerSide")) yield return step;
            require(button("Open Side Contract") != null && button("Close Free Player Side") != null &&
                button("Market Scout Search") != null, "Opening a profile must preserve the free agent list.");
            foreach (var step in InspectOverview("Known", new LegacyOpeningScouting.Report(1, 1, 0, 0)))
                yield return step;
            foreach (var step in InspectAbilities("Known", new LegacyOpeningScouting.Report(1, 1, 0, 0)))
                yield return step;
            press("Open Free Player Relationships");
            foreach (var step in Capture("Relations")) yield return step;
            foreach (var step in CheckMarketRelationships(press, button, Capture, require, "FreeRelation")) yield return step;
            press("Close Candidate Relationships");
            yield return null;
            press("Open Side Contract");
            foreach (var step in Capture("Terms")) yield return step;
            require(!button("Confirm Free Agent Signing").IsInteractable() && button("Send Player Terms") != null &&
                home.GetComponentsInChildren<Dropdown>().Count(d => d.name.StartsWith("Player Clause ")) == 7,
                "An unopened offer needs seven clauses and must not sign the player.");
            require(home.GetComponentsInChildren<Image>().Count(image => image.name == "Eyes" && image.sprite != null) >= 2,
                "The contract and side portrait must include the eye layers.");
            press("Hide Contract Profile");
            yield return null;
            press("Show Contract Profile");
            yield return null;
            press("Contract Profile Ability");
            foreach (var step in Capture("PlayerSkills")) yield return step;
            press("Contract Profile Overview");
            yield return null;
            press("Toggle Player Claims");
            foreach (var step in Capture("AllClauses")) yield return step;
            press("Cancel Player Contract");
            foreach (var step in Capture("FreeAgain")) yield return step;
            press("Open Listed Transfers");
            foreach (var step in Capture("Listed")) yield return step;
            string name = PlayerName();
            var first = market.Listings(day).First().Player;
            require(name == first.Draft.PlayerIdentity.Nickname, "The first offer must match the displayed name.");
            foreach (var step in CheckDispatch(first.Id, name, false)) yield return step;
            ClickStandalone(Row("Contract Candidate"));
            yield return null;
            foreach (var step in EditMarketIdentity(false, name, "Offer72", "Offer")) yield return step;
            name = "Offer72";
            var restoredListing = recoverySave.Load().Restore().League.ContractMarket.AllListings(day)
                .Single(item => item.Seller.Id == first.TeamId && item.Player.Id == first.Id);
            require(PlayerName() == name && restoredListing.Player.Draft.PlayerIdentity.Nickname == name &&
                !string.IsNullOrEmpty(restoredListing.Player.Draft.PlayerIdentity.CustomFigure),
                "The original seller should still list the same player with the edited identity.");
            press("Close Listed Profile");
            yield return null;
            foreach (var step in InspectMarketMenus(press, Capture, require)) yield return step;
            press("Market Conditions");
            foreach (var step in Capture("Conditions")) yield return step;
            press("Choose Market Age");
            foreach (var step in Capture("AgeRule")) yield return step;
            require(market.CaptureFilters().Length == 0 && home.GetComponentsInChildren<InputField>()
                .Any(input => input.text == "20"), "Draft age should not replace the current filter before Search.");
            press("Market Abilities");
            foreach (var step in Capture("Abilities")) yield return step;
            press("Choose Ability 0");
            yield return null;
            press("Move Market Rule Up 1");
            foreach (var step in Capture("Reordered")) yield return step;
            press("Delete Market Rule 0");
            yield return null;
            press("Search Market Rules");
            foreach (var step in Capture("Searched")) yield return step;
            var filters = market.CaptureFilters();
            require(filters.Length == 1 && filters[0].First == 20 &&
                filters[0].Kind == LegacyOpeningContractMarket.FilterKind.Age &&
                filters[0].Compare == LegacyOpeningContractMarket.Comparison.AtLeast &&
                home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").All(b =>
                    int.Parse(b.transform.Find("Age").GetComponent<Text>().text) >= 20), "Only players meeting the age rule.");
            press("Open Listed Transfer Filters");
            foreach (var step in Capture("Editor")) yield return step;
            Toggle RuleToggle(int index) => home.GetComponentsInChildren<Toggle>()
                .Single(control => control.name == "Toggle Listed Filter " + index);
            press("Edit Listed Filter 0");
            yield return null;
            var ruleAge = home.GetComponentsInChildren<InputField>().Single(input => input.name == "Listed Filter First");
            require(ruleAge.text == "20" && RuleToggle(0).isOn, "Age rule should be enabled with the saved minimum.");
            ruleAge.text = "0";
            ClickStandalone(RuleToggle(0));
            yield return null;
            require(RuleToggle(0).isOn && home.GetComponentsInChildren<Text>().Any(label =>
                label.name == "Listed Filter Error" && !string.IsNullOrEmpty(label.text)),
                "An invalid age must not disable the rule.");
            ruleAge.text = "21";
            ClickStandalone(RuleToggle(0));
            yield return null;
            require(!RuleToggle(0).isOn && button("Edit Listed Filter 0").GetComponentInChildren<Text>().text.Contains("21"),
                "Disabling a rule should preserve its updated draft.");
            press("New Listed Transfer Condition");
            yield return null;
            press("Save Listed Transfer Condition");
            yield return null;
            press("Move Listed Filter Up 1");
            foreach (var step in Capture("EditorReordered")) yield return step;
            require(RuleToggle(0).isOn && !RuleToggle(1).isOn &&
                button("Edit Listed Filter 1").GetComponentInChildren<Text>().text.Contains("21"),
                "Rule order and the disabled state should move together.");
            press("Remove Listed Filter 0");
            yield return null;
            require(!RuleToggle(0).isOn && !button("Move Listed Filter Down 0").IsInteractable(),
                "Deleting the other rule must keep the disabled age draft.");
            press("Cancel Listed Transfer Filters");
            yield return null;
            filters = market.CaptureFilters();
            require(filters.Length == 1 && !filters[0].Disabled && filters[0].First == 20,
                "Cancelling must leave the last applied search intact.");
            press("Reset Market Rules");
            yield return null;
            require(market.CaptureFilters().Length == 0 && PlayerName() == name, "Reset must restore the original player order.");
            ClickStandalone(Row("Follow Listed Player"));
            yield return null;
            var own = league.AllPlayerMembers.First();
            var agent = league.Recruitment.Market(day).First();
            var agentId = league.RecruitedMemberId(agent.Sequence);
            market.ToggleFollow(own.Id);
            market.ToggleFollow(agentId);
            press("Toggle Followed Listings");
            foreach (var step in Capture("Favourite")) yield return step;
            require(market.IsFollowed(first.Id) && PlayerName() == name &&
                !button("Own Player Transfer").IsInteractable() && button("Negotiate Market Agent").IsInteractable(),
                "Favourites must include the listed player, a non-purchasable teammate and a free agent.");
            foreach (var step in CheckGreyOffer("Own Player Transfer", LegacyTitleGameSettings.Localize(
                "选手已经在你的队伍里", "This player is already on your team."), "Own")) yield return step;
            press("Market Teammate");
            foreach (var step in Capture("Teammate")) yield return step;
            string ProfileName(string side) => home.GetComponentsInChildren<Transform>().Single(t => t.name == side)
                .Find("Title/Text").GetComponent<Text>().text;
            var ownIcon = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Market Teammate Profile")
                .GetComponentInChildren<ScrollRect>().content.Find("person/gameType").GetComponent<Image>();
            require(ProfileName("Market Teammate Profile") == own.Draft.PlayerIdentity.Nickname &&
                ownIcon.gameObject.activeInHierarchy && ownIcon.sprite.name == league.GameType.ToString(),
                "Own profile must use the current game icon in the list.");
            foreach (var step in EditMarketIdentity(false, own.Draft.PlayerIdentity.Nickname, "Ours45", "Own")) yield return step;
            require(ProfileName("Market Teammate Profile") == "Ours45" &&
                Row("Market Teammate").transform.Find("nickName").GetComponent<Text>().text == "Ours45" &&
                recoverySave.Load().Restore().League.AllPlayerMembers.Single(p => p.Id == own.Id).Draft.PlayerIdentity.Nickname == "Ours45",
                "Refresh the replaced squad member in both the favourites and the current profile.");
            press("Close Market Player Profile");
            yield return null;
            press("Market Free Agent");
            foreach (var step in Capture("Agent")) yield return step;
            require(ProfileName("Market Agent Profile") == agent.Player.PlayerIdentity.Nickname, "Free agent in the list.");
            foreach (var step in EditMarketIdentity(true, agent.Player.PlayerIdentity.Nickname, "Agent56", "Agent")) yield return step;
            require(ProfileName("Market Agent Profile") == "Agent56" &&
                Row("Market Free Agent").transform.Find("nickName").GetComponent<Text>().text == "Agent56" &&
                recoverySave.Load().Restore().League.Recruitment.Market(day).Single(p => p.Sequence == agent.Sequence)
                    .Player.PlayerIdentity.Nickname == "Agent56", "Refresh a followed free agent before opening player terms.");
            press("Open Market Agent Contract");
            foreach (var step in Capture("DirectContract")) yield return step;
            require(button("Send Player Terms") != null && button("Accept Listed Transfer") == null &&
                ProfileName("Player Contract Profile") == agent.Player.PlayerIdentity.Nickname,
                "A free agent goes directly to player terms, without a selling club.");
            press("Cancel Player Contract");
            yield return null;
            require(button("Market Free Agent") != null && button("Market Teammate") != null && PlayerName() == name,
                "Cancelling player terms must return to the combined favourites.");
            press("Follow Market Teammate");
            yield return null;
            press("Follow Market Agent");
            yield return null;
            require(!market.IsFollowed(own.Id) && !market.IsFollowed(agentId) && market.IsFollowed(first.Id) &&
                button("Market Free Agent") == null && button("Market Teammate") == null,
                "Removing favourites affects only the selected rows.");
            press("All Transfer Players");
            foreach (var step in Capture("All")) yield return step;
            var ids = market.AllListings(day).Concat(market.DirectOffers(day)).Select(q => q.Player.Id)
                .Concat(league.AllPlayerMembers.Select(p => p.Id))
                .Concat(league.Recruitment.Market(day).Select(a => league.RecruitedMemberId(a.Sequence))).ToArray();
            int expected = game == LegacyOpeningConfig.Game.FPS ? 1920 : 2400;
            require(ids.Length == expected && ids.Distinct().Count() == expected &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Transfer Filter Result").text.Contains(expected.ToString()),
                "Each player must appear once in the original global market.");
            var scroll = Row("Contract Candidate").GetComponentInParent<ScrollRect>();
            var wheel = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { scrollDelta = new Vector2(0, -12) };
            scroll.OnScroll(wheel);
            yield return null;
            foreach (var step in Capture("Wheel")) yield return step;
            require(PlayerName() == market.AllListings(day)[12].Player.Draft.PlayerIdentity.Nickname &&
                home.GetComponentsInChildren<Button>().Count(b => b.name == "Contract Candidate") == 10,
                "The wheel crosses page boundaries without duplicating the loaded rows.");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            foreach (var step in Capture("End")) yield return step;
            require(home.GetComponentsInChildren<Button>().Count(b => b.name == "Market Free Agent") == 5 &&
                home.GetComponentsInChildren<Button>().Count(b => b.name == "Market Teammate") == 5 &&
                home.GetComponentsInChildren<Button>().Last(b => b.name == "Market Free Agent")
                    .transform.Find("nickName").GetComponent<Text>().text == league.Recruitment.Market(day).Last().Player.PlayerIdentity.Nickname &&
                !button("Next Contract Page").IsInteractable(), "Scroll to both groups at the end of the roster.");
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            yield return null;
            require(PlayerName() == market.AllListings(day)[0].Player.Draft.PlayerIdentity.Nickname,
                "The top of the roster must be restored after a full scroll.");
            press("Sort Listings Age");
            foreach (var step in Capture("Age")) yield return step;
            press("Next Contract Page");
            foreach (var step in Capture("Page2")) yield return step;
            name = PlayerName();
            ClickStandalone(Row("Contract Candidate"));
            foreach (var step in Capture("Profile")) yield return step;
            require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text == name,
                "Sorted profile must belong to the player clicked.");
            require(button("Next Contract Page") != null && PlayerName() == name &&
                button("Open Listed Player Relationships") != null && button("Scout Listed Profile") != null,
                "Inspecting a rival must preserve the sorted list and show the live scouting desk.");
            foreach (var step in EditMarketIdentity(false, name, "Listed83")) yield return step;
            name = "Listed83";
            var editedOffer = market.DirectOffers(day).Single(item => item.Player.Draft.PlayerIdentity.Nickname == name);
            var savedMarket = recoverySave.Load().Restore().League;
            var restoredOffer = savedMarket.ContractMarket.FindOffer(editedOffer.Seller.Id, editedOffer.Player.Id, day);
            require(PlayerName() == name && home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text == name &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Transfer List Page").text.StartsWith("2 / "),
                "Preserve the updated player on the inspected page.");
            require(restoredOffer is { Direct: true } && restoredOffer.Player.Draft.PlayerIdentity.Nickname == name &&
                !string.IsNullOrEmpty(restoredOffer.Player.Draft.PlayerIdentity.CustomFigure) &&
                savedMarket.ContractMarket.AllListings(day).Any(item => item.Player.Id == first.Id &&
                    item.Player.Draft.PlayerIdentity.Nickname == "Offer72"),
                "Restore the unlisted player and portrait without losing the earlier listed player.");
            foreach (var step in InspectSeller(editedOffer.Seller.Id, false)) yield return step;
            foreach (var step in InspectOverview("Listed", null)) yield return step;
            foreach (var step in InspectAbilities("Listed", null)) yield return step;
            press("Contract Profile Ability");
            foreach (var step in Capture("ListedAbility")) yield return step;
            press("Contract Profile Overview");
            yield return null;
            press("Close Listed Profile");
            yield return null;
            require(PlayerName() == name && button("Back To Listing") == null,
                "Closing the side must not open a quote or change the page.");
            ClickStandalone(Row("Contract Candidate"));
            yield return null;
            press("Compare Market Player");
            foreach (var step in Capture("Comparison")) yield return step;
            require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text == name,
                "The comparison must use the player inspected on this page.");
            press("Back To Listing");
            foreach (var step in Capture("Quote")) yield return step;
            var quoteSide = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Transfer Quote Side");
            require(quoteSide.Find("Member/Head/name").GetComponent<Text>().text == name &&
                quoteSide.Find("Contract/EndDate").GetComponent<Text>().text.Length > 0 &&
                button("Review Transfer Terms").transform.parent == quoteSide &&
                button("Confirm Contract Transaction").transform.parent == quoteSide &&
                GameObject.Find("Contract Market Content") == null && PlayerName() == name &&
                Row("Contract Candidate").GetComponentInParent<ScrollRect>() == scroll,
                "Quoting must keep the original list and the selected player's side, without the separate compact grid.");
            foreach (string term in new[] { "StartDate", "EndDate", "Salary", "SignFee", "TransferFee", "Penalty", "MatchBonus", "SeasonBonus" })
            {
                var amount = quoteSide.Find("Contract/" + term).GetComponent<Text>();
                var caption = quoteSide.Find("Contract/Bg/" + term + "Label").GetComponent<Text>();
                require(new[] { caption, amount }.All(t => t.text.Length > 0 &&
                    t.cachedTextGenerator.characterCountVisible >= t.text.Length), "Render both fields of " + term);
            }
            if (button("Plan Transfer Lineup")?.IsInteractable() == true)
            {
                var startersBeforePlan = league.PlayerTeam.Members.ToArray();
                press("Plan Transfer Lineup");
                foreach (var step in Capture("TransferLineup")) yield return step;
                var plan = GameObject.Find("Contract Lineup Sheet").transform;
                require(plan.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Length == startersBeforePlan.Length &&
                    !plan.Find("Incoming Reserve Card/Overall").gameObject.activeSelf &&
                    !button("Confirm Contract Transaction").IsInteractable() &&
                    button("Plan Transfer Slot 2").GetComponentInChildren<Text>().text.Contains(
                        startersBeforePlan[2].Draft.PlayerIdentity.Nickname), "Show the proposed replacement and block payment.");
                press("Plan Transfer Slot 2");
                foreach (var step in Capture("TransferPlanned")) yield return step;
                press("Plan Transfer Lineup");
                yield return null;
                press("Cancel Transfer Plan");
                yield return null;
                require(GameObject.Find("Contract Costs").GetComponent<Text>().text.Contains(
                    startersBeforePlan[2].Draft.PlayerIdentity.Nickname), "Keep the planned starter after cancelling the picker.");
                press("Plan Transfer Lineup");
                yield return null;
                press("Plan Transfer Bench");
                yield return null;
                require(startersBeforePlan.SequenceEqual(league.PlayerTeam.Members) && league.Balance == cash &&
                    league.CupPoints == points && PlayerName() == name, "Planning does not move players or pay a transfer fee.");
            }
            press("Review Transfer Terms");
            foreach (var step in Capture("TransferTerms")) yield return step;
            require(button("Accept Listed Transfer") != null && button("Close Listed Profile") != null &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text == name,
                "The carried contract review must show the matching player beside it.");
            foreach (var step in InspectSeller(editedOffer.Seller.Id, true)) yield return step;
            var clubStrip = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "UIContractTransfer");
            var masthead = clubStrip.Find("Team/clubicon/name").GetComponent<Button>();
            var accept = button("Accept Listed Transfer");
            bool canBuy = accept.IsInteractable();
            require(masthead.GetComponent<Text>().text == editedOffer.Seller.Name &&
                masthead.transform.parent.parent.name == "Team", "Use the separate seller in the transfer form.");
            ClickStandalone(masthead);
            foreach (var step in Capture("TermsClub")) yield return step;
            require(button("Accept Listed Transfer") == null && button("Open Transfer Seller") == null &&
                button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text ==
                editedOffer.Seller.Members[0].Draft.PlayerIdentity.Nickname, "Show only this seller's team.");
            press("Close Team Home");
            foreach (var step in Capture("TermsClubReturn")) yield return step;
            require(masthead.IsInteractable() && clubStrip.Find("Team/clubicon/name").GetComponent<Button>() == masthead && button("Accept Listed Transfer") == accept &&
                accept.IsInteractable() == canBuy && league.Balance == cash && league.CupPoints == points,
                "Keep the exact terms and purchase eligibility on return from the seller.");
            press("Cancel Transfer Review");
            yield return null;
            require(quoteSide.gameObject.activeInHierarchy && PlayerName() == name &&
                quoteSide.Find("Member/Head/name").GetComponent<Text>().text == name,
                "Closing the fee review must restore the same player beside the market.");
            press("Close Contract Market");
            foreach (var step in Capture("ListReturn")) yield return step;
            require(PlayerName() == name && home.GetComponentsInChildren<Text>()
                .Single(t => t.name == "Transfer List Page").text.StartsWith("2 / "),
                "A quote must return to the same page, order and market scope.");
            press("Unlisted Players Tab");
            foreach (var step in Capture("Unlisted")) yield return step;
            press("Dismiss Contract Market");
            yield return null;
            require(button("Open Listed Transfers") != null && league.Balance == cash && league.CupPoints == points &&
                home.CurrentDate == day, "Close without advancing or paying for an unconfirmed offer.");
            Button[] VisibleAgents() => home.GetComponentsInChildren<Button>().Where(row => row.name == "Free Agent").ToArray();
            string[] AgentNames() => VisibleAgents().Select(row => row.transform.Find("nickName").GetComponent<Text>().text).ToArray();
            string SelectedAgent() => VisibleAgents().Single(row => ((Color32)row.image.color).Equals(new Color32(21, 212, 255, 64)))
                .transform.Find("nickName").GetComponent<Text>().text;
            string ageRule = VisibleAgents().Last().transform.Find("Age").GetComponent<Text>().text;
            press("Open Free Agent Filters");
            yield return null;
            press("condition");
            yield return null;
            press("Market Condition Age");
            yield return null;
            home.GetComponentsInChildren<InputField>().Single(input => input.name == "Listed Filter First").text = ageRule;
            press("Apply Listed Transfer Filters");
            yield return null;
            press("Sort Free Agent id");
            foreach (var step in Capture("BeforeRivals")) yield return step;
            var previousNames = AgentNames();
            string beforeRivals = SelectedAgent();
            string filterActive = LegacyTitleGameSettings.Localize("退出筛选", "Turn off filters");
            require(previousNames.Length > 0 && VisibleAgents().All(row => row.transform.Find("Age")
                .GetComponent<Text>().text == ageRule) && button("Toggle Free Agent Filters").GetComponentInChildren<Text>().text == filterActive,
                "The age rule should be active before scouting rival clubs.");
            press("Browse Rival Clubs");
            foreach (var step in Capture("Rivals")) yield return step;
            string RivalName() => home.GetComponentsInChildren<Text>().Single(t => t.name == "Rival Name").text;
            var rival = league.Scouting.OpponentsOn(day).First().Members[0];
            require(RivalName() == rival.Draft.PlayerIdentity.Nickname && button("Review Rival Offer") != null,
                "The opponent pane must show the selected player and team.");
            Button[] ScoutRows(string id) => home.GetComponentsInChildren<Button>().Where(b => b.name == id).ToArray();
            void RollScoutingList(ScrollRect view, int direction)
            {
                var viewport = view.viewport;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(view.GetComponentInParent<Canvas>().worldCamera,
                        viewport.TransformPoint(viewport.rect.center)),
                    scrollDelta = Vector2.up * direction * 20
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler)
                    == view.gameObject, "Scroll the original list through the visible opponent rows.");
            }
            var clubScroll = ScoutRows("Rival Club")[0].GetComponentInParent<ScrollRect>();
            var rosterScroll = ScoutRows("Rival Player")[0].GetComponentInParent<ScrollRect>();
            var leagueClubs = league.Scouting.OpponentsOn(day).ToArray();
            require(clubScroll.verticalScrollbar.isActiveAndEnabled && rosterScroll.verticalScrollbar.isActiveAndEnabled &&
                clubScroll.content.rect.height > clubScroll.viewport.rect.height &&
                rosterScroll.content.rect.height > rosterScroll.viewport.rect.height, "Exercise two full-length scout lists.");
            RollScoutingList(clubScroll, -1);
            yield return null;
            ClickStandalone(ScoutRows("Rival Club").Last());
            yield return null;
            var finalRoster = leagueClubs.Last().Members;
            require(RivalName() == finalRoster[0].Draft.PlayerIdentity.Nickname, "Select the last club through its visible row.");
            RollScoutingList(rosterScroll, -1);
            yield return null;
            var endPlayer = finalRoster.Last();
            bool wasFollowed = league.ContractMarket.IsFollowed(endPlayer.Id);
            float bottomOffset = rosterScroll.content.anchoredPosition.y;
            ClickStandalone(ScoutRows("Follow Rival Player").Last());
            yield return null;
            require(league.ContractMarket.IsFollowed(endPlayer.Id) != wasFollowed &&
                Mathf.Abs(bottomOffset - rosterScroll.content.anchoredPosition.y) < .5f &&
                RivalName() == finalRoster[0].Draft.PlayerIdentity.Nickname, "Following a scrolled rival must not jump to the selected captain.");
            ClickStandalone(ScoutRows("Follow Rival Player").Last());
            yield return null;
            ClickStandalone(ScoutRows("Rival Player").Last());
            foreach (var step in Capture("RivalLast")) yield return step;
            require(RivalName() == endPlayer.Draft.PlayerIdentity.Nickname &&
                league.ContractMarket.IsFollowed(endPlayer.Id) == wasFollowed &&
                Mathf.Abs(ScoutRows("Rival Player").Last().transform.position.y -
                    ScoutRows("Follow Rival Player").Last().transform.position.y) < .5f,
                "Watchlist control, player side and scrolled nickname must belong to the same player.");
            float clubOffset = clubScroll.content.anchoredPosition.y;
            float playerOffset = rosterScroll.content.anchoredPosition.y;
            ClickStandalone(ScoutRows("Rival Club").Last().transform.Find("Open Scouting Club").GetComponent<Button>());
            foreach (var step in Capture("RivalClub")) yield return step;
            require(button("Close Scouting") == null && finalRoster.Select((player, index) =>
                    button("Team Member " + index).transform.Find("person/nickname").GetComponent<Text>().text ==
                    player.Draft.PlayerIdentity.Nickname).All(same => same),
                "Opening the last badge must show the original team page for this rival.");
            press("Team Member 0");
            foreach (var step in Capture("RivalMember")) yield return step;
            require(home.GetComponentsInChildren<Text>().Single(text => text.name == "Listed Name").text ==
                finalRoster[0].Draft.PlayerIdentity.Nickname, "Inspect the rival in that team's roster.");
            press("Close Rival Member");
            yield return null;
            press("Close Team Home");
            foreach (var step in Capture("RivalClubBack")) yield return step;
            require(RivalName() == endPlayer.Draft.PlayerIdentity.Nickname &&
                Mathf.Abs(clubScroll.content.anchoredPosition.y - clubOffset) < .5f &&
                Mathf.Abs(rosterScroll.content.anchoredPosition.y - playerOffset) < .5f &&
                league.Balance == cash && league.CupPoints == points && home.CurrentDate == day,
                "The team badge must return to both scroll offsets and the selected scouting target without payment.");
            RollScoutingList(clubScroll, 1);
            yield return null;
            ClickStandalone(ScoutRows("Rival Club")[0]);
            yield return null;
            require(RivalName() == rival.Draft.PlayerIdentity.Nickname && rosterScroll.content.anchoredPosition.y < .5f,
                "Changing club must reveal its first player.");
            press("Contract Profile Ability");
            foreach (var step in Capture("RivalSkills")) yield return step;
            press("Contract Profile Overview");
            yield return null;
            press("Scout Listed Profile");
            foreach (var step in Capture("Assign")) yield return step;
            press("Confirm Scout Search");
            foreach (var step in Capture("Assigned")) yield return step;
            require(league.Scouting.GetReport(rival.Id, day).Remaining > 0 && RivalName() == rival.Draft.PlayerIdentity.Nickname &&
                recoverySave.Load().Restore().League.Scouting.GetReport(rival.Id, day).Remaining > 0,
                "An investigation must follow its player and survive recovery.");
            press("Close Rival Player Side");
            yield return null;

            int? assignedId = league.Scouting.ActiveInvestigator(rival.Id, day);
            var assignedAnalyst = league.ObserverOn(assignedId.Value, day).Value.Staff;
            var scoutDesk = button("Inspect Scouting Analyst").transform.parent.parent;
            var assignedName = scoutDesk.Find("Desk Analyst/Icon/Assigned Observer").GetComponent<Text>();
            var scoutTargetName = scoutDesk.Find("Desk Target/Scouting Candidate").GetComponent<Text>();
            require(assignedName.text == assignedAnalyst.Name && scoutTargetName.text.StartsWith(rival.Draft.PlayerIdentity.Nickname) &&
                assignedName.cachedTextGenerator.characterCountVisible >= assignedName.text.Length &&
                scoutTargetName.cachedTextGenerator.characterCountVisible >= scoutTargetName.text.Length &&
                scoutDesk.Find("Desk Analyst/Icon").GetComponent<Image>().sprite != null &&
                scoutDesk.Find("Desk Target/Overall").gameObject.activeInHierarchy == league.Scouting.GetReport(rival.Id, day).FullKnowledge,
                "Keep the scout, rival and the known rating on their original cards.");
            press("Inspect Scouting Analyst");
            foreach (var step in Capture("DeskAnalyst")) yield return step;
            var staffSheet = home.GetComponentsInChildren<LegacyOpeningStaffDetail>().Single();
            var staffContent = staffSheet.transform.Find("Observer").GetComponent<ScrollRect>().content;
            require(staffContent.Find("Original Staff Profile Header/name/name").GetComponent<Text>().text == assignedAnalyst.Name,
                "Open the selected analyst without replacing the investigation.");
            press("Staff Analyst Tasks");
            foreach (var step in Capture("DeskTasks")) yield return step;
            press("Close Staff Contract Profile");
            yield return null;
            press("Inspect Scouting Target");
            foreach (var step in Capture("DeskTarget")) yield return step;
            var deskControls = home.GetComponentsInChildren<CanvasGroup>().Single(group => group.name == "Scouting Panel");
            require(deskControls.alpha == 0 && !deskControls.interactable && !deskControls.blocksRaycasts,
                "The original profile must not show the rival list through its translucent paper.");
            require(button("Close Scouting Profile") != null && league.Scouting.ActiveInvestigator(rival.Id, day) == assignedId &&
                league.Scouting.GetReport(rival.Id, day).Remaining == recoverySave.Load().Restore().League.Scouting.GetReport(rival.Id, day).Remaining,
                "Inspecting the rival must not restart or transfer the assignment.");
            press("Close Scouting Profile");
            yield return null;
            require(deskControls.alpha == 1 && deskControls.interactable && deskControls.blocksRaycasts,
                "Return pointer input to the scouting desk after closing the profile.");

            var targets = league.Scouting.OpponentsOn(day).First().Members.Take(3).ToArray();
            Button[] ActiveRows() => home.GetComponentsInChildren<Button>().Where(b => b.name == "Active Investigation").ToArray();
            void CheckRows(int count)
            {
                var rows = ActiveRows();
                var slots = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Investigation Slots");
                require(rows.Length == count && slots.childCount == 3 &&
                    slots.GetComponentsInChildren<Text>().Count(t => t.name == "Empty") == 3 - count,
                    "Each investigator has exactly three visible slots, including idle positions.");
                for (int index = 0; index < count; index++)
                {
                    var row = rows[index].transform;
                    var label = row.Find("Name").GetComponent<Text>();
                    var left = row.Find("Left").GetComponent<Text>();
                    require(row.parent.name == "Item" + (index + 1) && row.Find("Nation").GetComponent<Image>().sprite != null &&
                        row.Find("ProgressBg/Progress") != null && label.text.Length > 0 && left.text.Length > 0 &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        left.cachedTextGenerator.characterCountVisible >= left.text.Length &&
                        button("Cancel Scouting Task " + index).transform.parent == row,
                        "A task needs a visible flag, player, progress, days and an independent cancel button.");
                }
            }
            foreach (var step in Capture("SlotsOne")) yield return step;
            CheckRows(1);
            for (int i = 1; i <= 2; i++)
            {
                ClickStandalone(home.GetComponentsInChildren<Button>().Where(b => b.name == "Rival Player").ElementAt(i));
                yield return null;
                require(RivalName() == targets[i].Draft.PlayerIdentity.Nickname, "Assign the selected rival only.");
                press("Scout Listed Profile");
                yield return null;
                press("Confirm Scout Search");
                yield return null;
                press("Close Rival Player Side");
                foreach (var step in Capture(i == 1 ? "SlotsTwo" : "SlotsFull")) yield return step;
                CheckRows(i + 1);
            }
            var middle = ActiveRows()[1];
            string middleName = middle.transform.Find("Name").GetComponent<Text>().text;
            var cancelledRival = targets.Single(t => t.Draft.PlayerIdentity.Nickname == middleName);
            ClickStandalone(middle);
            foreach (var step in Capture("SlotProfile")) yield return step;
            require(button("Close Scouting Profile") != null && RivalName() == middleName,
                "Open the profile for the middle assignment without changing ownership.");
            press("Close Scouting Profile");
            yield return null;
            press("Close Rival Player Side");
            yield return null;
            press("Cancel Scouting Task 1");
            foreach (var step in Capture("SlotConfirm")) yield return step;
            press("Keep Scout Search");
            yield return null;
            CheckRows(3);
            press("Cancel Scouting Task 1");
            yield return null;
            press("Stop Scout Search");
            yield return null;
            if (button("Close Rival Player Side") != null)
                press("Close Rival Player Side");
            foreach (var step in Capture("SlotsAfter")) yield return step;
            CheckRows(2);
            var savedScouting = recoverySave.Load().Restore().League.Scouting;
            require(targets.All(t => (league.Scouting.GetReport(t.Id, day).Remaining > 0) == (t.Id != cancelledRival.Id) &&
                (savedScouting.GetReport(t.Id, day).Remaining > 0) == (t.Id != cancelledRival.Id)) &&
                league.Balance == cash && league.CupPoints == points && home.CurrentDate == day,
                "Cancel only the selected assignment, persist the two others and keep the date and balances.");
            ClickStandalone(home.GetComponentsInChildren<Button>().Where(b => b.name == "Rival Player").ElementAt(1));
            foreach (var step in Capture("AnotherRival")) yield return step;
            require(RivalName() == league.Scouting.OpponentsOn(day).First().Members[1].Draft.PlayerIdentity.Nickname,
                "After closing, selecting another row must not reopen the previous profile.");
            press("Open Free Market");
            foreach (var step in Capture("FromRivals")) yield return step;
            require(AgentNames().SequenceEqual(previousNames) && SelectedAgent() == beforeRivals &&
                button("Sort Free Agent id").transform.Find("Image").gameObject.activeInHierarchy &&
                button("Toggle Free Agent Filters").GetComponentInChildren<Text>().text == filterActive,
                "Returning from rivals must restore the active filter, sorted rows and selected free agent.");
            press("Dismiss Free Market");
            yield return null;
            press("Close Scouting");
            yield return null;
            require(home.CheckCurrentPage == "Home" && button("Dismiss Free Market") == null,
                "The rival club route must release both windows.");
        }

        private IEnumerator InspectBadgeHistory(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsBadgeHistory";
            var config = LegacyOpeningConfig.Load("CHN", fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA,
                2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Club Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var state = new LegacyOpeningLeague(config, identity, 17729, 38467);
            state.SelectLeague(config.LeagueId);
            state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            state.ConfirmTeam();
            state.ManagerTutorial.SetEnabled(false);
            var day = state.RegularFixtures.Min(fixture => fixture.Date).Date;
            int rival = state.GetScheduledPlayerFixtures(day).First().Team2Id;
            void Edit(DateTime date, string manager, string opponent, string ours, string theirs)
            {
                var edits = state.GetStandings(date).Rows.Select(row => state.StageClubEdit(state.GetMatchTeam(row.TeamId))).ToArray();
                var a = edits.Single(item => item.teamId == state.PlayerTeam.Id);
                var b = edits.Single(item => item.teamId == rival);
                (a.name, b.name, a.badge, b.badge) = (manager, opponent, ours, theirs);
                require(state.ApplyClubEdits(edits, date) == -1, "Change two clubs using the team editor.");
            }
            Edit(state.OpeningDate, "Orchid", "Meteor", "1.png", "2.png");
            foreach (var step in RecordTeamLineups(state, day.AddDays(1), require, true)) yield return step;
            Edit(day, "Harbor", "North", "3.png", "4.png");
            league = ReloadTeam(state, day);
            var game = league.GetMatchArchive(day).First();
            var one = game.Club(league, 0);
            var two = game.Club(league, 1);
            require(game.Match.Team2Id == rival && game.HasReplay && one.name == "Orchid" && one.badge == "1.png" &&
                two.name == "Meteor" && two.badge == "2.png" && league.PlayerTeam.Name == "Harbor" &&
                league.GetMatchTeam(rival).Name == "North", "Keep saved club identities separate from today's team edits.");

            while (button("Enter Career Game") == null) yield return null;
            careerMenu.Hide();
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, day);
            RefreshFacilityRooms();
            IEnumerable Capture(string key)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + key))) yield return step;
            }
            bool HasOldNames()
            {
                var names = home.GetComponentsInChildren<Text>().Select(text => text.text).ToArray();
                return names.Contains("Orchid") && names.Contains("Meteor");
            }
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            foreach (var step in Capture("Current")) yield return step;
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            press("Open Match Archive");
            foreach (var step in Capture("History")) yield return step;
            require(HasOldNames() && home.GetComponentsInChildren<Text>().Single(t => t.name == "Archive Game 0").text.Contains("Meteor"),
                "The archive list and both badges must identify the clubs at kickoff.");
            press("Archive Result 0");
            foreach (var step in Capture("Report")) yield return step;
            require(HasOldNames(), "The scorecard must use the same names as the archive.");
            press(fps ? "Btn_Finish" : "Close MOBA Result");
            yield return null;
            press("Watch Selected Match");
            float limit = Time.realtimeSinceStartup + 30;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Watch")) yield return step;
            require(HasOldNames(), "Use the saved clubs in the replay header.");
            press("Btn_Finish");
            yield return null;
            press(fps ? "Btn_Finish" : "Close MOBA Result");
            foreach (var step in Capture("Back")) yield return step;
            press("Close Match Archive");
            yield return null;
            press("Close Schedule");
            foreach (var step in Capture("Home")) yield return step;
            require(league.PlayerTeam.Name == "Harbor" && league.PlayerTeam.BadgeFigure == "3.png" &&
                league.GetMatchTeam(rival).BadgeFigure == "4.png" && home.CurrentDate == day,
                "Viewing the past must leave the current names, badges and date alone.");
        }

        private IEnumerator InspectClubRecords(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            if (phase == "MobaBills")
                WritePendingBills(sample, path);
            else
                File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The saved club records did not load through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var day = home.CurrentDate;
            long funds = league.Balance;
            string saved = File.ReadAllText(path);
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var frame in WaitForScreen(snapshot(phase + page))) yield return frame;
            }
            if (phase is "MobaNat" or "FpsNat")
            {
                foreach (var step in InspectNaturalConcerns(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaObserverYear" or "FpsObserverYear")
            {
                foreach (var step in InspectScoutYear(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaObserverExit" or "FpsObserverExit")
            {
                foreach (var step in InspectRetiringTarget(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "MobaBills")
            {
                var check = InspectPendingBills(press, button, require, Capture);
                while (check.MoveNext()) yield return check.Current;
                yield break;
            }
            if (phase is "MobaFinance" or "FpsFinance")
            {
                ClickStandalone(home.transform.Find("Money").GetComponent<Button>());
                foreach (var frame in Capture("Current")) yield return frame;
                var report = home.transform.Find("Current Finance/Finance Center/Current Report");
                string advice = report.Find("Status Text/Status Text").GetComponent<Text>().text;
                long wages = league.MonthlyPayrollOn(day);
                long months = wages > 0 ? Math.Max(0, funds / wages) : 0;
                string outlook = months >= 12 ? LegacyTitleGameSettings.Localize("良好", "Good") :
                    months >= 6 ? LegacyTitleGameSettings.Localize("一般", "Fair") :
                    LegacyTitleGameSettings.Localize("紧张", "Tight");
                require(home.BlurFacility && wages > 0 && advice.Contains(months.ToString()) && advice.Contains(outlook) &&
                    button("Open Payroll Bill") != null && button("Open Upkeep Bill") != null &&
                    !button("Open Current Finance").interactable, "Wrong payroll advice, bills or selected tab.");
                bool payroll = phase == "MobaFinance";
                if (payroll)
                {
                    require(button("Open Payroll Bill").interactable &&
                        league.Payroll.VisibleStatements(day).All(item => item.IsPaid), "Use a settled payroll sample.");
                    press("Open Payroll Bill");
                    foreach (var frame in Capture("Payroll")) yield return frame;
                    require(button("Paid Payroll") is { interactable: false } paid && button("Close Mailbox") != null &&
                        paid.transform.GetChild(0).GetComponent<Text>().text == LegacyTitleGameSettings.Localize("已支付", "Paid") &&
                        home.GetComponentsInChildren<Text>().Single(item => item.name == "Payroll Status").text ==
                            LegacyTitleGameSettings.Localize("已支付", "Paid"), "A paid bill should not be payable twice.");
                    press("Close Mailbox");
                    yield return null;
                    require(report.gameObject.activeInHierarchy && home.BlurFacility && league.Balance == funds &&
                        home.CurrentDate == day, "The payroll letter did not return to the same report.");
                    saved = File.ReadAllText(path); // Reading a letter may persist its read bit.
                }
                press("Open Season Finance");
                foreach (var frame in Capture("Season")) yield return frame;
                require(!report.gameObject.activeInHierarchy && !button("Open Season Finance").interactable &&
                    button("Open Finance Transactions") != null, "Missing season view.");
                if (payroll)
                {
                    press("Finance Expense Payroll");
                    foreach (var frame in Capture("Wages")) yield return frame;
                    press("Finance Transaction 0 2");
                    foreach (var frame in Capture("Receipt")) yield return frame;
                    press("Back To Season Report");
                    yield return null;
                    press("Back To Finance Overview");
                    yield return null;
                }
                press("Open Finance Transactions");
                foreach (var frame in Capture("Entries")) yield return frame;
                CheckFinanceSurface(button, require, false);
                press("Back To Finance Overview");
                yield return null;
                press("Open Current Finance");
                yield return null;
                if (payroll)
                    foreach (var frame in InspectArchivedPrize(press, button, Capture, require)) yield return frame;
                foreach (var frame in Capture("Returned")) yield return frame;
                require(report.gameObject.activeInHierarchy &&
                    report.Find("Status Text/Status Text").GetComponent<Text>().text == advice,
                    "Changed payroll assessment on tab return.");
                press("Close Finance");
                yield return null;
                require(home.CurrentDate == day && league.Balance == funds && File.ReadAllText(path) == saved &&
                    !home.BlurFacility && button("Open Season Finance") == null, "Viewing finances changed the club or left a hidden modal.");
                yield break;
            }

            bool fps = phase == "FpsArchive";
            var games = league.GetMatchArchive(day);
            require(games.Count > 1 && games.Any(game => game.HasReplay) && games.Any(game => !game.HasReplay),
                "The sample must contain both recorded games and results without a recording.");
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            bool sawMeeting = false, sawLongHistory = false;
            int earlierMonths = 0;
            var pointer = new PointerEventData(EventSystem.current);
            while (true)
            {
                foreach (var cell in home.GetComponentsInChildren<EventTrigger>().Where(item =>
                             item.name.StartsWith("Day ", StringComparison.Ordinal)))
                {
                    ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    var detail = home.GetComponentsInChildren<RectTransform>().FirstOrDefault(item => item.name == "Match Detail");
                    var history = detail?.Find("bg/fighthistory/Scroll View")?.GetComponent<ScrollRect>();
                    if (history != null && history.gameObject.activeInHierarchy)
                    {
                        var row = history.content.Find("Meeting 0");
                        require(row.gameObject.activeInHierarchy && row.Find("vs").GetComponent<Text>().text.Length > 0 &&
                            row.Find("leagueIcon/phase").GetComponent<Text>().text.Contains("BO") &&
                            row.Find("Text").GetComponent<Text>().text.Length > 0 &&
                            row.Find("Text (2)").GetComponent<Text>().text.Length > 0 && history.inertia &&
                            detail.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget),
                            "Calendar meeting must show both teams, competition and score without blocking the day.");
                        int count = history.content.Cast<Transform>().Count(t => t.gameObject.activeSelf);
                        if (!sawMeeting || count > 2)
                            foreach (var step in Capture(count > 2 ? "Meetings" : "Meeting")) yield return step;
                        require(home.BlurFacility && backdrop != null && backdrop.isActiveAndEnabled &&
                            backdrop.BlurBackground && detail.GetComponentInParent<LegacyOpeningModalBackdrop>() == null,
                            "Blur only the office camera behind the calendar, leaving the main controls usable.");
                        if (!sawMeeting)
                        {
                            var name = cell.transform.Find("Opponent").GetComponent<Text>();
                            var month = home.GetComponentsInChildren<Text>().Single(t => t.name == "Month");
                            string caption = month.text;
                            int id = games.Select(game => game.Match.Team2Id).Distinct()
                                .Single(teamId => league.GetMatchTeam(teamId).Name == name.text);
                            foreach (var step in InspectClubLink(name, id, press, button, Capture, require, "CalendarOpponent"))
                                yield return step;
                            require(month.isActiveAndEnabled && month.text == caption && button("Open Match Archive") != null &&
                                home.CurrentDate == day && league.Balance == funds && File.ReadAllText(path) == saved,
                                "The club link must return to the same month without opening a result or advancing the save.");
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                            yield return null;
                            require(detail.gameObject.activeInHierarchy, "Match history must reopen on the same day.");
                        }
                        sawMeeting = true;
                        if (count > 2)
                        {
                            var title = detail.Find("bg/history/title").GetComponent<Text>();
                            require(title.text.Contains("1–2/") && history.verticalNormalizedPosition > .99f,
                                "Start each matchup at the newest two games.");
                            pointer.scrollDelta = Vector2.down;
                            for (int i = 0; i < count; i++)
                                ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.scrollHandler);
                            yield return null;
                            var oldest = (RectTransform)history.content.GetChild(count - 1);
                            require(history.verticalNormalizedPosition < .01f && title.text.Contains($"–{count}/{count}") &&
                                history.viewport.rect.Contains(history.viewport.InverseTransformPoint(oldest.position)) &&
                                oldest.Find("leagueIcon/phase").GetComponent<Text>().text !=
                                row.Find("leagueIcon/phase").GetComponent<Text>().text,
                                "Scroll to the oldest distinct series and bring it inside the mask.");
                            foreach (var step in Capture("Earlier")) yield return step;
                            pointer.scrollDelta = Vector2.up;
                            for (int i = 0; i < count; i++)
                                ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.scrollHandler);
                            pointer.position = RectTransformUtility.WorldToScreenPoint(null, cell.transform.position);
                            pointer.button = PointerEventData.InputButton.Left;
                            pointer.eligibleForClick = true;
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.initializePotentialDrag);
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.beginDragHandler);
                            pointer.position += Vector2.up * 25;
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.dragHandler);
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                            require(!pointer.eligibleForClick && detail.gameObject.activeInHierarchy &&
                                history.content.anchoredPosition.y > 0, "Drag a meeting without opening or losing its day.");
                            foreach (var step in Capture("DragMeeting")) yield return step;
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.endDragHandler);
                            require(!detail.gameObject.activeInHierarchy, "Releasing outside the day closes the panel.");
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                            yield return null;
                            require(history.verticalNormalizedPosition > .99f && history.velocity.sqrMagnitude < .01f,
                                "Reopening a meeting must clear drag, momentum and the old scroll position.");
                            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                            sawLongHistory = true;
                            break;
                        }
                    }
                    ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                }
                if (fps || sawLongHistory || earlierMonths == 4)
                    break;
                press("Previous Month");
                earlierMonths++;
                yield return null;
            }
            require(sawMeeting && (fps || sawLongHistory), "Check a finished matchup and a multi-season MOBA history.");
            for (int i = 0; i < earlierMonths; i++)
            {
                press("Next Month");
                yield return null;
            }
            press("Open Match Archive");
            foreach (var step in Capture("List")) yield return step;
            void VerifyRow(int index, LegacyOpeningLeague.ArchivedGame game)
            {
                var fields = home.GetComponentsInChildren<Text>();
                string TextOf(string id) => fields.Single(label => label.name == id).text;
                var (blue, red) = game.ScoreAfterGame(league);
                var row = fields.Single(label => label.name == "Archive Game " + index);
                string kind = game.Match.IsCup ? LegacyTitleGameSettings.Localize("杯赛", "Cup") :
                    game.Match.IsFriendly ? LegacyTitleGameSettings.Localize("友谊赛", "Friendly") :
                    game.Match.IsPromotionPlayoff ? LegacyTitleGameSettings.Localize("附加赛", "Playoff") :
                    LegacyTitleGameSettings.Localize("联赛", "League");
                require(row.text.Contains(kind) && row.cachedTextGenerator.lineCount == 2 &&
                    row.text.Contains(league.GetMatchTeam(game.Match.Team2Id).Name) && blue + red == game.Number &&
                    TextOf("Archive Series").EndsWith($"{blue} : {red}", StringComparison.Ordinal) &&
                    TextOf("Archive Score") == game.Score && TextOf("Archive Date") == LegacyTitleGameSettings.FormatDate(game.Match.Date) &&
                    row.text.Contains(game.Score) && (button("Archive Watch " + index) != null) == game.HasReplay &&
                    button("Watch Selected Match").IsInteractable() == game.HasReplay, "Invalid historical detail or replay availability.");
            }
            VerifyRow(0, games[0]);
            int noReplay = Enumerable.Range(0, Math.Min(games.Count, 10)).First(i => !games[i].HasReplay);
            press("Select Archive Game " + noReplay);
            foreach (var step in Capture("ResultOnly")) yield return step;
            VerifyRow(noReplay, games[noReplay]);
            press("Archive Result " + noReplay);
            foreach (var step in Capture("Report")) yield return step;
            press(fps ? "Btn_Finish" : "Close MOBA Result");
            yield return null;
            VerifyRow(noReplay, games[noReplay]);
            if (games.Count > 10)
            {
                press("Next Archive Page");
                foreach (var step in Capture("Next")) yield return step;
                VerifyRow(0, games[10]);
                press("Previous Archive Page");
                yield return null;
                VerifyRow(0, games[0]);
            }
            press("Archive Year");
            press("Archive Filter Replays");
            foreach (var step in Capture("Recorded")) yield return step;
            var recording = games.First(game => game.HasReplay);
            VerifyRow(0, recording);
            press("Archive Competition");
            foreach (var step in Capture("Empty")) yield return step;
            require(button("Select Archive Game 0") == null && button("Watch Selected Match") == null &&
                !button("Previous Archive Page").IsInteractable() && !button("Next Archive Page").IsInteractable(),
                "League-only filter must clear the cup selection.");
            press("Archive Competition");
            yield return null;
            VerifyRow(0, recording);
            press("Watch Selected Match");
            float limit = Time.realtimeSinceStartup + 30;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Replay")) yield return step;
            press("Btn_Finish");
            yield return null;
            press(fps ? "Btn_Finish" : "Close MOBA Result");
            foreach (var step in Capture("Returned")) yield return step;
            VerifyRow(0, recording);
            press("Close Match Archive");
            yield return null;
            press("Close Schedule");
            yield return null;
            require(home.CurrentDate == day && league.Balance == funds && File.ReadAllText(path) == saved &&
                league.GetMatchArchive(day).Count == games.Count && home.CheckCurrentPage == "Home",
                "Historical inspection must return home without changing the season or save.");
        }
        private IEnumerator InspectClubHistory(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null, "Cannot load the test club.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var previous = home.transform.Find("Btn_UILast").GetComponent<Button>();
            var next = home.transform.Find("Btn_UINext").GetComponent<Button>();
            var date = home.CurrentDate;
            long cash = league.Balance;
            void Navigate(string id)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == id);
                ClickStandalone(nav.GetComponentInChildren<Button>());
            }
            void State(string page, bool back, bool forward)
            {
                require(home.CheckCurrentPage == page && previous.IsInteractable() == back && next.IsInteractable() == forward,
                    $"Navigation {page}: {home.CheckCurrentPage}, back {previous.IsInteractable()}, next {next.IsInteractable()}.");
                require(date == home.CurrentDate && cash == league.Balance, "Browsing advanced a day or changed the balance.");
            }
            State("Home", false, false);
            Navigate("email");
            yield return null;
            State("Inbox", true, false);
            bool lateSeason = league.GameType == LegacyOpeningConfig.Game.FPS;
            string child = lateSeason ? "Team" : "Business";
            if (lateSeason)
            {
                // The 2026 FPS slot has retirement reports, not the opening sponsor reminder.
                if (!home.GetComponentsInChildren<LegacyOpeningRoleTags>().Any())
                {
                    // Reopening a slot may select the next unread row. Choose the latest report explicitly.
                    Canvas.ForceUpdateCanvases();
                    var letter = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                        .Where(item => item.name == "Retirement Mail" && item.Row != null && item.Row.gameObject.activeInHierarchy)
                        .OrderByDescending(item => item.Row.position.y).FirstOrDefault();
                    require(letter != null, "No retirement report in the FPS slot.");
                    ScrollTo(letter.Row);
                    yield return null;
                    ClickStandalone(letter.Row.GetComponent<Button>());
                    yield return null;
                }
                var tags = home.GetComponentsInChildren<LegacyOpeningRoleTags>();
                var roles = tags.Where(item => item.name == "Position").ToArray();
                require(roles.Length > 0 && tags.Count(item => item.name == "Style") == roles.Length,
                    "Missing retirement roles or style counts.");
                foreach (var step in WaitForScreen(snapshot("HistoryRetirements"))) yield return step;
                foreach (var tag in tags)
                {
                    var label = tag.transform.Find("Position1/Text").GetComponent<Text>();
                    require(!string.IsNullOrWhiteSpace(label.text) && label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        (tag.name == "Position" || int.TryParse(label.text, out _)), "Missing or clipped retirement detail.");
                }
                Debug.Log("Standalone retirement nations " + string.Join(" ", league.RetirementReports
                    .OrderBy(report => report.Day).SelectMany(report => report.Members).Select(m => m.Member.Draft.PlayerIdentity.Nation)));
                Top("Team/Button");
            }
            else
            {
                if (button("Choose Cup Sponsor") == null)
                {
                    var row = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).First(item =>
                        item.name == "Cup Sponsor Mail Row" && item.Row != null && item.Row.gameObject.activeInHierarchy);
                    ClickStandalone(row.Row.GetComponent<Button>());
                    yield return null;
                }
                press("Choose Cup Sponsor");
            }
            yield return null;
            State(child, true, false);
            foreach (var step in WaitForScreen(snapshot("History" + child))) yield return step;
            press("Open Club Pause Menu");
            yield return null;
            State(child, false, false);
            press("Resume");
            yield return null;
            State(child, true, false);
            ClickStandalone(previous);
            yield return null;
            State("Inbox", true, true);
            require(lateSeason ? button("Close Mailbox") != null : button("Choose Cup Sponsor") != null,
                "The history arrow lost the original letter.");
            foreach (var step in WaitForScreen(snapshot("HistoryInbox"))) yield return step;
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            ClickStandalone(next);
            yield return null;
            State("Inbox", true, true);
            ClickStandalone(next);
            yield return null;
            State(child, true, false);
            press(lateSeason ? "Close Team Home" : "Close Business");
            yield return null;
            State("Inbox", true, false);
            // Switching modules with a bottom button starts a fresh stack, unlike a link in mail.
            Navigate("business");
            yield return null;
            State("Business", true, false);
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            // A new branch drops the forward tail. The same route twice never duplicates a page.
            Navigate("scouting");
            yield return null;
            State("Scouting", true, false);
            press("Open Transfer History");
            yield return null;
            State("Scouting", false, false);
            press("Close Transfer History");
            yield return null;
            State("Scouting", true, false);
            Navigate("scouting");
            yield return null;
            State("Scouting", true, false);
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            ClickStandalone(next);
            yield return null;
            State("Scouting", true, false);
            press("Dismiss Free Market");
            yield return null;
            State("Home", false, false);
            void Top(string name) => ClickStandalone(home.transform.Find(name).GetComponent<Button>());
            Top("Btn_Date/bg");
            yield return null;
            State("Calendar", true, false);
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            Top("Money");
            yield return null;
            State("Finance", true, false);
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            Top("Team/Button");
            yield return null;
            State("Team", true, false);
            ClickStandalone(previous);
            yield return null;
            State("Home", false, true);
            foreach (var pair in new[] { ("construction", "Facility"), ("staff", "Staff"),
                         ("teamrelationmanager", "Relations"), ("training", "Training"),
                         ("communication", "Communication"), ("pergame", "Pregame") })
            {
                if (pair.Item2 == "Communication" && league.GameType == LegacyOpeningConfig.Game.FPS)
                    continue;
                Navigate(pair.Item1);
                yield return null;
                State(pair.Item2, true, false);
                ClickStandalone(previous);
                yield return null;
                State("Home", false, true);
            }
            foreach (var step in WaitForScreen(snapshot("HistoryHome"))) yield return step;
            Debug.Log("Standalone club navigation passed: previous, next, close, new branch, no extra day or payment.");
        }

        private IEnumerator InspectReserveRoom(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Rich);
            var club = new LegacyOpeningLeague.ClubIdentity("Training", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            var choice = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            require(source.Recruitment.Market(day).Any(member => source.Recruitment.TrySign(member, day, choice)),
                "No reserve signed for the upgraded training room.");
            var model = source.Construction;
            foreach (string room in new[] { "BedRoom", "EntertainmentRoom", "Home", "DiningRoom", "PeripheralProducts",
                         "Home", "HealthCenter", "TrainingRoom" })
            {
                require(model.TryOrder(room, day), "Room unavailable: " + room);
                day = model.Active.CompletionDay;
                model.AdvanceThrough(day);
            }

            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path) &&
                home.CurrentDate == day && facility != null && facility.name.StartsWith("BuildLevel3", StringComparison.Ordinal),
                "The upgraded base did not reload through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var rooms = facility.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();
            require(rooms.Contains("TrainingRoom2") && !rooms.Contains("TrainingRoom1") && rooms.Contains("HealthCenterRoom1"),
                "The wrong training or treatment room was loaded.");
            var seats = facility.GetComponentsInChildren<LegacyFacilityItem>()
                .Where(i => i.Type == LegacyFacilityItem.ItemType.Computer).Select(i => i.transform).ToArray();
            var starter = league.PlayerTeam.Members[0];
            var incoming = league.Reserves.Single();
            foreach (var phase in new[] { "TrainingRoomReserve", "TrainingRoomSwap" })
            {
                if (phase == "TrainingRoomSwap")
                {
                    require(league.TryStartReserve(incoming, 0) && league.Reserves.Single().Id == starter.Id,
                        "The signed substitute could not start.");
                    yield return null;
                }
                yield return null;
                yield return null;
                var players = league.AllPlayerMembers.ToArray();
                var actors = facility.GetComponentsInChildren<Animator>()
                    .Where(t => t.name.StartsWith("Club Player ", StringComparison.Ordinal)).ToArray();
                require(actors.Length == 6 && players.Length == actors.Length && seats.Length > 0, "Expected six seated players.");
                float[] time = actors.Select(t => t.GetCurrentAnimatorStateInfo(0).normalizedTime).ToArray();
                yield return null;
                yield return null;
                for (int i = 0; i < players.Length; i++)
                {
                    var actor = actors[i];
                    var seat = seats[Math.Min(i, seats.Length - 1)];
                    var position = seat.position;
                    position.y = 0;
                    var state = actor.GetCurrentAnimatorStateInfo(0);
                    require(actor.name == "Club Player " + players[i].Id && actor.transform.position == position &&
                        Quaternion.Angle(seat.rotation, actor.transform.rotation) < .1f &&
                        state.IsName("PlayComputer") && state.normalizedTime > time[i] &&
                        actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(mesh => mesh.isVisible),
                        "Missing live player or stale seat " + i + " in " + phase);
                }
                foreach (var step in WaitForScreen(snapshot(phase))) yield return step;
            }
        }

        private IEnumerator InspectFpsDecider(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", "FpsCupDecider.json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The FPS decider did not load through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var fixture = league.GetDuePlayerFixture(home.CurrentDate, _ => false);
            require(fixture is { CompetitionId: 1004, BestOf: 3 } &&
                league.GetFpsSeriesScore(fixture) == (1, 1), "Not the saved BO3.");
            var maps = league.GetFpsGames(fixture).ToArray();
            int? map = league.NextFpsSeriesMap(fixture);
            int uses = league.CupSponsors.Active(0).Remaining;
            long funds = league.Balance;
            if (button("FPS Cup Tab") == null)
                ClickStandalone(home.CheckContinueButton);
            yield return null;
            press("Close FPS Pregame");
            yield return null;
            require(button("FPS Cup Tab") == null && league.NextFpsSeriesMap(fixture) == map &&
                league.GetFpsSeriesScore(fixture) == (1, 1) && league.CupSponsors.Active(0).Remaining == uses,
                "Closing the original match header changed the BO3 or the sponsor.");
            EditFpsDeciderRoster(fixture, require);
            funds = league.Balance;
            IEnumerable CalendarCapture(string label) => WaitForScreen(snapshot("FpsCup" + label));
            foreach (var step in EnterCalendarCup(fixture, press, button, CalendarCapture, require)) yield return step;
            require(button("FPS Cup Tab") != null, "Calendar fixture did not reopen FPS preparation.");
            press("FPS Cup Tab");
            yield return null;
            var page = home.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Cup");
            var sponsor = page.Find("SponsorInfo/Sponsor1");
            Canvas.ForceUpdateCanvases();
            var start = button("Btn_StartMatch").GetComponentInChildren<Text>();
            require(home.BlurFacility && start.cachedTextGenerator.lineCount == 1 &&
                start.cachedTextGenerator.characterCountVisible >= start.text.Length, "Clipped decider action.");
            require(page.Find("SponsorInfo/Cover").gameObject.activeInHierarchy &&
                sponsor.Find("Lock").gameObject.activeInHierarchy &&
                !sponsor.Find("BtnSelect").GetComponent<Button>().IsInteractable() &&
                sponsor.Find("BtnSelect/Image").gameObject.activeInHierarchy &&
                page.Find("RecordInfo/Score").GetComponent<Text>().text == "1 - 1" && maps.Length == 2 &&
                uses > 0 && map == 3 && !league.CupSponsors.CanSelect(fixture),
                "The locked sponsor or the tied score was lost.");
            foreach (var step in WaitForScreen(snapshot("FpsCupLocked"))) yield return step;
            press("Cup Sponsor Terms");
            yield return null;
            require(button("Select Cup Sponsor 0")?.IsInteractable() == false,
                "A confirmed map must keep the sponsor locked while reviewing terms.");
            foreach (var step in WaitForScreen(snapshot("FpsCupTerms"))) yield return step;
            press("Close Business");
            yield return null;
            foreach (var result in maps)
            {
                string id = "Cup Map " + result.GameNumber;
                require(button(id).transform.Find("Text").GetComponent<Text>().text.Contains(
                    $"{result.PlayerRounds} : {result.OpponentRounds}"), "Incorrect map score.");
                press(id);
                yield return null;
                var report = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                require(report.Find("Watch FPS Replay") != null && report.Find("Prepare Next FPS Map") == null,
                    "Past maps must open as a read-only report.");
                Canvas.ForceUpdateCanvases();
                for (int side = 1; side <= 2; side++)
                {
                    var titles = report.Find($"Common/Statistics/team{side}/title");
                    require(titles.Find("name").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.Localize("选手名", "Player"), "Wrong player header language.");
                    foreach (var text in titles.GetComponentsInChildren<Text>())
                        require(text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                            text.cachedTextGenerator.lineCount == 1 &&
                            (!LegacyTitleGameSettings.English || !text.text.Any(c => c >= '一' && c <= '鿿')),
                            "Truncated or untranslated map report header: " + text.text);
                }
                foreach (var step in WaitForScreen(snapshot("FpsCupMap" + result.GameNumber))) yield return step;
                foreach (var step in CheckFpsMapReport(report, result, snapshot, require)) yield return step;
                report = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                ClickStandalone(report.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(page.gameObject.activeInHierarchy && league.NextFpsSeriesMap(fixture) == map &&
                    league.CupSponsors.Selected(fixture) == 0 && !league.CupSponsors.CanSelect(fixture) &&
                    league.CupSponsors.Active(0).Remaining == uses && league.Balance == funds,
                    "Reading a report changed the decider or settled sponsor uses early.");
            }
            foreach (var step in WaitForScreen(snapshot("FpsCupReturn"))) yield return step;
            press("Close FPS Pregame");
            yield return null;
            foreach (var step in CheckFpsIntermission(maps.Last(), press, snapshot, require)) yield return step;
            require(league.Balance == funds && league.CupSponsors.Active(0).Remaining == uses &&
                league.NextFpsSeriesMap(fixture) == map && league.GetFpsSeriesScore(fixture) == (1, 1),
                "Lineup changes must not settle the deciding map.");
            Debug.Log("Standalone FPS cup locked sponsor and two read-only map reports passed.");
            foreach (var step in CheckFpsBonusTab(fixture, press, button, CalendarCapture, require)) yield return step;
            require(league.GetFpsSeriesScore(fixture) == (1, 1) && league.NextFpsSeriesMap(fixture) == map &&
                league.CupSponsors.Active(0).Remaining == uses && !league.CupSponsors.CanSelect(fixture),
                "Bonus previews must not settle the cup, change the next map or free a locked sponsor.");
            foreach (var step in CheckFpsCupSettlement(fixture, press, button, CalendarCapture, require)) yield return step;
        }

        private IEnumerator InspectManagerMail(bool original, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            IEnumerable Capture(string name)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var wait in WaitForScreen(snapshot(name)))
                    yield return wait;
            }

            IEnumerable OpenLetter(string name)
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                // The date header adopts the row button. Its original owner may be hidden.
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).FirstOrDefault(item =>
                    item.name == name && item.Row != null && item.Row.gameObject.activeInHierarchy);
                require(group != null, "Missing mail entry: " + name);
                ScrollTo(group.Row);
                yield return null;
                ClickStandalone(group.Row.GetComponent<Button>());
                yield return null;
            }

            byte[] before = null;
            string copy = Path.Combine(Application.persistentDataPath, "OriginalCopies", "cross-season.sav");
            if (original)
                before = File.ReadAllBytes(copy);
            else
            {
                // Signing creates a recovery checkpoint. Start each layout from the unsigned
                // original slot, leaving both it and any previous test's recovery untouched.
                string root = Application.persistentDataPath;
                string path = Path.Combine(root, "legacy-opening." + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(Path.Combine(root, "legacy-opening.json"), path);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            }
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            if (original)
            {
                press("Open Career Slots");
                yield return null;
                var slot = GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Career Save Slot ",
                    StringComparison.Ordinal)).OrderBy(b => int.Parse(b.name.Split(' ').Last())).Last();
                ScrollTo((RectTransform)slot.transform);
                yield return null;
                ClickStandalone(slot);
                yield return null;
                press("Confirm Career Load");
                yield return null;
                press("Confirm Manager Save Operation");
            }
            else
                press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null, "Manager did not load.");
            yield return null;
            if (!original)
            {
                var offers = league.CupSponsors.Offers(0).ToArray();
                require(offers.Length == 3 && league.CupSponsors.Active(0).Offer == null, "Expected three offers.");
                if (button("Choose Cup Sponsor") == null)
                    foreach (var step in OpenLetter("Cup Sponsor Mail Row")) yield return step;
                foreach (var step in Capture("SponsorLetter")) yield return step;
                press("Choose Cup Sponsor");
                yield return null;
                press("Sign Cup Sponsor 0 0");
            foreach (var step in Capture("SponsorComparison")) yield return step;
                require(!home.transform.Find("Btn_UILast").GetComponent<Button>().IsInteractable() &&
                    !home.transform.Find("Btn_UINext").GetComponent<Button>().IsInteractable(),
                    "Comparison must keep the page arrows locked.");
                press("Confirm Cup Sponsor Contract");
                yield return null;
                var contract = league.CupSponsors.Active(0);
                require(contract.Offer == offers[0] && contract.Remaining == offers[0].Uses &&
                    league.CupSponsors.Offers(0).Count == 0 && league.CupSponsors.Offers(1).Count == 3,
                    "Signing must bind exactly one sponsor at full uses.");
                foreach (var step in Capture("SponsorSigned")) yield return step;
                press("Close Business");
                yield return null;
                require(button("Choose Cup Sponsor") != null, "Closing the offer must restore its source letter.");
                foreach (var step in Capture("SponsorLetterReturn")) yield return step;
                var (loaded, _) = league.CaptureCheckpoint(home.CurrentDate).Restore();
                var restored = loaded.CupSponsors.Active(0);
                require(restored.Offer?.Id == contract.Offer.Id && restored.Remaining == contract.Remaining,
                    "Contract changed after reload.");
                Debug.Log("Standalone cup sponsor letter, signature, return and reload passed.");
                yield break;
            }

            var day = new DateTime(2018, 6, 1);
            require(home.CurrentDate == day && league.OriginalManager != null &&
                league.OriginalManager.transactions.Length == 484, "Missing cross-season journal.");
            var funds = league.Balance;
            var points = league.CupPoints;
            home.CheckHomeCounters();
            if (button("Cup Details 37") == null)
                foreach (var step in OpenLetter("Cup Registration Mail")) yield return step;
            require(button("Toggle Cup Registration 37")?.IsInteractable() == false &&
                button("Confirm Cup Registration") == null && button("Skip Cup Registration") != null,
                "A qualified club must not select or lose its spot.");
            foreach (var step in Capture("WorldInvitation")) yield return step;
            press("Cup Details 37");
            foreach (var step in Capture("WorldOverview")) yield return step;
            var window = (RectTransform)button("Close Club Cup").transform.parent;
            var corners = new Vector3[4];
            window.GetWorldCorners(corners);
            var canvas = window.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            var screen = new Vector2(Screen.width, Screen.height);
            require((max - min).x >= .53f * screen.x && (max - min).y >= .74f * screen.y &&
                Vector2.Distance((max + min) * .5f, screen * .5f) <= .06f * screen.y &&
                min.x >= -1 && min.y >= -1 && max.x <= screen.x + 1 && max.y <= screen.y + 1,
                $"World tournament detail must fill the center of the screen. Found {min} to {max} on {screen}.");
            int Rows(string prefix) => window.GetComponentsInChildren<RectTransform>()
                .Count(node => node.name.StartsWith(prefix, StringComparison.Ordinal));
            require(Rows("Cup Entrant ") == 10 && button("Cup Entrant 1")?.IsInteractable() == true,
                "The original world overview must show the ten qualified teams.");
            press("Cup Entrant 1");
            foreach (var step in Capture("WorldTeam")) yield return step;
            require(Rows("Cup Pool Match ") == 9, "Show only the selected team's nine fixtures.");
            press("Cup Schedule Records");
            foreach (var step in Capture("WorldGroups")) yield return step;
            require(Rows("Cup Standing ") == 10 && Rows("Cup Pool Match ") == 45,
                "The group must contain ten teams and the full round robin.");
            var phasePicker = window.Find("Schedule/Phase").GetComponent<Dropdown>();
            ClickStandalone(phasePicker);
            yield return null;
            ClickStandalone(phasePicker.GetComponentsInChildren<Toggle>().Last());
            for (int i = 0; i < 60 && phasePicker.transform.Find("Dropdown List") != null; i++) yield return null;
            foreach (var step in Capture("WorldBracket")) yield return step;
            require(Rows("Cup Pair ") == 3 && Rows("Cup Winner ") == 1, "Preview two semifinals and a final.");
            press("Cup Overview Tab");
            yield return null;
            press("Close Club Cup");
            yield return null;
            require(button("Cup Details 37") != null, "Return did not restore the original registration.");
            foreach (var step in OpenLetter("Cup Reward Mail")) yield return step;
            var reward = league.CupRewards.Visible(home.CurrentDate).First(item => item.CupId == 18);
            var originalPrize = league.OriginalPrize(reward.CupId, reward.Day);
            require(originalPrize?.sponsorIds is { Length: 1 or 2 } &&
                originalPrize.bonuses.Sum() == reward.SponsorCash, "Missing the original Shanghai sponsor amounts.");
            for (int i = 0; i < originalPrize.sponsorIds.Length; i++)
            {
                string brand = LegacyOpeningCupSponsors.OriginalRewardBrand(originalPrize.sponsorIds[i]);
                string name = i == 0 ? "Cup Reward Bonus Ledger" : "Cup Reward Second Bonus Ledger";
                var row = button(name);
                require(!string.IsNullOrWhiteSpace(brand) && row != null &&
                    ((Text)row.targetGraphic).text.Contains(brand), "Cup statement lost a sponsor name.");
            }
            Debug.Log("Standalone original statement: " + originalPrize.sponsorIds.Length + " sponsor lines.");
            foreach (var step in Capture("OriginalCupReward")) yield return step;
            press("Previous Cup Reward");
            yield return null;
            require(button("Confirm Cup Reward") == null && button("Return To Cup Reward") != null,
                "An archived reward must be read-only.");
            foreach (var step in Capture("OriginalPreviousCup")) yield return step;
            press("Return To Cup Reward");
            yield return null;
            foreach (string link in new[] { "Cup Reward Prize Ledger", "Cup Reward Bonus Ledger" })
            {
                press(link);
                yield return null;
                require(button("Back To Finance Overview") != null &&
                    home.GetComponentsInChildren<Text>().Any(text => text.text.StartsWith("> ", StringComparison.Ordinal)),
                    "A combined prize must locate the single original journal row.");
                foreach (var step in Capture(link.Contains("Prize") ? "OriginalJournal" : "OriginalBonus")) yield return step;
                press("Close Finance");
                yield return null;
                require(button("Cup Reward Prize Ledger") != null, "Ledger lost the source prize letter.");
            }
            foreach (var step in OpenLetter("Cup Registration Mail")) yield return step;
            press("Skip Cup Registration");
            yield return null;
            require(!league.CupRegistration.HasPending && league.GetWorldCupStatus(37, day).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.PlayerQualified && league.Balance == funds &&
                league.CupPoints == points && File.ReadAllBytes(copy).SequenceEqual(before),
                "Registration changed the team, cash, prize points or source copy.");
            Debug.Log("Standalone world invitation, groups and combined original prize ledger passed.");
        }
    }
}
#endif
