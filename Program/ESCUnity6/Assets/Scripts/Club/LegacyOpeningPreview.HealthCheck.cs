#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Injuries = ESportsClub.Club.LegacyOpeningInjuries;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectFullBase(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Rich);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            league = new LegacyOpeningLeague(config, club, 17729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            league.ManagerTutorial.SetEnabled(false);
            var day = league.OpeningDate;
            var model = league.Construction;
            var catalog = model.Catalog;
            var rooms = LegacyOpeningFacilityCatalog.Rooms;
            const string training = LegacyOpeningFacilityCatalog.TrainingRoom;
            const string main = LegacyOpeningFacilityCatalog.Home;
            long start = league.Balance, cost = 0;
            // Only the construction clock advances. Each project uses the live order, expense and completion rules.
            void Finish(string room)
            {
                var quote = model.GetQuote(room);
                require(quote.IsAvailable && model.TryOrder(room, day), "Cannot build " + room + " " + quote.Requirement);
                cost += quote.Terms.Price;
                day = model.Active.CompletionDay;
                model.AdvanceThrough(day);
                require(model.GetLevel(room) == quote.Level && league.Balance == start - cost, "Wrong level or construction debit.");
            }
            while (model.GetLevel(main) < catalog.MaxLevel(main))
            {
                foreach (var id in catalog.AvailableRooms(model.GetLevel(main)))
                    if (model.GetLevel(id) == 0) Finish(id);
                Finish(main);
            }
            foreach (var (id, _) in rooms)
                while (model.GetLevel(id) < catalog.MaxLevel(id) - (id == training ? 1 : 0))
                    Finish(id);

            home = Instantiate(homePrefab, transform, false);
            IEnumerable Open()
            {
                home.Show(league, day);
                RefreshFacilityRooms();
                yield return null;
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "construction");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("RoomMax" + page))) yield return step;
            }
            var final = model.GetQuote(training);
            long oldFee = model.MonthlyFee(training);
            long shortBy = Math.Min(2500L, final.Terms.Price);
            long held = league.Balance - final.Terms.Price + shortBy;
            void VerifyInvoice(bool funded)
            {
                var pay = button("Confirm Construction");
                var expense = pay.transform.parent.parent;
                var panel = expense.Find("Panel");
                var row = panel.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
                var status = expense.Find("Facility Status").GetComponent<Text>();
                var remainder = panel.Find("Construction Balance").GetComponent<Text>();
                string debit = LegacyTitleGameSettings.FormatMoney(-final.Terms.Price);
                bool Visible(Text label) => !label.canvasRenderer.cull &&
                    label.cachedTextGenerator.characterCountVisible >= label.text.Replace("\n", "").Length;
                require(pay.IsInteractable() == funded && button("Cancel Construction Quote").IsInteractable() &&
                    row.Find("name").GetComponent<Text>().text.Contains(LegacyOpeningFacilityCatalog.DisplayName(training)) &&
                    row.Find("cost").GetComponent<Text>().text == debit && panel.Find("total/cost").GetComponent<Text>().text == debit &&
                    panel.Find("current/finance").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(league.Balance) &&
                    remainder.text.Contains(LegacyTitleGameSettings.FormatMoney(funded ? league.Balance - final.Terms.Price : shortBy)) &&
                    status.text.Contains(LegacyTitleGameSettings.FormatDate(day.AddDays(final.Terms.Days))) &&
                    Visible(remainder) && Visible(status), "Check the room, charge, balance, shortfall and completion date.");
            }
            // This isolated base has no recovery save. Use ledger postings to exercise the funding boundary.
            require(final.IsAvailable && held > 0 && league.TryPostDiplomacyCash(day, "Validation", held, 0) &&
                model.GetQuote(training).CanReview && !model.GetQuote(training).IsAvailable, "Prepare a shortfall.");
            foreach (var step in Open()) yield return step;
            press("Room " + training);
            yield return null;
            press("BtnLevelUp");
            foreach (var step in Capture("Shortfall")) yield return step;
            VerifyInvoice(false);
            press("Cancel Construction Quote");
            yield return null;
            require(model.Active == null && league.Balance == start - cost - held &&
                button("Confirm Construction") == null && button("BtnLevelUp").IsInteractable(),
                "Cancelling an unfunded quote returns to the same room without an order.");
            press("Close Facility");
            yield return null;
            require(league.TryPostDiplomacyCash(day, "Validation", 0, held), "Restore funds before reopening.");
            foreach (var step in Open()) yield return step;
            press("Room " + training);
            yield return null;
            press("BtnLevelUp");
            foreach (var step in Capture("Quote")) yield return step;
            VerifyInvoice(true);
            require(league.Balance == start - cost && model.Active == null, "Wait for confirmation before charging.");
            press("Confirm Construction");
            yield return null;
            cost += final.Terms.Price;
            require(league.Balance == start - cost && model.Active?.Quote.RoomId == training &&
                model.Active.CompletionDay == day.AddDays(final.Terms.Days), "Check the final upgrade date and debit.");
            press("Close Facility");
            day = model.Active.CompletionDay.AddDays(-1);
            model.AdvanceThrough(day);
            foreach (var step in Open()) yield return step;
            foreach (var step in Capture("BaseBuilding")) yield return step;
            press("Review Room " + training);
            foreach (var step in Capture("TrainingBuilding")) yield return step;
            var card = home.transform.Find("Facility Management/Facility Details");
            var time = card.Find("Facility TrainingRoom/LevelUp/slider/Text").GetComponent<Text>();
            require(card.Find("Facility TrainingRoom/LevelUp/Level").GetComponent<Text>().text.Contains("5") &&
                Mathf.Abs(((RectTransform)card.Find("Facility TrainingRoom/CurLevel")).rect.height - 280f) < .01f &&
                time.isActiveAndEnabled && time.text.Contains(LegacyTitleGameSettings.Localize("1 天", "1 day")) &&
                time.text.Contains(LegacyTitleGameSettings.FormatDate(day.AddDays(1))) &&
                model.MonthlyFee(training) == oldFee && button("BtnLevelUp") == null, "Training must still be at level four.");
            press("Close Facility");
            day = day.AddDays(1);
            model.AdvanceThrough(day);
            foreach (var step in Open()) yield return step;
            int number = 0;
            foreach (var (id, _) in rooms)
            {
                press("Room " + id);
                foreach (var step in Capture("Max" + ++number)) yield return step;
                var page = card.Find("Facility " + id);
                var preview = page.GetComponentsInChildren<Image>().Single(image => image.name == "HomeImage");
                var body = preview.transform.parent.parent;
                require(model.GetLevel(id) == catalog.MaxLevel(id) && preview.sprite != null &&
                    !body.Find("LevelUp").gameObject.activeInHierarchy && !model.GetQuote(id).IsAvailable,
                    "No upgrade or missing icon at maximum level: " + id);
                if (id != main)
                    require(Mathf.Abs(((RectTransform)body.Find("CurLevel")).rect.height - 763.79f) < .01f &&
                        body.Find("CurLevel/Level").GetComponent<Text>().text == "5" &&
                        body.Find("CurLevel/Fee").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.FormatMoney(model.MonthlyFee(id)), "Show the current level and upkeep for " + id);
                foreach (var text in page.GetComponentsInChildren<Text>())
                {
                    string value = text.text ?? "";
                    require(!value.Contains("STRINGS.") && (!LegacyTitleGameSettings.English ||
                        !value.Any(ch => ch >= '\u4e00' && ch <= '\u9fff')), "Wrong language in room " + id);
                    if (text.name is "Func" or "HomeDesc" or "Level" or "Fee" or "Name")
                        require(text.cachedTextGenerator.characterCountVisible >= value.Replace("\n", "").Length,
                            "Clipped room field " + id + "/" + text.name);
                }
            }
            press("Room Home");
            yield return null;
            var last = button("Review Room PeripheralProducts");
            ScrollTo((RectTransform)last.transform);
            foreach (var step in Capture("ListEnd")) yield return step;
            ClickStandalone(last);
            yield return null;
            require(card.Find("Facility PeripheralProducts").gameObject.activeInHierarchy &&
                !model.CanBuildNow && model.Active == null && model.MonthlyFee(training) > oldFee &&
                league.Balance == start - cost, "All rooms complete, no new charges.");
            press("Close Facility");
            Debug.Log($"Full base checked: {model.Capture().Length} projects, cost {cost}, balance {league.Balance}.");
        }

        private IEnumerator InspectHealth(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            bool fps = phase.StartsWith("Fps", StringComparison.Ordinal);
            bool full = phase.EndsWith("Full", StringComparison.Ordinal);
            var config = LegacyOpeningConfig.Load("CHN", fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA,
                2, full ? LegacyOpeningConfig.Finance.Rich : LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            if (full)
            {
                var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
                for (int i = source.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                    require(source.Recruitment.Market(source.OpeningDate).Any(candidate =>
                        source.Recruitment.TrySign(candidate, source.OpeningDate, terms)), "Fill the injury list from the market.");
                require(source.AllPlayerMembers.Count() == 10, "Expected a full roster.");
            }
            var day = source.OpeningDate;
            var rooms = source.Construction;
            for (int i = 0; i < 7 && !source.Injuries.HasTreatmentRoom; i++)
            {
                string room = rooms.RehabPlan(day).Next;
                require(rooms.TryOrder(room, day), "Cannot order " + room);
                day = rooms.Active.CompletionDay;
                rooms.AdvanceThrough(day);
            }
            require(source.Injuries.HasTreatmentRoom, "Rehab construction did not finish.");
            // Only this in-memory club gets synthetic conditions. Never touch an existing save.
            var ids = source.AllPlayerMembers.Take(3).Select(p => p.Id).ToArray();
            var sender = source.AllPlayerMembers.Single(p => p.Id == ids[2]);
            string senderName = LegacyOpeningCommunicationView.MemberName(sender);
            source.Injuries.Restore(new Injuries.Saved
            {
                openDayTicks = day.Ticks,
                notices = full ? Array.Empty<Injuries.NoticeState>() : new[]
                {
                    new Injuries.NoticeState
                    {
                        dayTicks = day.Ticks, memberId = sender.Id, memberName = senderName, injuryId = 1,
                        type = Injuries.NoticeType.Injured, channel = Injuries.InjuryChannel.Mental
                    }
                },
                players = full ? source.AllPlayerMembers.Select(member => new Injuries.PlayerState(member.Id)
                {
                    physical = 14, channel = Injuries.InjuryChannel.Physical, injuryId = 1
                }).ToArray() : new[]
                {
                    new Injuries.PlayerState(ids[0]) { physical = 14, channel = Injuries.InjuryChannel.Physical, injuryId = 1 },
                    new Injuries.PlayerState(ids[2]) { mental = 20, channel = Injuries.InjuryChannel.Mental, injuryId = 1 }
                }
            }, day);
            long funds = source.Balance;
            var quote = source.Injuries.QuoteTreatment(ids[2], day).Value;
            league = source;
            source.ManagerTutorial.SetEnabled(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(source, day);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            Button[] Entries(string id) => home.GetComponentsInChildren<Button>().Where(b => b.name == id).ToArray();
            if (full)
            {
                var team = source.AllPlayerMembers.ToArray();
                var target = team.Last();
                var charge = source.Injuries.QuoteTreatment(target.Id, day).Value;
                var open = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "construction");
                ClickStandalone(open.GetComponentInChildren<Button>());
                yield return null;
                press("Room HealthCenter");
                yield return null;
                press("Open Club Health");
                foreach (var step in Capture("First")) yield return step;
                Text Heading(string name) => home.GetComponentsInChildren<RectTransform>().Single(t => t.name == name)
                    .Find("Title/Text").GetComponent<Text>();
                void CheckList(int page)
                {
                    int count = page == 1 ? 8 : 2;
                    require(Entries("Inspect Injured Player").Length == count && Entries("Treat Injured Player").Length == count &&
                        button("Previous Health Players").IsInteractable() == (page > 1) &&
                        button("Next Health Players").IsInteractable() == (page < 2) &&
                        Heading("Club Health Panel").text.EndsWith($"{page}/2", StringComparison.Ordinal),
                        $"Wrong row count or navigation for health page {page}.");
                }
                void CheckCase(int number)
                {
                    var identity = team[number - 1].Draft.PlayerIdentity;
                    string player = string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;
                    var label = home.GetComponentsInChildren<Text>().Single(t => t.name == "Health Case Index");
                    require(label.text == $"{number} / {team.Length}" && Heading("Health Player Profile").text == player &&
                        button("Previous Health Case").IsInteractable() == (number > 1) &&
                        button("Next Health Case").IsInteractable() == (number < team.Length) &&
                        !Entries("Inspect Injured Player").Any(row => row.IsInteractable()),
                        $"Wrong patient, counter, or focus while viewing case {number}.");
                }
                CheckList(1);
                ClickStandalone(Entries("Inspect Injured Player")[0]);
                yield return null;
                CheckCase(1);
                press("Back To Health List");
                yield return null;
                press("Next Health Players");
                foreach (var step in Capture("Second")) yield return step;
                CheckList(2);
                ClickStandalone(Entries("Inspect Injured Player")[0]);
                yield return null;
                CheckCase(9);
                press("Previous Health Case");
                foreach (var step in Capture("Eighth")) yield return step;
                CheckCase(8);
                press("Back To Health List");
                yield return null;
                CheckList(1);
                ClickStandalone(Entries("Inspect Injured Player")[7]);
                yield return null;
                press("Next Health Case");
                foreach (var step in Capture("Ninth")) yield return step;
                CheckCase(9);
                press("Next Health Case");
                foreach (var step in Capture("Last")) yield return step;
                CheckCase(team.Length);
                press("Treat From Profile");
                foreach (var step in Capture("Cancel")) yield return step;
                CheckVisibleCharge(button("Confirm Health Treatment"), charge.cost, require);
                press("Cancel Health Treatment");
                yield return null;
                CheckList(2);
                require(source.Balance == funds && !source.Injuries.GetHealth(target.Id).Treated &&
                    source.Injuries.TreatmentHistory.Count == 0, "Cancelling must keep the same list without a debit.");
                ClickStandalone(Entries("Inspect Injured Player")[1]);
                yield return null;
                CheckCase(team.Length);
                press("Treat From Profile");
                yield return null;
                press("Confirm Health Treatment");
                foreach (var step in Capture("Paid")) yield return step;
                CheckList(2);
                var actions = Entries("Treat Injured Player");
                require(actions[0].IsInteractable() && !actions[1].IsInteractable() && source.Balance == funds - charge.cost &&
                    source.Injuries.TreatmentHistory.Count == 1 && source.Injuries.GetHealth(target.Id).Treated &&
                    !team.Take(team.Length - 1).Any(member => source.Injuries.GetHealth(member.Id).Treated),
                    "Only the final roster member should be charged and treated once.");
                press("Previous Health Players");
                yield return null;
                CheckList(1);
                press("Next Health Players");
                yield return null;
                ClickStandalone(Entries("Inspect Injured Player")[1]);
                foreach (var step in Capture("Reopen")) yield return step;
                CheckCase(team.Length);
                require(!button("Treat From Profile").IsInteractable(), "Do not offer a second treatment.");
                press("Previous Health Case");
                yield return null;
                CheckCase(team.Length - 1);
                require(button("Treat From Profile").IsInteractable(), "An untreated patient must still be eligible.");
                press("Back To Health List");
                yield return null;
                press("Close Club Health");
                Debug.Log($"Full health list passed: {phase}, {team.Length} injuries, last treatment {charge.cost}.");
                yield break;
            }
            var notice = source.Injuries.Visible(day).Single();
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            foreach (var step in Capture("InjuryMail")) yield return step;
            string Caption(string id) => home.GetComponentsInChildren<Text>().Single(t => t.name == id).text;
            var letter = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .Single(g => g.name == "Player Health Mail" && g.Row.gameObject.activeInHierarchy);
            require(home.CurrentDate == day && notice.IsRead && !notice.IsAcknowledged &&
                letter.SenderPortrait != null && Caption("Injury Member Name") == senderName &&
                Caption("Player Health Mail Body") == notice.Body && !notice.Body.Contains("WORD."),
                "Pending health mail must open the sender's original profile without confirming.");
            var portrait = home.GetComponentsInChildren<LegacyRosterFaceView>().Single(face => face.name == "Mail Sender Face");
            var layers = LegacyRosterPortraits.ResolveFace(sender.Draft.PlayerIdentity.Figure);
            require(portrait.transform.Find("hair").GetComponent<Image>().sprite == layers.Hair &&
                portrait.transform.Find("Eyes").GetComponent<Image>().sprite == layers.Eyes &&
                portrait.transform.Find("Eyebrow").GetComponent<Image>().sprite == layers.Brows,
                "Generated senders must not display just the base head.");
            var profile = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var list = profile.GetComponentInParent<ScrollRect>();
            var claims = list.content.Find("Player Team Claims") as RectTransform;
            require(claims != null && sender.TeamClaims.Count > 0 && claims.gameObject.activeInHierarchy,
                "Show the team requirements on the player's original overview.");
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("Claims")) yield return step;
            void VerifyClaims(LegacyOpeningLeague.LeagueMember person)
            {
                var requirements = claims.Find("content").Cast<Transform>().Where(item =>
                    item.name.StartsWith("Item", StringComparison.Ordinal) && item.gameObject.activeInHierarchy).ToArray();
                require(requirements.Length == person.TeamClaims.Count, "Show one row per requirement.");
                for (int i = 0; i < requirements.Length; i++)
                {
                    int id = person.TeamClaims[i];
                    var label = requirements[i].Find("content").GetComponent<Text>();
                    bool met = source.ContractMarket.ClaimAchieved(person, id, day);
                    require(label.text == source.ContractMarket.RenewalRequirement(person, id) &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        label.transform.Find("icon").GetComponent<Image>().sprite.name == (met ? "face_1" : "face_3"),
                        "Verify the full requirement and the same decision used by contract negotiations.");
                }
            }
            VerifyClaims(sender);
            float fullHeight = claims.rect.height;
            press("Toggle Player Team Claims");
            for (int i = 0; i < 20 && claims.rect.height > 36f; i++) yield return null;
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsFold")) yield return step;
            require(Mathf.Approximately(claims.rect.height, 36f), "Fold the team requirements.");
            press("Toggle Player Team Claims");
            for (int i = 0; i < 20 && claims.rect.height < fullHeight; i++) yield return null;
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsReopen")) yield return step;
            require(Mathf.Approximately(claims.rect.height, fullHeight) && source.Balance == funds && !notice.IsAcknowledged,
                "Reading requirements must not change the letter or charge a fee.");
            list.verticalNormalizedPosition = 1f;
            yield return null;
            ClickStandalone(profile.TutorialAbilityTab);
            yield return null;
            require(!claims.gameObject.activeInHierarchy, "Overview requirements leaked to the ability tab.");
            ClickStandalone(profile.TutorialOverviewTab);
            yield return null;
            require(claims.gameObject.activeInHierarchy, "Return to the player's requirements.");
            press("Close Injury Sidebar");
            yield return null;
            require(button("Close Injury Sidebar") == null, "Leaving the profile must keep the letter open.");
            // This isolated club also exercises the original three-row view and a reused sidebar.
            LegacyOpeningLeague.LeagueMember WithClaims(params int[] idsForPlayer) =>
                new(sender.Id, sender.TeamId, sender.Draft, sender.Contract, sender.Experience, sender.Personality,
                    idsForPlayer, sender.Relations);
            var multiple = WithClaims(100001, 100002, 101001);
            source.ReplaceOwnedMember(sender, multiple);
            press("Open Injury Player");
            foreach (var step in Capture("InjuryReopen")) yield return step;
            require(Caption("Injury Member Name") == senderName, "Reopen the same sender from the portrait.");
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsMultiple")) yield return step;
            VerifyClaims(multiple);
            require(source.ContractMarket.ClaimAchieved(multiple, 100001, day) &&
                !source.ContractMarket.ClaimAchieved(multiple, 100002, day) &&
                !source.ContractMarket.ClaimAchieved(multiple, 101001, day) && claims.rect.height > fullHeight,
                "The club meets the division requirement, but has neither a cup win nor a qualifying league record.");
            press("Close Injury Sidebar");
            yield return null;
            var none = WithClaims();
            source.ReplaceOwnedMember(multiple, none);
            press("Open Injury Player");
            yield return null;
            require(!claims.gameObject.activeInHierarchy, "A player without any requirements must leave no stale rows.");
            press("Close Injury Sidebar");
            yield return null;
            source.ReplaceOwnedMember(none, sender);
            press("Open Injury Player");
            yield return null;
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsRestored")) yield return step;
            VerifyClaims(sender);
            require(Mathf.Approximately(claims.rect.height, fullHeight) && !notice.IsAcknowledged && source.Balance == funds,
                "Restoring one requirement must discard extra rows and leave the notice pending.");
            press("View Health From Mail");
            foreach (var step in Capture("InjuryList")) yield return step;
            require(!notice.IsAcknowledged && button("Close Mailbox") == null && source.Balance == funds,
                "Viewing health must neither confirm the letter nor start treatment.");
            press("Close Club Health");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            yield return null;
            require(button("Acknowledge Player Health Mail") != null && home.CurrentDate == day,
                "An unread or unconfirmed player injury must still block the date.");
            press("Change Training From Mail");
            foreach (var step in Capture("InjuryTraining")) yield return step;
            require(notice.IsAcknowledged && Caption("Training Member Name") == senderName &&
                button("Close Mailbox") == null && source.Balance == funds,
                "Changing training must acknowledge this letter and select its sender.");
            press("Close Club Training");
            yield return null;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email")
                .GetComponentInChildren<Button>());
            yield return null;
            ClickStandalone(letter.Row.GetComponent<Button>());
            foreach (var step in Capture("InjuryRead")) yield return step;
            require(notice.IsAcknowledged && button("Acknowledge Player Health Mail") == null &&
                button("Change Training From Mail") != null && Caption("Injury Member Name") == senderName,
                "The sender's training must remain accessible after confirmation.");
            var other = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .FirstOrDefault(g => g != letter && g.HasMail && g.Row.gameObject.activeInHierarchy);
            require(other != null, "Need an unrelated message to verify the sender reset.");
            ClickStandalone(other.Row.GetComponent<Button>());
            foreach (var step in Capture("InjurySwitch")) yield return step;
            require(!portrait.gameObject.activeInHierarchy && button("Close Injury Sidebar") == null &&
                button("Open Injury Player") == null, "The next letter inherited the previous sender.");
            press("Close Mailbox");
            foreach (var step in Capture("Home")) yield return step;
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "construction");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            yield return null;
            press("Room HealthCenter");
            foreach (var step in Capture("Room")) yield return step;
            press("Open Club Health");
            foreach (var step in Capture("List")) yield return step;
            var injuries = Entries("Inspect Injured Player");
            require(injuries.Length == 2 && Entries("Treat Injured Player").Length == 2,
                "Two injured members must sort ahead of their healthy teammates.");
            ClickStandalone(injuries[1]);
            foreach (var step in Capture("Profile")) yield return step;
            var patient = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            ClickStandalone(patient.GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            foreach (var step in Capture("Editor")) yield return step;
            var input = home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(item => item.name == "NickNameInput");
            require(!button("Treat From Profile").IsInteractable() &&
                input.text == source.AllPlayerMembers.First(m => m.Id == ids[2]).Draft.PlayerIdentity.Nickname,
                "The sorted injury profile must edit the correct player and block treatment.");
            input.text = "River92";
            press("Apply Player Identity");
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in Capture("Edited")) yield return step;
            require(source.AllPlayerMembers.First(m => m.Id == ids[2]).Draft.PlayerIdentity.Nickname == "River92" &&
                button("Treat From Profile").IsInteractable() && source.Balance == funds &&
                source.Injuries.QuoteTreatment(ids[2], day)?.cost == quote.cost,
                "Refresh the injury sheet without changing the quote or paying for treatment.");
            if (!fps)
            {
                var detail = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                ClickStandalone(detail.TutorialAbilityTab);
                yield return null;
                Canvas.ForceUpdateCanvases();
                detail.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
                foreach (var step in Capture("Abilities")) yield return step;
                ClickStandalone(detail.GetComponentInChildren<LegacyOpeningHeroPool>()
                    .transform.Find("DetailBtn").GetComponent<Button>());
                foreach (var step in Capture("Heroes")) yield return step;
                var pool = home.GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(v => v.name == "Health Hero Pool");
                require(!button("Treat From Profile").IsInteractable(), "A hero preview must block payment.");
                ClickStandalone(pool.transform.Find("btnOK").GetComponent<Button>());
                yield return null;
            }
            press("Back To Health List");
            yield return null;
            require(injuries[1].IsInteractable() && source.Balance == funds, "Inspecting a condition charged money.");
            ClickStandalone(injuries[1]);
            yield return null;
            press("Treat From Profile");
            foreach (var step in Capture("Quote")) yield return step;
            CheckVisibleCharge(button("Confirm Health Treatment"), quote.cost, require);
            press("Cancel Health Treatment");
            yield return null;
            require(source.Balance == funds && !source.Injuries.GetHealth(ids[2]).Treated,
                "Cancelling must not treat the player.");
            ClickStandalone(Entries("Treat Injured Player")[1]);
            yield return null;
            press("Confirm Health Treatment");
            foreach (var step in Capture("Paid")) yield return step;
            var paid = Entries("Treat Injured Player");
            require(source.Balance == funds - quote.cost && !source.Injuries.GetHealth(ids[0]).Treated &&
                source.Injuries.GetHealth(ids[2]).Treated && source.Injuries.TreatmentHistory.Count == 1 &&
                paid[0].interactable && !paid[1].interactable, "Charge once for the selected member only.");
            press("Close Club Health");
            yield return null;
            require(button("Close Club Health") == null, "Close the health list.");
            Debug.Log($"Standalone health passed: {phase}, two injuries, cancelled, paid {quote.cost} once.");
        }
    }
}
#endif
