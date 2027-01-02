#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckStaffHeadings(Transform content, Action<bool, string> require)
        {
            foreach (Transform section in content)
            {
                var title = section.Find("Title");
                if (title == null || !title.gameObject.activeInHierarchy || !title.TryGetComponent<Text>(out var label))
                    continue;
                require(label.text.Length > 0 && label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                    "Missing staff profile heading in " + section.name);
            }
        }

        private static void CheckVisibleCharge(Button confirm, long amount, Action<bool, string> require)
        {
            var panel = confirm.transform.parent;
            var row = panel.Find("detailMultiple/Scroll View/Viewport/Content").GetChild(0);
            string debit = LegacyTitleGameSettings.FormatMoney(-amount);
            var total = panel.Find("total").GetComponentInChildren<Text>();
            var charge = row.GetComponentsInChildren<Text>().Single(label => label.text == debit);
            foreach (var field in new[] { charge, total })
                require(field.text == debit && field.cachedTextGenerator.lineCount == 1 &&
                        field.cachedTextGenerator.characterCountVisible >= debit.Length,
                    $"The quoted fee and total must both render in full: {debit}");
        }

        private IEnumerable InspectStaffVacancy(string phase, Role role, bool recruiting, Action<string> press,
            Func<string, Button> button, Func<string, string> snapshot, Action<bool, string> require)
        {
            var model = league.StaffRecruitment;
            var day = home.CurrentDate;
            long funds = league.Balance;
            var search = model.ActiveFor(role);
            require(!league.StaffOn(role, day).Any() && recruiting == (search != null),
                $"The team needs an actual vacant {role} slot and the expected recruitment status.");
            bool coach = role == Role.Coach;
            float position = 0;
            if (coach)
            {
                ClickStandalone(home.transform.Find("Team/Button").GetComponent<Button>());
                yield return null;
                var plus = button("Team Coach Vacancy 0");
                require(plus != null && plus.IsInteractable() && plus.transform.parent.name == "Empty" &&
                    button("Team Coach Vacancy 1") == null && button("Team Coach 0") == null,
                    "Only the unlocked, vacant team slot should expose the original plus button.");
                var list = button("Team Member 0").GetComponentInParent<ScrollRect>();
                list.verticalNormalizedPosition = .4f;
                yield return null;
                position = list.verticalNormalizedPosition;
                foreach (var step in WaitForScreen(snapshot(phase + "TeamVacancy"))) yield return step;
                ClickStandalone(plus);
            }
            else
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                    .Single(nav => nav.name == "staff").GetComponentInChildren<Button>());
            yield return null;
            var center = button("Close Staff Center");
            require(center != null && button("Close Team Home") == null && button("Close Staff Contract Profile") == null,
                "The staff center should open without a contract profile.");
            var vacancy = button($"Staff {role} Vacancy 0");
            require(vacancy != null && vacancy.IsInteractable() == !recruiting &&
                button($"Staff {role} Vacancy 1") == null, "Only a free, unlocked slot may start a new search.");
            foreach (var step in WaitForScreen(snapshot(phase + "StaffVacancy"))) yield return step;
            if (recruiting)
            {
                var time = center.transform.parent.parent.Find("List/Coach/Recruiting/Time").GetComponent<Text>();
                int days = (model.EndsOn(search) - day).Days;
                require(time.isActiveAndEnabled && time.cachedTextGenerator.characterCountVisible >= time.text.Length &&
                    time.text == LegacyTitleGameSettings.Localize($"剩余 {days} 天",
                    days == 1 ? "1 day left" : $"{days} days left") && button("Open Coach Recruitment") == null,
                    "An active search must show its original remaining time and prevent duplicate posting.");
            }
            else
            {
                string entry = coach ? "Coach" : "City Observer";
                var caption = button($"Open {entry} Recruitment").GetComponentInChildren<Text>();
                require(caption.text == (coach ? LegacyTitleGameSettings.Localize("招聘教练", "Recruit Coach") :
                    LegacyTitleGameSettings.Localize("招聘分析师", "Recruit Analyst")) &&
                    caption.cachedTextGenerator.characterCountVisible >= caption.text.Length,
                    "The vacancy and the original recruitment button must refer to the same role.");
                ClickStandalone(vacancy);
                yield return null;
                press($"Select City {role} Recruitment");
                yield return null;
                press($"Post {entry} Recruitment");
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckVisibleCharge(button("Confirm Staff Recruitment Expense"),
                    model.Methods.Single(item => item.Role == role && item.Icon == "icon_city").Cost, require);
                press("Cancel Staff Recruitment Expense");
                yield return null;
                press("Cancel Staff Recruitment");
                yield return null;
            }
            press("Close Staff Center");
            yield return null;
            require(button("Close Staff Center") == null && home.CurrentDate == day &&
                model.ActiveFor(role) == search && league.Balance == funds, "Viewing a vacancy cannot post or pay twice.");
            if (coach)
            {
                var restored = button("Team Member 0").GetComponentInParent<ScrollRect>();
                require(button("Team Coach Vacancy 0") != null && Mathf.Abs(restored.verticalNormalizedPosition - position) < .01f,
                    "Closing staff must restore the team and scroll position.");
                press("Close Team Home");
                yield return null;
            }
            else
                require(button("Close Team Home") == null, "The staff navigation entry must return directly to the club.");
        }

        private IEnumerable InspectStaffCandidates(string phase, Role role, DateTime day, Action<string> press,
            Func<string, Button> button, Func<string, string> snapshot, Action<bool, string> require)
        {
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            var model = league.StaffRecruitment;
            var campaign = model.Visible(day).Single();
            int[] pool = campaign.candidates;
            require(pool.Length == 2 && !campaign.finished, "Two staff candidates after the two-day search.");
            long funds = league.Balance;
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            foreach (var step in Capture("Inbox")) yield return step;
            // Mail rows are reparented to their date group. The owning template may be hidden.
            var letter = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(g =>
                g.name == (role == Role.Coach ? "Coach Recruitment Mail" : "Staff Recruitment Mail") &&
                g.Row != null && g.Row.gameObject.activeInHierarchy);
            ScrollTo(letter.Row);
            yield return null;
            ClickStandalone(letter.Row.GetComponent<Button>());
            foreach (var step in Capture("Mail")) yield return step;
            Button Row(int index, string key) => home.GetComponentsInChildren<Button>().Where(t => t.name == key).ElementAt(index);
            var advance = home.transform.Find("Btn_Next").GetComponent<Button>();
            string pending = LegacyTitleGameSettings.Localize("必须回复", "Must respond");
            require(advance.GetComponentInChildren<Text>().text == pending, "Show the pending reply on the calendar button.");
            press("Close Mailbox");
            yield return null;
            foreach (var step in InspectStaffVacancy(phase, role, false, press, button, snapshot, require))
                yield return step;
            ClickStandalone(advance);
            foreach (var step in Capture("Required")) yield return step;
            require(home.CurrentDate == day && button("Finish Staff Recruitment") != null,
                "Trying to advance must reopen the mandatory recruitment without changing the day.");
            var stars = Row(0, "Open Staff Candidate Contract").transform.parent.Find("Icon/Overall/starMask");
            require(stars.childCount == 5 && ((RectTransform)stars).rect.width > 0, "Use all five original star segments.");
            int index = Enumerable.Range(0, pool.Length).Where(i => model.SignBlock(campaign, pool[i], day).Length == 0)
                .OrderByDescending(i => model.Candidate(pool[i]).Patience).First();
            int id = pool[index];
            var staff = model.Candidate(id);
            var before = staff.CaptureIdentity(role);
            var employees = model.CurrentIdentities(day);
            var other = model.Candidate(pool[1 - index]).CaptureIdentity(role);
            string newName = LegacyTitleGameSettings.Localize("莱利", "Riley");
            foreach (int i in new[] { 0, 1 })
            {
                var inspect = Row(i, "Inspect Staff Candidate");
                ClickStandalone(inspect);
                foreach (var step in Capture("Candidate" + i)) yield return step;
                var head = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Original Staff Profile Header");
                CheckStaffHeadings(head.parent, require);
                require(head.Find("name/name").GetComponent<Text>().text == model.Candidate(pool[i]).Name &&
                    button("Submit Staff Contract") == null && button("Edit Profile Staff")?.IsInteractable() == true &&
                    button("Open Staff Renewal Offer") == null && button("Open Staff Dismissal Expense") == null &&
                    button("Staff Analyst Tasks") == null, "Inspect must show the selected applicant without an incumbent's actions.");
                if (i == index)
                {
                    press("Edit Profile Staff");
                    yield return null;
                    var editor = home.GetComponentInChildren<LegacyOpeningStaffEditView>();
                    var name = editor.GetComponentInChildren<TMP_InputField>();
                    require(name.text == before.Name && button("Edit Staff Slot 0") != null && button("Edit Staff Slot 1") == null,
                        "Unsigned applicants use a single-person editor.");
                    name.text = "Cancelled";
                    press("Cancel Staff Identity");
                    yield return null;
                    require(staff.CaptureIdentity(role).Equals(before), "Discard the applicant draft on cancel.");
                    press("Edit Profile Staff");
                    yield return null;
                    require(name.text == before.Name, "Reopening must start from the original identity.");
                    name.text = newName;
                    var nation = editor.GetComponentsInChildren<Dropdown>().Single(item => item.name == "NationDropdown");
                    var continent = editor.GetComponentsInChildren<Dropdown>().Single(item => item.name == "ContDropdown");
                    if (nation.options.Count > 1)
                        nation.value = (nation.value + 1) % nation.options.Count;
                    else
                        continent.value = (continent.value + 1) % continent.options.Count;
                    var portraits = editor.GetComponentsInChildren<LegacyOpeningEditPortrait>();
                    int face = before.Portrait.EndsWith("_10.png", StringComparison.Ordinal) ? 2 : 1;
                    require(portraits.Length == 15, "Use the applicant's original portrait gallery.");
                    ClickStandalone(portraits[face].GetComponent<Button>());
                    foreach (var step in Capture("ApplicantEdit")) yield return step;
                    press("Apply Staff Identity");
                    foreach (var step in Capture("ApplicantSaved")) yield return step;
                    var icon = Row(i, "Inspect Staff Candidate").transform.parent.Find("Icon");
                    string portrait = (role == Role.Coach ? "coach_" : "observers_") + (face == 1 ? "10.png" : "11.png");
                    require(staff.Name == newName && staff.Portrait == portrait && staff.Nation != before.Nation &&
                        head.Find("name/name").GetComponent<Text>().text == newName &&
                        icon.Find("Name").GetComponent<Text>().text == newName &&
                        icon.GetComponent<Image>().sprite == LegacyRosterPortraits.ResolveStaff(portrait) &&
                        !model.IsHired(id, day) && model.Patience(staff, day) == staff.Patience && !campaign.finished &&
                        league.Balance == funds && model.CurrentIdentities(day).SequenceEqual(employees) &&
                        model.Candidate(other.StaffId).CaptureIdentity(role).Equals(other),
                        "Apply only the applicant identity, leaving the campaign, offer and employees unchanged.");
                    var saved = recoverySave.Load().Restore().League.StaffRecruitment;
                    require(saved.Candidate(id).CaptureIdentity(role).Equals(staff.CaptureIdentity(role)) &&
                        !saved.IsHired(id, day) && saved.HasPending, "Reload the edited applicant before making any offer.");
                }
                press("Close Staff Contract Profile");
                yield return null;
            }
            ClickStandalone(Row(index, "Open Staff Candidate Contract"));
            foreach (var step in Capture("Offer")) yield return step;
            var form = button("Submit Staff Contract").transform.parent;
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            require(mailbox.GetComponent<CanvasGroup>().alpha == 0, "The mail must not show through the contract.");
            require(button("Submit Staff Contract").IsInteractable() &&
                !form.Find("Player/contract/clubicon").gameObject.activeInHierarchy, "Vacant position accepts a free staff offer.");
            var terms = new[] { "Staff Contract Salary", "Staff Contract Duration", "Staff Contract Penalty" }
                .Select(key => form.GetComponentsInChildren<Dropdown>().Single(t => t.name == key)).ToArray();
            void CheckResult(bool accepted)
            {
                var label = form.Find(accepted ? "ResultPanel/AgreePanel/AgreeText" : "ResultPanel/RefusePanel/RefuseText")
                    .GetComponent<Text>();
                require(label.gameObject.activeInHierarchy && label.text.StartsWith(staff.Name, StringComparison.Ordinal) &&
                    label.text.Length > staff.Name.Length && label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                    "The full staff offer outcome must fit beside the employee name.");
            }
            void CheckFreshOffer()
            {
                require(terms.All(t => t.options.All(option => option.image == null) &&
                    !t.transform.Find("Image (1)").gameObject.activeInHierarchy),
                    "Do not show an untried term or carry another applicant's reactions into the offer.");
            }
            IEnumerable Choose(bool positive)
            {
                for (int i = 0; i < terms.Length; i++)
                {
                    int clause = i;
                    var menu = terms[i];
                    var byScore = Enumerable.Range(0, menu.options.Count)
                        .OrderBy(n => model.City.Satisfaction(staff, clause, n));
                    if (!positive)
                    {
                        menu.value = byScore.First();
                        continue;
                    }
                    ScrollTo((RectTransform)menu.transform);
                    yield return null;
                    ClickStandalone(menu);
                    yield return new WaitForSecondsRealtime(.25f);
                    var rows = menu.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ToArray();
                    var tried = model.PreviousChoices(staff, clause, day);
                    require(rows.Length == menu.options.Count, "Open all options for " + menu.name);
                    for (int n = 0; n < rows.Length; n++)
                    {
                        var face = rows[n].transform.Find("Staff Option Reaction").GetComponent<Image>();
                        require(!face.raycastTarget && (tried.Contains(n)
                            ? face.isActiveAndEnabled && face.sprite == LegacyPlayerOfferReactions.Face(
                                Math.Sign(model.City.Satisfaction(staff, clause, n)))
                            : !face.isActiveAndEnabled && face.sprite == null),
                            "Show only the original reactions for tried options in " + menu.name);
                    }
                    if (tried.Length > 0)
                    {
                        ScrollTo((RectTransform)rows[tried.Last()].transform);
                        foreach (var step in Capture("OfferChoices" + clause)) yield return step;
                    }
                    int revised = byScore.Last();
                    ScrollTo((RectTransform)rows[revised].transform);
                    yield return null;
                    ClickStandalone(rows[revised]);
                    yield return new WaitForSecondsRealtime(.25f);
                    require(menu.value == revised && !menu.transform.Find("Image (1)").gameObject.activeInHierarchy,
                        "Select a new option without disclosing its reaction.");
                }
            }
            CheckFreshOffer();
            if (staff.Patience > 1)
            {
                foreach (var step in Choose(false)) yield return step;
                press("Submit Staff Contract");
                foreach (var step in Capture("Refused")) yield return step;
                CheckResult(false);
                press("Acknowledge Staff Offer Refusal");
                foreach (var step in Capture("Reaction")) yield return step;
                require(model.Patience(staff, day) == staff.Patience - 1 && league.Balance == funds &&
                    terms.All(t => t.transform.Find("Image (1)").gameObject.activeInHierarchy),
                    "Only the rejected terms reveal reactions and consume one point of patience.");
                var restored = recoverySave.Load().Restore().League.StaffRecruitment;
                require(restored.PreviousChoices(restored.Candidate(id), 0, day).SequenceEqual(new[] { terms[0].value }),
                    "Remember previously rejected terms after reload.");
                press("Close Staff Contract");
                yield return null;
                ClickStandalone(Row(1 - index, "Open Staff Candidate Contract"));
                yield return null;
                CheckFreshOffer();
                press("Close Staff Contract");
                yield return null;
                ClickStandalone(Row(index, "Open Staff Candidate Contract"));
                yield return null;
                require(terms.All(t => t.transform.Find("Image (1)").gameObject.activeInHierarchy),
                    "Reopening restores the previous offer.");
            }
            foreach (var step in Choose(true)) yield return step;
            foreach (var step in Capture("Revised")) yield return step;
            require(terms.All(t => !t.transform.Find("Image (1)").gameObject.activeInHierarchy),
                "Do not reveal reactions to untried terms.");
            press("Submit Staff Contract");
            foreach (var step in Capture("Accepted")) yield return step;
            CheckResult(true);
            press("Acknowledge Staff Signing");
            foreach (var step in Capture("Signed")) yield return step;
            require(mailbox.GetComponent<CanvasGroup>().alpha > 0 && model.IsHired(id, day) &&
                !Row(index, "Open Staff Candidate Contract").IsInteractable() &&
                league.Balance == funds, "Acknowledge a single new appointment without a duplicate fee.");
            var remaining = model.Candidate(pool[1 - index]);
            int patience = model.Patience(remaining, day);
            var recruit = Row(1 - index, "Open Staff Candidate Contract");
            require(recruit.IsInteractable() && league.StaffOn(role, day).Count() == league.StaffCapacity(role, day),
                "The other candidate remains selectable after filling the last unlocked slot.");
            ClickStandalone(recruit);
            foreach (var step in Capture("Full")) yield return step;
            var ok = button("Dismiss Staff Capacity Notice");
            string full = role == Role.Coach ? LegacyTitleGameSettings.Localize("教练已满", "Coach slots are full.") :
                LegacyTitleGameSettings.Localize("分析师已满", "Analyst slots are full.");
            require(ok != null && ok.IsInteractable() && button("Submit Staff Contract") == null &&
                !button("Close Staff Contract Profile").IsInteractable() && mailbox.GetComponent<CanvasGroup>().alpha > 0,
                "Block negotiation with the original notice over the selected profile and its recruitment letter.");
            var box = ok.transform.parent.parent;
            require(box.GetComponentsInChildren<Button>().Length == 1 && ((RectTransform)ok.transform).anchoredPosition == Vector2.zero &&
                box.Find("content").GetComponent<Text>().text == full &&
                ok.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("确定", "OK"),
                "Show the full role and one centered OK button.");
            press("Dismiss Staff Capacity Notice");
            yield return null;
            require(button("Dismiss Staff Capacity Notice") == null && button("Close Staff Contract Profile").IsInteractable() &&
                home.GetComponentsInChildren<Transform>().Single(t => t.name == "Original Staff Profile Header")
                    .Find("name/name").GetComponent<Text>().text == remaining.Name,
                "Dismiss only the warning and keep the other applicant's details.");
            press("Close Staff Contract Profile");
            yield return null;
            require(Row(1 - index, "Open Staff Candidate Contract") == recruit && !campaign.finished &&
                !model.IsHired(remaining.Id, day) && model.Patience(remaining, day) == patience && league.Balance == funds,
                "Return to the same pending letter without a fee, offer or appointment.");
            ClickStandalone(Row(index, "Inspect Staff Candidate"));
            foreach (var step in Capture("Incumbent")) yield return step;
            require(button("Open Staff Renewal Offer") != null && button("Edit Profile Staff") != null,
                "A signed employee's profile must have their contract actions.");
            press("Close Staff Contract Profile");
            yield return null;
            press("Finish Staff Recruitment");
            foreach (var step in Capture("End")) yield return step;
            press("Cancel Finish Staff Recruitment");
            yield return null;
            require(!campaign.finished, "Keep the results open when the user cancels.");
            press("Finish Staff Recruitment");
            yield return null;
            press("Confirm Finish Staff Recruitment");
            foreach (var step in Capture("Finished")) yield return step;
            var reload = recoverySave.Load().Restore().League;
            require(advance.GetComponentInChildren<Text>().text != pending &&
                campaign.finished && reload.StaffRecruitment.IsHired(id, day) && !reload.StaffRecruitment.HasPending &&
                reload.StaffRecruitment.CurrentIdentities(day).Single(edit => edit.StaffId == id).Equals(staff.CaptureIdentity(role)) &&
                reload.Balance == funds, "The applicant's identity, appointment, replied mail and funds must survive reload.");
        }

        private IEnumerator InspectStaffCenter(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool hiring = phase is "MobaHire" or "FpsHire";
            var game = phase is "FpsStaff" or "FpsHire" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ManagerTutorial.SetEnabled(false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            Role vacancy = game == LegacyOpeningConfig.Game.MOBA ? Role.Coach : Role.Observer;
            if (hiring)
            {
                var employee = source.StaffOn(vacancy, day).Single();
                var hiringModel = source.StaffRecruitment;
                var method = hiringModel.Methods.Single(m => m.Role == vacancy && m.Icon == "icon_city");
                require(hiringModel.TryDismiss(employee.Staff.Id, day) && hiringModel.TryStartMethod(method, day),
                    "Create a vacancy and post a city advertisement.");
                day = day.AddDays(method.Days);
                hiringModel.AdvanceThrough(day);
            }
            var checkpoint = source.CaptureCheckpoint(day);
            checkpoint.staffRecruitment.identities = null; // Pre-editor checkpoint.
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load an opening staff roster.");
            if (hiring)
            {
                foreach (var step in InspectStaffCandidates(phase, vacancy, day, press, button, snapshot, require))
                    yield return step;
                yield break;
            }
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            void OpenCenter() => ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                .Single(nav => nav.name == "staff").GetComponentInChildren<Button>());
            TMP_InputField EditorName() => home.GetComponentInChildren<LegacyOpeningStaffEditView>()
                .GetComponentInChildren<TMP_InputField>();
            var model = league.StaffRecruitment;
            var before = model.CurrentIdentities(day);
            long funds = league.Balance;
            OpenCenter();
            foreach (var step in Capture("Center")) yield return step;
            press("Edit Current Staff");
            foreach (var step in Capture("Secretary")) yield return step;
            EditorName().text = "Cancelled";
            press("Cancel Staff Identity");
            yield return null;
            require(model.CurrentIdentities(day).SequenceEqual(before), "Cancelling must discard all edits.");
            press("Edit Current Staff");
            yield return null;
            string[] names = { "Luna", "Morgan", "Alex" };
            require(before.Length == names.Length && EditorName().text != "Cancelled", "Expected three opening appointments.");
            for (int i = 0; i < before.Length; i++)
            {
                if (i > 0)
                {
                    press($"Edit Staff Slot {i}");
                    foreach (var step in Capture(i == 1 ? "EditCoach" : "EditObserver")) yield return step;
                }
                EditorName().text = names[i];
                var portraits = home.GetComponentsInChildren<LegacyOpeningEditPortrait>();
                require(portraits.Length == (i == 0 ? 5 : 15), "Use the correct portrait group for each profession.");
                ClickStandalone(portraits[1].GetComponent<Button>());
                yield return null;
            }
            press("Apply Staff Identity");
            foreach (var step in Capture("Edited")) yield return step;
            var edited = model.CurrentIdentities(day);
            require(edited.Select(row => row.Name).SequenceEqual(names) &&
                edited.Select(row => row.StaffId).SequenceEqual(before.Select(row => row.StaffId)) &&
                edited.Select(row => row.Portrait).SequenceEqual(new[] { "secretary_2.png", "coach_10.png", "observers_10.png" }) &&
                edited.Select(row => row.Nation).SequenceEqual(before.Select(row => row.Nation)) && league.Balance == funds,
                "Apply names and portraits without changing appointments, nationality or finances.");
            require(recoverySave.Load().Restore().League.StaffRecruitment.CurrentIdentities(day).SequenceEqual(edited),
                "Reload edited staff immediately, without requiring a later expense.");

            GameObject Center() => home.GetComponentsInChildren<Transform>()
                .Single(t => t.name == "Original Staff Center").gameObject;
            void OpenCard(bool coach)
            {
                string path = coach ? "List/Coach/Coach1/Coach" : "List/Observer/O1/ObserverHead";
                ClickStandalone(Center().transform.Find(path).GetComponent<Button>());
            }
            for (int index = 1; index <= 2; index++)
            {
                bool coach = index == 1;
                string prefix = coach ? "Coach" : "Observer";
                OpenCard(coach);
                foreach (var step in Capture(prefix + "Profile")) yield return step;
                var detail = home.GetComponentsInChildren<LegacyOpeningStaffDetail>().Single();
                var scroll = detail.GetComponentsInChildren<ScrollRect>().First();
                var content = scroll.content;
                CheckStaffHeadings(content, require);
                var header = content.Find("Original Staff Profile Header");
                var summary = content.Find("Original Staff Contract Summary/contractSelf");
                var terms = model.TermsFor(edited[index].StaffId, day).Value;
                require(Center().activeInHierarchy && header.Find("name/name").GetComponent<Text>().text == names[index] &&
                    header.Find("gameType").GetComponent<Image>().sprite.name == league.GameType.ToString() &&
                    summary.Find("salaryUnitl").GetComponent<Text>().cachedTextGenerator.lineCount >= 2,
                    "Staff sidebar must preserve the roster and show the current name, game and terms.");
                var clubName = summary.Find("clubicon/Name").GetComponent<Graphic>();
                ScrollTo(clubName.rectTransform);
                yield return null;
                float position = scroll.verticalNormalizedPosition;
                foreach (var step in InspectClubLink(clubName, league.PlayerTeam.Id, press, button, Capture, require,
                    prefix + "Club")) yield return step;
                require(Center().activeInHierarchy && header.Find("name/name").GetComponent<Text>().text == names[index] &&
                    Mathf.Abs(position - scroll.verticalNormalizedPosition) < .01f && league.Balance == funds &&
                    model.TermsFor(edited[index].StaffId, day).Value.EndDate == terms.EndDate,
                    "Return to the same employee and contract, preserving scroll, terms and funds.");
                scroll.verticalNormalizedPosition = 1f;
                yield return null;
                press("Edit Profile Staff");
                foreach (var step in Capture(prefix + "Direct")) yield return step;
                require(EditorName().text == names[index], "Opening a profile must select that employee.");
                EditorName().text = "Discard";
                press("Cancel Staff Identity");
                yield return null;
                require(model.CurrentIdentities(day).SequenceEqual(edited), "Profile edit cancelled.");
                press("Open Staff Dismissal Expense");
                foreach (var step in Capture(prefix + "Dismissal")) yield return step;
                CheckVisibleCharge(button("Confirm Staff Dismissal"), terms.Penalty, require);
                press("Cancel Staff Dismissal");
                yield return null;
                require(league.Balance == funds && model.TermsFor(edited[index].StaffId, day).HasValue,
                    "Dismissal preview must not change funds or employment.");
                press("Open Staff Renewal Offer");
                foreach (var step in Capture(prefix + "Renewal")) yield return step;
                var negotiation = button("Submit Staff Contract").transform.parent;
                var controls = negotiation.Find("Player/contract");
                require(detail.gameObject.activeInHierarchy && !button("Submit Staff Contract").IsInteractable() &&
                    controls.Find("clubicon/clubName").GetComponent<Text>().text == league.PlayerClub.Name &&
                    controls.Find("salaryUnitl").GetComponent<Text>().cachedTextGenerator.lineCount >= 2 &&
                    negotiation.Find("Player/attitude/communicate/msg").GetComponent<Text>().text == model.RenewalBlock(terms.Staff.Id, day) &&
                    negotiation.Find("Player/chance/Position").Cast<Transform>().Count(t => t.gameObject.activeInHierarchy) == terms.Staff.Patience,
                    "Early renewal must show the blocker, club, salary, expiry and employee patience.");
                var claims = negotiation.Find("PlayerRequire/Mask");
                require(claims.Cast<Transform>().Count(t => t.gameObject.activeInHierarchy) == terms.Staff.TeamClaims.Count &&
                    !negotiation.GetComponentsInChildren<Text>().Any(t => t.text.Contains("main force")),
                    "Use employee requirements and preferences, not template captions.");
                press("Toggle Staff Requirements");
                yield return null;
                require(!claims.gameObject.activeInHierarchy, "Collapse negotiation requirements.");
                press("Toggle Staff Requirements");
                yield return null;
                press("Explain Staff Contract");
                foreach (var step in Capture(prefix + "Terms")) yield return step;
                require(claims.gameObject.activeInHierarchy && negotiation.Find("Warning").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0,
                    "Reopen negotiation requirements and display the patience rules.");
                press(coach ? "Close Staff Contract" : "Close Staff Offer Window");
                yield return null;
                if (coach)
                {
                    scroll.verticalNormalizedPosition = 0;
                    foreach (var step in Capture("CoachPrograms")) yield return step;
                    var programs = content.Find("Original Coach Specialties/content");
                    require(programs.Cast<Transform>().Skip(1).Where(row => row.gameObject.activeInHierarchy)
                        .Select(row => row.name).SequenceEqual(terms.Staff.TeamActivities.Select(program => "Coach Specialty " + program.Id)),
                        "Original coach programs must follow the selected coach.");
                }
                else
                {
                    IEnumerable CheckFold(string section, string stage)
                    {
                        var block = (RectTransform)content.Find(section);
                        var control = block.Find("Title/Button").GetComponent<Button>();
                        float original = block.rect.height;
                        require(((RectTransform)control.transform).rect.width >= 400 && original > 33,
                            "Use the original full-width analyst heading, not just the small arrow.");
                        ClickStandalone(control);
                        for (int frame = 0; frame < 12 && block.rect.height > 33; frame++) yield return null;
                        require(Mathf.Approximately(block.rect.height, 33), "Collapse " + section);
                        foreach (var step in Capture(stage)) yield return step;
                        ClickStandalone(control);
                        for (int frame = 0; frame < 12 && block.rect.height < original; frame++) yield return null;
                        yield return null;
                        require(Mathf.Approximately(block.rect.height, original), "Restore " + section);
                    }

                    press("Staff Analyst Tasks");
                    foreach (var step in Capture("ObserverTasks")) yield return step;
                    int analyst = terms.Staff.Id;
                    var scouting = league.Scouting;
                    require(button("Start Staff Search").IsInteractable() && !summary.gameObject.activeInHierarchy,
                        "The analyst's task tab must replace their employment terms.");
                    press("Start Staff Search");
                    foreach (var step in Capture("Seek")) yield return step;
                    press("Confirm Scout Search");
                    foreach (var step in Capture("Seeking")) yield return step;
                    foreach (var step in CheckFold("seek", "FoldSearch")) yield return step;
                    require(scouting.CurrentSeek(analyst) != null &&
                        recoverySave.Load().Restore().League.Scouting.CurrentSeek(analyst) != null,
                        "Starting a search from the profile must save the selected analyst.");
                    press("Stop Staff Search");
                    foreach (var step in Capture("StopSeek")) yield return step;
                    press("Keep Scout Search");
                    yield return null;
                    require(scouting.CurrentSeek(analyst) != null, "Keep searching must leave the task active.");
                    press("Stop Staff Search");
                    yield return null;
                    press("Stop Scout Search");
                    yield return null;
                    require(scouting.CurrentSeek(analyst) == null && button("Start Staff Search").IsInteractable(),
                        "Stopping a search returns its original action.");
                    press("Staff Analyst Ability");
                    yield return null;
                    require(summary.gameObject.activeInHierarchy && button("Start Staff Search") == null, "Restore the ability tab.");
                    scroll.verticalNormalizedPosition = 0;
                    foreach (var step in Capture("ObserverAreas")) yield return step;
                    foreach (var step in CheckFold("area", "FoldDivision")) yield return step;
                    scroll.verticalNormalizedPosition = 0;
                    yield return null;
                    var question = content.Find("area/Title/CupTip").GetComponent<Button>();
                    foreach (var step in InspectClubTip(question, "Observer Division", "ObserverHelp",
                        LegacyTitleGameSettings.Localize("了解程度", "Division Knowledge"), Capture, require)) yield return step;
                    var areaBody = detail.transform.Find("Observer Division Hint/content/content").GetComponent<Text>();
                    var areaRows = content.GetComponentsInChildren<LegacyOpeningObserverAreaRow>();
                    require(areaRows.Length > 0 && areaRows.Length == terms.Staff.ScoutingAreas.Count,
                        "Every scouting area needs its own type hint.");
                    for (int i = 0; i < areaRows.Length; i++)
                    {
                        var target = areaRows[i].transform.Find("hint").GetComponent<LegacyOpeningTrainingHint>();
                        var pointer = LetterPointer(target, require);
                        ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        if (i == areaRows.Length - 1)
                            foreach (var step in Capture("ObserverType")) yield return step;
                        Canvas.ForceUpdateCanvases();
                        var tooltip = detail.transform.Find("Observer Type Hint");
                        var text = tooltip.Find("content/content").GetComponent<Text>();
                        var label = areaRows[i].transform.Find("level").GetComponent<Text>();
                        string[] types = LegacyTitleGameSettings.English
                            ? new[] { "Practical", "Balanced", "Potential" } : new[] { "实用型", "平衡型", "潜力型" };
                        require(tooltip.gameObject.activeInHierarchy && text.text.Length > 4 &&
                            label.text == types[terms.Staff.ScoutingAreas[i].Expertise - 1] &&
                            label.cachedTextGenerator.characterCountVisible == label.text.Length &&
                            areaBody.text.Contains(label.text + " · " + text.text) &&
                            text.preferredHeight <= text.rectTransform.rect.height + 1 &&
                            !tooltip.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                            "The visible row must explain its own scouting type in the current language.");
                        ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        require(!tooltip.gameObject.activeInHierarchy, "Hide the row hint after exit.");
                    }
                    ClickStandalone(question);
                    require(GameObject.Find("Observer Division Hint") != null, "Reopen the division help.");
                    press("Staff Analyst Tasks");
                    yield return null;
                    require(GameObject.Find("Observer Division Hint") == null && button("Start Staff Search") != null,
                        "Switching to tasks must dismiss the original division card.");
                    press("Close Staff Contract Profile");
                    yield return null;
                    int[] players = scouting.OpponentsOn(day).SelectMany(team => team.Members).Select(p => p.Id)
                        .Where(id => scouting.InvestigateRival(id, day, analyst)).Take(LegacyOpeningScouting.Capacity).ToArray();
                    require(players.Length == 3, "Seed three real investigations for the profile.");
                    OpenCard(false);
                    yield return null;
                    press("Staff Analyst Tasks");
                    foreach (var step in Capture("Investigations")) yield return step;
                    foreach (var step in CheckFold("investigate", "FoldInvestigations")) yield return step;
                    for (int i = 0; i < players.Length; i++)
                    {
                        var row = button("Stop Staff Investigation " + i).transform.parent;
                        var label = row.Find("Name").GetComponent<Text>();
                        var left = row.Find("Left").GetComponent<Text>();
                        require(row.parent.name == "Item" + (i + 1) && label.GetComponent<Button>().IsInteractable() &&
                            row.Find("Nation").GetComponent<Image>().sprite != null && left.gameObject.activeInHierarchy &&
                            left.text == LegacyTitleGameSettings.Localize($"剩余 {scouting.Duration} 天",
                                LegacyOpeningScoutingView.Days(scouting.Duration) + " left") &&
                            left.cachedTextGenerator.characterCountVisible >= left.text.Length,
                            "Staff details must show all three original rows with separate player and remaining days.");
                    }
                    for (int slot = 2; slot >= 0; slot--)
                    {
                        press("Stop Staff Investigation " + slot);
                        yield return null;
                        if (slot == 2)
                        {
                            foreach (var step in Capture("StopInvestigation")) yield return step;
                            press("Keep Scout Search");
                            yield return null;
                            require(scouting.TasksFor(day, analyst).Count() == 3, "Keep all investigations on cancel.");
                            press("Stop Staff Investigation " + slot);
                            yield return null;
                        }
                        press("Stop Scout Search");
                        yield return null;
                        require(scouting.TasksFor(day, analyst).Count() == slot &&
                            recoverySave.Load().Restore().League.Scouting.TasksFor(day, analyst).Count() == slot,
                            "Confirmed task cancellation must free one slot and persist.");
                    }
                    require(league.Balance == funds, "Scouting previews and cancellations must preserve funds.");
                }
                press("Close Staff Contract Profile");
                yield return null;
            }
            const LegacyOpeningSettings.EmailType result = LegacyOpeningSettings.EmailType.StaffRecruitResult;
            Text Notice() => home.GetComponentsInChildren<Text>().Single(label => label.name == "Recruitment Result Notice");
            foreach (bool blocked in new[] { true, false })
            {
                league.Settings.SetEmailEnabled(result, !blocked);
                league.Settings.SetEmailAutoConfirmed(result, !blocked);
                press("Open Coach Recruitment");
                foreach (var step in Capture(blocked ? "Blocked" : "AutoConfirm")) yield return step;
                require(Notice().text.Contains(blocked ? LegacyTitleGameSettings.Localize("关闭", "off") :
                        LegacyTitleGameSettings.Localize("自动确认", "auto-confirm")) &&
                    Notice().cachedTextGenerator.characterCountVisible >= Notice().text.Length, "Warn before paying for unusable recruitment mail.");
                press("Cancel Staff Recruitment");
                yield return null;
            }
            league.Settings.SetEmailAutoConfirmed(result, false);
            foreach (var role in new[] { Role.Coach, Role.Observer })
            {
                string kind = role.ToString();
                string entry = role == Role.Coach ? "Coach" : "City Observer";
                var method = model.Methods.Single(item => item.Role == role && item.Icon == "icon_city");
                press("Open " + entry + " Recruitment");
                foreach (var step in Capture(kind + "Methods")) yield return step;
                require(Notice().text.Contains(LegacyTitleGameSettings.Localize("收到邮件", "by email")) &&
                    Notice().cachedTextGenerator.characterCountVisible >= Notice().text.Length, "Explain how to negotiate from the results mail.");
                string post = "Post " + entry + " Recruitment";
                require(!button(post).IsInteractable() && !button($"Select Regional {kind} Recruitment").IsInteractable() &&
                    !button($"Select Global {kind} Recruitment").IsInteractable(), "Tier and selection must gate posting.");
                press($"Select City {kind} Recruitment");
                foreach (var step in Capture(kind + "Chosen")) yield return step;
                press(post);
                foreach (var step in Capture(kind + "Cost")) yield return step;
                CheckVisibleCharge(button("Confirm Staff Recruitment Expense"), method.Cost, require);
                press("Cancel Staff Recruitment Expense");
                yield return null;
                require(model.ActiveFor(role) == null && league.Balance == funds && button(post).IsInteractable(),
                    "Cancel keeps the choice but charges nothing.");
                press(post);
                yield return null;
                press("Confirm Staff Recruitment Expense");
                foreach (var step in Capture(kind + "Active")) yield return step;
                funds -= method.Cost;
                require(league.Balance == funds && model.EndsOn(model.ActiveFor(role)) == day.AddDays(method.Days) &&
                    button("Open " + entry + " Recruitment") == null, "One recruitment fee and timer per role.");
            }
            press("Close Staff Center");
            yield return null;
            OpenCenter();
            foreach (var step in Capture("Reopened")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            require(restored.Balance == funds && restored.StaffRecruitment.ActiveFor(Role.Coach) != null &&
                restored.StaffRecruitment.ActiveFor(Role.Observer) != null &&
                restored.StaffRecruitment.CurrentIdentities(day).SequenceEqual(edited),
                "Both campaigns and all edits must survive a recovery save.");
            int coachId = edited[1].StaffId;
            var dismissed = model.TermsFor(coachId, day).Value;
            OpenCard(true);
            yield return null;
            press("Open Staff Dismissal Expense");
            yield return null;
            press("Confirm Staff Dismissal");
            foreach (var step in Capture("CoachVacant")) yield return step;
            funds -= dismissed.Penalty;
            require(league.Balance == funds && !model.TermsFor(coachId, day).HasValue &&
                model.CurrentIdentities(day).Length == 2, "Dismiss one coach and pay the quoted penalty once.");
            OpenCard(false);
            yield return null;
            press("Edit Profile Staff");
            foreach (var step in Capture("ObserverAfterVacancy")) yield return step;
            require(EditorName().text == names[2] &&
                home.GetComponentsInChildren<LegacyOpeningEditPortrait>().Length == 15,
                "A vacant coach slot must not move the analyst into the coach portrait gallery.");
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningEditPortrait>()[0].GetComponent<Button>());
            yield return null;
            EditorName().text = "Riley";
            press("Apply Staff Identity");
            foreach (var step in Capture("EditedProfile")) yield return step;
            var current = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Original Staff Profile Header");
            var after = recoverySave.Load().Restore().League;
            require(current.Find("name/name").GetComponent<Text>().text == "Riley" &&
                after.StaffRecruitment.CurrentIdentities(day)[1].Name == "Riley" && after.Balance == funds &&
                after.StaffRecruitment.CurrentIdentities(day)[1].Portrait.StartsWith("observers_", StringComparison.Ordinal) &&
                !after.StaffRecruitment.TermsFor(coachId, day).HasValue, "Apply to the selected analyst and reload after dismissal.");
            press("Close Staff Contract Profile");
            yield return null;
            press("Close Staff Center");
            yield return null;
            foreach (var step in InspectStaffVacancy(phase, Role.Coach, true, press, button, snapshot, require))
                yield return step;
        }
    }
}
#endif
