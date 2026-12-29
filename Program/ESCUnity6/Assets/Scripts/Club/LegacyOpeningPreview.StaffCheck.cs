#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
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

        private IEnumerator InspectStaffCenter(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase == "FpsStaff" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ManagerTutorial.SetEnabled(false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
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
                var header = content.Find("Original Staff Profile Header");
                var summary = content.Find("Original Staff Contract Summary/contractSelf");
                var terms = model.TermsFor(edited[index].StaffId, day).Value;
                require(Center().activeInHierarchy && header.Find("name/name").GetComponent<Text>().text == names[index] &&
                    header.Find("gameType").GetComponent<Image>().sprite.name == league.GameType.ToString() &&
                    summary.Find("salaryUnitl").GetComponent<Text>().cachedTextGenerator.lineCount >= 2,
                    "Staff sidebar must preserve the roster and show the current name, game and terms.");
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
                press("Close Staff Contract");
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
                    press("Close Staff Contract Profile");
                    yield return null;
                    int[] players = scouting.OpponentsOn(day).SelectMany(team => team.Members).Select(p => p.Id)
                        .Where(id => scouting.InvestigateRival(id, day, analyst)).Take(LegacyOpeningScouting.Capacity).ToArray();
                    require(players.Length == 3, "Seed three real investigations for the profile.");
                    OpenCard(false);
                    yield return null;
                    press("Staff Analyst Tasks");
                    foreach (var step in Capture("Investigations")) yield return step;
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
        }
    }
}
#endif
