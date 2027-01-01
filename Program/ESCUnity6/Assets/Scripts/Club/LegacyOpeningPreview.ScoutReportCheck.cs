#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static LegacyOpeningLeague.SavedAiReserveDeal PrepareScoutMove(LegacyOpeningLeague source,
            out DateTime day, Action<bool, string> require)
        {
            var market = source.ContractMarket;
            var last = market.WindowCloses(source.OpeningDate).Value;
            var date = source.OpeningDate;
            LegacyOpeningLeague.SavedAiReserveDeal bid = null;
            while (date <= last)
            {
                source.AdvanceAiReserveDeals(date);
                var listed = market.Listings(date).Select(item => item.Player.Id).ToHashSet();
                bid = source.CaptureAiReserveDeals().FirstOrDefault(deal =>
                    !deal.settled && !deal.cancelled && listed.Contains(deal.memberId));
                if (bid != null) break;
                date = date.AddDays(1);
            }
            require(bid != null && source.Scouting.InvestigateRival(bid.memberId, date, 0),
                "Assign a scout to a real pending AI bid.");
            int id = bid.memberId;
            day = bid.Delivery;
            var original = source.Scouting.TaskRival(id, date);
            require(original?.TeamId == bid.sellerId && source.Scouting.MoveSinceAssignment(original, date) == null,
                "A pending bid must not appear as a transfer.");

            // Fork only the isolated checkpoint. A purchase by our manager cancels the
            // AI bid and the now redundant assignment, including after reopening the save.
            var fork = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(
                JsonUtility.ToJson(source.CaptureCheckpoint(date))).Restore().League;
            var quote = fork.ContractMarket.Listings(date).Single(item => item.Player.Id == id);
            fork.EarnCupPoints(fork.ContractMarket.CupPointsFor(quote, date));
            require(fork.ContractMarket.TryBuy(quote, date), "Preempt a pending bid through the normal purchase.");
            fork.AdvanceAiReserveDeals(day);
            var bought = fork.CaptureCheckpoint(day).Restore().League;
            require(bought.AllPlayerMembers.Count(item => item.Id == id) == 1 &&
                bought.Scouting.ActiveCount(day) == 0 && !bought.Scouting.Capture().Any(item => item.memberId == id) &&
                bought.CaptureAiReserveDeals().Any(item => item.memberId == id && item.cancelled && !item.settled),
                "Player preemption must free the scout and deliver exactly one player.");

            source.SettleDueAiReserveDeals(day);
            var moved = source.Scouting.TaskRival(id, day);
            require(moved?.TeamId == bid.buyerId && source.Scouting.MoveSinceAssignment(moved, day) != null,
                "Follow the player on delivery rather than the seller's replacement.");
            return bid;
        }

        private IEnumerable InspectObserverSide(string name, LegacyOpeningScouting.Report report, bool rival,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var opener = button("View Investigation Target");
            var picker = opener.transform.parent.parent;
            var selected = picker.Cast<Transform>().Single(t => t.name.StartsWith("Search Analyst ", StringComparison.Ordinal) &&
                t.Find("SelectBtn").gameObject.activeSelf);
            var active = league.Scouting.ActiveCount(home.CurrentDate);
            var funds = league.Balance;
            press("View Investigation Target");
            foreach (var step in capture("Side")) yield return step;
            var side = (RectTransform)button("Return To Analyst Selection").transform.parent;
            var body = side.Find("Free Agent Information/Scroll View").GetComponent<ScrollRect>();
            var row = body.content;
            var title = side.Find(rival ? "Title/Listed Name" : "Title/Text").GetComponent<Text>();
            require(opener.isActiveAndEnabled && title.text == name &&
                title.cachedTextGenerator.characterCountVisible >= name.Length && row.Find("contract").gameObject.activeInHierarchy,
                "Keep the investigation and full contract visible for the same player.");
            press("Edit Investigation Target");
            foreach (var step in capture("SideEdit")) yield return step;
            var nickname = button("Cancel Player Identity").GetComponentInParent<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(input => input.name == "NickNameInput");
            require(nickname.text == name && !opener.IsInteractable(), "Only the focused player editor takes input.");
            nickname.text = "Discard";
            press("Cancel Player Identity");
            yield return null;
            require(opener.IsInteractable() && title.text == name && button("Apply Player Identity") == null,
                "Discard an edit without closing the investigation or the profile.");
            var corners = new Vector3[4];
            var camera = side.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            ((RectTransform)picker.parent).GetWorldCorners(corners);
            float right = RectTransformUtility.WorldToScreenPoint(camera, corners[2]).x;
            side.GetWorldCorners(corners);
            require(corners.All(c =>
            {
                var at = RectTransformUtility.WorldToScreenPoint(camera, c);
                return at.x >= right && at.x <= Screen.width && at.y >= 0 && at.y <= Screen.height;
            }), "The player sheet must fit beside the investigation.");
            var view = row.Find("investigate/Investigate");
            var graph = view.Find(rival ? "Open Listed Player Relationships" : "Open Free Player Relationships").GetComponent<Button>();
            require(graph.IsInteractable() == report.CanViewRelations &&
                view.Find("ProgressText").GetComponent<Text>().text == LegacyOpeningScoutingView.Percent(report.Knowledge),
                "Show only the available relationship knowledge.");
            if (report.CanViewRelations)
            {
                ClickStandalone(graph);
                foreach (var step in capture("SideGraph")) yield return step;
                press("Close Candidate Relationships");
                yield return null;
            }
            ClickStandalone(row.Find("buttonType/Contract Profile Ability").GetComponent<Button>());
            foreach (var step in capture("SideAbility")) yield return step;
            require(row.Find("abilitiesandstates").gameObject.activeInHierarchy && !row.Find("contract").gameObject.activeInHierarchy,
                "Switch from overview to the actual skill panels.");
            body.verticalNormalizedPosition = 0;
            foreach (var step in capture("SideBottom")) yield return step;
            press("Return To Analyst Selection");
            foreach (var step in capture("SideReturn")) yield return step;
            require(selected.Find("SelectBtn").gameObject.activeInHierarchy && button("Return To Analyst Selection") == null &&
                button("View Investigation Target") == opener && league.Scouting.ActiveCount(home.CurrentDate) == active &&
                league.Balance == funds, "Return to the selected analyst without changing the assignment.");
        }

        private static DateTime PrepareReportHistory(LegacyOpeningLeague source, Action<bool, string> require)
        {
            var day = source.OpeningDate;
            var desk = source.Scouting;
            int analyst = source.DefaultObserverId(day);
            var used = new System.Collections.Generic.HashSet<int>();
            for (int batch = 0; batch < 4; batch++)
            {
                int needed = batch < 3 ? LegacyOpeningScouting.Capacity : 1;
                foreach (var player in source.Teams.SelectMany(t => t.Members))
                {
                    if (used.Contains(player.Id) || !desk.InvestigateRival(player.Id, day, analyst)) continue;
                    used.Add(player.Id);
                    if (--needed == 0) break;
                }
                require(needed == 0, "Find distinct players for three completed batches and one current assignment.");
                if (batch == 3) break;
                for (int d = 0; d < desk.Duration; d++)
                {
                    day = day.AddDays(1);
                    source.AdvanceManagementDay(day);
                }
            }
            return day;
        }

        private IEnumerable InspectReportHistory(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            int analyst = league.DefaultObserverId(day);
            var desk = league.Scouting;
            var reports = desk.InvestigationsFor(day, analyst).ToArray();
            long balance = league.Balance;
            require(reports.Length == 10 && reports[0].Remaining > 0 && reports.Skip(1).All(r => r.Remaining == 0) &&
                reports.Select(r => r.Due).SequenceEqual(reports.Select(r => r.Due).OrderByDescending(d => d)),
                "One live assignment followed by nine distinct reports in descending order.");
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "scouting").GetComponentInChildren<Button>());
            yield return null;
            press("Market Analyst Tasks");
            foreach (var step in capture("Active")) yield return step;
            require(button("Market Investigations 0") != null && button("Market Investigations 0 1") == null,
                "The original task view shows active assignments only.");
            press("Toggle Market Task History");
            foreach (var step in capture("Reports")) yield return step;
            var first = button("Market Investigations 0").transform;
            var live = first.GetComponentInParent<ScrollRect>();
            var card = live.content.Find("Analyst Investigations 0");
            require(card.Find("Task2/Empty").gameObject.activeInHierarchy &&
                card.Find("Task3/Empty").gameObject.activeInHierarchy && button("Cancel Market Investigation 0 0") != null,
                "Completed reports must not occupy the two free slots.");
            var labels = live.content.GetComponentsInChildren<Text>().Where(t => t.name == "Completed Reports").ToArray();
            require(labels.Length == 3 && labels.All(t => t.cachedTextGenerator.characterCountVisible == t.text.Length) &&
                card.Find("Icon/Overall").gameObject.activeInHierarchy, "Separate the three report groups from the live analyst.");
            for (int i = 1; i < reports.Length; i++)
            {
                var text = button("Market Investigations 0 " + i).GetComponent<Text>();
                require(text.text.Contains(LegacyTitleGameSettings.FormatDate(reports[i].Due)) &&
                    button("Cancel Market Investigation 0 " + i) == null,
                    "Every report shows the actual completion date without a cancel button.");
            }
            live.verticalNormalizedPosition = 0;
            foreach (var step in capture("Oldest")) yield return step;
            int id = reports.Last().MemberId;
            var name = desk.TaskRival(id, day).Draft.PlayerIdentity.Nickname;
            var link = button("Market Investigations 0 9").GetComponent<Text>();
            require(link.text.Contains(name) && link.cachedTextGenerator.characterCountVisible >= link.text.Length - 1,
                "The oldest report must fit at the bottom of the original scroll view.");
            float offset = live.content.anchoredPosition.y;
            bool prior = league.ContractMarket.IsFollowed(id);
            press("Market Investigations 0 9");
            foreach (var step in capture("Read")) yield return step;
            require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Investigation Name").text == name,
                "Open a report outside the three-slot summary.");
            press("Follow Investigation Player");
            yield return null;
            press("Close Investigation Profile");
            foreach (var step in capture("Return")) yield return step;
            var saved = recoverySave.Load().Restore().League;
            require(saved.ContractMarket.IsFollowed(id) != prior && saved.Balance == balance &&
                saved.Scouting.ActiveCountFor(day, analyst) == 1 && saved.Scouting.InvestigationsFor(day, analyst).Count() == 10 &&
                Mathf.Abs(live.content.anchoredPosition.y - offset) < 1,
                "Keep report position and save only the follow change.");
            press("Toggle Market Task History");
            foreach (var step in capture("Back")) yield return step;
            require(button("Market Investigations 0 9") == null && button("Cancel Market Investigation 0 0") != null,
                "Return to the one active assignment.");
        }

        private IEnumerable InspectScoutYear(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var start = home.CurrentDate;
            var desk = league.Scouting;
            var task = desk.RecentTasks(start).Single(t => t.Remaining > 0);
            int id = task.MemberId;
            var analyst = desk.ActiveInvestigator(id, start);
            var before = desk.GetSpectatorReport(id, start);
            require(start == new DateTime(2017, 12, 31) && analyst.HasValue && task.Remaining == desk.Duration &&
                before.Completed == 0, "Load the year-end club with one new investigation.");
            var scout = league.ObserverOn(analyst.Value, start).Value.Staff;
            float currentGoal = Mathf.Min(1, before.Current + scout.Abilities[0] / 100f);
            float potentialGoal = Mathf.Min(1, before.Potential + scout.Abilities[1] / 100f);
            IEnumerable Inspect(string page)
            {
                var day = home.CurrentDate;
                int left = Math.Max(0, desk.Duration - (day - start).Days);
                var target = desk.TaskRival(id, day);
                var name = target.Draft.PlayerIdentity.Nickname;
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                    n.name == "scouting").GetComponentInChildren<Button>());
                yield return null;
                press("Market Analyst Tasks");
                yield return null;
                if (button("Market Investigations 0") == null) press("Toggle Market Task History");
                foreach (var step in capture(page)) yield return step;
                var line = button("Market Investigations 0").GetComponent<Text>();
                var current = desk.GetSpectatorReport(id, day);
                var link = button("Cancel Market Investigation 0 0");
                require(line.text.Contains(name) && line.cachedTextGenerator.characterCountVisible >= line.text.Length - 1 &&
                    current.Remaining == left && (link != null) == (left > 0) &&
                    desk.ActiveCountFor(day, analyst.Value) == (left > 0 ? 1 : 0),
                    "The same investigator, target, remaining days and cancel button must survive January.");
                press("Market Investigations 0");
                foreach (var step in capture(page + "Profile")) yield return step;
                require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Investigation Name").text == name,
                    "Do not substitute another team's player after registration.");
                press("Close Investigation Profile");
                yield return null;
                press("Dismiss Free Market");
                yield return null;
            }
            // The long-run fixture pays invoices but deliberately leaves the year's notices unread.
            // Clear the backlog with the same actions as the inbox before testing real daily stops.
            foreach (var notice in league.VisibleCupNotices(start).Where(n => n.Pending))
                league.ReadCupNotice(notice, start, true);
            foreach (var reminder in league.ContractReminders) reminder.TryConfirm();
            foreach (var unlock in league.StaffRecruitment.VisibleUnlocks(start)) unlock.Confirm();
            foreach (var notice in league.ContractDepartures) notice.Read = true;
            foreach (var offer in league.Communication.Offers)
            {
                league.Communication.TryDefer(offer.Id);
                league.Communication.TryAcknowledgeCompletion(offer.Id);
            }
            foreach (var step in Inspect("Before")) yield return step;
            for (int i = 1; i <= desk.Duration; i++)
            {
                var old = home.CurrentDate;
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                for (int count = 0; count < 20 && (league.MandatoryClubMailPending || league.WelcomeMail is { IsRead: false }); count++)
                {
                    ClickStandalone(home.CheckContinueButton);
                    yield return null;
                    foreach (string choice in new[] { "Confirm Cup Notice", "Confirm Cup Registration", "Confirm Payroll",
                        "Confirm Facility Maintenance", "Acknowledge Social Mail", "Acknowledge Winter Transfer",
                        "Confirm Match Result Mail", "Confirm League Sponsor Mail", "Confirm Cup Sponsor Mail",
                        "Confirm Season Team Prize", "Confirm Cup Reward", "Acknowledge Training Report" })
                    {
                        var buttonToPress = button(choice);
                        if (buttonToPress == null || !buttonToPress.IsInteractable()) continue;
                        ClickStandalone(buttonToPress);
                        yield return null;
                        break;
                    }
                    if (button("Close Mailbox") != null) press("Close Mailbox");
                    yield return null;
                }
                ClickStandalone(home.CheckContinueButton);
                yield return null;
                var strip = home.transform.parent.Find("UINextDay");
                if (strip != null && strip.gameObject.activeInHierarchy)
                {
                    var progress = strip.Find("Continue/Scroll View/Viewport/Content/Day 3/Title/Process");
                    while (strip != null && home.CurrentDate == old && progress.localScale.x < .5f) yield return null;
                    if (strip != null && home.CurrentDate == old)
                    {
                        Canvas.ForceUpdateCanvases();
                        ClickStandalone(strip.Find("Continue/Pause").GetComponent<Button>());
                    }
                }
                for (int n = 0; n < 300 && strip != null && strip.gameObject.activeInHierarchy; n++)
                    yield return null;
                yield return null;
                if (home.CurrentDate != old.AddDays(1))
                    foreach (var step in capture("Blocked" + i)) yield return step;
                require(home.CurrentDate == old.AddDays(1), "Advance exactly once across " + old.ToString("yyyy-MM-dd") +
                    " pending " + league.MandatoryClubMailPending + " " + string.Join(" ", home.GetComponentsInChildren<Button>()
                    .Where(b => b.IsInteractable()).Select(b => b.name).Distinct().TakeLast(15)));
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                if (i != 1 && i != desk.Duration) continue;
                var (loaded, date) = recoverySave.Load().Restore();
                var report = loaded.Scouting.GetSpectatorReport(id, date);
                require(date == home.CurrentDate && loaded.Balance == league.Balance &&
                    report.Remaining == desk.Duration - i && (i == 1
                        ? loaded.Scouting.ActiveInvestigator(id, date) == analyst && report.Completed == 0
                        : loaded.Scouting.ActiveCountFor(date, analyst.Value) == 0 && report.Completed == 1 &&
                          Mathf.Approximately(report.Current, currentGoal) && Mathf.Approximately(report.Potential, potentialGoal)),
                    "Restore the active assignment at New Year, then exactly one completed report.");
                foreach (var step in Inspect(i == 1 ? "NewYear" : "Completed")) yield return step;
            }
        }

        private IEnumerable InspectRetiringTarget(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            int id = league.Scouting.RecentTasks(day).Single(task => task.Remaining > 0).MemberId;
            require(league.IsAiPendingRetirement(id, day), "Load a scout assigned before a real retirement.");
            var nickname = league.Scouting.TaskRival(id, day).Draft.PlayerIdentity.Nickname;
            long cash = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "scouting").GetComponentInChildren<Button>());
            yield return null;
            press("Market Analyst Tasks");
            foreach (var step in capture("Tasks")) yield return step;
            var target = button("Market Investigations 0").GetComponent<Text>();
            require(target.text.Contains(nickname) && target.text.Contains(LegacyTitleGameSettings.Localize("即将退役", "Retiring")) &&
                target.cachedTextGenerator.characterCountVisible >= target.text.Length, "Fit both target identity and retirement status.");
            press("Market Investigations 0");
            foreach (var step in capture("Profile")) yield return step;
            Text Field(string name) => home.GetComponentsInChildren<Text>().Single(label => label.name == name);
            var hint = Field("Investigation Offer Status");
            require(!button("Review Investigation Offer").IsInteractable() && button("Manage Report Investigation").IsInteractable() &&
                hint.text.Contains(LegacyTitleGameSettings.Localize("即将退役", "retiring")) &&
                hint.cachedTextGenerator.characterCountVisible >= hint.text.Length,
                "Explain retirement before the transfer window and leave the investigation manageable.");
            press("Manage Report Investigation");
            foreach (var step in capture("Manage")) yield return step;
            var warning = Field("Search Feedback");
            require(warning.text.Contains(LegacyTitleGameSettings.Localize("名额释放", "slot opens")) &&
                warning.cachedTextGenerator.characterCountVisible >= warning.text.Length,
                "Tell the manager what will happen to the slot.");
            foreach (var step in InspectObserverSide(nickname, league.Scouting.GetSpectatorReport(id, day), true,
                press, button, capture, require)) yield return step;
            press("Back From Scout Search");
            yield return null;
            press("Close Investigation Profile");
            foreach (var step in capture("Return")) yield return step;
            require(button("Market Investigations 0") != null && league.Balance == cash &&
                league.Scouting.ActiveCount(day) == 1, "Browsing must not cancel the report or spend money.");

            var next = day.AddDays(1);
            var advanced = ReloadTeam(league, day);
            advanced.AdvanceManagementDay(next);
            foreach (var state in new[] { advanced, ReloadTeam(advanced, next) })
            {
                int replacement = state.CaptureAiRetirements().Single(entry => entry.memberId == id &&
                    entry.retiredTicks == next.Ticks).replacementId;
                require(state.Scouting.ActiveCount(next) == 0 && state.Scouting.TaskRival(id, next) == null &&
                    !state.Scouting.RecentTasks(next).Any(item => item.MemberId == id || item.MemberId == replacement) &&
                    !state.Scouting.InvestigateRival(id, next, state.DefaultObserverId(next)),
                    "Release the scout without assigning knowledge or an active task to a replacement.");
            }
            press("Market Investigations 0");
            yield return null;
            press("Manage Report Investigation");
            yield return null;
            press("Confirm Scout Search");
            foreach (var step in capture("Stop")) yield return step;
            press("Stop Scout Search");
            foreach (var step in capture("Cancelled")) yield return step;
            require(league.Scouting.ActiveCount(day) == 0 && league.Balance == cash &&
                ReloadTeam(league, day).Scouting.ActiveCount(day) == 0, "Allow explicit cancellation before retirement.");
        }

        private IEnumerable InspectScoutMove(LegacyOpeningLeague.SavedAiReserveDeal bid, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            int id = bid.memberId;
            var date = home.CurrentDate;
            long balance = league.Balance;
            int points = league.CupPoints;
            var scouting = league.Scouting;
            var player = scouting.TaskRival(id, date);
            string seller = league.GetMatchTeam(bid.sellerId).Name;
            string buyer = league.GetMatchTeam(bid.buyerId).Name;
            string nickname = player.Draft.PlayerIdentity.Nickname;
            require(date == bid.Delivery && player.TeamId == bid.buyerId && scouting.ActiveCount(date) == 1 &&
                scouting.GetReport(id, date).Remaining == scouting.Duration - 1 &&
                league.ContractMarket.FindOffer(bid.sellerId, id, date) == null, "Reopen the delivered transfer and original countdown.");

            press("Market Analyst Tasks");
            foreach (var step in capture("Tasks")) yield return step;
            var target = button("Market Investigations 0").GetComponent<Text>();
            require(target.text.Contains(nickname) && target.text.Contains(LegacyTitleGameSettings.Localize("已转会", "Transferred")) &&
                target.cachedTextGenerator.characterCountVisible >= target.text.Length, "Show a readable move on the active task.");
            press("Market Investigations 0");
            foreach (var step in capture("Profile")) yield return step;
            Text Field(string key) => home.GetComponentsInChildren<Text>().Single(label => label.name == key);
            var hint = Field("Investigation Offer Status");
            require(Field("Investigation Name").text == nickname && hint.text.Contains(buyer) && hint.text.Contains(seller) &&
                hint.text.Contains(LegacyTitleGameSettings.FormatDate(date)) &&
                hint.cachedTextGenerator.characterCountVisible >= hint.text.Length, "The report must show the actual delivery and both clubs.");
            if (league.ContractMarket.FindOffer(bid.buyerId, id, date) == null)
            {
                press("Review Investigation Offer");
                foreach (var step in capture("Unavailable")) yield return step;
                require(button("Close Investigation Profile") != null && Field("Investigation Name").text == nickname,
                    "An unavailable listing must never redirect to the old seller.");
                press("Close Investigation Profile");
            }
            else
            {
                press("Review Investigation Offer");
                foreach (var step in capture("Offer")) yield return step;
                var context = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Transfer Search Context");
                var quoteKnowledge = scouting.GetSpectatorReport(id, date);
                void CheckGauge(string path, float known)
                {
                    var track = context.Find(path);
                    var bg = (RectTransform)track.Find("ProgressBg");
                    var fill = (RectTransform)bg.Find("Progress");
                    require(bg.rect.width > 0 && Mathf.Abs(fill.rect.width * fill.localScale.x - bg.rect.width * known) < .1f &&
                        track.Find("Left").GetComponent<Text>().text == LegacyOpeningScoutingView.Percent(known),
                        "Render the true scouted fraction, independent of the original prefab's preview scale.");
                }
                CheckGauge("Transfer Ability Knowledge", quoteKnowledge.Current);
                CheckGauge("Transfer Potential Knowledge", quoteKnowledge.Potential);
                require(Field("Contract Costs").text.StartsWith(buyer + " · ", StringComparison.Ordinal) &&
                    Field("Contract Market Heading").text.Contains(buyer) && button("Inspect Transfer Target") != null &&
                    button("Open Listed Transfer Filters") == null && button("Toggle Followed Listings") == null,
                    "The report and quote must both name the current seller and bypass the saved filters.");
                press("Review Transfer Terms");
                foreach (var step in capture("Terms")) yield return step;
                var form = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "UIContractTransfer");
                require(form.Find("Member/Head/name").GetComponent<Text>().text == nickname,
                    "Review the transferred player on the original contract.");
                var link = form.Find("Team/clubicon/name").GetComponent<Button>();
                var accept = button("Accept Listed Transfer");
                require(link.GetComponent<Text>().text == buyer, "The transfer form must link to the new owner.");
                ClickStandalone(link);
                foreach (var step in capture("CurrentOwner")) yield return step;
                var current = league.GetMatchTeam(bid.buyerId);
                require(button("Accept Listed Transfer") == null && button("Open Transfer Seller") == null &&
                    current.Members.Select((member, i) => button("Team Member " + i).transform.Find("person/nickname")
                        .GetComponent<Text>().text == member.Draft.PlayerIdentity.Nickname).All(shown => shown),
                    "The linked roster must include the delivered transfer at the destination.");
                press("Close Team Home");
                yield return null;
                require(link.IsInteractable() && form.Find("Team/clubicon/name").GetComponent<Button>() == link && button("Accept Listed Transfer") == accept &&
                    form.gameObject.activeInHierarchy, "Return to the original transfer terms and amount.");
                press("Cancel Transfer Review");
                yield return null;
                require(Field("Contract Costs").text.StartsWith(buyer + " · ", StringComparison.Ordinal),
                    "Return to the same seller after cancelling.");
            }
            yield return null;
            require(league.Balance == balance && league.CupPoints == points && home.CurrentDate == date,
                "Viewing the transfer cannot change the day or spend funds.");

            var due = bid.BidDay.AddDays(scouting.Duration);
            var report = league.CaptureCheckpoint(due).Restore().League;
            var arrived = report.Scouting.TaskRival(id, due);
            require(report.Scouting.ActiveCount(due) == 0 && report.Scouting.GetReport(id, due).Completed == 1 &&
                arrived.TeamId == bid.buyerId && report.Scouting.MoveSinceAssignment(arrived, due) != null,
                "Complete the original assignment exactly once and free the slot in the loaded report.");
            if (!report.Scouting.GetReport(id, due).FullKnowledge)
                require(report.Scouting.InvestigateRival(id, due, 0) &&
                    report.Scouting.MoveSinceAssignment(arrived, due) == null, "A new assignment cannot repeat an older transfer.");
            Debug.Log($"Scout move verified {bid.sellerId} to {bid.buyerId} with one report. Purchase path also passed.");
        }

        private IEnumerable InspectScoutSalary(LegacyOpeningRecruitment.Candidate candidate,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var salary = home.GetComponentsInChildren<Dropdown>().Single(item => item.name == "Player Clause 1");
            var wages = league.Recruitment.Rules.Choices[0];
            require(league.Publicity.PlayerSalary(day) == .95f && salary.value == 0 &&
                salary.options.Count == wages.Length && salary.IsInteractable(),
                "The scout fixture must offer the first wage tier with the real player approval discount.");
            string Adjustment(int tier)
            {
                var choice = new LegacyOpeningRecruitment.Choice(tier, 0, 0, 0, 0, true);
                var quote = league.Recruitment.Quote(candidate, day, choice);
                long before = Convert.ToInt64(quote.BaseSalary * wages[tier]);
                long after = quote.Terms.MonthlySalary;
                string change = "(" + LegacyTitleGameSettings.FormatMoney(after - before, true) + ")";
                require(after < before && salary.options[tier].text == LegacyTitleGameSettings.FormatMoney(after) + " " + change,
                    $"Show the quoted salary and its own approval adjustment at tier {tier}.");
                return change;
            }
            var changes = Enumerable.Range(0, wages.Length).Select(Adjustment).ToArray();
            for (int tier = 0; tier < 2; tier++)
            {
                if (tier == 1)
                {
                    ClickStandalone(salary);
                    yield return null;
                    ClickStandalone(salary.GetComponentsInChildren<Toggle>().ElementAt(1));
                    for (int i = 0; i < 40 && salary.transform.Find("Dropdown List"); i++) yield return null;
                }
                var pointer = LetterPointer(salary, require);
                ExecuteEvents.Execute(salary.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                if (tier == 1)
                    foreach (var step in capture("SalaryApproval")) yield return step;
                Canvas.ForceUpdateCanvases();
                var popup = GameObject.Find("Player Salary Hint");
                var detail = popup?.transform.Find("content/content").GetComponent<Text>();
                require(salary.value == tier && salary.captionText.text == salary.options[tier].text &&
                    salary.captionText.cachedTextGenerator.characterCountVisible == salary.captionText.text.Length &&
                    detail && detail.text == LegacyTitleGameSettings.Localize("选手好感度影响", "Player approval effect") +
                        " " + changes[tier] && detail.cachedTextGenerator.characterCountVisible == detail.text.Length &&
                    popup.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                    "The salary tooltip must follow the chosen tier without clipping or intercepting clicks.");
                ExecuteEvents.Execute(salary.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!popup.activeSelf, "Hide the salary explanation on exit.");
            }
        }

        private IEnumerable InspectScoutMail(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, Func<IEnumerator> contract)
        {
            long balance = league.Balance;
            var day = home.CurrentDate;
            var report = league.Scouting.VisibleSeeks(day).Single();
            var found = league.Scouting.SeekResults(report);
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            if (button("View Scout Report From Mail") == null)
            {
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>()
                    .Single(g => g.From == league.Scouting.ScoutName(report));
                ClickStandalone(group.Row.GetComponent<Button>());
            }
            foreach (var step in capture("SearchMail")) yield return step;
            var paper = GameObject.Find("Content_PlayerMarketView").transform;
            Transform[] Visible() => paper.Find("TeamMember").Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray();
            var rows = Visible();
            require(rows.Length == found.Count && rows.Length > 1 && report.Pending && league.Balance == balance,
                "Read the full report in the inbox without acknowledging it.");
            foreach (var row in rows)
            {
                var name = row.Find("nickName").GetComponent<Text>();
                require(name.text.Length > 0 && name.cachedTextGenerator.characterCountVisible == name.text.Length &&
                    row.Find("Nation").GetComponent<Image>().sprite != null, "Show each player and country.");
            }
            int[] Ages() => Visible().Select(t => int.Parse(t.Find("Age").GetComponent<Text>().text)).ToArray();
            var ages = Ages();
            var sort = paper.Find("title/age").GetComponent<Button>();
            ClickStandalone(sort);
            foreach (var step in capture("Age")) yield return step;
            require(Ages().SequenceEqual(ages.OrderBy(v => v)), "Sort all returned prospects by age.");
            ClickStandalone(sort);
            foreach (var step in capture("AgeBack")) yield return step;
            require(Ages().SequenceEqual(ages.OrderByDescending(v => v)), "Reverse without losing any prospects.");
            var first = Visible()[0];
            string[] sortedNames = Visible().Select(r => r.name).ToArray();
            var candidate = found.Single(c => first.name == "Scout Mail Candidate " + c.Sequence);
            int id = league.RecruitedMemberId(candidate.Sequence);
            var nickname = candidate.Player.PlayerIdentity.Nickname;
            bool prior = league.ContractMarket.IsFollowed(id);
            ClickStandalone(first.Find("follow").GetComponent<Button>());
            foreach (var step in capture("Follow")) yield return step;
            require(Visible().Select(r => r.name).SequenceEqual(sortedNames) &&
                first.Find("follow/Image").gameObject.activeSelf != prior && league.ContractMarket.IsFollowed(id) != prior &&
                recoverySave.Load().Restore().League.ContractMarket.IsFollowed(id) != prior && report.Pending,
                "Save only the follow toggle from this letter.");
            ClickStandalone(first.GetComponent<Button>());
            foreach (var step in capture("Profile")) yield return step;
            require(button("Close Scout Mail Profile") != null && first.Find("nickName").GetComponent<Text>().text == nickname,
                "Show a side profile next to the selected report row.");
            var sheet = GameObject.Find("Scout Mail Profile").transform.GetChild(0).GetComponent<RectTransform>();
            var canvas = sheet.GetComponentInParent<Canvas>();
            var corners = new Vector3[4];
            sheet.GetWorldCorners(corners);
            require(corners.All(c =>
            {
                var point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, c);
                return point.x >= Screen.width * .73f && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height;
            }), "The player sheet must fit to the right of the inbox.");
            bool Assigned(LegacyOpeningLeague state) => state.Scouting.Investigator(
                state.Scouting.SeekResults(state.Scouting.VisibleSeeks(day).Single()).Single(c => c.Sequence == candidate.Sequence),
                day).HasValue;
            require(!Assigned(league), "Only an explicit assignment starts scouting.");
            press("Contract Scout Player");
            foreach (var step in capture("Investigate")) yield return step;
            foreach (var step in InspectObserverSide(nickname, league.Scouting.ProspectReport(candidate, day), false,
                press, button, capture, require)) yield return step;
            press("Back From Scout Search");
            yield return null;
            require(!Assigned(league), "Cancel the investigation without leaving the player.");
            press("Contract Scout Player");
            yield return null;
            press("View Investigation Target");
            yield return null;
            press("Edit Investigation Target");
            yield return null;
            nickname = "Scout27";
            button("Apply Player Identity").GetComponentInParent<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(input => input.name == "NickNameInput").text = nickname;
            press("Apply Player Identity");
            foreach (var step in capture("Renamed")) yield return step;
            var renamed = button("Return To Analyst Selection").transform.parent;
            var restored = recoverySave.Load().Restore().League;
            require(renamed.Find("Title/Text").GetComponent<Text>().text == nickname &&
                button("View Investigation Target").transform.parent.Find("Name").GetComponent<Text>().text == nickname &&
                restored.Scouting.SeekResults(restored.Scouting.VisibleSeeks(day).Single()).Single(c => c.Sequence == candidate.Sequence)
                    .Player.PlayerIdentity.Nickname == nickname && !Assigned(restored) && restored.Balance == balance,
                "Persist an edit in both panels without ordering an investigation.");
            // Exercise the same profile at zero knowledge without changing the scout or its report.
            var evaluation = renamed.Find("Free Agent Information/Scroll View").GetComponent<ScrollRect>().content.Find("evaluation");
            var reference = Resources.Load<GameObject>("UI/Club/team_init").transform.Find("Detail")
                .GetComponentInChildren<LegacyOpeningPlayerOverview>(true);
            reference.BindScoutedEvaluation(evaluation, evaluation.GetComponentInChildren<Text>(true).font,
                candidate.Player, league, new LegacyOpeningScouting.Report(0, 0, 0, 0));
            var upgrade = evaluation.Find("content/upgrade");
            var empty = upgrade.Find("futureText/NoEvaluation").GetComponent<Text>();
            var maskedGoals = upgrade.Find("futureContent").Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray();
            string hidden = LegacyTitleGameSettings.Localize("未知", "Unknown");
            bool Masked(Transform section) => !section.Find("overall").gameObject.activeSelf &&
                section.Find("Unknown Rating").GetComponent<Text>().text == hidden &&
                section.Cast<Transform>().Count(child => child.name == "Unknown Rating" && child.gameObject.activeSelf) == 1;
            require(maskedGoals.Length == candidate.Player.Growth.PotentialGoals.Count &&
                empty.gameObject.activeSelf == (maskedGoals.Length == 0) &&
                (maskedGoals.Length > 0 || empty.text == LegacyTitleGameSettings.Localize("暂无潜力目标", "No potential goals")) &&
                Masked(evaluation.Find("content/current")) &&
                maskedGoals.Select(row => row.Find("main")).All(goal => Masked(goal) &&
                    goal.Find("type").GetComponent<Text>().text == hidden &&
                    goal.Find("difficulty").GetComponent<Text>().text == hidden),
                "At zero knowledge retain the original goal rows but hide ratings, requirements and difficulty.");
            press("Return To Analyst Selection");
            yield return null;
            press("Close Scout Search");
            foreach (var step in capture("EditedReturn")) yield return step;
            require(first.Find("nickName").GetComponent<Text>().text == nickname && !Assigned(league),
                "Refresh the sorted report after an edit without dispatching the analyst.");
            press("Contract Scout Player");
            yield return null;
            press("Confirm Scout Search");
            foreach (var step in capture("Active")) yield return step;
            require(Assigned(league) && Assigned(recoverySave.Load().Restore().League) && report.Pending,
                "Dispatch one analyst from the report without confirming the letter.");
            press("Close Scout Mail Profile");
            foreach (var step in capture("Return")) yield return step;
            int left = league.Recruitment.OffersLeft(candidate, day);
            ClickStandalone(first.Find("signbtn").GetComponent<Button>());
            foreach (var step in capture("Transfer")) yield return step;
            require(button("Cancel Player Contract") != null && button("Close Mailbox") == null,
                "Open the original free agent contract directly.");
            foreach (var step in InspectScoutSalary(candidate, capture, require)) yield return step;
            press("Cancel Player Contract");
            foreach (var step in capture("Canceled")) yield return step;
            require(button("View Scout Report From Mail") != null && Visible().Select(r => r.name).SequenceEqual(sortedNames) &&
                Visible()[0].Find("nickName").GetComponent<Text>().text == nickname &&
                league.Recruitment.OffersLeft(candidate, day) == left && report.Pending && league.Balance == balance,
                "Keep the sorted inbox on cancel, without consuming a negotiation attempt.");
            press("View Scout Report From Mail");
            foreach (var step in capture("OpenMarket")) yield return step;
            require(button("Scout Report Options") != null && home.GetComponentsInChildren<Button>()
                .Count(b => b.name == "Negotiate Free Agent") == found.Count, "Use this report's rows in the free market.");
            ClickStandalone(home.GetComponentsInChildren<Button>().First(b => b.name == "Negotiate Free Agent"));
            yield return null;
            press("Cancel Player Contract");
            yield return null;
            require(button("Scout Report Options") != null && button("Close Mailbox") == null,
                "A negotiation started in the report's market must return there on cancellation.");
            press("Close Free Market");
            foreach (var step in capture("MarketReturn")) yield return step;
            press("Acknowledge Social Mail");
            foreach (var step in capture("Confirmed")) yield return step;
            var state = recoverySave.Load().Restore().League;
            require(!report.Pending && !state.Scouting.VisibleSeeks(day).Single().Pending &&
                !button("Acknowledged Scout Report").IsInteractable() && state.Balance == balance &&
                state.ContractMarket.IsFollowed(id) != prior, "Persist the acknowledged report and the exact followed player.");
            var signing = contract();
            while (signing.MoveNext()) yield return signing.Current;
            require(Visible().Select(r => r.name).SequenceEqual(sortedNames) && !report.Pending,
                "Keep the acknowledged report and selected sort after a successful signing.");
            press("Close Mailbox");
            yield return null;
        }
    }
}
#endif
