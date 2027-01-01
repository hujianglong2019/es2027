#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using ESportsClub.Simulation;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using Unlock = ESportsClub.Club.LegacyOpeningStaffRecruitment.Unlock;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private void CheckMarketAnalystSeats(Transform desk, DateTime date, Action<bool, string> require)
        {
            var seats = desk.Find("Staffer");
            var goals = LegacyTitleGameSettings.English
                ? new[] { "", "Play 3 matches", "Win 5 matches", "Reach Division 1", "Reach the Super League" }
                : new[] { "", "战队进行3场比赛", "战队获得5场比赛的胜利", "战队进入甲级联赛", "战队进入超级联赛" };
            require(seats.childCount == goals.Length, "Keep all five original analyst seats.");
            for (int i = 0; i < goals.Length; i++)
            {
                var slot = seats.GetChild(i);
                var locked = slot.Find("Locked");
                var label = locked.Find("Text").GetComponent<Text>();
                bool available = league.IsStaffSlotUnlocked(Role.Observer, i, date);
                require(locked.gameObject.activeInHierarchy == !available && (available ||
                    label.isActiveAndEnabled && label.text == goals[i] &&
                    label.cachedTextGenerator.characterCountVisible == label.text.Length &&
                    !slot.Find("Empty").gameObject.activeSelf && !slot.Find("ObserverHead").gameObject.activeSelf),
                    $"Show the complete unlock condition only on locked analyst seat {i + 1}.");
            }
        }

        private IEnumerator InspectStaffUnlock(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsStaffUnlock";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            foreach (var type in new[] { Email.StaffPositionUnlock, Email.StaffRecruitStyleUnlock })
            {
                source.Settings.SetEmailEnabled(type, true);
                source.Settings.SetEmailAutoConfirmed(type, false);
            }
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = source.NextSeasonStartDate;
            if (fps)
            {
                for (var date = source.OpeningDate; date <= day; date = date.AddDays(1))
                {
                    source.AdvanceAiMatchesThrough(date);
                    source.AdvancePromotionThrough(date);
                    var next = source.GetDuePlayerFixture(date, _ => false);
                    if (next != null)
                        require(source.TryRecordFpsMatch(next, 443, 16, 9), "Record the controlled FPS win.");
                    source.StaffRecruitment.AdvanceStaffUnlocks(date);
                }
            }
            else
            {
                foreach (var date in source.RegularFixtures.Select(f => f.Date.Date).Distinct().ToArray())
                {
                    source.AdvanceAiMatchesThrough(date);
                    var draft = source.CreateDueMobaDraft(date, _ => false);
                    draft.PassRemainingTurns();
                    var random = new System.Random(draft.Fixture.Team2Id);
                    while (!draft.IsComplete) draft.AdvanceAutomatic(random);
                    var clock = new LegacyMobaMatchClock(false);
                    clock.BeginTick(false, true, 0, 0);
                    require(source.TryRecordMobaResult(draft.CreateMatchInput(1), clock, default, default),
                        "Record the controlled MOBA win.");
                    source.StaffRecruitment.AdvanceStaffUnlocks(date);
                }
                source.AdvancePromotionThrough(day);
            }
            source.StaffRecruitment.AdvanceStaffUnlocks(day);
            var data = source.CaptureCheckpoint(day);
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(data));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the promotion letters.");
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            IEnumerable Open(Unlock notice)
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                var mail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                    item.name == "Staff Unlock " + notice.Type + " " + notice.MailId && item.Row != null && item.Row.gameObject.activeInHierarchy);
                ScrollTo(mail.Row);
                yield return null;
                ClickStandalone(mail.Row.GetComponent<Button>());
                yield return null;
                require(notice.read && notice.Pending, "Opening a letter does not acknowledge it.");
            }

            var model = league.StaffRecruitment;
            IEnumerable MarketVacancy(bool recruiting)
            {
                long balance = league.Balance;
                var campaign = model.ActiveFor(Role.Observer);
                require((campaign != null) == recruiting, "Use the live analyst recruitment status.");
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                    .Single(nav => nav.name == "scouting").GetComponentInChildren<Button>());
                yield return null;
                press("Sort Free Agent age");
                foreach (var step in Capture(recruiting ? "MarketRecruiting" : "MarketVacancy")) yield return step;
                string[] Names() => home.GetComponentsInChildren<Button>().Where(b => b.name == "Free Agent")
                    .Select(b => b.transform.Find("nickName").GetComponent<Text>().text).ToArray();
                var sorted = Names();
                var add = button("Market Observer Vacancy 3");
                require(add != null && add.IsInteractable() && add.transform.parent.name == "Empty" &&
                    button("Market Observer Vacancy 0") == null && button("Market Observer Vacancy 4") == null,
                    "Expose the promoted analyst slot without replacing a staff portrait or unlocking the last slot.");
                var desk = button("Market Scout Search").transform.parent;
                CheckMarketAnalystSeats(desk, day, require);
                if (!recruiting)
                {
                    var analyst = league.ObserversOn(day).First().Staff;
                    var name = desk.Find("Staffer/O1/ObserverHead/Name").GetComponent<Text>();
                    require(name.text == analyst.Name && name.cachedTextGenerator.characterCountVisible >= name.text.Length,
                        "Display the employed analyst on the market desk.");
                    ClickStandalone(name.GetComponent<Button>());
                    foreach (var step in Capture("MarketAnalyst")) yield return step;
                    var profile = home.GetComponentsInChildren<LegacyOpeningStaffDetail>().Single();
                    var content = profile.transform.Find("Observer").GetComponent<ScrollRect>().content;
                    require(content.Find("Original Staff Profile Header/name/name").GetComponent<Text>().text == analyst.Name &&
                        button("Open Staff Renewal Offer") != null && button("Confirm Scout Search") == null,
                        "The occupied seat must open that analyst's contract and abilities.");
                    press("Staff Analyst Tasks");
                    yield return null;
                    require(button("Start Staff Search")?.IsInteractable() == true, "Inspect the analyst's own assignments.");
                    press("Close Staff Contract Profile");
                    yield return null;
                    require(!profile.gameObject.activeInHierarchy && name.isActiveAndEnabled && Names().SequenceEqual(sorted),
                        "Close the analyst sidebar onto the same sorted free agents.");
                    press("Market Scout Search");
                    yield return null;
                    require(button("Confirm Scout Search")?.IsInteractable() == true &&
                        button("Select Search Analyst 0").transform.parent.Find("Icon/Name").GetComponent<Text>().text == analyst.Name,
                        "The independent search button must still offer the employed analyst.");
                    var card = button("Select Search Analyst 0");
                    require(button("Close Staff Contract Profile") == null, "Automatic selection must not open the analyst sidebar.");
                    ClickStandalone(card);
                    foreach (var step in Capture("SearchAnalyst")) yield return step;
                    var staff = home.GetComponentsInChildren<LegacyOpeningStaffDetail>().Single();
                    var header = staff.transform.Find("Observer").GetComponent<ScrollRect>().content.Find("Original Staff Profile Header");
                    require(header.Find("name/name").GetComponent<Text>().text == analyst.Name &&
                        card.transform.parent.Find("SelectBtn").gameObject.activeSelf && button("Confirm Scout Search").IsInteractable(),
                        "Inspect the chosen analyst without blocking the search confirmation.");
                    press("Confirm Scout Search");
                    yield return null;
                    require(league.Scouting.CurrentSeek(analyst.Id) != null && button("Close Staff Contract Profile") == null &&
                        button("Confirm Scout Search") == null, "Dispatch directly beside the analyst and close both panels.");
                    press("Market Scout Search");
                    yield return null;
                    press("Select Search Analyst 0");
                    yield return null;
                    press("Staff Analyst Tasks");
                    yield return null;
                    ScrollTo((RectTransform)button("Stop Staff Search").transform);
                    yield return null;
                    press("Stop Staff Search");
                    yield return null;
                    press("Stop Scout Search");
                    yield return null;
                    card = button("Select Search Analyst 0");
                    require(card.transform.parent.Find("SelectBtn").gameObject.activeSelf &&
                        !card.transform.parent.Find("Busy").gameObject.activeSelf && league.Scouting.CurrentSeek(analyst.Id) == null,
                        "Stopping the task in the sidebar must release the selected card.");
                    ScrollTo((RectTransform)button("Start Staff Search").transform);
                    yield return null;
                    press("Start Staff Search");
                    yield return null;
                    require(button("Select Search Analyst 0") == card && button("Close Staff Contract Profile") == null &&
                        button("Confirm Scout Search").IsInteractable() && league.Scouting.CurrentSeek(analyst.Id) == null,
                        "Find players must return to the same picker without nesting or dispatching.");
                    press("Back From Scout Search");
                    yield return null;
                    require(league.Scouting.CurrentSeek(analyst.Id) == null && league.Balance == balance && add.IsInteractable(),
                        "Backing out must keep the analyst idle and the vacancy accessible.");
                }
                var time = desk.Find("Recruiting/Time").GetComponent<Text>();
                require(time.isActiveAndEnabled == recruiting, "Only display progress during an active search.");
                if (recruiting)
                {
                    int days = (model.EndsOn(campaign) - day).Days;
                    require(time.text == LegacyTitleGameSettings.Localize($"剩余 {days} 天",
                        days == 1 ? "1 day left" : $"{days} days left") &&
                        time.cachedTextGenerator.characterCountVisible >= time.text.Length,
                        "Render the remaining recruitment days on the free market.");
                }
                ClickStandalone(add);
                yield return null;
                var vacancy = button("Staff Observer Vacancy 3");
                require(vacancy != null && vacancy.IsInteractable() == !recruiting && button("Market Scout Search") == null,
                    "Open the analyst desk without starting a second campaign.");
                if (!recruiting)
                {
                    ClickStandalone(vacancy);
                    yield return null;
                    press("Select City Observer Recruitment");
                    yield return null;
                    press("Post City Observer Recruitment");
                    foreach (var step in Capture("MarketExpense")) yield return step;
                    CheckVisibleCharge(button("Confirm Staff Recruitment Expense"),
                        model.Methods.Single(m => m.Role == Role.Observer && m.Icon == "icon_city").Cost, require);
                    press("Cancel Staff Recruitment Expense");
                    yield return null;
                    press("Cancel Staff Recruitment");
                    yield return null;
                }
                press("Close Staff Center");
                foreach (var step in Capture(recruiting ? "MarketBusyReturn" : "MarketReturn")) yield return step;
                require(button("Market Observer Vacancy 3") == add && Names().SequenceEqual(sorted) &&
                    button("Sort Free Agent age").transform.Find("Image").gameObject.activeInHierarchy &&
                    league.Balance == balance && model.ActiveFor(Role.Observer) == campaign,
                    "Return to the sorted market with the same balance and recruitment state.");
                press("Dismiss Free Market");
                yield return null;
            }

            var notices = model.VisibleUnlocks(day).Where(n => n.Day == day).ToArray();
            require(notices.Length == 3, "One seat and two regional recruitment methods after promotion.");
            var seats = notices.Single(n => n.methodId == 0);
            foreach (var step in Open(seats)) yield return step;
            foreach (var step in Capture("Seats")) yield return step;
            press("Unlock Staff Profile 0");
            foreach (var step in Capture("Profile")) yield return step;
            press("Close Staff Contract Profile");
            yield return null;
            press("Fill Unlocked Slot 3");
            foreach (var step in Capture("Center")) yield return step;
            press("Close Staff Center");
            yield return null;
            require(seats.Pending && button("Fill Unlocked Slot 3") != null, "Return to the pending seat notice.");
            press("Acknowledge Social Mail");
            yield return null;
            require(!seats.Pending && !seats.Confirm(), "A slot can only be acknowledged once.");
            foreach (var step in MarketVacancy(false)) yield return step;
            var funds = league.Balance;
            foreach (var notice in notices.Where(n => n.methodId != 0))
            {
                var method = model.Methods.Single(m => m.Id == notice.methodId);
                var role = notice.role;
                string post = role == Role.Coach ? "Post Coach Recruitment" : "Post City Observer Recruitment";
                foreach (var step in Open(notice)) yield return step;
                foreach (var step in Capture(role + "Method")) yield return step;
                press("Recruit From Unlock");
                foreach (var step in Capture(role + "Selected")) yield return step;
                require(button(post).IsInteractable(), "Preselect the new method for the correct role.");
                press("Cancel Staff Recruitment");
                yield return null;
                require(model.ActiveFor(role) == null && league.Balance == funds && notice.Pending, "No posting on cancel.");
                press("Recruit From Unlock");
                yield return null;
                press(post);
                foreach (var step in Capture(role + "Expense")) yield return step;
                CheckVisibleCharge(button("Confirm Staff Recruitment Expense"), method.Cost, require);
                press("Cancel Staff Recruitment Expense");
                yield return null;
                require(model.ActiveFor(role) == null && league.Balance == funds && button(post).IsInteractable(),
                    "No charge when declining the expense.");
                press(post);
                yield return null;
                press("Confirm Staff Recruitment Expense");
                foreach (var step in Capture(role + "Active")) yield return step;
                funds -= method.Cost;
                require(league.Balance == funds && model.MethodFor(model.ActiveFor(role)).Id == method.Id &&
                    model.EndsOn(model.ActiveFor(role)) == day.AddDays(method.Days) && notice.Pending &&
                    !button("Recruit From Unlock").IsInteractable(), "Only one campaign per role, billed once.");
                press("Acknowledge Social Mail");
                yield return null;
                require(!notice.Pending && !notice.Confirm(), "One reply per recruitment letter.");
            }
            foreach (var step in MarketVacancy(true)) yield return step;
            var restored = recoverySave.Load().Restore().League;
            var saved = restored.StaffRecruitment;
            require(restored.Balance == funds && saved.VisibleUnlocks(day).Count(n => n.Day == day && n.confirmed) == 3 &&
                notices.Where(n => n.methodId != 0).All(n => saved.MethodFor(saved.ActiveFor(n.role)).Id == n.methodId),
                "Reload both campaigns and the three responses together.");
        }
    }
}
#endif
