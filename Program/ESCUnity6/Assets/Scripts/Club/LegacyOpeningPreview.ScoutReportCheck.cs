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
