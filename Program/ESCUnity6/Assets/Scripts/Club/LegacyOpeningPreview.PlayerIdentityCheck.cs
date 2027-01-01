#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable CheckMarketRelationships(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, string prefix)
        {
            var top = button("Relationship Roster 0").transform;
            var panel = top.GetComponentInParent<ScrollRect>().transform.parent.parent;
            var layer = panel.parent.parent;
            var pan = panel.Find("Relation/Scroll View").GetComponent<ScrollRect>();
            Transform Node(int i) => pan.content.Find("Relationship Graph/Relationship Player " + i);
            bool Selected(int i) => Node(i).Find("Head/Image (1)").gameObject.activeSelf;
            var team = league.AllPlayerMembers.ToArray();
            long cash = league.Balance;
            int points = league.CupPoints;
            string before = JsonUtility.ToJson(league.TeamRelations.Capture());
            require(top.parent.Cast<Transform>().Count(t => t.gameObject.activeSelf) == team.Length + 1 &&
                Selected(0) && layer.Find("Relationship Candidate Profile").gameObject.activeInHierarchy,
                "Keep the candidate in its own slot before every starter and reserve.");
            void CheckLabels()
            {
                foreach (int i in Enumerable.Range(0, team.Length + 1))
                {
                    var caption = Node(i).Find("Relation/Text").GetComponent<Text>();
                    require(caption.isActiveAndEnabled && caption.text.Length > 0 &&
                        caption.cachedTextGenerator.characterCountVisible >= caption.text.Length &&
                        caption.cachedTextGenerator.lineCount == 1, "Render every relationship label: " + i + " " + caption.text);
                }
            }
            var mood = button("Toggle Relationship Mood").transform;
            var events = mood.parent.Find("Items");
            void CheckMood(int index)
            {
                var caption = mood.Find("Title/Text").GetComponent<Text>();
                var icon = mood.Find("Title/Image").GetComponent<Image>();
                var state = index == 0
                    ? (Mood: LegacyOpeningTeamRelations.EmotionState.Calm, Discontent: false, Angry: false)
                    : league.GetPlayerCardEmotion(team[index - 1].Id);
                require(icon.sprite != null && icon.sprite == LegacyOpeningPlayerCardArt.EmotionIcon(
                        state.Mood, state.Discontent, state.Angry) &&
                    caption.text == (state.Angry || state.Discontent
                        ? LegacyOpeningTeamRelations.ConcernStatus(state.Angry, false)
                        : LegacyOpeningTeamRelations.MoodName(state.Mood)) &&
                    caption.cachedTextGenerator.characterCountVisible >= caption.text.Length &&
                    !events.GetComponentsInChildren<Button>().Any(b => b.IsInteractable()) &&
                    (index != 0 || !events.Cast<Transform>().Any(t => t.gameObject.activeSelf)),
                    "Keep the focused player's mood and disallow negotiations from a pre-signing preview.");
            }
            CheckLabels();
            CheckMood(0);
            var locks = panel.Find("Activity/Items").Cast<Transform>()
                .Select(t => t.Find("Empty/Add").GetComponent<Button>()).ToArray();
            require(locks.Length == 4 && locks.All(b => b.isActiveAndEnabled && !b.IsInteractable() &&
                b.GetComponent<Image>().sprite.name == "lock2"), "No team activities before signing.");
            press("Relationship Roster 1");
            foreach (var step in capture(prefix + "ClubMember")) yield return step;
            CheckLabels();
            CheckMood(1);
            if (team.Length == LegacyOpeningRecruitment.RosterLimit)
            {
                bool expanded = events.gameObject.activeSelf;
                press("Toggle Relationship Mood");
                yield return null;
                require(events.gameObject.activeSelf != expanded, "Fold the mood panel without changing focus.");
                press("Toggle Relationship Mood");
                yield return null;
                require(events.gameObject.activeSelf == expanded && Selected(1), "Restore the same mood panel.");
            }
            var side = layer.Find("Relationship Club Profile");
            require(side.gameObject.activeInHierarchy && Selected(1) && !Selected(0) &&
                side.Find("Title/Text").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(team[0]),
                "Inspect the teammate and centre the map from the roster.");
            IEnumerable InspectMemberPool(int slot, int centre, string stage)
            {
                if (league.GameType != LegacyOpeningConfig.Game.MOBA) yield break;
                var member = team[slot - 1];
                var detail = side.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                var scroll = detail.GetComponentInParent<ScrollRect>();
                var zoom = pan.content.localScale;
                var position = pan.content.anchoredPosition;
                ClickStandalone(detail.TutorialAbilityTab);
                yield return null;
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 0;
                yield return null;
                var more = detail.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn").GetComponent<Button>();
                var offset = scroll.content.anchoredPosition;
                ClickStandalone(more);
                yield return null;
                var pool = layer.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
                require(pool != null && !pool.transform.Find("Select").gameObject.activeSelf &&
                    !more.IsInteractable() && !button("Relationship Player " + centre).IsInteractable() &&
                    !button("Close Candidate Relationships").IsInteractable(), "Only the teammate's read-only hero pool accepts clicks.");
                var hero = pool.GetComponentsInChildren<LegacyOpeningMobaPickCard>().Where(c => c.HeroId > 0).ElementAt(1);
                ClickStandalone(hero.GetComponentInChildren<Button>());
                foreach (var step in capture(prefix + stage)) yield return step;
                var title = pool.transform.Find("Original Member Hero Pool/MemberText").GetComponent<Text>();
                var name = member.Draft.PlayerIdentity.Nickname;
                require(title.text == LegacyTitleGameSettings.Localize(name + "的英雄池", name + "'s hero pool") &&
                    title.cachedTextGenerator.characterCountVisible >= title.text.Length && hero.transform.Find("select").gameObject.activeSelf &&
                    int.Parse(hero.transform.Find("Exp").GetComponent<Text>().text) == league.Communication.HeroUnderstanding(member.Id, hero.HeroId),
                    "Show the inspected teammate's name, selected hero and actual knowledge.");
                ClickStandalone(pool.transform.Find("btnOK").GetComponent<Button>());
                yield return null;
                require(!pool.isActiveAndEnabled && more.IsInteractable() && !detail.TutorialAbilityTab.IsInteractable() &&
                    Vector2.Distance(offset, scroll.content.anchoredPosition) < 1 && Selected(centre) &&
                    pan.content.localScale == zoom && Vector2.Distance(position, pan.content.anchoredPosition) < 1,
                    "Restore the teammate's ability tab, scroll position and relationship map.");
            }
            press("Relationship Roster 0");
            foreach (var step in capture(prefix + "Candidate")) yield return step;
            if (team.Length == LegacyOpeningRecruitment.RosterLimit)
            {
                var strip = top.GetComponentInParent<ScrollRect>();
                void Wheel(Transform pivot, int delta)
                {
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(null, pivot.position),
                        scrollDelta = Vector2.up * delta
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    require(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer,
                        ExecuteEvents.scrollHandler) != null, "Wheel must reach the relationship page.");
                }
                // The original horizontal ScrollRect advances on positive vertical wheel ticks.
                Wheel(button("Relationship Roster 1").transform.Find("Head"), 14);
                yield return null;
                require(strip.horizontalNormalizedPosition > .98f, "Reach the last reserve with the wheel.");
                press("Relationship Roster " + team.Length);
                foreach (var step in capture(prefix + "Last")) yield return step;
                CheckLabels();
                CheckMood(team.Length);
                require(Selected(team.Length) && side.Find("Title/Text").GetComponent<Text>().text ==
                    LegacyOpeningCommunicationView.MemberName(team.Last()), "Focus the last reserve and open his profile.");
                Wheel(Node(team.Length), 5);
                foreach (var step in capture(prefix + "Zoom")) yield return step;
                require(Mathf.Approximately(pan.content.localScale.x, 1.5f), "Zoom from the centre portrait.");
                press("Relationship Player " + team.Length);
                yield return null;
                require(Mathf.Approximately(pan.content.localScale.x, 1.5f) && Selected(team.Length),
                    "Inspecting a portrait must not reset zoom.");
                foreach (var step in InspectMemberPool(team.Length, team.Length, "ReservePool")) yield return step;
                Wheel(button("Relationship Roster 9").transform.Find("Head"), -14);
                yield return null;
                press("Relationship Roster 0");
                yield return null;
                require(Selected(0) && Mathf.Approximately(pan.content.localScale.x, 1),
                    "Switch back to the candidate and reset zoom.");
            }
            var origin = pan.content.anchoredPosition;
            press("Relationship Player 2");
            foreach (var step in capture(prefix + "Inspect")) yield return step;
            CheckMood(0);
            require(Selected(0) && !Selected(2) && side.gameObject.activeInHierarchy &&
                side.Find("Title/Text").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(team[1]) &&
                (pan.content.anchoredPosition - origin).sqrMagnitude < 1, "Inspect from the map without recentering it.");
            foreach (var step in InspectMemberPool(2, 0, "MemberPool")) yield return step;
            press("Relationship Player 0");
            yield return null;
            require(layer.Find("Relationship Candidate Profile").gameObject.activeInHierarchy &&
                !side.gameObject.activeInHierarchy && cash == league.Balance && points == league.CupPoints &&
                before == JsonUtility.ToJson(league.TeamRelations.Capture()), "Return to the unmodified candidate.");
        }

        private IEnumerator InspectPlayerEditor(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase is "FpsIdentity" or "FpsDeparture" or "FpsTraining";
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
            if (phase == "TwoCoaches")
            {
                var file = Path.Combine(Application.dataPath, "..", "Samples", "TwoCoaches.json");
                (source, day) = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(File.ReadAllText(file)).Restore();
                source.ManagerTutorial.SetEnabled(false);
                checkpoint = source.CaptureCheckpoint(day);
            }
            else
                checkpoint.rosterIdentities = null;
            if (phase == "AdvicePriority")
                PrepareAdvicePriority(checkpoint.teamRelations, source, day);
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
            if (phase == "AdvicePriority")
            {
                foreach (var step in InspectAdvicePriority(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaDeparture" or "FpsDeparture")
            {
                var release = InspectPlayerDeparture(press, button, Capture, require);
                while (release.MoveNext()) yield return release.Current;
                yield break;
            }
            var before = league.AllPlayerMembers.ToArray();
            long funds = league.Balance;
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "training");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Training")) yield return step;
            if (phase == "TwoCoaches")
            {
                foreach (var step in InspectTwoCoaches(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaTraining" or "FpsTraining")
            {
                foreach (var step in InspectTrainingReport(fps, Capture, require)) yield return step;
                foreach (var step in InspectTrainingProfile(fps, press, button, Capture, require)) yield return step;
                require(league.Balance == funds && league.AllPlayerMembers.SequenceEqual(before) &&
                    before.All(m => league.Training.GetActive(m.Id) == null), "Reading abilities must be free.");
                foreach (var step in InspectSharedTraining(source, press, button, Capture, require)) yield return step;
                yield break;
            }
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
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            press("Inspect Planned Trainee");
            foreach (var step in Capture("TraineeAgain")) yield return step;
            require(button("Close Staff Contract Profile") == null && button("Close Training Sidebar") != null,
                "Clicking the trainee in the planner must replace the coach's profile.");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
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
            var teamPage = home.transform.Find("Club Team Home/UITeam");
            var teamList = button("Team Member 0").GetComponentInParent<ScrollRect>();
            var beforeProfile = ((RectTransform)teamPage).anchoredPosition;
            require(home.BlurFacility && beforeProfile.x < 0 && beforeProfile.y < 0, "Team home position and facility blur.");
            float beforeCoach = teamList.verticalNormalizedPosition;
            press("Team Coach 0");
            foreach (var step in Capture("CoachSide")) yield return step;
            var profile = button("Close Staff Contract Profile").transform.parent;
            var rosterCorners = new Vector3[4];
            var sideCorners = new Vector3[4];
            ((RectTransform)teamPage).GetWorldCorners(rosterCorners);
            ((RectTransform)profile).GetWorldCorners(sideCorners);
            require(rosterCorners[2].x < sideCorners[0].x, "Coach profile obscures the standings or calendar.");
            press("Close Staff Contract Profile");
            yield return null;
            teamList = button("Team Member 0").GetComponentInParent<ScrollRect>();
            require(Vector2.Distance(((RectTransform)teamPage).anchoredPosition, beforeProfile) < .01f &&
                Mathf.Abs(beforeCoach - teamList.verticalNormalizedPosition) < .01f, "Restore roster after coach.");
            var second = button("Team Member 1").transform.Find("person");
            var mood = second.Find("Emotion").GetComponent<Button>();
            var morale = second.Find("Morale").GetComponent<Image>();
            var teamLayer = teamPage.parent;
            IEnumerable InspectEndurance(Transform bar, LegacyStarterRoster.Starter player, string stage, Button row = null)
            {
                var area = (RectTransform)bar;
                Canvas.ForceUpdateCanvases();
                var cursor = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(area.GetComponentInParent<Canvas>().worldCamera,
                        area.TransformPoint(area.rect.center))
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(cursor, hits);
                require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(bar) &&
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, cursor, ExecuteEvents.pointerEnterHandler) == bar.gameObject,
                    "The visible endurance bar must receive pointer entry on " + stage);
                if (row != null)
                    require(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == row.gameObject &&
                        ExecuteEvents.GetEventHandler<IScrollHandler>(hits[0].gameObject) == teamList.gameObject,
                        "The stamina readout must preserve selection and roster scrolling.");
                foreach (var frame in Capture(stage)) yield return frame;
                var tip = GameObject.Find("Player Endurance Hint");
                string value = LegacyTitleGameSettings.Localize("耐力", "Endurance") +
                    $"({player.Endurance}/{player.Growth.Endurance})";
                require(tip != null && tip.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    tip.GetComponentsInChildren<Text>().Any(t => t.text == value &&
                        t.cachedTextGenerator.characterCountVisible >= value.Length),
                    "Display the current endurance and capacity on " + stage);
                var corners = new Vector3[4];
                ((RectTransform)tip.transform).GetWorldCorners(corners);
                var parent = (RectTransform)tip.transform.parent;
                require(corners.All(corner => parent.rect.Contains(parent.InverseTransformPoint(corner))) &&
                    corners.All(corner => corner.x >= 0 && corner.y >= 0 && corner.x <= Screen.width && corner.y <= Screen.height) &&
                    tip.GetComponentInParent<Mask>() == null && tip.GetComponentInParent<RectMask2D>() == null,
                    "Display the entire endurance hint outside the scrolling mask.");
                ExecuteEvents.Execute(bar.gameObject, cursor, ExecuteEvents.pointerExitHandler);
                require(!tip.activeSelf, "Close endurance on pointer exit.");
            }
            foreach (var frame in InspectEndurance(second.Find("Endurance"), roster[1].Draft,
                "TeamEndurance", button("Team Member 1"))) yield return frame;
            foreach (var target in new[] { mood.transform, morale.transform })
            {
                Canvas.ForceUpdateCanvases();
                var camera = target.GetComponentInParent<Canvas>().worldCamera;
                var cursor = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(camera, target.position)
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(cursor, hits);
                require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target), "Blocked " + target.name);
                ExecuteEvents.Execute(target.gameObject, cursor, ExecuteEvents.pointerEnterHandler);
                bool isMood = target == mood.transform;
                foreach (var step in Capture(isMood ? "Mood" : "Morale")) yield return step;
                var tip = teamLayer.Find(isMood ? "Team Mood Hint" : "Team Morale Hint");
                require(tip.gameObject.activeInHierarchy &&
                    tip.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget) &&
                    tip.GetComponentsInChildren<Text>().All(label => string.IsNullOrEmpty(label.text) ||
                        label.cachedTextGenerator.characterCountVisible > 0), "Readable non-blocking " + target.name);
                if (isMood)
                    require(tip.Find("Title/Image").GetComponent<Image>().sprite == mood.image.sprite,
                        "Show the actual mood icon.");
                else
                    require(tip.Find("Self/CurrentMoraleValue/Value").GetComponent<Text>().text ==
                        league.TeamRelations.GetMorale(roster[1].Id).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                        "Show actual morale including endurance.");
                ExecuteEvents.Execute(target.gameObject, cursor, ExecuteEvents.pointerExitHandler);
                require(!tip.gameObject.activeSelf, "Hide the hint on pointer exit.");
            }
            ClickStandalone(mood);
            foreach (var step in Capture("MoodMember")) yield return step;
            require(button("Team Relation Member 1").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "Focus the second player directly from the roster mood icon.");
            press("Close Team Relations");
            foreach (var step in Capture("MoodBack")) yield return step;
            require(button("Team Member 1") != null && button("Close Team Member") == null, "Return to the roster.");
            press("Team Member " + slot);
            foreach (var step in Capture("Lineup")) yield return step;
            var stamina = FindObjectsByType<LegacyTeamMoodTarget>(FindObjectsSortMode.None)
                .Single(t => t.name == "Endurance Range" && t.Show != null);
            foreach (var frame in InspectEndurance(stamina.transform, league.AllPlayerMembers.ElementAt(slot).Draft, "MemberEndurance"))
                yield return frame;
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
            int alternate = slot == 0 ? 1 : 0;
            ClickStandalone(button("Team Member " + alternate));
            foreach (var step in Capture("LineupSwitch")) yield return step;
            require(sheet.ProfileMemberId == roster[alternate].Id &&
                sheet.transform.Find("Team Member Profile/Title/Text").GetComponent<Text>().text == Player(alternate).Nickname,
                "Switch the open profile by clicking the active roster.");
            foreach (var step in InspectMemberLeague(sheet, roster[alternate].Id, false, press, button, Capture, require))
                yield return step;
            ClickStandalone(button("Team Member " + slot));
            yield return null;
            require(sheet.ProfileMemberId == trainee.Id &&
                sheet.transform.Find("Team Member Profile/Title/Text").GetComponent<Text>().text == "Star99",
                "Return to the edited player without closing the sidebar.");
            foreach (var step in InspectMemberLeague(sheet, trainee.Id, true, press, button, Capture, require))
                yield return step;
            press("Close Team Member");
            foreach (var step in Capture("LineupBack")) yield return step;
            var after = recoverySave.Load().Restore().League;
            require(button("Team Member " + slot).GetComponentsInChildren<Text>().Any(text => text.text == "Star99") &&
                after.Training.GetActive(trainee.Id)?.PlanId == course.Id &&
                after.AllPlayerMembers.Single(m => m.Id == trainee.Id).Draft.PlayerIdentity.Nickname == "Star99" &&
                after.Balance == funds, "Return to the same club with the updated name and ongoing plan.");

            press("Team Open Transfers");
            foreach (var step in Capture("TeamMarket")) yield return step;
            require(button("Open Listed Transfers") != null && button("Close Contract Market") == null,
                "The team page recruits from the free market.");
            press("Dismiss Free Market");
            yield return null;
            press("Team Open Calendar");
            foreach (var step in Capture("TeamCalendar")) yield return step;
            require(home.transform.Find("Club Schedule/Schedule Panel/Days").childCount == 42,
                "The club schedule must include the complete six-week grid.");
            press("Close Schedule");
            foreach (var step in Capture("TeamReturn")) yield return step;
            require(button("Team Open Transfers") != null && button("Team Open Calendar") != null &&
                button("Team Member " + slot).GetComponentsInChildren<Text>().Any(text => text.text == "Star99"),
                "Return to the same club and preserve the edited roster.");

            var nextMatch = teamPage.Find("Home/NextMatch/Item");
            var nextName = nextMatch.Find("t2/clubicon/name").GetComponent<Text>();
            var fixture = Enumerable.Range(0, (league.GetCalendarEndDate(day) - day).Days + 1)
                .SelectMany(offset => league.GetScheduledPlayerFixtures(day.AddDays(offset))).First();
            require(nextMatch.gameObject.activeInHierarchy &&
                !nextMatch.Find("t1/clubicon/name").GetComponent<Text>().raycastTarget,
                "Keep the current club inert and link only the next opponent.");
            foreach (var step in InspectClubLink(nextName, fixture.Team2Id, press, button, Capture, require, "NextOpponent"))
                yield return step;
            require(button("Team Open Calendar") != null && home.CurrentDate == day &&
                button("Team Member " + slot).GetComponentsInChildren<Text>().Any(text => text.text == "Star99"),
                "The next opponent must return to the same edited roster.");
            string move = button("Next Club Team").IsInteractable() ? "Next Club Team" : "Previous Club Team";
            string back = move == "Next Club Team" ? "Previous Club Team" : "Next Club Team";
            press(move);
            foreach (var step in Capture("RivalTeam")) yield return step;
            var firstRow = button("Team Member 0");
            var rivalList = firstRow.GetComponentInParent<ScrollRect>();
            string Nick(int i) => button("Team Member " + i).transform.Find("person/nickname").GetComponent<Text>().text;
            string rivalName = Nick(0);
            var opponent = league.Teams.Where(t => t.Id != league.PlayerTeam.Id)
                .SelectMany(t => t.Members).Single(m => m.Draft.PlayerIdentity.Nickname == rivalName);
            var knowledge = league.Scouting.GetSpectatorReport(opponent.Id, day);
            var hidden = new LegacyOpeningScouting.Report(.3f, .299f, 0, 0);
            var threshold = new LegacyOpeningScouting.Report(.5f, .1f, 0, 0);
            var condition = firstRow.transform.Find("person/Endurance");
            require(!hidden.CanViewEndurance && threshold.CanViewEndurance && !threshold.CanViewRelations &&
                condition.Find("endurance").gameObject.activeInHierarchy == knowledge.CanViewEndurance &&
                condition.Find("enduranceUnknown").gameObject.activeInHierarchy != knowledge.CanViewEndurance &&
                !knowledge.FullKnowledge, "The stamina threshold is 30% of total knowledge, before rounding.");
            require((condition.GetComponent<LegacyTeamMoodTarget>()?.Show != null) == knowledge.CanViewEndurance,
                "The opponent's endurance tooltip must obey the scouting threshold.");
            var market = league.ContractMarket;
            bool followed = market.IsFollowed(opponent.Id);
            press("Team Member 0");
            foreach (var step in Capture("RivalProfile")) yield return step;
            Transform Side() => home.transform.Find("Club Team Home/Team Rival Profile/Rival Team Member");
            var side = Side();
            require(firstRow == button("Team Member 0") && side != null &&
                side.Find("Title/Listed Name").GetComponent<Text>().text == rivalName &&
                button("Close Scouting") == null && button("Edit Rival Member").IsInteractable() &&
                side.GetComponentsInChildren<Text>().Any(t => t.text == LegacyTitleGameSettings.Localize("合同未知", "Unknown contract")) &&
                button("Open Listed Player Relationships").IsInteractable() == knowledge.CanViewRelations,
                "Keep the rival roster and mask the contract according to the scouting report.");
            require(button("Review Rival Offer").IsInteractable(), "The fixture includes a direct offer.");
            press("Review Rival Offer");
            foreach (var step in Capture("RivalQuote")) yield return step;
            require(!button("Close Rival Member").IsInteractable() &&
                button("Dismiss Contract Market").IsInteractable(), "Open the quote over the team's current member.");
            press("Dismiss Contract Market");
            yield return null;
            require(Side() == side && button("Edit Rival Member").IsInteractable() &&
                button("Close Free Market") == null && league.Balance == funds,
                "Dismissing a quote must return to this same rival without charges.");
            press("Follow Rival Member");
            yield return null;
            require(market.IsFollowed(opponent.Id) != followed &&
                recoverySave.Load().Restore().League.ContractMarket.IsFollowed(opponent.Id) != followed,
                "Follow this opponent and save it immediately.");
            press("Follow Rival Member");
            yield return null;
            if (knowledge.CanViewRelations)
            {
                press("Open Listed Player Relationships");
                foreach (var step in Capture("RivalRelations")) yield return step;
                foreach (var step in CheckMarketRelationships(press, button, Capture, require, "RivalRelation")) yield return step;
                press("Close Candidate Relationships");
                yield return null;
            }
            press("Scout Listed Profile");
            foreach (var step in Capture("RivalScout")) yield return step;
            require(!button("Close Rival Member").IsInteractable(), "Block the side panel while assigning an analyst.");
            press("Close Scout Search");
            yield return null;
            var rivalScroll = side.Find("Free Agent Information/Scroll View").GetComponent<ScrollRect>();
            rivalScroll.verticalNormalizedPosition = 0;
            foreach (var step in Capture("RivalBottom")) yield return step;
            press("Close Rival Member");
            foreach (var step in Capture("RivalBack")) yield return step;
            require(firstRow == button("Team Member 0") && Nick(0) == rivalName && button("Close Rival Member") == null &&
                button("Team Open Transfers") == null && market.IsFollowed(opponent.Id) == followed,
                "Return to the same rival without opening a scouting list.");
            rivalList.verticalNormalizedPosition = 0;
            yield return null;
            int bottom = rivalList.content.childCount - 1;
            string lastName = Nick(bottom);
            press("Team Member " + bottom);
            foreach (var step in Capture("RivalReserve")) yield return step;
            require(Side().Find("Title/Listed Name").GetComponent<Text>().text == lastName &&
                rivalList.verticalNormalizedPosition < .01f, "Inspect a reserve at the bottom without resetting the list.");
            var reserve = league.GetMatchTeam(opponent.TeamId).Members[bottom];
            press("Edit Rival Member");
            foreach (var step in Capture("RivalEditor")) yield return step;
            require(Field("NickNameInput").text == lastName && !button("Close Rival Member").IsInteractable(),
                "Start on the selected rival reserve.");
            Field("NickNameInput").text = "CancelMe";
            press("Cancel Player Identity");
            yield return null;
            require(Nick(bottom) == lastName && button("Close Rival Member").IsInteractable(),
                "Cancellation must not affect the opponent.");
            press("Edit Rival Member");
            yield return new WaitForSecondsRealtime(.25f);
            Field("NickNameInput").text = "Away711";
            var rivalFaces = home.GetComponentsInChildren<LegacyOpeningEditPortrait>();
            ClickStandalone(rivalFaces[3].GetComponent<Button>());
            foreach (var step in Capture("RivalPortrait")) yield return step;
            press("Apply Player Identity");
            foreach (var step in Capture("RivalEdited")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            var renamed = restored.GetMatchTeam(opponent.TeamId).Members[bottom];
            require(Nick(bottom) == "Away711" && Side().Find("Title/Listed Name").GetComponent<Text>().text == "Away711" &&
                button("Team Member " + bottom).GetComponentInParent<ScrollRect>().verticalNormalizedPosition < .01f &&
                renamed.Id == reserve.Id && renamed.Draft.PlayerIdentity.Nickname == "Away711" &&
                !string.IsNullOrEmpty(renamed.Draft.PlayerIdentity.CustomFigure) &&
                restored.AllPlayerMembers.Single(m => m.Id == trainee.Id).Draft.PlayerIdentity.Nickname == "Star99" &&
                restored.Scouting.GetSpectatorReport(opponent.Id, day).Knowledge == knowledge.Knowledge,
                "Persist rival identity and focus without changing scouting or the managed team.");
            press(back);
            yield return null;
            require(button("Team Open Transfers") != null && button("Close Rival Member") == null &&
                recoverySave.Load().Restore().League.Balance == funds,
                "Switch clubs and dismiss the rival without changing funds.");
            CheckEditedTransfer(source, require);
        }

        private IEnumerable InspectMemberLeague(LegacyTeamInitView sheet, int memberId, bool inspectPages,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var schedule = league.GetActiveRegularFixtures(day);
            int division = league.GetEnrolledLeagueId(day);
            var link = button("Open Team Member League");
            var name = link.GetComponent<TMP_Text>();
            var profile = link.GetComponentInParent<ScrollRect>();
            var team = button("Team Member 0").GetComponentInParent<ScrollRect>();
            var close = button("Close Team Member");
            long balance = league.Balance;
            ScrollTo(name.rectTransform);
            yield return null;
            float sideY = profile.verticalNormalizedPosition, listY = team.verticalNormalizedPosition;
            require(sheet.ProfileMemberId == memberId && link.IsInteractable() && name.raycastTarget &&
                name.text == league.GetDomesticLeagueName(division) && !name.isTextTruncated && !name.canvasRenderer.cull,
                "Link the selected player's current league name.");
            ClickStandalone(link);
            foreach (var step in capture(inspectPages ? "MemberLeague" : "MemberLeagueSwitch")) yield return step;
            var shade = sheet.transform.Find("Player League Details");
            var frame = shade.Find("Player Competition");
            var page = frame.Find("League Standings");
            var first = schedule[0].Date;
            string split = $"{first.Year}, S{(first.Month <= 6 ? 1 : 2)}";
            var viewport = team.viewport;
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(viewport.GetComponentInParent<Canvas>().worldCamera,
                    viewport.TransformPoint(viewport.rect.center))
            }, hits);
            require(!link.IsInteractable() && !close.IsInteractable() && hits.Count > 0 &&
                hits[0].gameObject.transform.IsChildOf(shade) && schedule[0].SeasonId % 1000 == division &&
                frame.Find("UICenter/Title/Player League Title").GetComponent<Text>().text ==
                    league.LeagueOptions.Single(option => option.Id == division).Abbreviation &&
                page.Find("Home/Name/cpDate").GetComponent<Text>().text.StartsWith(split) &&
                button("Round Pregame") == null && button("Round Report") == null,
                "Open the active split once and keep the underlying profile and roster blocked.");
            if (inspectPages)
            {
                foreach (string tab in new[] { "Schedule", "Stat", "About", "Home" })
                {
                    press("Competition " + tab);
                    yield return null;
                    require(page.Find(tab).gameObject.activeInHierarchy, "Open the member's league " + tab + " page.");
                }
            }
            press("Close Team Member League");
            yield return null;
            require(link.IsInteractable() && close.IsInteractable() && button("Close Team Member League") == null &&
                sheet.ProfileMemberId == memberId && Mathf.Abs(sideY - profile.verticalNormalizedPosition) < .01f &&
                Mathf.Abs(listY - team.verticalNormalizedPosition) < .01f && league.Balance == balance && home.CurrentDate == day,
                "Restore the same team and player positions without advancing or settling anything.");
            if (inspectPages)
                foreach (var step in capture("MemberLeagueReturn")) yield return step;
        }

        private static void CheckEditedTransfer(LegacyOpeningLeague source, Action<bool, string> require)
        {
            // Keep the original auction open during the edit. Use a fresh league, away from the player's save.
            var day = source.OpeningDate;
            var market = source.ContractMarket;
            var listing = market.Listings(day).First(row => market.FeeFor(row, day).Cash <= source.Balance);
            var roster = listing.Seller.Members;
            int index = Array.FindIndex(roster.ToArray(), m => m.Id == listing.Player.Id);
            var edits = roster.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
            var old = edits[index];
            edits[index] = new LegacyOpeningLeague.PlayerEdit("Move522", old.FirstName, old.LastName, old.Nation, old.CustomFigure);
            long cash = source.Balance;
            long price = market.FeeFor(listing, day).Cash;
            int points = market.CupPointsFor(listing, day);
            require(source.ApplyCurrentPlayerEdits(roster, edits, out _, listing.Seller.Id) ==
                LegacyOpeningLeague.PlayerEditRejection.None, "Edit a listed reserve.");
            var quote = market.FindOffer(listing.Seller.Id, listing.Player.Id, day);
            require(quote != null && quote.Player.Draft.PlayerIdentity.Nickname == "Move522" &&
                market.FeeFor(quote, day).Cash == price && market.CupPointsFor(quote, day) == points,
                "Editing a listed player must refresh the existing quote without repricing.");
            source.EarnCupPoints(points);
            require(market.TryBuy(quote, day) && !market.TryBuy(quote, day), "Charge the edited player only once.");
            var saved = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            var loaded = saved.Restore().League;
            foreach (var state in new[] { source, loaded })
                require(state.AllPlayerMembers.Single(m => m.Id == listing.Player.Id).Draft.PlayerIdentity.Nickname == "Move522" &&
                    state.GetMatchTeam(listing.Seller.Id).Members.All(m => m.Id != listing.Player.Id &&
                        m.Draft.PlayerIdentity.Nickname != "Move522") &&
                    state.Balance == cash - price && state.CupPoints == 0,
                    "The edit follows a transferred member, not the replacement, before and after reload.");

            var signed = loaded.AllPlayerMembers.ToArray();
            int slot = Array.FindIndex(signed, m => m.Id == listing.Player.Id);
            var next = signed.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
            next[slot] = new LegacyOpeningLeague.PlayerEdit("Home522", old.FirstName, old.LastName, old.Nation, old.CustomFigure);
            require(loaded.ApplyCurrentPlayerEdits(signed, next, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                "Edit the same signing a second time.");
            var second = loaded.CaptureCheckpoint(day);
            require(second.Restore().League.AllPlayerMembers.Single(m => m.Id == listing.Player.Id)
                .Draft.PlayerIdentity.Nickname == "Home522" &&
                second.financeLedger.entries.Any(row => row.title == "购买选手 · Move522"),
                "A later rename cannot rewrite the old receipt.");
            int rowIndex = Array.FindIndex(saved.financeLedger.entries, row => row.title == "购买选手 · Move522");
            saved.financeLedger.entries[rowIndex].title = "购买选手 · Incorrect";
            bool rejected = false;
            try { saved.Restore(); }
            catch (InvalidDataException) { rejected = true; }
            require(rejected, "A mismatched receipt must still fail ledger validation.");

            // Before the receipt field existed, purchases were always logged under the original name.
            saved.contractMarket[0].receiptName = null;
            saved.contractMarket[0].hasReceiptName = false;
            saved.financeLedger.entries[rowIndex].title = "购买选手 · " + old.Nickname;
            require(saved.Restore().League.Balance == cash - price, "Load the original purchase journal format.");
        }
    }
}
#endif
