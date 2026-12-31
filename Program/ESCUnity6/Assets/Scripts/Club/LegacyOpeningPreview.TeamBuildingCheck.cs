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
            {
                press("Cancel Player Contract");
                yield return null;
            }
            press("Close Contract Market");
            foreach (var step in Capture("RelationReturn")) yield return step;
            require(SideFor(0) && league.Balance == balance && priorContract.Equals(league.ContractAt(players[0], day)),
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
            foreach (var step in Capture("Plan")) yield return step;
            require(!button("Start Team Activity").IsInteractable(), "No empty activities.");
            var plan = (activity: -1, organizer: -1, guests: Array.Empty<int>());
            for (int i = 0; i < model.Activities.Count && plan.activity < 0; i++)
            {
                var item = model.Activities[i];
                if (item.Type != LegacyOpeningCoachOptions.ActivityType.Normal || item.MinMembers < 2) continue;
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

            foreach (var step in InspectFullRelations(identity, game, press, button, Capture, require))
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

        private IEnumerable InspectFullRelations(LegacyOpeningLeague.ClubIdentity identity, LegacyOpeningConfig.Game game,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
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
            state = ReloadTeam(state, day);
            int last = LegacyOpeningRecruitment.RosterLimit - 1;
            home.gameObject.SetActive(false);
            var fixture = Instantiate(homePrefab, transform, false);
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
            require(labels.Length == last && labels.All(label =>
            {
                label.GetWorldCorners(corners);
                return corners.All(corner => graph.viewport.rect.Contains(graph.viewport.InverseTransformPoint(corner)));
            }), "All nine relation labels must fit the initial view of a full roster.");
            require(fixture.GetComponentsInChildren<RawImage>().Any(i => i.name == "Modal Background" &&
                i.texture is RenderTexture texture && texture.IsCreated()), "Blur the office behind the team graph.");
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
            press("Close Team Relations");
            yield return null;
            fixture.gameObject.SetActive(false);
            Destroy(fixture.gameObject);
            home.gameObject.SetActive(true);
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
            home.gameObject.SetActive(false);
            var fixture = Instantiate(homePrefab, transform, false);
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
            home.gameObject.SetActive(true);
            Debug.Log("Standalone natural dual concerns passed: separate replies, return, mediation and reload.");
        }
    }
}
#endif
