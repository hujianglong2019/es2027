#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectPlayerEditor(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsIdentity";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = source.OpeningDate;
            var checkpoint = source.CaptureCheckpoint(day);
            checkpoint.rosterIdentities = null;
            var path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load pre-editor roster.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            TMP_InputField Field(string name) => home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMP_InputField>().Single(input => input.name == name);
            void Edit() => ClickStandalone(home.GetComponentInChildren<LegacyOpeningPlayerDetail>()
                .GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            LegacyStarterRoster.Identity Player(int slot) => league.AllPlayerMembers.ElementAt(slot).Draft.PlayerIdentity;
            var before = league.AllPlayerMembers.ToArray();
            long funds = league.Balance;
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "training");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Training")) yield return step;
            press("Inspect Trainee 0");
            yield return null;
            Edit();
            foreach (var step in Capture("Editor")) yield return step;
            require(!button("Previous Player Identities").IsInteractable() &&
                !button("Next Player Identities").IsInteractable(), "The opening team fits on one page.");
            Field("NickNameInput").text = "Discard";
            press("Edit Player Slot 1");
            yield return null;
            press("Cancel Player Identity");
            yield return null;
            require(league.AllPlayerMembers.SequenceEqual(before) && league.CaptureRosterIdentities().Length == 0,
                "Cancel all staged changes.");
            Edit();
            yield return new WaitForSecondsRealtime(.25f);
            require(Field("NickNameInput").text == Player(0).Nickname, "Focus the original player after cancellation.");
            Field("NickNameInput").text = "ACE721";
            var faces = home.GetComponentsInChildren<LegacyOpeningEditPortrait>();
            require(faces.Length == 23, "Load the complete player portrait gallery.");
            ClickStandalone(faces[2].GetComponent<Button>());
            foreach (var step in Capture("Portrait")) yield return step;
            press("Edit Player Slot 1");
            yield return null;
            Field("FirstNameInput").text = "Kai";
            Field("LastNameInput").text = "Lin";
            var nationality = home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<Dropdown>().Single(item => item.name == "NationDropdown");
            nationality.value = (nationality.value + 1) % nationality.options.Count;
            press("Edit Player Slot 0");
            foreach (var step in Capture("Return")) yield return step;
            require(Field("NickNameInput").text == "ACE721", "Keep the draft while switching people.");
            press("Apply Player Identity");
            foreach (var step in Capture("Applied")) yield return step;
            require(Player(0).Nickname == "ACE721" && Player(0).CustomFigure == "11.png" && Player(1).Name == "Lin Kai" &&
                Player(1).Nation != before[1].Draft.PlayerIdentity.Nation &&
                home.GetComponentsInChildren<Text>().Single(item => item.name == "Training Member Name").text == "ACE721",
                "Refresh the selected profile and applied edits.");
            press(fps ? "Open FPS Map Research" : "Open MOBA Skill Research");
            foreach (var step in Capture("Research")) yield return step;
            Edit();
            foreach (var step in Capture("ResearchEditor")) yield return step;
            press("Edit Player Slot 2");
            yield return null;
            Field("NickNameInput").text = "Sky83";
            press("Apply Player Identity");
            foreach (var step in Capture("ResearchApplied")) yield return step;
            require(Player(2).Nickname == "Sky83" && league.Balance == funds, "Edit from the research sidebar without fees.");
            var loaded = recoverySave.Load().Restore().League;
            require(loaded.CaptureRosterIdentities().Length == 3 && loaded.Balance == funds &&
                loaded.AllPlayerMembers.Select(m => m.Draft.PlayerIdentity).SequenceEqual(
                    league.AllPlayerMembers.Select(m => m.Draft.PlayerIdentity)) &&
                loaded.AllPlayerMembers.Select(m => m.Id).SequenceEqual(before.Select(m => m.Id)),
                "Reload identities by player ID without changing starters or reserves.");
            press(fps ? "Leave FPS Research" : "Close MOBA Research");
            foreach (var step in Capture("Back")) yield return step;

            // The same sidebar is usable while the training plan remains open.
            var course = league.Training.PlansOn(day)[0];
            var coach = league.CoachesOn(day).First().Staff;
            var roster = league.AllPlayerMembers.ToArray();
            int slot = Array.FindIndex(roster, m => league.Training.StartBlockWithCoach(m.Id, course.Id, coach.Id, day).Length == 0);
            require(slot >= 0, "Expected a player with enough stamina and XP for the first training plan.");
            var trainee = roster[slot];
            var control = button("Add Training Plan " + slot);
            var list = control.GetComponentInParent<ScrollRect>();
            if (slot >= 3) list.verticalNormalizedPosition = 0;
            yield return null;
            press("Add Training Plan " + slot);
            foreach (var step in Capture("Plan")) yield return step;
            press("Choose Training Card 0");
            foreach (var step in Capture("Choice")) yield return step;
            var scroll = button("Choose Training Card 0").GetComponentInParent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            press("Choose Training Coach 0");
            foreach (var step in Capture("Coach")) yield return step;
            Edit();
            yield return new WaitForSecondsRealtime(.25f);
            Field("NickNameInput").text = "Rook88";
            press("Apply Player Identity");
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in Capture("Summary")) yield return step;
            var planner = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Original Training Planner");
            var captions = planner.GetComponentsInChildren<Text>();
            require(captions.Any(t => t.name == "nickName" && t.text == "Rook88") &&
                captions.Any(t => t.text.Contains("Rook88") && t.text.Contains(coach.Name)) &&
                button("Confirm Training Selection").IsInteractable() && scroll.verticalNormalizedPosition < .03f,
                "Keep the selected coach and plan, refresh both the heading and the summary.");
            press("Confirm Training Selection");
            foreach (var step in Capture("Progress")) yield return step;
            var continuing = recoverySave.Load().Restore().League;
            var active = continuing.Training.GetActive(trainee.Id);
            var current = continuing.AllPlayerMembers.Single(m => m.Id == trainee.Id);
            require(active?.PlanId == course.Id && active.CoachId == coach.Id &&
                current.Draft.PlayerIdentity.Nickname == "Rook88" && current.Draft.Endurance ==
                    trainee.Draft.Endurance - course.EnduranceCost && current.Experience == trainee.Experience - course.ExperienceCost,
                "Training and renamed player must reload together, with the cost deducted once.");

            press("Close Club Training");
            yield return null;
            ClickStandalone(home.transform.Find("Team/Button").GetComponent<Button>());
            yield return null;
            press("Team Member " + slot);
            foreach (var step in Capture("Lineup")) yield return step;
            Edit();
            foreach (var step in Capture("LineupEditor")) yield return step;
            require(Field("NickNameInput").text == "Rook88" && !button("Close Team Member").IsInteractable(),
                "Open the player from the club sheet and block controls behind the editor.");
            Field("NickNameInput").text = "Star99";
            press("Apply Player Identity");
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in Capture("LineupEdited")) yield return step;
            var sheet = home.GetComponentInChildren<LegacyTeamInitView>();
            require(sheet.transform.Find("Team Member Profile/Title/Text").GetComponent<Text>().text == "Star99" &&
                button("Close Team Member").IsInteractable(), "Update the selected member after editing.");
            press("Close Team Member");
            foreach (var step in Capture("LineupBack")) yield return step;
            var after = recoverySave.Load().Restore().League;
            require(button("Team Member " + slot).GetComponentsInChildren<Text>().Any(text => text.text == "Star99") &&
                after.Training.GetActive(trainee.Id)?.PlanId == course.Id &&
                after.AllPlayerMembers.Single(m => m.Id == trainee.Id).Draft.PlayerIdentity.Nickname == "Star99" &&
                after.Balance == funds, "Return to the same club with the updated name and ongoing plan.");
        }
    }
}
#endif
