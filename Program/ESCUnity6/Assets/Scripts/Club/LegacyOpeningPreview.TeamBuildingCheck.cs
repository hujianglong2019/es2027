#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal void PrepareSalaryRequest(int id, long requested, DateTime day)
        {
            salaryConcerns[id] = new SalaryConcern
            {
                memberId = id, demand = requested, complainedTicks = day.Ticks, cooldownTicks = day.Ticks
            };
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectTeamBuilding(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase == "FpsTeam" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            void Pick(string id)
            {
                Canvas.ForceUpdateCanvases();
                var graphic = (RectTransform)button(id).transform;
                var scroll = graphic.GetComponentInParent<ScrollRect>();
                if (scroll != null && scroll.vertical && scroll.viewport != null)
                {
                    var point = graphic.TransformPoint(graphic.rect.center);
                    var viewport = scroll.viewport;
                    float available = scroll.content.rect.height - viewport.rect.height;
                    if (available > 0 && !viewport.rect.Contains(viewport.InverseTransformPoint(point)))
                    {
                        float fromTop = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(point).y;
                        scroll.StopMovement();
                        scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((fromTop - viewport.rect.height / 2) / available);
                        Canvas.ForceUpdateCanvases();
                    }
                }
                press(id);
            }
            var model = league.TeamRelations;
            var players = league.AllPlayerMembers.ToArray();
            long balance = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            foreach (var step in Capture("Relations")) yield return step;
            var mood = button("Toggle Player Salary Emotion");
            require(mood != null && mood.transform.Find("Title/Image").GetComponent<Image>().sprite != null,
                "Display the emotion strip even before a salary or lineup dispute.");
            var arrow = mood.transform.Find("Image (1)");
            var prior = arrow.localRotation;
            press("Toggle Player Salary Emotion");
            foreach (var step in Capture("Fold")) yield return step;
            require(arrow.localRotation != prior, "Folding must also move the arrow.");
            press("Team Relation Member 1");
            foreach (var step in Capture("Focus")) yield return step;
            require(arrow.localRotation == prior &&
                button("Team Relation Member 1").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "Selecting another teammate must also reset the emotion panel.");
            press("Team Graph Member 0");
            foreach (var step in Capture("Graph")) yield return step;
            require(button("Team Relation Member 0").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "Graph selections must update the roster.");
            // Stage an unresolved demand in the isolated QA club; both answers come from actual controls.
            var player = players[2];
            long salary = league.SalaryOn(player, day);
            model.PrepareSalaryRequest(player.Id, salary + 1000, day);
            press("Team Relation Member 2");
            foreach (var step in Capture("Salary")) yield return step;
            require(button("Discuss Player Salary Again")?.IsInteractable() == true,
                "A pay dispute must be actionable under the player's mood.");
            press("Toggle Player Salary Emotion");
            yield return null;
            require(button("Discuss Player Salary Again") == null, "A folded event is not clickable.");
            press("Toggle Player Salary Emotion");
            yield return null;
            foreach (int option in new[] { 1, 0 })
            {
                press("Discuss Player Salary Again");
                string reply = "Player Dialogue Reply " + option;
                float timeout = Time.realtimeSinceStartup + 20;
                while (button(reply)?.IsInteractable() != true)
                {
                    require(Time.realtimeSinceStartup < timeout, "Opening the salary conversation.");
                    yield return null;
                }
                foreach (var step in Capture("Discuss" + option)) yield return step;
                press(reply);
                timeout = Time.realtimeSinceStartup + 20;
                while (button("Confirm Player Dialogue")?.IsInteractable() != true)
                {
                    require(Time.realtimeSinceStartup < timeout, "Waiting for the player's salary response.");
                    yield return null;
                }
                press("Confirm Player Dialogue");
                foreach (var step in Capture(option == 1 ? "Waiting" : "Resolved")) yield return step;
                var restored = recoverySave.Load().Restore().League;
                var restoredPlayer = restored.AllPlayerMembers.Single(m => m.Id == player.Id);
                var claim = restored.TeamRelations.SalaryConcernOn(player.Id);
                require(restored.Balance == balance && (option == 1
                    ? claim.Active && claim.Waiting && restored.SalaryOn(restoredPlayer, day) == salary &&
                        button("Discuss Player Salary Again")?.IsInteractable() == true
                    : !claim.Active && restored.SalaryOn(restoredPlayer, day) == salary + 1000 &&
                        button("Discuss Player Salary Again") == null && button("Toggle Player Salary Emotion") != null),
                    "Postponement and a later raise must persist without paying wages early.");
            }
            Debug.Log($"Standalone team salary persisted: {phase} {salary} to {league.SalaryOn(player, day)}.");
            press("Add Team Activity 0");
            foreach (var step in Capture("Plan")) yield return step;
            require(!button("Start Team Activity").IsInteractable(), "No empty activities.");
            var plan = (activity: -1, organizer: -1, guests: Array.Empty<int>());
            for (int i = 0; i < model.Activities.Count && plan.activity < 0; i++)
            {
                var item = model.Activities[i];
                if (item.MinMembers < 2) continue;
                for (int j = 0; j < players.Length; j++)
                {
                    int first = players[j].Id;
                    int[] guests = Enumerable.Range(0, players.Length).Where(k => k != j &&
                            model.ParticipantBlock(item.Id, players[k].Id, false, first).Length == 0)
                        .Take(item.MinMembers - 1).ToArray();
                    if (model.StartBlock(item.Id, new[] { first }.Concat(guests.Select(k => players[k].Id)).ToArray(), day).Length != 0)
                        continue;
                    plan = (i, j, guests);
                    break;
                }
            }
            require(plan.activity >= 0, "No eligible team activity.");
            if (model.Activities.Count > 3)
            {
                press("Next Team Activities");
                foreach (var step in Capture("Next")) yield return step;
                press("Previous Team Activities");
                yield return null;
            }
            for (int i = 0; i < plan.activity / 3; i++)
            {
                press("Next Team Activities");
                yield return null;
            }
            Pick("Team Activity " + plan.activity % 3);
            foreach (var step in Capture("Organizer")) yield return step;
            for (int slot = 0; slot < players.Length; slot++)
            {
                var name = button("Team Activity Organizer " + slot).transform.Find("head/nickname").GetComponent<Text>();
                require(!string.IsNullOrWhiteSpace(name.text) &&
                    name.cachedTextGenerator.characterCountVisible >= name.text.Length, "The organizer's name must fit the card.");
            }
            Pick("Team Activity Organizer " + plan.organizer);
            yield return null;
            foreach (int index in plan.guests)
            {
                Pick("Team Activity Member " + index);
                yield return null;
            }
            foreach (var step in Capture("Participants")) yield return step;
            press("Start Team Activity");
            foreach (var step in Capture("Started")) yield return step;
            var loaded = recoverySave.Load().Restore().League;
            var running = loaded.TeamRelations.ActivePlans.Single();
            var ids = new[] { players[plan.organizer].Id }.Concat(plan.guests.Select(i => players[i].Id));
            require(running.Activity.Id == model.Activities[plan.activity].Id && running.MemberIds.SequenceEqual(ids) &&
                loaded.Balance == balance && league.Balance == balance, "Reload organizers and guests without an extra payment.");
            press("Show Team Relations");
            foreach (var step in Capture("Busy")) yield return step;
            press("Activity 0 Member 1");
            yield return null;
            require(button("Team Relation Member " + plan.guests[0]).transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "The activity participant must focus the same person in the graph.");
            press("Add Team Activity 1");
            yield return null;
            Pick("Team Activity 0");
            foreach (var step in Capture("Blocked")) yield return step;
            require(button("Team Activity Organizer " + plan.organizer)?.IsInteractable() == false, "Block a busy organizer.");
            press("Cancel Team Building");
            yield return null;
            press("Close Team Relations");
            yield return null;
            require(button("Close Team Relations") == null && league.TeamRelations.ActivePlans.Count == 1, "Cancel without adding a second activity.");
            Debug.Log($"Standalone team plan persisted: {phase} activity {running.Activity.Id}, members {running.MemberIds.Count}.");
        }
    }
}
#endif
