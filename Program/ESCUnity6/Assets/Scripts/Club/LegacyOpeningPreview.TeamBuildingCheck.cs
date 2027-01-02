#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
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
            bool rates = phase is "MobaRate" or "FpsRate";
            var game = phase is "FpsTeam" or "FpsRate" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = rates ? new LegacyOpeningLeague(config, identity, 17729, 38467) :
                new LegacyOpeningLeague(config, identity, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            if (rates)
            {
                source.ManagerTutorial.SetEnabled(false);
                SignTeamProspect(source, config);
                day = new DateTime(2017, 2, 28);
                foreach (var step in RecordTeamLineups(source, day.AddDays(1), require)) yield return step;
                source.TeamRelations.AdvanceThrough(day);
            }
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
            if (rates)
            {
                foreach (var step in InspectAppearanceRates(press, button, Capture, require)) yield return step;
                yield break;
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
            require(home.BlurFacility && backdrop != null && backdrop.isActiveAndEnabled && backdrop.BlurBackground,
                "Blur the office camera, not the manager controls.");
            ClickStandalone(home.transform.Find("Btn_UILast").GetComponent<Button>());
            yield return null;
            require(home.CheckCurrentPage == "Home" && !home.BlurFacility, "Back must leave the graph and restore the office.");
            ClickStandalone(home.transform.Find("Btn_UINext").GetComponent<Button>());
            yield return null;
            require(home.CheckCurrentPage == "Relations", "Forward must reopen the graph.");
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            foreach (var step in Capture("PartyCalendar")) yield return step;
            require(home.CheckCurrentPage == "Calendar" && home.BlurFacility && backdrop.BlurBackground,
                "The date must still open the calendar above a blurred office.");
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            yield return null;
            require(home.CheckCurrentPage == "Relations" && home.CurrentDate == day && league.Balance == balance,
                "Return from the calendar via the lower bar without changing the day or finances.");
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
            var side = GameObject.Find("Relation Sidebar");
            bool SideFor(int index) => side != null && side.activeInHierarchy &&
                side.transform.Find("Title/Relation Member Name").GetComponent<Text>().text ==
                LegacyOpeningCommunicationView.MemberName(players[index]);
            require(SideFor(1), "Open the selected member beside the graph.");
            press("Team Graph Member 0");
            foreach (var step in Capture("Graph")) yield return step;
            require(SideFor(0) && home.GetComponentsInChildren<Text>().Count(t => t.name == "Relation Member Name") == 1,
                "Selecting another node must refresh the same sidebar.");
            var renewal = side.GetComponentsInChildren<Button>().Single(b =>
                b.name == "btnRenewal" && b.transform.parent.name == "contractSelf");
            var details = renewal.GetComponentInParent<ScrollRect>();
            details.StopMovement();
            details.verticalNormalizedPosition = 1;
            Canvas.ForceUpdateCanvases();
            var clip = details.viewport;
            float range = details.content.rect.height - clip.rect.height;
            if (range > 0)
                details.verticalNormalizedPosition = 1 - Mathf.Clamp01(
                    (clip.rect.center.y - clip.InverseTransformPoint(renewal.transform.position).y) / range);
            yield return null;
            var priorContract = league.ContractAt(players[0], day);
            ClickStandalone(renewal);
            foreach (var step in Capture("RelationRenewal")) yield return step;
            if (button("Cancel Player Contract") != null)
                press("Cancel Player Contract");
            else press("Close Contract Market");
            foreach (var step in Capture("RelationReturn")) yield return step;
            require(button("Close Contract Market") == null && SideFor(0) && league.Balance == balance &&
                priorContract.Equals(league.ContractAt(players[0], day)),
                "Returning to the relationship graph must not commit changes to the player's contract.");
            press("Close Relation Sidebar");
            foreach (var step in Capture("RelationClosed")) yield return step;
            require(!side.activeInHierarchy && button("Close Team Relations") != null,
                "Close just the side sheet and leave the focused graph visible.");
            require(button("Team Relation Member 1").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "A graph inspection must preserve the selected relationship after returning from the contract.");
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
                // IsInteractable becomes true before the newly shown OK button has rendered.
                foreach (var step in Capture("SalaryReply" + option)) yield return step;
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
            yield return new WaitForSecondsRealtime(button("Start Team Activity").colors.fadeDuration);
            foreach (var step in Capture("Plan")) yield return step;
            var start = button("Start Team Activity");
            var title = start.transform.parent.parent.Find("UICenter/Title/Text").GetComponent<Text>();
            require(!start.IsInteractable() && start.GetComponentInChildren<Text>().text ==
                LegacyTitleGameSettings.Localize("确定", "Confirm"), "No empty activities. Check the localized action.");
            require(title.preferredWidth + 65 <= ((RectTransform)title.transform.parent).rect.width &&
                title.cachedTextGenerator.characterCountVisible >= title.text.Length,
                "Keep the full activity title on the dark portion of its tab.");
            var plan = (activity: -1, organizer: -1, guests: Array.Empty<int>());
            // Use the largest eligible party so later portraits are exercised on both rosters.
            for (int i = 0; i < model.Activities.Count; i++)
            {
                var item = model.Activities[i];
                if (item.Type != LegacyOpeningCoachOptions.ActivityType.Normal || item.MinMembers < 2) continue;
                for (int j = 0; j < players.Length; j++)
                {
                    int first = players[j].Id;
                    int[] guests = Enumerable.Range(0, players.Length).Where(k => k != j &&
                            model.ParticipantBlock(item.Id, players[k].Id, false, first).Length == 0)
                        .Take(item.MaxMembers - 1).ToArray();
                    if (guests.Length <= plan.guests.Length) continue;
                    if (model.StartBlock(item.Id, new[] { first }.Concat(guests.Select(k => players[k].Id)).ToArray(), day).Length != 0)
                        continue;
                    plan = (i, j, guests);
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
            require(!side.activeInHierarchy, "Choosing an activity alone must not open a player profile.");
            for (int slot = 0; slot < players.Length; slot++)
            {
                var name = button("Team Activity Organizer " + slot).transform.Find("head/nickname").GetComponent<Text>();
                require(!string.IsNullOrWhiteSpace(name.text) &&
                    name.cachedTextGenerator.characterCountVisible >= name.text.Length, "The organizer's name must fit the card.");
            }
            var planner = button("Team Activity Organizer 0").GetComponentInParent<ScrollRect>();
            var summary = planner.content.Find("Summary/Content").GetComponent<Text>();
            bool CanStart() => button("Start Team Activity").IsInteractable();
            void VerifyGuests(int organizer)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    var guest = button("Team Activity Member " + i);
                    var relation = guest.transform.Find("other");
                    bool show = organizer >= 0 && organizer != i;
                    require(relation.gameObject.activeInHierarchy == show, "Only other players display a relationship.");
                    if (!show)
                    {
                        require(!guest.IsInteractable(), "Block self-selection and guests without an organizer.");
                        continue;
                    }
                    int level = (int)model.GetRelation(players[i].Id, players[organizer].Id);
                    var label = relation.Find("relation").GetComponent<Text>();
                    require(label.text == LegacyOpeningTeamActivityCard.RelationName(level) &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        relation.Find("relationBg").GetComponent<Image>().color == LegacyOpeningTeamRelationsView.RelationColor(level),
                        "Each visible relationship must fit and match the graph color for the selected organizer.");
                }
            }
            void SelectGroup()
            {
                Pick("Team Activity Organizer " + plan.organizer);
                require(SideFor(plan.organizer), "Show the organizer beside the planner.");
                foreach (int index in plan.guests)
                {
                    Pick("Team Activity Member " + index);
                    require(SideFor(index), "Each participant must update the same profile while picking the group.");
                }
                planner.StopMovement();
                planner.verticalNormalizedPosition = 0;
            }
            SelectGroup();
            yield return new WaitForSecondsRealtime(button("Start Team Activity").colors.fadeDuration);
            foreach (var step in Capture("Participants")) yield return step;
            require(CanStart() && summary.text.Length > 0, "A complete selection must be ready to confirm.");
            VerifyGuests(plan.organizer);
            int lastPick = plan.guests.Last();
            ClickStandalone(side.GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            yield return null;
            var draftName = home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(input => input.name == "NickNameInput");
            require(!CanStart() && draftName.text == players[lastPick].Draft.PlayerIdentity.Nickname,
                "Edit the selected guest and block booking during the edit.");
            draftName.text = "Ridge57";
            press("Apply Player Identity");
            foreach (var step in Capture("PartyEdited")) yield return step;
            players[lastPick] = league.AllPlayerMembers.Single(m => m.Id == players[lastPick].Id);
            require(SideFor(lastPick) && CanStart() && summary.text.Contains("Ridge57") &&
                button("Team Activity Member " + lastPick).transform.Find("head/nickname").GetComponent<Text>().text == "Ridge57" &&
                planner.verticalNormalizedPosition < .01f && model.ActivePlans.Count == 0,
                "Refresh the unbooked party and its summary in place after the edit.");
            string ready = summary.text;
            details.StopMovement();
            details.verticalNormalizedPosition = 1;
            ClickStandalone(side.GetComponentInChildren<LegacyOpeningPlayerStatus>().transform.Find("content/emotion")
                .GetComponent<Button>());
            yield return null;
            require(!side.activeInHierarchy && !planner.isActiveAndEnabled && button("Team Relation Member " + lastPick)
                .transform.Find("Relation Portrait/select").gameObject.activeInHierarchy, "Open the guest's relationship graph.");
            press("Close Team Relations");
            foreach (var step in Capture("PartyReturn")) yield return step;
            require(!side.activeInHierarchy && CanStart() && summary.text == ready && planner.verticalNormalizedPosition < .01f &&
                button("Team Activity Organizer " + plan.organizer).transform.Find("select").gameObject.activeInHierarchy &&
                plan.guests.All(i => button("Team Activity Member " + i).transform.Find("select").gameObject.activeInHierarchy),
                "Return to the same draft with no automatic profile and the same organizer, guests and scroll position.");
            int replacement = plan.guests[0];
            Pick("Team Activity Organizer " + replacement);
            foreach (var step in Capture("PartyChanged")) yield return step;
            VerifyGuests(replacement);
            require(!CanStart() && summary.text.Length == 0 && !button("Team Activity Member " + replacement)
                .transform.Find("select").gameObject.activeSelf, "Changing the organizer must clear the invitation.");
            press("Close Relation Sidebar");
            yield return null;
            require(!side.activeInHierarchy && button("Team Activity Organizer " + replacement)
                .transform.Find("select").gameObject.activeInHierarchy, "Closing the profile must keep the organizer selected.");
            Pick("Team Activity Organizer " + replacement);
            foreach (var step in Capture("PartyCleared")) yield return step;
            VerifyGuests(-1);
            require(!CanStart() && summary.text.Length == 0 && planner.content.Find("Player2/Locked").gameObject.activeInHierarchy,
                "Deselecting the organizer must restore the participant lock.");
            SelectGroup();
            yield return null;
            foreach (var step in InspectPlannerSections(planner, Pick, button, Capture, require)) yield return step;
            require(ready == summary.text && CanStart() && league.Balance == balance && model.ActivePlans.Count == 0,
                "Changing the presentation must preserve the selection and never book an activity.");
            VerifyGuests(plan.organizer);
            require(SideFor(lastPick), "Keep the last guest visible while confirming the activity.");
            press("Start Team Activity");
            foreach (var step in Capture("Started")) yield return step;
            var loaded = recoverySave.Load().Restore().League;
            var running = loaded.TeamRelations.ActivePlans.Single();
            var ids = new[] { players[plan.organizer].Id }.Concat(plan.guests.Select(i => players[i].Id));
            require(!side.activeInHierarchy && running.Activity.Id == model.Activities[plan.activity].Id && running.MemberIds.SequenceEqual(ids) &&
                loaded.Balance == balance && league.Balance == balance, "Reload organizers and guests without an extra payment.");
            press("Show Team Relations");
            foreach (var step in Capture("Busy")) yield return step;
            var party = new[] { plan.organizer }.Concat(plan.guests).ToArray();
            bool Selected(int index) => button("Team Relation Member " + index)
                .transform.Find("Relation Portrait/select").gameObject.activeInHierarchy;
            for (int slot = 0; slot < party.Length; slot++)
            {
                press("Activity 0 Member " + slot);
                yield return null;
                require(SideFor(party[slot]) && Selected(party[slot]) &&
                    home.GetComponentsInChildren<Text>().Count(t => t.name == "Relation Member Name") == 1,
                    "The organizer and every guest must open their own profile in a single sidebar.");
            }
            foreach (var step in Capture("ActivityGuest")) yield return step;
            int guest = party.Last();
            int guestId = players[guest].Id;
            string lastPortrait = "Activity 0 Member " + (party.Length - 1);
            ClickStandalone(side.GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            foreach (var step in Capture("ActivityEditor")) yield return step;
            var nickname = home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(input => input.name == "NickNameInput");
            require(nickname.text == players[guest].Draft.PlayerIdentity.Nickname && !button(lastPortrait).IsInteractable(),
                "Edit the last guest by player ID and block the activity while editing.");
            nickname.text = "River92";
            press("Apply Player Identity");
            foreach (var step in Capture("ActivityEdited")) yield return step;
            loaded = recoverySave.Load().Restore().League;
            var savedPlan = loaded.TeamRelations.ActivePlans.Single();
            require(side.transform.Find("Title/Relation Member Name").GetComponent<Text>().text == "River92" &&
                button(lastPortrait).transform.Find("nickname").GetComponent<Text>().text == "River92" &&
                loaded.AllPlayerMembers.Single(m => m.Id == guestId).Draft.PlayerIdentity.Nickname == "River92" &&
                savedPlan.Id == running.Id && savedPlan.MemberIds.SequenceEqual(ids) && savedPlan.EndsOn == running.EndsOn &&
                loaded.Balance == balance && league.Balance == balance && home.CurrentDate == day,
                "Refresh and persist the guest's name without changing the booking, time or balance.");
            press("Close Relation Sidebar");
            yield return null;
            require(!side.activeInHierarchy && Selected(guest) && button(lastPortrait).IsInteractable(),
                "Closing the profile must leave the selected guest and the activity available.");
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
            // Settle the isolated reload, never the open profile. Both games use the same pair ledger.
            var end = running.EndsOn;
            int firstId = running.MemberIds[0], secondId = running.MemberIds[1];
            float before = loaded.TeamRelations.RelationValue(firstId, secondId);
            loaded.TeamRelations.AdvanceThrough(end);
            loaded.TeamRelations.AdvanceThrough(end);
            var report = loaded.TeamRelations.Visible(end).Single(item => item.Id == running.Id);
            float delta = (report.Success ? -2f : 2f) * (running.Activity.Effect * 3f + 3f);
            float expected = Mathf.Clamp(before + delta, 0, 75);
            require(loaded.Balance == balance && loaded.TeamRelations.ActivePlans.Count == 0 && report.RelationDelta == delta &&
                report.RelationChanges.Count == running.MemberIds.Count * (running.MemberIds.Count - 1) / 2 &&
                Mathf.Approximately(loaded.TeamRelations.RelationValue(firstId, secondId), expected) &&
                Mathf.Approximately(loaded.TeamRelations.RelationValue(secondId, firstId), expected),
                "Settle every pair once, without charging for a second visit to the completion day.");
            Debug.Log($"Standalone team plan persisted: {phase} activity {running.Activity.Id}, members {running.MemberIds.Count}.");

            foreach (var step in InspectFullRelations(identity, game, press, button, Pick, Capture, require))
                yield return step;
            foreach (var step in InspectTwoTeamConcerns(identity, game, press, button, Pick, Capture, require))
                yield return step;
        }

        private IEnumerable InspectAppearanceRates(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            int current = league.GetMonthLineups(day).Length;
            int previous = league.GetLastMonthLineups(day).Length;
            var reserve = league.Reserves.Single();
            require(current > 0 && previous > 0 && reserve.Contract.IsStarting, "A signed starter stayed on the bench.");
            long cash = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "training").GetComponentInChildren<Button>());
            yield return null;
            bool en = LegacyTitleGameSettings.English;
            foreach (int slot in new[] { 0, 5 })
            {
                string id = "Inspect Trainee " + slot;
                var list = button(id).GetComponentInParent<ScrollRect>();
                list.verticalNormalizedPosition = slot == 0 ? 1 : 0;
                yield return null;
                press(id);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var view = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                string label = slot == 0 ? en ? "Starter" : "首发" : en ? "Reserve" : "替补";
                var target = view.GetComponentsInChildren<Text>().Single(t =>
                    t.text == label && t.TryGetComponent<LegacyOpeningTrainingHint>(out _)).rectTransform;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center))
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject == target.gameObject, "Lineup label must receive the pointer.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture(slot == 0 ? "Starter" : "Reserve")) yield return step;
                var popup = (RectTransform)view.GetComponentInParent<ScrollRect>().transform.Find("Appearance Rate Hint");
                var text = popup.Find("content/content").GetComponent<Text>();
                var lines = text.text.Split('\n');
                var corners = new Vector3[4];
                popup.GetWorldCorners(corners);
                var labelCorners = new Vector3[4];
                target.GetWorldCorners(labelCorners);
                require(corners[1].y < labelCorners[0].y || corners[0].y > labelCorners[1].y,
                    "The popup must leave the current lineup role visible.");
                string Rate(int total) => slot == 0 ? $"100% ({total}/{total})" : $"0% (0/{total})";
                require(popup.gameObject.activeInHierarchy && lines.Length == 3 &&
                    lines[0].Contains("40%") && lines[1].Contains(Rate(current)) && lines[2].Contains(Rate(previous)) &&
                    text.preferredHeight <= text.rectTransform.rect.height + 1 &&
                    !popup.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget) &&
                    corners.All(p => p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height),
                    $"Check monthly starts for {slot} in {current} and {previous} series, with no clipping: {text.text}");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!popup.gameObject.activeSelf, "Leave the roster role to hide the rates.");
            }
            foreach (var step in capture("Closed")) yield return step;
            require(league.Balance == cash && league.Reserves.Single().Id == reserve.Id &&
                !league.TeamRelations.AppearanceDialogues.Any(), "Reading a rate must not affect the roster or trigger a complaint.");
        }

        private static (LegacyOpeningLeague.LeagueMember Member, float[] Skills) SignTeamProspect(
            LegacyOpeningLeague state, LegacyOpeningConfig config)
        {
            var market = state.Recruitment;
            foreach (var candidate in market.Market(state.OpeningDate))
            {
                var draft = candidate.Player;
                if (draft.Growth.TeamClaims.Any(id => config.ContractMarketRules.Claim(id).Type == "MemberAbility"))
                    continue;
                float trained = Math.Min(95, draft.Potential / (float)draft.Abilities.Count);
                var skills = Enumerable.Repeat(trained, draft.Abilities.Count).ToArray();
                var developed = draft.WithTraining(skills, draft.Endurance);
                long demand = config.Contracts.MinimumExpectedSalary(developed, draft.Fans);
                for (int length = 0; length < 4; length++)
                    for (int penalty = 0; penalty < 3; penalty++)
                    {
                        var choice = new LegacyOpeningRecruitment.Choice(0, length, penalty, 0, 0, true);
                        var offer = market.Quote(candidate, state.OpeningDate, choice);
                        if (offer.Accepted && offer.Terms.MonthlySalary <= demand * 0.6f &&
                            market.TrySign(candidate, state.OpeningDate, choice))
                            return (state.Reserves.Single(), skills);
                    }
            }
            throw new InvalidOperationException("No affordable prospect accepted a starting role.");
        }

        private static IEnumerable RecordTeamLineups(LegacyOpeningLeague state, DateTime month, Action<bool, string> require,
            bool recordReplay = false, DateTime? from = null)
        {
            foreach (var date in state.FriendlyFixtures.Select(item => item.Date.Date)
                .Concat(state.RegularFixtures.Select(item => item.Date.Date)).Distinct()
                .Where(day => day < month && (!from.HasValue || day >= from.Value)).OrderBy(day => day))
            {
                state.AdvanceAiMatchesThrough(date);
                if (state.GameType == LegacyOpeningConfig.Game.FPS)
                {
                    var fixture = state.GetScheduledPlayerFixtures(date).First();
                    var (first, second) = state.GetFpsLineups(fixture);
                    int seed = 1729 + date.DayOfYear;
                    const int map = LegacyOpeningLeague.OriginalFpsTrainMapId;
                    var inputFps = state.CreateFpsMatchInput(fixture, first, second, seed, map, null);
                    var simulation = new LegacyFpsMatchSimulation(inputFps);
                    var frame = simulation.Capture();
                    for (int tick = 0; tick < 25000 && !frame.WinnerSide.HasValue; tick++)
                    {
                        simulation.AdvanceTick();
                        if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                            frame = simulation.Capture();
                    }
                    var a = state.GetMatchTeam(fixture.Team1Id);
                    var b = state.GetMatchTeam(fixture.Team2Id);
                    var statistics = LegacyOpeningFpsScorecard.Capture(frame, a, b);
                    require(frame.WinnerSide.HasValue && state.TryRecordFpsMatch(fixture, seed, frame.FirstScore,
                        frame.SecondScore, map, recordReplay ? LegacyOpeningFpsReplay.Capture(inputFps, a, b,
                            simulation.TacticCommands, simulation.ElapsedTicks) : null, statistics), "Record a real FPS final-game lineup.");
                    state.TeamRelations.AdvanceThrough(date);
                    yield return null;
                    continue;
                }
                var draft = state.CreateDueMobaDraft(date, _ => false);
                draft.PassRemainingTurns();
                var random = new System.Random(draft.Fixture.Team2Id);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                var input = draft.CreateMatchInput(1729 + draft.GameNumber);
                LegacyOpeningMobaMatchRunResult? finished = null;
                var match = LegacyMobaNativeRunner.Run(input, result => finished = result);
                while (match.MoveNext()) { }
                require(finished is { } result && result.Statistics != null &&
                    state.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                    "Record the real prior-month lineup.");
                if (recordReplay)
                    state.GetLatestMobaGame(input.Fixture).Replay = new LegacyOpeningMobaReplay(input);
                state.TeamRelations.AdvanceThrough(date);
                yield return null;
            }
        }

        private static LegacyOpeningLeague ReloadTeam(LegacyOpeningLeague source, DateTime date) =>
            JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(JsonUtility.ToJson(source.CaptureCheckpoint(date))).Restore().League;

        private static IEnumerable InspectPlannerSections(ScrollRect scroll, Action<string> pick,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            foreach (var (section, height) in new[] { ("Activities", 540), ("Player1", 214), ("Player2", 230), ("Summary", 163) })
            {
                string id = "Toggle Team Building " + section;
                var bounds = (RectTransform)scroll.content.Find(section);
                var arrow = button(id).transform.Find("Image (1)");
                var group = bounds.GetChild(2).GetComponent<CanvasGroup>();
                void Check(bool open)
                {
                    require(Mathf.Approximately(bounds.sizeDelta.y, open ? height : 36) &&
                        Mathf.Approximately(scroll.content.sizeDelta.y, open ? 1147 : 1147 - height + 36) &&
                        Mathf.Abs(Mathf.DeltaAngle(arrow.localEulerAngles.z, open ? 270 : 0)) < 1 &&
                        group.blocksRaycasts == open && group.interactable == open && group.alpha == (open ? 1 : 0),
                        "Incorrect planner height, arrow or input state for " + section + " open=" + open);
                }
                Check(true);
                pick(id);
                require(!group.blocksRaycasts && bounds.sizeDelta.y > 36, "Disable input during animated folding.");
                for (int frame = 0; frame < 14; frame++) yield return null;
                Check(false);
                if (section == "Activities")
                    foreach (var step in capture("PartyFold")) yield return step;
                pick(id);
                for (int frame = 0; frame < 14; frame++) yield return null;
                Check(true);
            }
            pick("Toggle Team Building Activities");
            yield return null;
            pick("Toggle Team Building Activities");
            for (int frame = 0; frame < 14; frame++) yield return null;
            require(Mathf.Approximately(scroll.content.sizeDelta.y, 1147), "Rapidly reversing a fold must restore the catalog.");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("PartyUnfold")) yield return step;
        }

        private IEnumerable InspectFullRelations(LegacyOpeningLeague.ClubIdentity identity, LegacyOpeningConfig.Game game,
            Action<string> press, Func<string, Button> button, Action<string> pick, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Rich);
            var state = new LegacyOpeningLeague(config, identity, 17729, 1729);
            state.SelectLeague(config.LeagueId);
            state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            state.ConfirmTeam();
            state.ManagerTutorial.SetEnabled(false);
            var day = state.OpeningDate;
            var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            for (int i = state.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                require(state.Recruitment.Market(day).Any(c => state.Recruitment.TrySign(c, day, terms)),
                    "Fill the team from the free market.");
            int last = LegacyOpeningRecruitment.RosterLimit - 1;
            var roster = state.AllPlayerMembers.ToArray();
            var edits = roster.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
            var original = edits[last];
            string nickname = LegacyTitleGameSettings.Localize("深蓝海岸战术分析师九号", "ThunderWolves_2027");
            edits[last] = new LegacyOpeningLeague.PlayerEdit(nickname, original.FirstName, original.LastName,
                original.Nation, original.CustomFigure);
            require(state.ApplyCurrentPlayerEdits(roster, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                "Edit the final reserve through the roster rules.");
            state = ReloadTeam(state, day);
            require(state.AllPlayerMembers.Last().Draft.PlayerIdentity.Nickname == nickname,
                "Retain the long nickname on a full roster after reopening.");
            var primary = home;
            primary.gameObject.SetActive(false);
            // LateUpdate binds the office camera to the active manager home.
            var fixture = home = Instantiate(homePrefab, transform, false);
            fixture.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(fixture.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            foreach (var step in capture("FullRoster")) yield return step;
            var first = button("Team Relation Member 0");
            var list = first.GetComponentInParent<ScrollRect>();
            var graph = button("Team Graph Member 0").GetComponentInParent<ScrollRect>();
            require(list != graph && graph.content.localScale.x == 1 && fixture.GetComponentsInChildren<Button>()
                .Count(b => b.name.StartsWith("Team Graph Member ", StringComparison.Ordinal)) == last + 1,
                "Every player is present in the default graph after loading a full squad.");
            list.horizontalNormalizedPosition = 1;
            yield return null;
            press("Team Relation Member " + last);
            foreach (var step in capture("FullLast")) yield return step;
            var corners = new Vector3[4];
            var labels = graph.GetComponentsInChildren<RectTransform>().Where(t =>
                t.name.StartsWith("Team Relation Label ", StringComparison.Ordinal)).ToArray();
            require(button("Close Relation Sidebar") != null, "Inspect the last player on a ten-person roster.");
            var lastRow = button("Team Relation Member " + last);
            var lastName = lastRow.GetComponentsInChildren<Text>().Single(label => label.name == "nickname");
            var nodeNames = graph.GetComponentsInChildren<Text>().Where(label => label.name == "nickname").ToArray();
            require(lastName.text == nickname && lastName.cachedTextGenerator.characterCountVisible >= nickname.Length &&
                nodeNames.Length == last + 1 && nodeNames.All(label =>
                    label.cachedTextGenerator.characterCountVisible >= label.text.Length),
                "Show the full name on the final roster portrait and every graph node.");
            var nameBounds = nodeNames.Select(label =>
                RectTransformUtility.CalculateRelativeRectTransformBounds(graph.viewport, label.transform)).ToArray();
            require(labels.All(label =>
            {
                var tag = RectTransformUtility.CalculateRelativeRectTransformBounds(graph.viewport, label);
                return !nameBounds.Any(name => name.Intersects(tag));
            }), "A relationship tag must not obscure another player's nickname.");
            require(labels.Length == last && labels.All(label =>
            {
                label.GetWorldCorners(corners);
                return corners.All(corner => graph.viewport.rect.Contains(graph.viewport.InverseTransformPoint(corner)));
            }), "All nine relation labels must fit the initial view of a full roster.");
            require(fixture.BlurFacility && backdrop.isActiveAndEnabled && backdrop.BlurBackground &&
                !fixture.GetComponentsInChildren<RawImage>().Any(i => i.name == "Modal Background"),
                "The full roster must leave both manager navigation bars clear.");
            var focus = button("Team Graph Member " + last);
            var camera = graph.GetComponentInParent<Canvas>().worldCamera;
            Vector2 Center() => RectTransformUtility.WorldToScreenPoint(camera,
                focus.transform.Find("Head/Image").position);
            void Wheel(int delta, float scale)
            {
                var pointer = new PointerEventData(EventSystem.current) { position = Center(), scrollDelta = Vector2.up * delta };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler)
                    == graph.viewport.gameObject && Mathf.Approximately(graph.content.localScale.x, scale),
                    "Zoom the team graph through the visible portrait without moving the roster.");
            }
            Vector2 before = Center();
            Wheel(5, 1.5f);
            foreach (var step in capture("ZoomNear")) yield return step;
            require(Vector2.Distance(before, Center()) < 2 && list.horizontalNormalizedPosition > .98f,
                "Wheel zoom must keep the selected player under the cursor.");
            Wheel(25, 2);
            foreach (var step in capture("ZoomMax")) yield return step;
            Wheel(-25, .8f);
            foreach (var step in capture("ZoomMin")) yield return step;
            var offset = graph.content.anchoredPosition;
            press("Team Graph Member 0");
            foreach (var step in capture("ZoomInspect")) yield return step;
            require(Mathf.Approximately(graph.content.localScale.x, .8f) &&
                Vector2.Distance(offset, graph.content.anchoredPosition) < .1f &&
                button("Team Relation Member " + last).transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "Inspect another node without losing the pan, zoom or roster selection.");
            list.horizontalNormalizedPosition = 0;
            yield return null;
            press("Team Relation Member 0");
            foreach (var step in capture("ZoomReset")) yield return step;
            require(graph.content.localScale.x == 1 && list.horizontalNormalizedPosition < .02f &&
                first.transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "A roster selection restores the normal zoom and brings the correct roster row back into view.");
            press("Add Team Activity 0");
            yield return null;
            pick("Team Activity 0");
            yield return null;
            // Reach the far-right card while a different organizer's sidebar is already visible.
            pick("Team Activity Organizer 0");
            yield return null;
            pick("Team Activity Organizer " + last);
            yield return null;
            require(fixture.GetComponentsInChildren<Text>().Single(t => t.name == "Relation Member Name").text == nickname,
                "The open profile must leave the tenth organizer reachable.");
            pick("Team Activity Member 0");
            var planner = button("Team Activity Member 0").GetComponentInParent<ScrollRect>();
            planner.verticalNormalizedPosition = 0;
            yield return new WaitForSecondsRealtime(button("Start Team Activity").colors.fadeDuration);
            foreach (var step in capture("FullParty")) yield return step;
            require(button("Team Activity Organizer " + last).transform.Find("select").gameObject.activeInHierarchy &&
                !button("Team Activity Member " + last).IsInteractable() &&
                button("Team Activity Member 0").transform.Find("select").gameObject.activeInHierarchy,
                "An organizer in the tenth slot must be able to invite the first player.");
            pick("Toggle Team Building Activities");
            yield return null;
            press("Cancel Team Building");
            yield return null;
            press("Add Team Activity 0");
            yield return null;
            require(Mathf.Approximately(planner.content.sizeDelta.y, 1147) && planner.verticalNormalizedPosition > .99f &&
                !button("Start Team Activity").IsInteractable() && state.TeamRelations.ActivePlans.Count == 0,
                "Reopening mid-animation must restore the catalog and discard the unconfirmed plan.");
            // The second initial activity (6) accepts all relationships and has four seats including its organizer.
            long balance = state.Balance;
            pick("Team Activity 1");
            yield return null;
            pick("Team Activity Organizer " + last);
            yield return null;
            for (int slot = 0; slot < 3; slot++)
            {
                pick("Team Activity Member " + slot);
                yield return null;
            }
            var summary = planner.content.Find("Summary/Content").GetComponent<Text>();
            string originalParty = summary.text;
            bool Picked(int slot) => button("Team Activity Member " + slot).transform.Find("select").gameObject.activeInHierarchy;
            require(button("Start Team Activity").IsInteractable() && button("Team Activity Member 3").IsInteractable() &&
                Picked(0) && Picked(1) && Picked(2) && !Picked(3), "A full group must still allow inspecting eligible players.");
            pick("Team Activity Member 3");
            foreach (var step in capture("FullPartyInspect")) yield return step;
            require(fixture.GetComponentsInChildren<Text>().Single(t => t.name == "Relation Member Name").text ==
                LegacyOpeningCommunicationView.MemberName(roster[3]) && summary.text == originalParty &&
                Picked(0) && Picked(1) && Picked(2) && !Picked(3) && button("Start Team Activity").IsInteractable(),
                "Inspecting a fifth player must not displace a guest or overbook the group.");
            press("Close Relation Sidebar");
            yield return null;
            require(summary.text == originalParty && button("Team Activity Organizer " + last)
                .transform.Find("select").gameObject.activeInHierarchy, "Closing the inspection must preserve the draft.");
            pick("Team Activity Member 0");
            yield return null;
            pick("Team Activity Member 3");
            foreach (var step in capture("FullPartySwap")) yield return step;
            require(!Picked(0) && Picked(1) && Picked(2) && Picked(3) && summary.text != originalParty &&
                button("Start Team Activity").IsInteractable(), "Fill the seat only after explicitly freeing it.");
            press("Cancel Team Building");
            yield return null;
            require(state.TeamRelations.ActivePlans.Count == 0 && state.Balance == balance &&
                button("Close Relation Sidebar") == null, "Cancelling the new group must close the profile and book nothing.");
            press("Close Team Relations");
            yield return null;
            // The opening coach need not unlock activities 11 or 12. Use a separate
            // in-memory booking to exercise the fifth portrait and a long reserve name.
            var full = state.CaptureCheckpoint(day);
            full.teamRelations.plans = new[]
            {
                new LegacyOpeningTeamRelations.PlanEntry
                {
                    id = full.teamRelations.nextId++, activity = 11, startedTicks = day.Ticks,
                    memberIds = new[] { 0, 1, 2, 3, last }.Select(index => roster[index].Id).ToArray()
                }
            };
            fixture.Show(full.Restore().League, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(fixture.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            foreach (var step in capture("FiveParticipants")) yield return step;
            var fifth = button("Activity 0 Member 4").transform.Find("nickname").GetComponent<Text>();
            require(fifth.text == nickname && fifth.cachedTextGenerator.characterCountVisible >= nickname.Length,
                "The fifth participant must fit the card even with the long reserve nickname.");
            press("Activity 0 Member 4");
            foreach (var step in capture("FifthParticipant")) yield return step;
            require(lastRow.transform.Find("Relation Portrait/select").gameObject.activeInHierarchy &&
                fixture.GetComponentsInChildren<Text>().Single(t => t.name == "Relation Member Name").text == nickname,
                "The final portrait must open the tenth squad member, not the fifth.");
            press("Close Relation Sidebar");
            yield return null;
            press("Close Team Relations");
            yield return null;
            fixture.gameObject.SetActive(false);
            Destroy(fixture.gameObject);
            home = primary;
            home.gameObject.SetActive(true);
            yield return null;
        }

        private IEnumerable InspectNaturalConcerns(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // Normal signings, completed matches with statistics, training and a change of starters.
            // Both requests are already present in the career loaded through the title.
            var model = league.TeamRelations;
            var member = league.AllPlayerMembers.Single(m =>
                model.SalaryDialogueFor(m.Id).HasValue &&
                model.LineupDialogueFor(m.Id)?.Kind == LegacyOpeningTeamRelations.Concern.Appearance);
            int id = member.Id;
            var pay = model.SalaryDialogueFor(id).Value;
            var day = home.CurrentDate;
            long cash = league.Balance;
            require(member.Contract.IsStarting && league.Reserves.Contains(member) &&
                league.GetLastMonthLineups(day) is { Length: > 0 } lineups && lineups.All(row => !row.Contains(id)) &&
                league.SalaryOn(member, day) < pay.Salary, "Load an underpaid starter benched for the last month.");
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            yield return null;
            string rowName = "Team Relation Member " + Array.IndexOf(league.AllPlayerMembers.ToArray(), member);
            press(rowName);
            foreach (var frame in capture("Two")) yield return frame;
            const string salary = "Discuss Player Salary Again", lineup = "Discuss Player Lineup Again";
            Button Item(string name) => button(name).transform.parent.parent.GetComponent<Button>();
            bool first = Item(lineup).transform.GetSiblingIndex() < Item(salary).transform.GetSiblingIndex();
            require(first == model.LineupPrecedesSalary(id) && Item(lineup).IsInteractable() && Item(salary).IsInteractable(),
                "Keep both requests clickable and in event order.");
            foreach (string stage in new[] { "Raise", "Decline", "Promise" })
            {
                bool raise = stage == "Raise", promise = stage == "Promise";
                ClickStandalone(Item(raise ? salary : lineup));
                string reply = "Player Dialogue Reply " + (stage == "Decline" ? 1 : 0);
                float timeout = Time.realtimeSinceStartup + 20;
                while (button(reply) == null)
                {
                    require(Time.realtimeSinceStartup < timeout, "Open the selected concern.");
                    yield return null;
                }
                foreach (var frame in capture(stage + "Offer")) yield return frame;
                press(reply);
                timeout = Time.realtimeSinceStartup + 20;
                while (button("Confirm Player Dialogue") == null)
                {
                    require(Time.realtimeSinceStartup < timeout, "Confirm the selected answer.");
                    yield return null;
                }
                foreach (var frame in capture(stage + "Answer")) yield return frame;
                press("Confirm Player Dialogue");
                foreach (var frame in capture(stage + "Back")) yield return frame;
                require(button(rowName).transform.Find("Relation Portrait/select").gameObject.activeInHierarchy &&
                    button(salary) == null && Item(lineup).IsInteractable() == !promise, "Retain the remaining concern and focus.");
                var restored = recoverySave.Load().Restore().League;
                var target = restored.AllPlayerMembers.Single(m => m.Id == id);
                require(restored.SalaryOn(target, day) == pay.Salary && restored.Balance == cash &&
                    !restored.TeamRelations.SalaryConcernOn(id).Active &&
                    restored.TeamRelations.LineupConcernOn(id).Waiting == promise &&
                    restored.TeamRelations.PromisedPlayingTime(id) == promise &&
                    (promise ? !restored.TeamRelations.LineupDialogueFor(id).HasValue :
                        restored.TeamRelations.LineupDialogueFor(id)?.Reopened == !raise),
                    "Reopen the corrected salary without losing or re-answering the separate appearance concern.");
            }
            press("Close Team Relations");
            yield return null;
        }

        private IEnumerable InspectTwoTeamConcerns(LegacyOpeningLeague.ClubIdentity identity, LegacyOpeningConfig.Game game,
            Action<string> press, Func<string, Button> button, Action<string> pick, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            // Like the appearance and salary editor checks, use real final-game lineups and a progressed
            // training snapshot. Neither complaint is injected. This home has no disk save handler.
            const int seed = 17729;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var state = new LegacyOpeningLeague(config, identity, seed, 38467);
            state.SelectLeague(config.LeagueId);
            state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            state.ConfirmTeam();
            state.ManagerTutorial.SetEnabled(false);
            var (prospect, skills) = SignTeamProspect(state, config);
            int id = prospect.Id;
            var model = state.TeamRelations;
            DateTime month = new(2017, 3, 1);
            foreach (var step in RecordTeamLineups(state, month, require)) yield return step;
            model.AdvanceThrough(month.AddDays(-1));
            require(!model.AppearanceDialogues.Any(), "Do not raise next month's complaint a day early.");
            var lineups = state.GetLastMonthLineups(month);
            require(lineups is { Length: > 0 } && lineups.All(slots => slots.Length == 5 && !slots.Contains(id)),
                "Use only the recorded starters of completed series.");
            model.AdvanceThrough(month);
            require(prospect.Contract.IsStarting && model.LineupDialogueFor(id)?.Kind == LegacyOpeningTeamRelations.Concern.Appearance &&
                !model.SalaryConcernOn(id).Active, "The signed starter missed the February finals and objects to playing time first.");
            prospect = state.Reserves.Single();
            state.ReplaceTrainingMember(prospect, prospect.Experience, skills, prospect.Draft.Endurance);
            DateTime due = month;
            while (!model.SalaryConcernOn(id).Active && due < month.AddDays(59))
            {
                due = due.AddDays(1);
                model.AdvanceThrough(due);
            }
            require(model.SalaryConcernOn(id).Active, "The monthly pay check must open a second concern.");
            // Pick a normal success so the extra days (and the untouched salary) are observable.
            DateTime day = Enumerable.Range(0, 10).Select(offset => due.AddDays(offset)).First(start =>
            {
                var draw = new System.Random(unchecked(((seed * 397 ^ 1) * 397 ^ 101) * 397 ^ (int)start.Ticks));
                return draw.NextDouble() < 0.7 && draw.NextDouble() > 0.2;
            });
            model.AdvanceThrough(day);
            state = ReloadTeam(state, day);
            model = state.TeamRelations;
            prospect = state.Reserves.Single();
            var pay = model.SalaryDialogueFor(id).Value;
            require(pay.Day > month && model.LineupPrecedesSalary(id) && model.AppearanceDialogues.Any(item => item.Member.Id == id),
                "Both independently triggered requests must survive a reload.");
            long cash = state.Balance;
            long wage = state.SalaryOn(prospect, day);
            var primary = home;
            primary.gameObject.SetActive(false);
            // LateUpdate binds the office camera to the active manager home.
            var fixture = home = Instantiate(homePrefab, transform, false);
            fixture.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(fixture.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "teamrelationmanager").GetComponentInChildren<Button>());
            yield return null;
            press("Team Relation Member 5");
            foreach (var step in capture("TwoConcerns")) yield return step;
            const string salary = "Discuss Player Salary Again", lineup = "Discuss Player Lineup Again";
            Button Item(string talk) => button(talk).transform.parent.parent.GetComponent<Button>();
            require(Item(lineup).transform.GetSiblingIndex() < Item(salary).transform.GetSiblingIndex() &&
                Item(lineup).IsInteractable() && Item(salary).IsInteractable(), "Choose either issue in original event order.");

            IEnumerable Answer(string talk, int option)
            {
                ClickStandalone(Item(talk));
                string reply = "Player Dialogue Reply " + option;
                float timeout = Time.realtimeSinceStartup + 20;
                while (button(reply) == null)
                {
                    require(Time.realtimeSinceStartup < timeout, "Open the selected concern.");
                    yield return null;
                }
                string issue = talk == salary ? "Salary" : "Lineup";
                foreach (var step in capture("Choose" + issue + option)) yield return step;
                press(reply);
                timeout = Time.realtimeSinceStartup + 20;
                while (button("Confirm Player Dialogue") == null)
                {
                    require(Time.realtimeSinceStartup < timeout, "Finish the selected reply.");
                    yield return null;
                }
                foreach (var step in capture("Answered" + issue + option)) yield return step;
                if (talk == lineup && option == 0)
                {
                    string promise = model.RenewalPromise(prospect, day);
                    var hint = fixture.GetComponentsInChildren<TMPro.TMP_Text>().Single(text =>
                        text.text.StartsWith(promise, StringComparison.Ordinal));
                    require(promise.Contains("%") && promise.Contains(LegacyTitleGameSettings.FormatDate(day.AddDays(60))) &&
                        hint.text.Contains(LegacyTitleGameSettings.Localize("另一项诉求", "Still open")) &&
                        !hint.isTextTruncated && !hint.isTextOverflowing,
                        "Show the promised monthly rate, deadline and other issue without clipping.");
                }
                require(button("Confirm Player Dialogue").GetComponentInChildren<Text>().text ==
                    LegacyTitleGameSettings.Localize("返回队内关系", "Back to relationships"), "Return to the selected member.");
                press("Confirm Player Dialogue");
                yield return null;
                require(button("Team Relation Member 5").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                    "Answering must not move the selection.");
            }

            foreach (var step in Answer(salary, 1)) yield return step;
            require(model.SalaryConcernOn(id).Waiting && !model.TryAnswerSalary(pay, 0) && state.SalaryOn(prospect, day) == wage &&
                Item(lineup).IsInteractable() && model.AppearanceDialogues.Any(item => item.Member.Id == id),
                "Deferring pay consumes only that request and rejects the stale approval.");
            // Book while only pay is waiting. The earlier event can still change the outcome before completion.
            require(model.MediationTopic(id) == LegacyTitleGameSettings.Localize("薪资", "Salary"),
                "An unanswered appearance request does not qualify for mediation.");
            var members = state.AllPlayerMembers.ToArray();
            int organizer = Array.FindIndex(members, player => model.StartBlock(101, new[] { player.Id, id }, day).Length == 0);
            require(organizer >= 0, "Find an eligible organizer for this participant.");
            int leader = members[organizer].Id;
            float distance = model.RelationValue(leader, id);
            press("Show Team Activities");
            yield return null;
            pick("Team Activity " + model.Activities.ToList().FindIndex(activity => activity.Id == 101));
            yield return null;
            pick("Team Activity Organizer " + organizer);
            yield return null;
            pick("Team Activity Member 5");
            yield return null;
            var startButton = button("Start Team Activity");
            var planner = startButton.transform.parent.parent.Find("Scroll View").GetComponent<ScrollRect>();
            require(planner.content.Find("Summary/Content").GetComponent<Text>().text.Contains(model.MediationTopic(id)),
                "The planner must name the first waiting issue.");
            press("Start Team Activity");
            startButton.onClick.Invoke();
            foreach (var step in capture("Mediation")) yield return step;
            string ActivePlanText() => fixture.GetComponentsInChildren<Text>().Single(label => label.name == "Active Team Activity 0").text;
            require(model.ActivePlans.Count == 1 && !model.TryStart(101, new[] { leader, id }, day) && state.Balance == cash &&
                ActivePlanText().Contains(model.MediationTopic(id)), "Show the current mediation topic and block duplicate plans.");
            press("Show Team Relations");
            yield return null;
            press("Activity 0 Member 1");
            yield return null;
            require(fixture.GetComponentsInChildren<Text>().Single(text => text.name == "Relation Member Name").text ==
                LegacyOpeningCommunicationView.MemberName(prospect), "Inspect the player awaiting mediation.");
            press("Close Relation Sidebar");
            yield return null;
            foreach (var step in Answer(lineup, 0)) yield return step;
            foreach (var step in capture("BothWaiting")) yield return step;
            require(!Item(lineup).IsInteractable() && Item(salary).IsInteractable() && model.PromisedPlayingTime(id) &&
                model.MediationTopic(id) == LegacyTitleGameSettings.Localize("出场机会", "Playing time"),
                "Only salary may be reopened while both promises are pending.");
            press("Show Active Team Activities");
            yield return null;
            require(ActivePlanText().Contains(model.MediationTopic(id)), "The pending plan must now show the older concern.");
            press("Show Team Relations");
            yield return null;
            DateTime finish = model.ActivePlans.Single().EndsOn;
            var bothWaiting = ReloadTeam(state, day);
            foreach (var step in Answer(salary, 0)) yield return step;
            foreach (var step in capture("OneConcern")) yield return step;
            require(button(salary) == null && button(lineup) != null && !Item(lineup).IsInteractable() &&
                model.PromisedPlayingTime(id) && state.SalaryOn(prospect, day) == pay.Salary && state.Balance == cash,
                "Resolving pay must leave the separate playing-time promise in place without an early payment.");
            var raised = ReloadTeam(state, day);
            require(raised.TeamRelations.PromisedPlayingTime(id) && !raised.TeamRelations.SalaryConcernOn(id).Active &&
                raised.TeamRelations.Capture().salaryChanges.Count(change => change.memberId == id) == 1 &&
                raised.SalaryOn(raised.Reserves.Single(), day) == pay.Salary && raised.Balance == cash,
                "The remaining issue and the single new contractual wage must survive reload.");
            bothWaiting.TeamRelations.AdvanceThrough(finish);
            bothWaiting.TeamRelations.AdvanceThrough(finish);
            state = ReloadTeam(bothWaiting, finish);
            model = state.TeamRelations;
            var mediation = model.Visible(finish).Single().Mediation;
            require(model.ActivePlans.Count == 0 && mediation.DaysRemaining == 71 && mediation.SalaryReduced == 0 &&
                model.LineupConcernOn(id).Days == 71 && model.SalaryConcernOn(id).Days == 59 &&
                model.SalaryDialogueFor(id)?.Salary == pay.Salary && state.SalaryOn(state.Reserves.Single(), finish) == wage &&
                state.Balance == cash && model.RelationValue(leader, id) == distance,
                "Apply one 12-day extension to the older event only, without changing payroll, cash or pair distance.");
            fixture.gameObject.SetActive(false);
            Destroy(fixture.gameObject);
            home = primary;
            home.gameObject.SetActive(true);
            Debug.Log("Standalone natural dual concerns passed: separate replies, return, mediation and reload.");
        }
    }
}
#endif
