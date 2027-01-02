#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectSponsorTabs(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase is "FpsPublicity" or "FpsCampaignResult" or "FpsEndorsementResult" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            if (phase == "SponsorBrands")
            {
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, true);
            }
            void SetSponsorRelations(LegacyOpeningLeague session)
            {
                // The opening tier is generated from the club seed, not stored in a save.
                if (phase != "LeagueQuotes") return;
                var values = (int[])typeof(LegacyOpeningPublicity).GetField("opening",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(session.Publicity);
                values[(int)LegacyOpeningPublicity.Audience.Sponsor] = 100;
            }
            SetSponsorRelations(source);
            var day = source.OpeningDate.AddDays(1);
            source.AdvanceManagementDay(day);
            require(source.CupSponsors.AvailableOfferCount == 6 &&
                source.LeagueSponsors.HasOffersOn(day) == (phase != "SponsorBrands"),
                "Expected six cup offers and league terms only when league notifications are enabled.");
            if (phase == "LeagueQuotes")
            {
                // Pin the longest original brand to the signed card in the Win64 sample.
                var sponsor = source.LeagueSponsors;
                var sample = sponsor.Capture();
                const int longBrand = 4004;
                int index = Array.IndexOf(sample.offers, longBrand);
                if (index >= 0) sample.offers[index] = sample.offers[5];
                sample.offers[5] = longBrand;
                sponsor.Restore(sample, day);
            }
            bool contracts = phase is "EndorserListing" or "EndorserRenewal";
            if (contracts)
            {
                var owner = source.PlayerTeam.Members.First();
                day = phase == "EndorserRenewal" ? owner.Contract.RenewalWindowStart :
                    Enumerable.Range(1, 365).Select(i => source.OpeningDate.AddDays(i))
                        .First(d => source.OutgoingListingBlock(owner, d).Length == 0);
                source.SettleDueAiReserveDeals(day);
                require(source.Endorsements.TryUnlock(LegacyOpeningEndorsements.Products.Single(p => p.Id == 3102), day),
                    "A real endorsement can be assigned during the contract window.");
            }
            bool payments = phase is "MobaEndorsementResult" or "FpsEndorsementResult";
            if (payments)
            {
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.ClubEndorsementResult, true);
                source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.ClubEndorsementResult, false);
                var business = source.Endorsements;
                for (int slot = 0; slot < 2; slot++)
                {
                    if (slot == 1 && game == LegacyOpeningConfig.Game.FPS)
                        source.AdvanceManagementDay(day = day.AddDays(1));
                    var plan = LegacyOpeningEndorsements.Products.Single(p => p.Id == (slot == 0 ? 1102 : 3102));
                    require(business.TryUnlock(plan, day), "Unlock both stamina plans.");
                    var player = source.AllPlayerMembers.Skip(slot).First(p => business.StartBlock(slot, plan, p.Id, day).Length == 0);
                    if (slot == 1)
                    {
                        var roster = source.EditableRoster(null, null).ToArray();
                        var edits = roster.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
                        int index = Array.IndexOf(roster, player);
                        var original = edits[index];
                        edits[index] = new LegacyOpeningLeague.PlayerEdit("ACE<i>WING88", original.FirstName,
                            original.LastName, original.Nation, original.CustomFigure);
                        source.ApplyCurrentPlayerEdits(roster, edits, out int rejected);
                        player = source.AllPlayerMembers.Single(m => m.Id == player.Id);
                        require(rejected < 0 && player.Draft.PlayerIdentity.Nickname == edits[index].Nickname,
                            "Record the edited nickname at the start of the endorsement.");
                    }
                    require(business.TryStart(slot, plan, player.Id, day), "Start a genuine player endorsement.");
                }
                var due = business.ActiveIn(1).End;
                while (day < due)
                    source.AdvanceManagementDay(day = day.AddDays(1));
                require(business.Visible(day).Sum(r => r.lines.Length) == 2 && business.Visible(day).All(r => r.Pending),
                    "Mail 204 must contain both completed plans.");
            }
            bool settledCampaign = phase is "MobaCampaignResult" or "FpsCampaignResult";
            if (settledCampaign)
            {
                var publicity = source.Publicity;
                source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.ClubPublicityResult, false);
                require(publicity.TryStart(LegacyOpeningPublicity.Platforms[0], 1, .1f, day),
                    "Start the first one-week plan.");
                var due = publicity.Active.End;
                while (day < due)
                    source.AdvanceManagementDay(day = day.AddDays(1));
                require(publicity.HasPending && publicity.Active == null, "Deliver the result on its due date.");
            }
            if (contracts)
            {
                // Exercise each date-dependent dialog without writing a checkpoint that skips the intervening season.
                while (button("Enter Career Game") == null) yield return null;
                yield return null;
                careerMenu.Hide();
                league = source;
                source.ManagerTutorial.SetEnabled(false);
                home = Instantiate(homePrefab, transform, false);
                home.Show(source, day);
                RefreshFacilityRooms();
                yield return null;
            }
            else
            {
                string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
                var checkpoint = source.CaptureCheckpoint(day);
                if (phase == "SponsorBrands")
                {
                    // The second set deliberately repeats JIATONG with two different original contracts.
                    var data = checkpoint.cupSponsors;
                    data.firstOffers = new[] { 11, 18, 1 };
                    data.secondOffers = new[] { 22, 17, 8 };
                    data.reminderMails.Single().sponsorIds = data.firstOffers.Concat(data.secondOffers).ToArray();
                }
                File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                while (button("Enter Career Game") == null) yield return null;
                yield return null;
                press("Enter Career Game");
                yield return null;
                press("Open Career Manager Mode");
                yield return null;
                press("Continue Latest Career");
                yield return null;
                while (loadingProfile) yield return null;
            }
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (phase != "SponsorBrands" && button("Close Mailbox") != null) press("Close Mailbox");
            SetSponsorRelations(league);
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            if (phase == "SponsorBrands")
            {
                foreach (var step in InspectSponsorBrands(press, button, Capture, require)) yield return step;
                yield break;
            }
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Offers")) yield return step;
            if (contracts)
            {
                var player = league.PlayerTeam.Members.First();
                long beforeContract = league.Balance;
                press("Open Business Endorsements");
                yield return null;
                press("Business Slot 0");
                yield return null;
                press("Assign Product 3102");
                yield return null;
                press($"Endorser {player.Id}");
                foreach (var step in InspectEndorserContract(player, press, button, Capture, require,
                    phase == "EndorserListing")) yield return step;
                press("Close Team Member");
                foreach (var step in Capture("BackToPlan")) yield return step;
                require(button($"Endorser {player.Id}").transform.Find("Bg/select").gameObject.activeInHierarchy &&
                    button("Start Business Plan").IsInteractable() && league.Balance == beforeContract &&
                    league.Endorsements.ActiveIn(0) == null, "Return to this quote without starting it.");
                press("Cancel Business Plan");
                yield break;
            }
            if (payments)
            {
                foreach (var step in InspectEndorsementResults(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (settledCampaign)
            {
                foreach (var step in InspectCampaignResult(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaPublicity" or "FpsPublicity")
            {
                foreach (var step in InspectCampaign(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "LeagueQuotes")
            {
                foreach (var step in InspectLeagueQuotes(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "BusinessDetails" or "BusinessEndorser")
            {
                foreach (var step in InspectBusinessDetails(press, button, Capture, require, phase == "BusinessEndorser")) yield return step;
                yield break;
            }
            long before = league.Balance;
            foreach (var step in InspectClubTip(button("Explain Cup Appeal"), "Cup Sponsor Appeal", "CupAppeal",
                LegacyTitleGameSettings.Localize("对杯赛赞助商的吸引力", "Appeal to Cup Sponsors"), Capture, require))
                yield return step;
            foreach (var step in InspectClubTip(button("Explain League Appeal"), "League Sponsor Appeal", "LeagueAppeal",
                LegacyTitleGameSettings.Localize("对联赛赞助商的吸引力", "Appeal to League Sponsors"), Capture, require))
                yield return step;
            press("Explain League Appeal");
            require(GameObject.Find("League Sponsor Appeal Hint") != null, "Click also opens the original hint.");
            string[] route = { "Open Business Endorsements", "Endorsement Publicity Tab",
                "Open Endorsements from Publicity", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open League Sponsors", "Open Cup Sponsors", "Open League Sponsors",
                "Open Business Endorsements", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open Cup Sponsors" };
            for (int i = 0; i < route.Length; i++)
            {
                if (i is 11 or 13)
                    require(button("Open Cup Sponsors")?.IsInteractable() == true,
                        "A league-origin tab must return to the league sponsor page.");
                press(route[i]);
                foreach (var step in Capture("Visit" + i)) yield return step;
                if (i == 0)
                    require(GameObject.Find("League Sponsor Appeal Hint") == null, "Do not leave a hint above another tab.");
            }
            require(league.Balance == before && league.CupSponsors.AvailableOfferCount == 6 &&
                button("Sign Cup Sponsor 0 0")?.IsInteractable() == true,
                "Switching business tabs cannot sign or charge.");
            press("Close Business");
            yield return null;
            Debug.Log("Standalone sponsor navigation complete: both directions, fourteen steps.");
        }

        private static Button EndorserLink(Transform panel) => panel.GetComponentsInChildren<Text>()
            .Single(label => label.name == "name" && label.transform.parent.name == "head").GetComponent<Button>();

        private IEnumerable InspectEndorsementResults(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            long before = league.Balance;
            var business = league.Endorsements;
            var reports = business.Visible(home.CurrentDate).ToArray();
            long due = reports.Sum(r => business.Total(r));
            require(reports.Length == (league.GameType == LegacyOpeningConfig.Game.MOBA ? 1 : 2) && due == 3200,
                "Group the actual installments by due date, independently of the collection day.");
            press("Open Business Endorsements");
            yield return null;
            press("Open Business Payments");
            foreach (var step in capture("Due")) yield return step;
            var origin = business.Schedule(home.CurrentDate)[1];
            var accent = new Color32(166, 240, 101, 255);
            int line = Array.FindIndex(origin.Report.lines, entry => business.PlanFor(entry) == origin.Plan);
            Transform SelectedRow() => GameObject.Find("Content_EndorsementResult").transform.Find("Items").GetChild(line);
            void CheckSelection()
            {
                var row = SelectedRow();
                var label = row.Find("description").GetComponent<Text>();
                var clip = row.GetComponentInParent<ScrollRect>().viewport;
                var location = clip.InverseTransformPoint(label.transform.position);
                require(((Color32)label.color).Equals(accent) && clip.rect.Contains(location) &&
                    label.text.Contains(origin.Plan.nickname), "Highlight and reveal the exact installment, including later lines.");
            }
            IEnumerable InspectOwner(string stage)
            {
                var link = EndorserLink(SelectedRow());
                string name = league.AllPlayerMembers.Single(m => m.Id == origin.Plan.member).Draft.PlayerIdentity.Nickname;
                var label = link.GetComponent<Text>();
                require(label.text == name && !label.supportRichText && label.cachedTextGenerator.characterCountVisible == name.Length,
                    "The result must show the complete literal name of its endorser.");
                var scroll = link.GetComponentInParent<ScrollRect>();
                float position = scroll.verticalNormalizedPosition;
                long cash = league.Balance, paid = origin.Report.paid;
                ClickStandalone(link);
                foreach (var step in capture(stage)) yield return step;
                var heading = GameObject.Find("Endorsement Member Name").GetComponent<Text>();
                require(heading.text == name && !heading.supportRichText, "Inspect the player from this report line.");
                press("Close Endorsement Sidebar");
                yield return null;
                CheckSelection();
                require(button("Close Endorsement Sidebar") == null && origin.Report.paid == paid &&
                    league.Balance == cash && Mathf.Abs(scroll.verticalNormalizedPosition - position) < .005f,
                    "Keep this installment, payment state and scroll position after profile review.");
            }
            IEnumerable InspectInstallment(int index, string stage, bool clickHead)
            {
                var row = GameObject.Find("Business Payment " + index).GetComponent<Text>();
                string text = row.text;
                var tint = row.color;
                var parent = row.transform.parent;
                var owner = EndorserLink(parent);
                var item = business.Schedule(home.CurrentDate)[index];
                long cash = league.Balance, paid = item.Report.paid;
                require(parent.Find("Icon").GetComponent<Image>().sprite == LegacyOpeningEndorsementView.ProductIcon(item.Plan.Product) &&
                    owner.GetComponent<Text>().text == league.AllPlayerMembers.Single(m => m.Id == item.Plan.member).Draft.PlayerIdentity.Nickname &&
                    !row.supportRichText && row.cachedTextGenerator.characterCountVisible == text.Length,
                    "Match the pictured product, full installment text and literal player link.");
                ClickStandalone(clickHead ? parent.Find("head").GetComponent<Button>() : owner);
                foreach (var step in capture(stage)) yield return step;
                require(home.GetComponentInChildren<LegacyTeamInitView>().ProfileMemberId == item.Plan.member &&
                    !row.gameObject.activeInHierarchy, "Review the original player with no payments behind the profile.");
                press("Close Team Member");
                foreach (var step in capture(stage + "Back")) yield return step;
                require(row.gameObject.activeInHierarchy && row.text == text && row.color == tint &&
                    button("Business Report " + index).IsInteractable() && item.Report.paid == paid && league.Balance == cash,
                    "Return to the same group and period without claiming or re-crediting.");
            }
            foreach (var step in InspectInstallment(1, "DueProfile", true)) yield return step;
            press("Business Report 1");
            foreach (var step in capture("Mail")) yield return step;
            CheckSelection();
            foreach (var step in InspectOwner("UnclaimedOwner")) yield return step;
            require(reports.All(r => r.Pending) && league.Balance == before, "Opening a manual report cannot pay it.");
            press("Confirm Endorsement Result");
            foreach (var step in capture("Collected")) yield return step;
            foreach (var step in InspectOwner("PaidOwner")) yield return step;
            require(reports.Count(r => !r.Pending) == 1 &&
                league.Balance == before + business.Total(reports.Single(r => !r.Pending)),
                "Only credit the current report.");
            if (reports.Length > 1)
            {
                press("Next Unclaimed Endorsement");
                foreach (var step in capture("Next")) yield return step;
                press("Confirm Endorsement Result");
                foreach (var step in capture("BothPaid")) yield return step;
            }
            require(reports.All(r => !r.Pending) && league.Balance == before + due, "Credit both plans once.");
            var summary = GameObject.Find("Content_EndorsementResult").transform.Find("msg").GetComponent<Text>().text;
            press("Open Endorsement Ledger");
            foreach (var step in capture("Ledger")) yield return step;
            Text Focus() => home.GetComponentsInChildren<Text>().Single(t =>
                t.name.StartsWith("Finance Transaction ", StringComparison.Ordinal) &&
                t.text.StartsWith("> ", StringComparison.Ordinal));
            var selectedEntry = Focus();
            string selectedTitle = selectedEntry.text;
            ClickStandalone(selectedEntry.GetComponent<Button>());
            foreach (var step in capture("LedgerReceipt")) yield return step;
            void VerifyReceipt(LegacyOpeningEndorsements.Receipt report)
            {
                string heading = GameObject.Find("League Receipt Heading").GetComponent<Text>().text;
                string total = GameObject.Find("League Receipt Total").GetComponent<Text>().text;
                require(heading.Contains(LegacyTitleGameSettings.FormatDate(report.Day)) &&
                    heading.Contains(LegacyTitleGameSettings.FormatDate(new DateTime(report.paid))) &&
                    total.Contains(LegacyTitleGameSettings.FormatMoney(business.Total(report))),
                    "Open the correct paid installment by due date even for equal bank deposits.");
                var items = GameObject.Find("Endorsement Receipt Items").transform;
                require(items.Cast<Transform>().Count(t => t.gameObject.activeSelf) == report.lines.Length,
                    "Preserve every line of a grouped receipt.");
                for (int i = 0; i < report.lines.Length; i++)
                {
                    var row = items.GetChild(i);
                    var title = row.Find("title").GetComponent<Text>();
                    var plan = business.PlanFor(report.lines[i]);
                    require(!title.supportRichText && title.text.Contains(plan.nickname) &&
                        title.cachedTextGenerator.characterCountVisible == title.text.Length &&
                        row.Find("Product Icon").GetComponent<Image>().sprite != null &&
                        row.Find("value").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(plan.Product.Installment),
                        "Show the credited player, product and amount as literal text.");
                }
            }
            var selectedReport = reports.Single(r => reports.Length == 1 || r != origin.Report);
            VerifyReceipt(selectedReport);
            int last = selectedReport.lines.Length - 1;
            var product = business.PlanFor(selectedReport.lines[last]).Product;
            press("Repeat Receipt Plan " + last);
            foreach (var step in capture("ReceiptOffer")) yield return step;
            require(button("Assign Product " + product.Id).transform.Find("Active/select").gameObject.activeInHierarchy &&
                !button("Start Business Plan").IsInteractable(),
                "Preselect only the chosen line's product, never the old spokesperson.");
            press("Cancel Business Plan");
            foreach (var step in capture("ReceiptCancel")) yield return step;
            VerifyReceipt(selectedReport);
            require(business.ActiveIn(0) == null && business.ActiveIn(1) == null && league.Balance == before + due,
                "Returning to the same receipt cannot spend, start a new plan or post its payment again.");
            press("Back To Season Report");
            foreach (var step in capture("LedgerReturn")) yield return step;
            require(Focus().text == selectedTitle && league.Balance == before + due, "Restore the same bank row.");
            press("Close Finance");
            foreach (var step in capture("BackToReport")) yield return step;
            require(GameObject.Find("Content_EndorsementResult").transform.Find("msg").GetComponent<Text>().text == summary,
                "Return to the same paid report.");
            if (reports.Length == 1) CheckSelection();
            var repeat = reports.Length == 1 ? SelectedRow().Find("result/Repeat Report Plan").GetComponent<Button>() :
                home.GetComponentsInChildren<Button>().Single(b => b.name == "Repeat Report Plan" && b.IsInteractable());
            ClickStandalone(repeat);
            foreach (var step in capture("Repeat")) yield return step;
            press("Cancel Business Plan");
            foreach (var step in capture("BackFromPlan")) yield return step;
            if (reports.Length == 1) CheckSelection();
            press("Locate Endorsement Payments");
            foreach (var step in capture("Located")) yield return step;
            foreach (var step in InspectInstallment(0, "PaidProfile", false)) yield return step;
            if (reports.Length == 1)
            {
                var group = home.GetComponentsInChildren<Text>().Where(t => t.name.StartsWith("Business Payment ",
                    StringComparison.Ordinal) && ((Color32)t.color).Equals(accent)).ToArray();
                var selected = group.Single(t => t.text.StartsWith("> ", StringComparison.Ordinal));
                require(group.Length == 2 && selected.text.Contains(origin.Plan.nickname) && !selected.supportRichText &&
                    selected.cachedTextGenerator.characterCountVisible == selected.text.Length,
                    "Keep the paid group highlighted and mark the original plan, including a long, literal nickname.");
            }
            press("Close Business Endorsements");
            yield return null;
            if (button("Close Business") != null)
            {
                press("Close Business");
                yield return null;
            }
            ClickStandalone(home.transform.Find("Money").GetComponent<Button>());
            yield return null;
            press("Open Season Finance");
            yield return null;
            press("Finance Income ProductRevenue");
            foreach (var step in capture("Category")) yield return step;
            for (int i = 0; i < reports.Length; i++)
            {
                string key = "Finance Transaction " + i + " 2";
                CheckTransactionLink(button(key), i, require);
                var entry = button(key).GetComponent<Text>();
                string amount = GameObject.Find("Finance Transaction " + i + " 3").GetComponent<Text>().text;
                var receipt = reports.Single(r => amount == LegacyTitleGameSettings.FormatMoney(business.Total(r), true) &&
                    (reports.Count(item => business.Total(item) == business.Total(r)) == 1 ||
                    entry.text.Contains(LegacyTitleGameSettings.FormatDate(r.Day))));
                press(key);
                foreach (var step in capture("Statement" + i)) yield return step;
                VerifyReceipt(receipt);
                press("Back To Season Report");
                yield return null;
                require(Focus().name == key && league.Balance == before + due, "Back to the selected category and row.");
            }
            press("Close Finance");
            yield return null;
            var restored = recoverySave.Load().Restore().League;
            require(restored.Balance == before + due && league.Balance == restored.Balance &&
                restored.Endorsements.Visible(home.CurrentDate).All(r => !r.Pending) &&
                business.ActiveIn(0) == null && business.ActiveIn(1) == null,
                "Reloading the receipt must not restore claims or commit a canceled repeat.");
            if (reports.Length == 1)
                foreach (var step in InspectFormerEndorser(restored, capture, require)) yield return step;

            // Open the other product directly from the journal, without a mail return target.
            ClickStandalone(home.transform.Find("Money").GetComponent<Button>());
            yield return null;
            press("Open Season Finance");
            yield return null;
            press("Finance Income ProductRevenue");
            yield return null;
            var other = reports.Single(r => r.lines.Any(l => business.PlanFor(l).Product != product));
            int targetLine = Array.FindIndex(other.lines, l => business.PlanFor(l).Product != product);
            var oldPlan = business.PlanFor(other.lines[targetLine]);
            int rowIndex = Enumerable.Range(0, reports.Length).Single(i =>
                GameObject.Find("Finance Transaction " + i + " 3").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.FormatMoney(business.Total(other), true));
            press("Finance Transaction " + rowIndex + " 2");
            yield return null;
            VerifyReceipt(other);
            string action = "Repeat Receipt Plan " + targetLine;
            int slot = business.FreeSlot(home.CurrentDate);
            var candidate = league.AllPlayerMembers.First(player => player.Id != oldPlan.member &&
                business.StartBlock(slot, oldPlan.Product, player.Id, home.CurrentDate).Length == 0);
            int stamina = candidate.Draft.Endurance;
            long originalPayment = other.paid;
            press(action);
            yield return null;
            require(button("Assign Product " + oldPlan.Product.Id).transform.Find("Active/select").gameObject.activeInHierarchy &&
                !button("Start Business Plan").IsInteractable(), "The second receipt can select a different product.");
            press("Endorser " + candidate.Id);
            yield return null;
            press("Close Team Member");
            foreach (var step in capture("ReceiptChoice")) yield return step;
            require(button("Start Business Plan").IsInteractable() &&
                button("Endorser " + candidate.Id).transform.Find("Bg/select").gameObject.activeInHierarchy,
                "Viewing a new player preserves the pending contract.");
            press("Start Business Plan");
            foreach (var step in capture("ReceiptStarted")) yield return step;
            VerifyReceipt(other);
            var saved = recoverySave.Load().Restore().League;
            require(!button(action).IsInteractable() && business.ActiveIn(slot)?.member == candidate.Id &&
                other.paid == originalPayment && saved.Endorsements.ActiveIn(slot)?.product == oldPlan.product &&
                saved.Endorsements.ActiveIn(slot)?.member == candidate.Id && saved.Balance == league.Balance &&
                saved.Balance == before + due && saved.AllPlayerMembers.Single(p => p.Id == candidate.Id).Draft.Endurance ==
                stamina - oldPlan.Product.Cost, "One cost, same receipt and new spokesperson survive a checkpoint.");
            press("Back To Season Report");
            yield return null;
            require(Focus().name == "Finance Transaction " + rowIndex + " 2", "Keep the paid row selected after signing.");
            press("Close Finance");
            yield return null;
        }

        // Reuse the product and slot in a detached copy. The old report must still identify its own player.
        private IEnumerable InspectFormerEndorser(LegacyOpeningLeague restored, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var business = restored.Endorsements;
            var report = business.Visible(day).Single();
            var original = business.PlanFor(report.lines[0]);
            var replacement = restored.AllPlayerMembers.FirstOrDefault(player => player.Id != original.member &&
                business.StartBlock(original.slot, original.Product, player.Id, day).Length == 0);
            require(replacement != null && business.TryStart(original.slot, original.Product, replacement.Id, day),
                "Start a second contract on the same product with another available player.");
            while (day.Month == report.Day.Month)
                restored.AdvanceManagementDay(day = day.AddDays(1));
            var former = restored.AllPlayerMembers.Single(player => player.Id == original.member);
            require(restored.TryTerminatePlayer(former, day, restored.ContractAt(former, day).Penalty),
                "Release the original endorser after settlement.");
            long cash = restored.Balance, paid = report.paid;
            var copy = Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
            try
            {
                copy.ShowInbox(restored, day, false, endorsement: report);
                yield return null;
                var mail = copy.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_EndorsementResult");
                ClickStandalone(EndorserLink(mail.Find("Items").GetChild(0)));
                foreach (var step in capture("FormerOwner")) yield return step;
                var side = copy.transform.Find("Departure Sidebar");
                require(side.gameObject.activeInHierarchy && side.Find("Title/Text").GetComponent<Text>().text == original.nickname &&
                    side.GetComponentsInChildren<Button>().All(b => b.name != "btnRenewal"),
                    "The former endorser opens read-only, not the new occupant of the same slot.");
                ClickStandalone(side.Find("Close Departure Sidebar").GetComponent<Button>());
                yield return null;
                require(mail.gameObject.activeInHierarchy && !side.gameObject.activeSelf && report.paid == paid &&
                    restored.Balance == cash && business.ActiveIn(original.slot)?.member == replacement.Id,
                    "Reviewing a previous month's receipt cannot affect the next endorsement or credit it again.");
            }
            finally
            {
                copy.gameObject.SetActive(false);
                Destroy(copy.gameObject);
            }
            var stage = new GameObject("Historical payments", typeof(RectTransform));
            stage.transform.SetParent(home.transform, false);
            LegacyOpeningEndorsementView.Stretch((RectTransform)stage.transform);
            try
            {
                var font = home.GetComponentInChildren<Text>().font;
                var payments = new LegacyOpeningEndorsementView(stage.transform, font, null, null, null, null,
                    _ => throw new InvalidOperationException("Former spokesperson cannot open the editable squad."));
                payments.Show(restored, day);
                var schedule = business.Schedule(day);
                int index = Array.FindIndex(schedule, row => row.Plan == original && row.Report == report);
                require(index >= 0, "The original installment belongs to its own payment history.");
                payments.LocatePayments(report, schedule[index]);
                foreach (var step in capture("FormerPayment")) yield return step;
                var row = GameObject.Find("Business Payment " + index).GetComponent<Text>();
                var link = EndorserLink(row.transform.parent);
                string before = row.text;
                require(before.StartsWith("> ", StringComparison.Ordinal) && before.Contains(original.nickname) &&
                    link.GetComponent<Text>().text == original.nickname, "Reusing a slot preserves the old player's name.");
                ClickStandalone(link);
                foreach (var step in capture("FormerPaymentOwner")) yield return step;
                var side = stage.GetComponentsInChildren<Transform>().Single(t => t.name == "Departure Sidebar");
                require(!row.gameObject.activeInHierarchy &&
                    side.Find("Title/Text").GetComponent<Text>().text == original.nickname &&
                    side.GetComponentsInChildren<Button>().All(b => b.name != "btnRenewal"),
                    "The original payment opens read-only after the player leaves.");
                ClickStandalone(side.Find("Close Departure Sidebar").GetComponent<Button>());
                foreach (var step in capture("FormerPaymentBack")) yield return step;
                require(!side.gameObject.activeSelf && row.gameObject.activeInHierarchy && row.text == before &&
                    business.ActiveIn(original.slot)?.member == replacement.Id && report.paid == paid && restored.Balance == cash,
                    "A read-only profile cannot move the payment cursor, change the new deal or credit again.");
            }
            finally
            {
                stage.SetActive(false);
                Destroy(stage);
            }
        }

        private static IEnumerable InspectClubTip(Button source, string name, string stage, string title,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var rect = (RectTransform)source.transform;
            var camera = source.GetComponentInParent<Canvas>().worldCamera;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == source, stage + " target");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(stage)) yield return step;
            var hint = GameObject.Find(name + " Hint");
            require(hint != null, stage + " hover");
            var card = (RectTransform)hint.transform.Find("content");
            var body = card.Find("content").GetComponent<Text>();
            var corners = new Vector3[4];
            card.GetWorldCorners(corners);
            require(corners.Select(point => RectTransformUtility.WorldToScreenPoint(camera, point)).All(point =>
                    point.x >= -1 && point.y >= -1 && point.x <= Screen.width + 1 && point.y <= Screen.height + 1) &&
                card.Find("title/title").GetComponent<Text>().text == title &&
                card.Find("title/icon").GetComponent<Image>().sprite == source.image.sprite &&
                source.image.sprite.name is "tip" or "tip2" &&
                card.Find("kuang").GetComponent<Image>().sprite != null &&
                hint.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                body.preferredHeight > 0 && body.preferredHeight <= body.rectTransform.rect.height + 1 &&
                body.preferredHeight + 70 <= card.rect.height, stage + " frame, copy and bounds");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!hint.activeInHierarchy, stage + " pointer exit");
        }

        private static IEnumerable InspectSponsorStars(Transform source, float level, string stage,
            Func<string, IEnumerable> capture, Action<bool, string> require, Button select = null)
        {
            var strip = (RectTransform)source.Find("overall/bg");
            var camera = strip.GetComponentInParent<Canvas>().worldCamera;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, strip.TransformPoint(strip.rect.center))
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(strip), stage + " star hit");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(stage)) yield return step;
            var hint = GameObject.Find("Sponsor Star Hint");
            var text = hint?.transform.Find("content/content").GetComponent<Text>();
            string value = FormattableString.Invariant($"{level:F2}");
            string suffix = LegacyTitleGameSettings.Localize("星", Mathf.RoundToInt(level * 100) == 100 ? " star" : " stars");
            require(text != null && text.text == value + suffix &&
                text.cachedTextGenerator.characterCountVisible == text.text.Length &&
                hint.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget), stage + " two-decimal hint");
            if (select != null)
            {
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) ==
                    select.gameObject && select.IsInteractable(), stage + " offer click through stars");
                pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            }
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!hint.activeInHierarchy, stage + " pointer exit");
        }

        private IEnumerable InspectLeagueQuotes(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var sponsor = league.LeagueSponsors;
            var day = home.CurrentDate;
            var quotes = sponsor.OffersOn(day);
            long before = league.Balance;
            require(quotes.Count == 6 && quotes.Select(q => q.Key).Distinct().Count() == 6,
                "The high-impression sponsor letter must contain six distinct contracts.");
            const string card = "Sign League Sponsor ", mail = "Sign Sponsor Mail Offer ";
            const string compare = "Compare League Offers In Mail", sign = "Confirm League Sponsor";
            const string locate = "Locate League Mail Offer", accept = "Confirm League Sponsor Mail";
            bool Selected(string id) => button(id).transform.Find("select").gameObject.activeInHierarchy;
            string Price(string name) =>
                button(name).transform.Find("Image1/money/moneyValue").GetComponent<Text>().text;
            void VerifyBrand(string key)
            {
                var brand = button(key).transform.Find("product/name").GetComponent<Text>();
                require(brand.text == "basketball fire" && brand.cachedTextGenerator.characterCountVisible == brand.text.Length,
                    "Show the full original name on the offer and in the signed letter.");
            }
            void Wheel(string name, float amount)
            {
                var pointer = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, amount) };
                ExecuteEvents.ExecuteHierarchy(button(name).gameObject, pointer, ExecuteEvents.scrollHandler);
            }

            press("Open League Sponsors");
            foreach (var step in capture("First")) yield return step;
            require(button(card + 0) != null && button(card + 5) == null && !button(sign).IsInteractable(),
                "Offer browsing starts at the first three cards with no signature.");
            Wheel(card + 1, -1);
            yield return null;
            Wheel(card + 4, -1);
            foreach (var step in capture("Second")) yield return step;
            VerifyBrand(card + 5);
            string quote = Price(card + 5);
            require(sponsor.SigningAmount(quotes[5]) > sponsor.RenewalAmount(quotes[5]) && quote.Contains(" (+"),
                "Show the one-time relations bonus next to the season amount.");
            press(card + 5);
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in capture("Draft")) yield return step;
            require(Selected(card + 5) && button(sign).IsInteractable(), "Keep the sixth offer selected.");
            Wheel(card + 5, 1);
            foreach (var step in capture("Compare")) yield return step;
            require(!button(sign).IsInteractable() && button(card + 0) != null && league.Balance == before,
                "Comparison must not sign or replace a hidden offer.");
            press("More League Offers");
            yield return null;
            require(Selected(card + 5), "Restore the compared offer.");
            press(compare);
            foreach (var step in capture("MailBottom")) yield return step;
            require(Selected(mail + 5) && !Selected(mail + 0) && league.Balance == before,
                "The original mail must track the chosen contract, not the first matching sponsor.");
            var scroll = button(mail + 5).GetComponentInParent<ScrollRect>();
            bool AtRow(bool first) => scroll.content.rect.height <= scroll.viewport.rect.height ||
                Mathf.Abs(scroll.verticalNormalizedPosition - (first ? 1 : 0)) < .02f;
            require(AtRow(false) && Price(mail + 5) == quote,
                "Show the selected second-row offer with the same base amount and one-time bonus.");
            Wheel(mail + 5, 30);
            yield return new WaitForSecondsRealtime(.25f);
            require(AtRow(true), "Scroll back to the first row.");
            press(mail + 1);
            press(locate);
            foreach (var step in capture("MailTop")) yield return step;
            require(Selected(mail + 1) && !Selected(mail + 5) && AtRow(true), "Relocate the revised choice.");
            press("Close Mailbox");
            foreach (var step in capture("Return")) yield return step;
            require(Selected(card + 1) && button(sign).IsInteractable() && sponsor.PaymentsOn(day).Length == 0,
                "Closing an unsigned letter must return the edited draft without a payment.");
            press(compare);
            yield return null;
            Wheel(mail + 1, -30);
            yield return new WaitForSecondsRealtime(.25f);
            require(AtRow(false), "Scroll to the last three offers.");
            press(mail + 5);
            yield return null;
            long amount = sponsor.SigningAmount(quotes[5]);
            press(accept);
            foreach (var step in capture("Receipt")) yield return step;
            require(league.Balance == before + amount && sponsor.ContractOn(day).Offer.Key == quotes[5].Key &&
                !button(accept).IsInteractable(), "The signed letter must pay exactly once.");
            press("Sponsor Mail Contract Details");
            foreach (var step in capture("Payments")) yield return step;
            press("Sponsor Mail Contract Details");
            yield return null;
            press(locate);
            foreach (var step in capture("Signed")) yield return step;
            VerifyBrand(mail + 5);
            require(AtRow(false) && Selected(mail + 5) && Price(mail + 5) == quote && league.Balance == before + amount,
                "Return from payments to the signed row without a duplicate payout.");
            press("Close Mailbox");
            foreach (var step in capture("Business")) yield return step;
            require(Selected(card + 5) && !button(card + 5).IsInteractable() && button(sign) == null &&
                league.Balance == before + amount, "Business view must return to the signed contract.");
            press("Open League Payment Ledger");
            foreach (var step in capture("SigningLedger")) yield return step;
            CheckFinanceSurface(button, require, false);
            press("Finance Transaction 0 2");
            foreach (var step in capture("SigningContract")) yield return step;
            CheckFinanceSurface(button, require, true);
            var statement = button("Finance Contract Payment 0").transform;
            require(statement.parent.GetComponentsInChildren<Button>().Length == 1 &&
                statement.Find("value").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(amount) &&
                button("Claim Finance Sponsor Payment") == null &&
                GameObject.Find("Signed Finance Contract").transform.Find("Image1/money/moneyValue").GetComponent<Text>().text == quote,
                "A newly signed contract has one payment, including its signing bonus, and no second claim.");
            press("Back To Season Report");
            yield return null;
            require(button("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ", StringComparison.Ordinal),
                "Return to the single signing credit.");
            press("Close Finance");
            yield return null;
            require(Selected(card + 5) && league.Balance == before + amount && sponsor.PaymentsOn(day).Length == 1,
                "Return to the same signed offer, with one payment.");
        }
        private IEnumerable InspectBusinessDetails(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, bool endorsement)
        {
            var day = home.CurrentDate;
            var sponsor = league.LeagueSponsors;
            void CheckExpense(string action, string expected, string remaining)
            {
                var pane = button(action).transform.parent;
                Text Field(string path) => pane.Find(path).GetComponent<Text>();
                require(Field("total/cost").text == expected && Field("current/finance").text == remaining,
                    "Expense must show the quoted amount and the balance in the right currency.");
                var item = pane.Find("detailMultiple/Scroll View/Viewport/Content").GetChild(0);
                require(item.Find("cost").GetComponent<Text>().text == expected, "Debit row and total must match.");
                foreach (var label in new[] { Field("title"), Field("current/text"), item.Find("name").GetComponent<Text>() })
                    require(!string.IsNullOrWhiteSpace(label.text) && label.cachedTextGenerator.lineCount == 1 &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                        $"Expense label must fit on one line: {label.text}");
            }
            var offer = sponsor.OffersOn(day).First();
            long cash = league.Balance;
            int credits = league.Communication.AvailableCredit;
            press("Open League Sponsors");
            foreach (var step in capture("League")) yield return step;
            press("Sign League Sponsor 0");
            foreach (var step in capture("Offer")) yield return step;
            require(league.Balance == cash && sponsor.ContractOn(day).Offer == null, "Review must not collect a payment.");
            long amount = sponsor.SigningAmount(offer);
            press("Confirm League Sponsor");
            foreach (var step in capture("Payment")) yield return step;
            require(league.Balance == cash + amount && sponsor.ContractOn(day).Offer.Key == offer.Key,
                "A signed contract must post exactly one payment.");
            cash = league.Balance;
            press("Open Cup Sponsors");
            foreach (var step in capture("Signed")) yield return step;
            if (!endorsement)
            {
                var item = button("Explain League Appeal").transform.parent.Find("LeagueSponserItem/Item");
                foreach (var step in InspectSponsorStars(item, offer.Attraction, "LeagueContractStars", capture, require))
                    yield return step;
                require(league.Balance == cash && sponsor.ContractOn(day).Offer.Key == offer.Key,
                    "Inspecting a signed sponsor must not claim another payment.");
            }
            press("Open Business Publicity");
            foreach (var step in capture("Publicity")) yield return step;
            press("Set Publicity Plan");
            foreach (var step in capture("Media")) yield return step;
            var outlet = LegacyOpeningPublicity.Platforms.First(p => button($"Publicity Platform {p.Id}").IsInteractable());
            press($"Publicity Platform {outlet.Id}");
            foreach (var step in capture("Selected")) yield return step;
            press("Publicity 2 Weeks");
            foreach (var step in capture("Weeks")) yield return step;
            press("Review Publicity Expense");
            foreach (var step in capture("Cost")) yield return step;
            CheckExpense("Confirm Publicity Expense",
                LegacyTitleGameSettings.FormatMoney(-LegacyOpeningPublicity.Quote(outlet, 2, .1f)),
                LegacyTitleGameSettings.FormatMoney(cash));
            press("Cancel Publicity Expense");
            yield return null;
            require(league.Publicity.Active == null && league.Balance == cash &&
                !button("Publicity 2 Weeks").IsInteractable(), "Cancelling keeps the selected duration and funds.");
            press("Review Publicity Expense");
            yield return null;
            press("Confirm Publicity Expense");
            foreach (var step in capture("Active")) yield return step;
            var campaign = league.Publicity.Active;
            long expense = LegacyOpeningPublicity.Quote(outlet, 2, .1f);
            require(campaign != null && campaign.Platform.Id == outlet.Id && campaign.End == day.AddDays(13) &&
                campaign.Expense == expense && league.Balance == cash - expense && !button("Set Publicity Plan").IsInteractable(),
                "Campaign is active for 14 days and charges the confirmed quote only once.");
            cash = league.Balance;
            press("Publicity History");
            foreach (var step in capture("History")) yield return step;
            press("Close Campaign History");
            yield return null;
            press("Open Endorsements from Publicity");
            foreach (var step in capture("Endorsements")) yield return step;
            press("Open Business Plan Unlock");
            foreach (var step in capture("Unlock")) yield return step;
            var business = league.Endorsements;
            var offers = home.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Unlock Product ", StringComparison.Ordinal)).ToArray();
            require(offers.Length == 51 && offers[0].name == "Unlock Product 11005" && offers[2].name == "Unlock Product 3102",
                "Display the original catalog with investment and endorsement offers in order.");
            var product = LegacyOpeningEndorsements.Products.Single(p => p.Id == (endorsement ? 3102 : 11005));
            var stamina = LegacyOpeningEndorsements.Products.Single(p => p.Id == 3102);
            var segments = offers[2].Find("Active/cost/CostEndurance/UISizeBar/UIbarFront");
            require(segments.GetComponentsInChildren<Image>().Count(image => image.transform.parent == segments) == stamina.Cost,
                "One segment per point of stamina.");
            Button Unlock() => home.GetComponentsInChildren<Transform>().Single(t => t.name == $"Unlock Product {product.Id}")
                .Find("Active/Buy/BtnBuy").GetComponent<Button>();
            ClickStandalone(Unlock());
            foreach (var step in capture("Credit")) yield return step;
            CheckExpense("Confirm Business Plan Unlock", $"-{product.Credit}", credits.ToString());
            press("Cancel Business Plan Unlock");
            yield return null;
            require(league.Communication.AvailableCredit == credits && !business.IsUnlocked(product), "Cancel keeps credits.");
            ClickStandalone(Unlock());
            yield return null;
            press("Confirm Business Plan Unlock");
            foreach (var step in capture("Unlocked")) yield return step;
            require(league.Communication.AvailableCredit == credits - product.Credit && business.IsUnlocked(product) &&
                !Unlock().IsInteractable(), "Unlocking spends the displayed credits once.");
            press("Close Business Plan Unlock");
            foreach (var step in capture("Slots")) yield return step;
            require(business.UnlockedSlot(0, day), "First opening business slot is available.");
            press("Business Slot 0");
            yield return null;
            press($"Assign Product {product.Id}");
            foreach (var step in capture("Assign")) yield return step;
            press("Cancel Business Plan");
            yield return null;
            require(business.ActiveIn(0) == null && cash == league.Balance, "Cancelling preserves funds and the slot.");
            press("Business Slot 0");
            yield return null;
            press($"Assign Product {product.Id}");
            yield return null;
            int playerId = 0;
            int energy = 0;
            if (endorsement)
            {
                require(!button("Start Business Plan").IsInteractable(), "An endorsement requires a player.");
                var player = league.AllPlayerMembers.First(m => business.StartBlock(0, product, m.Id, day).Length == 0);
                playerId = player.Id;
                energy = player.Draft.Endurance;
                var portrait = button($"Endorser {playerId}");
                require(portrait.GetComponentsInChildren<Text>().Any(t => t.name == "name" &&
                    t.text == player.Draft.PlayerIdentity.Nickname && t.cachedTextGenerator.characterCountVisible > 0),
                    "The name under a selectable portrait must be visible.");
                press($"Endorser {playerId}");
                foreach (var step in capture("Profile")) yield return step;
                var listing = home.GetComponentsInChildren<Button>()
                    .Single(b => b.name == "btnSell" && b.transform.parent.name == "contractSelf");
                require(!listing.IsInteractable() && league.OutgoingListingBlock(player, day).Length > 0,
                    "An opening-day signing cannot be listed yet.");
                var rect = (RectTransform)listing.transform;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(listing.GetComponentInParent<Canvas>().worldCamera,
                        rect.TransformPoint(rect.rect.center))
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(rect), "The listing control is visible.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture("ListingHint")) yield return step;
                var hint = rect.parent.Find("Contract Listing Hint");
                var reason = hint.Find("content/content").GetComponent<Text>();
                require(hint.gameObject.activeInHierarchy && reason.text == league.OutgoingListingBlock(player, day) &&
                    reason.cachedTextGenerator.characterCountVisible == reason.text.Length, "Explain the disabled action.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!hint.gameObject.activeSelf, "Hide the restriction after leaving the button.");
                press("Close Team Member");
                yield return null;
                require(button($"Endorser {playerId}").transform.Find("Bg/select").gameObject.activeInHierarchy,
                    "The selected player survives visiting the profile.");
            }
            foreach (var step in capture("Quote")) yield return step;
            require(button("Start Business Plan").IsInteractable() && cash == league.Balance, "Review charges nothing.");
            press("Start Business Plan");
            foreach (var step in capture("Started")) yield return step;
            if (!endorsement) cash -= product.Cost;
            var plan = business.ActiveIn(0);
            require(plan?.Product == product && plan.member == playerId && plan.Start == day && league.Balance == cash &&
                (!endorsement || league.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost),
                "Confirm exactly one investment cost or stamina deduction.");
            if (endorsement)
            {
                var owner = EndorserLink(GameObject.Find("Peripheral").transform);
                var caption = owner.GetComponent<Text>();
                require(caption.text == plan.nickname && caption.cachedTextGenerator.characterCountVisible == caption.text.Length,
                    "Active endorsement must show the selected player.");
                ClickStandalone(owner);
                foreach (var step in capture("ActiveOwner")) yield return step;
                require(home.GetComponentInChildren<LegacyTeamInitView>().ProfileMemberId == playerId,
                    "The running plan links to its actual endorser.");
                press("Close Team Member");
                yield return null;
                require(owner.IsInteractable() && owner.gameObject.activeInHierarchy && business.ActiveIn(0) == plan &&
                    league.Balance == cash && league.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost,
                    "Return to the same running endorsement without paying its cost twice.");
            }
            press("Open Business Payments");
            foreach (var step in capture("Installments")) yield return step;
            var first = GameObject.Find("Business Payment 0").GetComponent<Text>();
            require(button("Business Report 0") == null && button("Previous Business Payments") == null &&
                button("Next Business Payments") == null, "Hide unavailable reports and single-page controls.");
            if (endorsement)
            {
                string text = first.text;
                ClickStandalone(EndorserLink(first.transform.parent));
                foreach (var step in capture("FutureProfile")) yield return step;
                require(home.GetComponentInChildren<LegacyTeamInitView>().ProfileMemberId == playerId,
                    "The future payment leads to the active endorser.");
                press("Close Team Member");
                foreach (var step in capture("FutureProfileBack")) yield return step;
                require(first.gameObject.activeInHierarchy && first.text == text && business.ActiveIn(0) == plan &&
                    league.Balance == cash && league.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost,
                    "Inspecting a future payment cannot reapply the plan.");
            }
            else
                require(!first.transform.parent.Find("head").gameObject.activeSelf, "A cash investment has no player link.");
            press("Back To Business Plans");
            yield return null;
            press("Endorsement Sponsors Tab");
            foreach (var step in capture("Return")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            require(league.Balance == cash && day == home.CurrentDate && restored.Balance == cash &&
                restored.LeagueSponsors.ContractOn(day).Offer.Key == offer.Key && restored.Publicity.Active.Expense == expense &&
                restored.Endorsements.IsUnlocked(product) && restored.Communication.AvailableCredit == credits - product.Credit,
                "Recovery must contain the current league sponsor, campaign and credit purchase.");
            require(restored.Endorsements.ActiveIn(0)?.Product == product &&
                restored.Endorsements.ActiveIn(0).member == playerId &&
                (!endorsement || restored.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost),
                "Restored plan keeps the selected player and the actual cost.");
            press("Close Business");
            yield return null;
        }

        private IEnumerable InspectEndorserContract(LegacyOpeningLeague.LeagueMember player,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require,
            bool testListing)
        {
            var day = home.CurrentDate;
            var contract = league.ContractAt(player, day);
            Button ActionFor(string action) => home.GetComponentsInChildren<Button>()
                .Single(b => b.name == action && b.transform.parent.name == "contractSelf");
            IEnumerable Reveal(string id)
            {
                var target = ActionFor("btnSell");
                var scroll = target.GetComponentInParent<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1;
                var clip = scroll.viewport;
                float range = scroll.content.rect.height - clip.rect.height;
                if (range > 0)
                    scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(
                        (clip.rect.center.y - clip.InverseTransformPoint(target.transform.position).y) / range);
                foreach (var step in capture(id)) yield return step;
                require(clip.rect.Contains(clip.InverseTransformPoint(target.transform.position)),
                    "The endorser's contract actions must scroll into view.");
            }
            foreach (var step in Reveal("Contract")) yield return step;
            ClickStandalone(ActionFor("btnRenewal"));
            foreach (var step in capture("Terms")) yield return step;
            require(testListing || button("Cancel Player Contract") != null, "Open renewal terms inside the actual window.");
            if (button("Cancel Player Contract") != null)
                press("Cancel Player Contract");
            else press("Close Contract Market");
            yield return null;
            require(button("Close Contract Market") == null && league.ContractAt(player, day).EndDate == contract.EndDate,
                "Inspection returns to the endorser without changing the contract.");
            foreach (var step in Reveal("ContractReturn")) yield return step;
            if (!testListing) yield break;
            require(ActionFor("btnSell").IsInteractable() && league.ActiveListing(player.Id) == null,
                "The selected endorser starts unlisted inside a transfer window.");
            foreach (bool withdraw in new[] { false, true })
            {
                ClickStandalone(ActionFor("btnSell"));
                foreach (var step in capture(withdraw ? "Withdraw" : "Sell")) yield return step;
                if (GameObject.Find("team_member_listing_warning(Clone)") is { } warning)
                {
                    ClickStandalone(warning.transform.Find("Panel/btn/BtnOK").GetComponent<Button>());
                    foreach (var step in capture("Price")) yield return step;
                }
                Button Withdrawal(string action) => GameObject.Find("Withdraw Player Listing").transform
                    .Find("Animation/btn/" + action).GetComponent<Button>();
                if (withdraw)
                {
                    var active = league.ActiveListing(player.Id);
                    ClickStandalone(Withdrawal("btnCancel"));
                    yield return null;
                    require(league.ActiveListing(player.Id) == active, "Cancelling withdrawal keeps the listing.");
                    foreach (var step in Reveal("CancelWithdrawal")) yield return step;
                    ClickStandalone(ActionFor("btnSell"));
                    yield return null;
                    ClickStandalone(Withdrawal("btnConfirm"));
                }
                else
                {
                    var sale = GameObject.Find("List Player For Transfer").transform.Find("Panel");
                    var tiers = sale.Find("content/Buttons").GetComponentsInChildren<Button>();
                    bool Selected(int tier) => tiers.Length == 4 && tiers.Count(b => !b.IsInteractable()) == 1 &&
                        !tiers[tier].IsInteractable() && tiers.Count(b =>
                            b.targetGraphic.canvasRenderer.GetColor() == b.colors.disabledColor * b.colors.colorMultiplier) == 1;
                    require(Selected(0), "Only the first price should be highlighted when listing opens.");
                    ClickStandalone(tiers[2]);
                    foreach (var step in capture("ThirdPrice")) yield return step;
                    require(Selected(2), "Move the highlight to the chosen price immediately.");
                    ClickStandalone(sale.Find("btn/BtnOK").GetComponent<Button>());
                }
                yield return null;
                var posted = league.ActiveListing(player.Id);
                require(withdraw ? posted == null : posted is { tier: 2 } && posted.price == league.OutgoingListingPrice(player, 2),
                    "Post the chosen price, then withdraw the same player's listing.");
                foreach (var step in Reveal(withdraw ? "Withdrawn" : "Listed")) yield return step;
            }
        }

        private IEnumerable InspectSponsorBrands(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string[] names = { "Online 8", LegacyTitleGameSettings.Localize("海越", "hai yue"),
                "basketball fire", "JIATONG", "YUNTI", "JIATONG" };
            int[] logos = { 11, 18, 1, 8, 17, 8 };
            long balance = league.Balance;
            Button Logo(int i) => home.GetComponentsInChildren<RectTransform>()
                .Single(row => row.name == $"Cup Sponsor Mail Brand Row {i / 3}").GetChild(i % 3).GetComponent<Button>();
            void Brand(int i, Image icon, Text label)
            {
                require(icon.sprite?.name == "sponsorname" + logos[i] && label.text == names[i] &&
                    label.cachedTextGenerator.vertexCount > 0, "Unexpected sponsor name or icon at " + i);
            }
            void CheckRow(int i, bool selected)
            {
                Transform row = button("Compare Cup Sponsor " + i % 3).transform;
                Brand(i, row.Find("product/icon").GetComponent<Image>(), row.Find("product/name").GetComponent<Text>());
                require(row.Find("select").gameObject.activeInHierarchy == selected,
                    "Comparison must highlight the clicked offer only.");
            }

            if (button("Close Mailbox") == null)
            {
                var mail = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(mail.GetComponentInChildren<Button>());
            }
            foreach (var step in capture("Mail")) yield return step;
            for (int i = 0; i < names.Length; i++)
                Brand(i, Logo(i).GetComponent<Image>(), Logo(i).transform.GetChild(0).GetComponent<Text>());
            ClickStandalone(Logo(5));
            foreach (var step in capture("Repeat")) yield return step;
            for (int i = 3; i < 6; i++) CheckRow(i, i == 5);
            press("Switch Cup Sponsor Contract");
            foreach (var step in capture("First")) yield return step;
            for (int i = 0; i < 3; i++) CheckRow(i, i == 0);
            press("Switch Cup Sponsor Contract");
            yield return null;
            CheckRow(5, true);
            var choice = button("Compare Cup Sponsor 1");
            foreach (var step in InspectSponsorStars(choice.transform, league.CupSponsors.Offers(1)[1].Level,
                         "OfferStars", capture, require, choice)) yield return step;
            CheckRow(4, true);
            CheckRow(5, false);
            press("Back To Cup Sponsors");
            foreach (var step in capture("Business")) yield return step;
            foreach (var step in InspectSponsorStars(button("Explain Cup Appeal").transform.parent.Find("CupStars"),
                         LegacyOpeningCupSponsors.Attraction(league.CupSponsors.Score(home.CurrentDate)),
                         "CupAppealStars", capture, require)) yield return step;
            foreach (var step in InspectSponsorStars(button("Explain League Appeal").transform.parent.Find("LeagueStars"),
                         league.LeagueSponsors.AttractionOn(home.CurrentDate), "LeagueAppealStars", capture, require))
                yield return step;
            press("Close Business");
            foreach (var step in capture("Acknowledged")) yield return step;
            require(Logo(3).IsInteractable() && Logo(5).IsInteractable() && league.CupSponsors.AvailableOfferCount == 6,
                "Looking at both sets of offers should only acknowledge the letter.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Second")) yield return step;
            CheckRow(3, true);
            CheckRow(5, false);
            press("Confirm Cup Sponsor Contract");
            foreach (var step in capture("Signed")) yield return step;
            var contract = league.CupSponsors.Active(1);
            require(contract.Offer is { Id: 22, BrandId: 8, SponsorId: 1 } && contract.Remaining == 1 &&
                league.Balance == balance && league.CupSponsors.Active(0).Offer == null,
                "Signing must preserve the sponsor and contract even with duplicate logos.");
            foreach (var step in InspectSponsorStars(button("Review Cup Sponsor 1").transform.parent.Find("item"),
                         contract.Offer.Level, "CupContractStars", capture, require)) yield return step;
            press("Close Business");
            foreach (var step in capture("SignedMail")) yield return step;
            Text Status(int index) => Logo(index).transform.Find("Offer Status").GetComponent<Text>();
            require(Logo(3).IsInteractable() && !Logo(5).IsInteractable() && !Status(0).gameObject.activeSelf &&
                Status(3).text == LegacyTitleGameSettings.Localize("已签约", "Signed") &&
                Status(5).text == LegacyTitleGameSettings.Localize("不可选", "Unavailable") &&
                Status(3).cachedTextGenerator.vertexCount > 0 && Status(5).cachedTextGenerator.vertexCount > 0 &&
                Logo(5).image.color.a < Logo(3).image.color.a, "Distinguish active, signed and unavailable offers.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Terms")) yield return step;
            require(!button("Compare Cup Sponsor 0").IsInteractable() && button("Confirm Cup Sponsor Contract") == null,
                "Do not sign a second time from the same letter.");
            Debug.Log("Standalone cup brands passed: six names and logos, two JIATONG offers, re-opened contract 22.");
        }
    }
}
#endif
