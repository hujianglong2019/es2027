#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Relations = ESportsClub.Club.LegacyOpeningTeamRelations;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectActivityMail(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase == "FpsActivity" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            var types = new[] { Email.TeamBuildResult_Character, Email.TeamBuildResult_Morale, Email.TeamBuildResult_Mood };
            foreach (var type in types)
            {
                source.Settings.SetEmailEnabled(type, true);
                source.Settings.SetEmailAutoConfirmed(type, false);
            }
            source.ConfirmTeam();
            var day = source.OpeningDate;
            var team = source.TeamRelations;
            var ids = source.AllPlayerMembers.Select(m => m.Id).ToArray();
            int target = ids.Skip(1).First(id => (int)team.GetRelation(ids[0], id) >= 0);
            team.Restore(new Relations.Saved
            {
                throughTicks = day.Ticks, nextId = 1,
                players = new[] { new Relations.PlayerEntry
                {
                    memberId = target, emotion = Relations.EmotionState.Calm,
                    concern = game == LegacyOpeningConfig.Game.FPS ? Relations.Concern.Appearance : Relations.Concern.Salary,
                    salaryDemand = game == LegacyOpeningConfig.Game.FPS ? 0 : 10000, waitingUntilTicks = day.AddDays(60).Ticks
                } }
            }, day);
            foreach (int id in new[] { 101, 201, 6 })
            {
                var activity = team.Activities.Single(a => a.Id == id);
                int[] group = id == 101 ? new[] { ids[0], target } : ids
                    .Select(leader => new[] { leader }.Concat(ids.Where(candidate => candidate != leader &&
                        team.ParticipantBlock(id, candidate, false, leader).Length == 0)).Take(activity.MaxMembers).ToArray())
                    .OrderByDescending(m => m.Length).First();
                require(team.TryStart(id, group, day), $"Schedule activity {id}: {team.StartBlock(id, group, day)}");
                day = day.AddDays(activity.Days);
                team.AdvanceThrough(day);
            }
            require(team.Visible(day).Count() == 3, "Complete all three activities.");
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load all three team letters.");
            if (button("Close Mailbox") == null)
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email")
                    .GetComponentInChildren<Button>());
            foreach (var step in Capture("Inbox")) yield return step;
            long balance = league.Balance;
            foreach (var type in types)
            {
                var entry = league.TeamRelations.Visible(day).Single(r => r.EmailType == type);
                string activity = LegacyOpeningCoachView.TeamActivityLabel(entry.Activity.NameKey);
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(g => g.HasMail && g.Row.gameObject.activeInHierarchy && g.Subject.StartsWith(activity + " · "));
                ClickStandalone(group.Row.GetComponent<Button>());
                string stage = type.ToString().Split('_').Last();
                foreach (var step in Capture(stage)) yield return step;
                var content = GameObject.Find("Content_" + type).transform;
                require(group.SenderPortrait != null && group.SenderPortrait == LegacyRosterPortraits.ResolveStaff(league.Secretary.Portrait),
                    "Show the secretary portrait instead of the welcome letter artwork.");
                var confirm = button("Acknowledge Social Mail");
                require(entry.IsRead && !entry.IsAcknowledged && confirm.IsInteractable() &&
                    content.Find("Activity/activity/name").GetComponent<Text>().text == activity &&
                    content.Find("Activity/activity").GetComponent<Image>().sprite != null,
                    $"Show {type} without acknowledging on open.");
                foreach (int index in Enumerable.Range(0, entry.MemberIds.Count))
                {
                    var item = content.Find((index == 0 ? "Initiator" : "Joiner") + "/Person/Activity Member " + index);
                    require(item.GetComponentsInChildren<Text>().Any(t => t.text == entry.MemberNames[index]),
                        "Render each saved participant.");
                    if (type != Email.TeamBuildResult_Morale) continue;
                    var delta = entry.MoraleChanges.Single(c => c.MemberId == entry.MemberIds[index]);
                    require(item.Find("Text").GetComponent<Text>().text == Relations.MoraleName(delta.Before) &&
                        item.Find("Text (1)").GetComponent<Text>().text == Relations.MoraleName(delta.After) &&
                        item.Find("Morale change").GetComponent<Text>().text.StartsWith(delta.Amount.ToString("+0.##;-0.##;0")),
                        "Each member keeps the morale values recorded at completion.");
                }
                if (type == Email.TeamBuildResult_Mood)
                {
                    var label = content.Find("Trend/Trend/stats").GetComponent<Text>();
                    var outcome = entry.Mediation;
                    require(!string.IsNullOrWhiteSpace(label.text) &&
                        (outcome.SalaryReduced <= 0 || label.text.Contains(outcome.SalaryReduced.ToString("N0"))) &&
                        (outcome.DaysRemaining <= 0 || label.text.Contains(outcome.DaysRemaining.ToString())),
                        "Show the actual mediation outcome.");
                    Debug.Log($"Activity outcome: success={entry.Success}, resolved={outcome.GreatSuccess}, angry={outcome.MadeAngry}, " +
                        $"salary={outcome.SalaryReduced}, days={outcome.DaysRemaining}");
                }
                if (type == Email.TeamBuildResult_Character)
                    require(content.Find("Trend/Mean relationship change").GetComponent<Text>().text.Length > 0,
                        "Show mean change after applying relationship limits.");
                var scroll = content.GetComponentInParent<ScrollRect>();
                scroll.OnScroll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { scrollDelta = new Vector2(0, -120) });
                foreach (var step in Capture(stage + "Members")) yield return step;
                var last = (RectTransform)content.Find("Joiner/Person/Activity Member " + (entry.MemberIds.Count - 1));
                var bottom = scroll.viewport.InverseTransformPoint(last.TransformPoint(last.rect.min));
                require(bottom.y >= scroll.viewport.rect.yMin - 1, "Scroll all participants into view.");
                foreach (int index in new[] { 0, entry.MemberIds.Count - 1 })
                {
                    var item = content.Find((index == 0 ? "Initiator" : "Joiner") + "/Person/Activity Member " + index);
                    var head = type == Email.TeamBuildResult_Morale ? item.Find("member") : item;
                    ScrollTo((RectTransform)head);
                    yield return null;
                    float offset = scroll.verticalNormalizedPosition;
                    ClickStandalone(head.GetComponent<Button>());
                    yield return null;
                    var person = league.AllPlayerMembers.Single(m => m.Id == entry.MemberIds[index]);
                    require(content.gameObject.activeInHierarchy && !entry.IsAcknowledged &&
                        home.GetComponentsInChildren<Text>().Single(t => t.name == "Letter Member Name").text ==
                            LegacyOpeningCommunicationView.MemberName(person) &&
                        Mathf.Abs(scroll.verticalNormalizedPosition - offset) < .005f,
                        "Inspect the organizer and the last participant without changing the team result.");
                    foreach (var step in Capture(stage + (index == 0 ? "First" : "Last"))) yield return step;
                    if (index != 0 && type == Email.TeamBuildResult_Morale)
                        foreach (var step in InspectMailMemberLeague("Close Letter Sidebar", press, button, Capture, require,
                                     stage + "League")) yield return step;
                }
                float back = scroll.verticalNormalizedPosition;
                press("Close Letter Sidebar");
                yield return null;
                require(Mathf.Abs(scroll.verticalNormalizedPosition - back) < .005f &&
                    button("Close Letter Sidebar") == null && confirm.IsInteractable() && !entry.IsAcknowledged,
                    "Closing the player retains the same unconfirmed activity.");
                foreach (var step in Capture(stage + "Back")) yield return step;
                press("Acknowledge Social Mail");
                foreach (var step in Capture(stage + "Confirmed")) yield return step;
                var saved = recoverySave.Load().Restore().League;
                var receipt = saved.TeamRelations.Visible(day).Single(r => r.Id == entry.Id);
                require(receipt.IsRead && receipt.IsAcknowledged && !button("Acknowledged Activity Mail").IsInteractable() &&
                    saved.Balance == balance && receipt.MemberIds.SequenceEqual(entry.MemberIds),
                    "Persist confirmation without repeating rewards or charging the team.");
            }
            require(!league.TeamRelations.HasPending, "Finish activity mail with no pending receipts.");
            press("Close Mailbox");
            foreach (var step in Capture("Closed")) yield return step;
            require(GameObject.Find("Team Building Letter") == null, "Closing the inbox hides the activity sheet.");

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
        }
    }
}
#endif
