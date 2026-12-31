#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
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
                require(Field("Contract Costs").text.StartsWith(buyer + " · ", StringComparison.Ordinal),
                    "The quote from the report must name the current seller.");
                press("Review Transfer Terms");
                foreach (var step in capture("Terms")) yield return step;
                var form = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "UIContractTransfer");
                require(form.Find("Member/Head/name").GetComponent<Text>().text == nickname,
                    "Review the transferred player on the original contract.");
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
            press("Back From Scout Search");
            yield return null;
            require(!Assigned(league), "Cancel the investigation without leaving the player.");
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
