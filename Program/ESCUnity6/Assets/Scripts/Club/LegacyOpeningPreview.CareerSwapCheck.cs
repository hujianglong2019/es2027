#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static IEnumerable ScrollReceiptToEnd(ScrollRect scroll, Action<bool, string> require, bool toTop = false)
        {
            var viewport = scroll.viewport;
            var point = RectTransformUtility.WorldToScreenPoint(null, viewport.TransformPoint(viewport.rect.center));
            for (int i = 0; i < 100 && (toTop ? scroll.verticalNormalizedPosition < .99f : scroll.verticalNormalizedPosition > .01f); i++)
            {
                var pointer = new PointerEventData(EventSystem.current) { position = point, scrollDelta = (toTop ? Vector2.up : Vector2.down) * 3 };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 &&
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler) == scroll.gameObject,
                    "The visible career list must receive wheel events.");
                yield return null;
            }
            scroll.StopMovement();
            require(toTop ? scroll.verticalNormalizedPosition >= .99f : scroll.verticalNormalizedPosition <= .01f,
                "Could not reach the end of the career list.");
        }

        private IEnumerable WaitForCareerReceipt(LegacyPlayerCareer career, string prefix,
            Func<int, float> reward, Action<bool, string> require)
        {
            var bars = GetComponentsInChildren<LegacyPlayerCareerExperienceBar>();
            int count = prefix == "Match Reward" ? 5 : career.TeamMembers().Count();
            require(bars.Length == count, $"Missing a {prefix} receipt row.");
            float deadline = Time.realtimeSinceStartup + 12;
            while (bars.Any(bar => bar.enabled))
            {
                require(Time.realtimeSinceStartup < deadline, $"The {prefix} bar did not settle.");
                yield return null;
            }
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (int id in career.TeamMembers().Take(count))
            {
                var panel = bars.Single(bar => bar.transform.parent.name == $"Player Career {prefix} {id}").transform;
                var result = career.MemberProgress(id, reward(id));
                bool LeveledUp() => result.Level > career.SettledMemberLevel(id);
                void CheckText(string path, string expected)
                {
                    var text = panel.Find(path).GetComponent<Text>();
                    require(text.isActiveAndEnabled && text.text == expected &&
                        text.cachedTextGenerator.characterCountVisible >= expected.Length,
                        $"Unreadable {prefix} {id} {path} ({text.text}, expected {expected}).");
                }
                CheckText("Level", $"Lv.{result.Level}");
                CheckText("EXP/Text", "EXP");
                CheckText("EXP/ExpText", $"+{Mathf.FloorToInt(reward(id))}");
                var arrow = panel.Find("EXP/LevelUp");
                require(arrow.gameObject.activeInHierarchy == LeveledUp() && arrow.localScale.x > 0 &&
                    panel.parent.GetComponent<CanvasGroup>().alpha >= .999f, "Show the promotion only on a level gain.");
                float Width(string part) => ((RectTransform)panel.Find("EXP/ProgressBg/" + part)).rect.width;
                float filled = Width("Base") + Width("Add");
                require(Mathf.Abs(filled - 476 * result.Experience / LegacyPlayerCareer.ExperienceForLevel(result.Level)) < .1f &&
                    (!LeveledUp() || Width("Base") < .01f), $"Incorrect {prefix} experience remaining for {id}: {filled}.");
                if (panel.Find("Hero").gameObject.activeInHierarchy)
                {
                    int hero = prefix == "Training Receipt" ? career.TrainedHero.id :
                        prefix == "Ladder Receipt" ? career.PendingLadderResult.Value.hero : career.PracticeRewardHero;
                    CheckText("Hero/Specific/Hero/Level", LegacyPlayerCareerResearchView.MasteryName(career.PlayerHeroMastery(hero)));
                }
            }
        }

        private IEnumerable CheckLiveReceipt(LegacyPlayerCareer career, Func<string, string> snapshot,
            Action<bool, string> require)
        {
            var screen = GameObject.Find("Original Player Career Match Result").transform;
            var scroll = screen.Find("Content").GetComponent<ScrollRect>();
            var items = scroll.content;
            var members = career.TeamMembers().Take(5).ToArray();
            var receipts = members.Select(id => items.Find($"Player Career Match Reward {id}")).ToArray();
            require(receipts.Length == 5 && receipts.All(row => row != null && row.gameObject.activeInHierarchy),
                "Show the five actual players on the receipt.");
            float deadline = Time.realtimeSinceStartup + 12f;
            while (receipts.Any(row => row.GetComponent<CanvasGroup>().alpha < .999f))
            {
                require(Time.realtimeSinceStartup < deadline, "The last player reward never became visible.");
                yield return null;
            }
            for (int i = 0; i < receipts.Length; i++)
            {
                var content = receipts[i].Find("Content");
                int reward = Mathf.FloorToInt(career.PracticeExperienceReward(members[i]));
                require(content.Find("Icon").GetComponent<Image>().sprite != null &&
                    content.Find("EXP/ExpText").GetComponent<Text>().text == $"+{reward}",
                    $"The receipt is missing the portrait or earned experience of member {members[i]}.");
            }
            foreach (var step in WaitForCareerReceipt(career, "Match Reward", career.PracticeExperienceReward, require))
                yield return step;
            var money = items.Find("Money");
            require(money.gameObject.activeInHierarchy && money.GetComponent<CanvasGroup>().alpha > .999f &&
                money.Find("Content/Count").GetComponent<Text>().text == career.PracticeMoneyReward.ToString() &&
                scroll.verticalNormalizedPosition > .99f, "Open the city final receipt at its money reward.");
            foreach (var frame in WaitForScreen(snapshot("LiveScorecard"))) yield return frame;
            var viewport = scroll.viewport;
            foreach (var step in ScrollReceiptToEnd(scroll, require)) yield return step;
            var last = (RectTransform)receipts.Last();
            require(scroll.verticalNormalizedPosition <= .01f &&
                viewport.rect.Contains(viewport.InverseTransformPoint(last.TransformPoint(last.rect.center))),
                "Scroll to the last player on the city final receipt.");
            foreach (var frame in WaitForScreen(snapshot("LiveScorecardLast"))) yield return frame;
        }

        // Use the live map, both original encounter buttons and the visible scorecard.
        // Only the interval between encounters is accelerated. No outcome is supplied.
        private static IEnumerable InspectLiveHistory(Func<string, string> snapshot, Action<bool, string> require)
        {
            var root = GameObject.Find("Career Match Log").transform;
            var scroll = root.Find("Detail").GetComponent<ScrollRect>();
            var expand = root.Find("ButtonShow").GetComponent<Button>();
            var fold = root.Find("ButtonHide").GetComponent<Button>();
            var pause = GameObject.Find("Btn_Play").GetComponent<Button>();
            ClickStandalone(pause);
            yield return null;
            ClickStandalone(expand);
            yield return null;
            var history = scroll.content.GetComponentInChildren<Text>();
            int length = history.text.Length;
            require(scroll.gameObject.activeInHierarchy && scroll.content.rect.height > scroll.viewport.rect.height &&
                scroll.verticalNormalizedPosition <= .01f && history.text.EndsWith(
                    root.Find("Simple/SimpleText").GetComponent<Text>().text, StringComparison.Ordinal),
                "The expanded report must end with the current summary.");
            foreach (var frame in WaitForScreen(snapshot("LiveHistoryLatest"))) yield return frame;
            foreach (var frame in ScrollReceiptToEnd(scroll, require, true)) yield return frame;
            require(Mathf.Abs(scroll.content.anchoredPosition.y) < 1f,
                "Wheel overshoot must not leave an empty space above the first career event.");
            foreach (var frame in WaitForScreen(snapshot("LiveHistoryFirst"))) yield return frame;
            foreach (var frame in ScrollReceiptToEnd(scroll, require)) yield return frame;
            require(Mathf.Abs(scroll.content.anchoredPosition.y + scroll.viewport.rect.height - scroll.content.rect.height) < 1f,
                "Wheel overshoot must not hide the latest career event.");
            require(history.text.Length == length, "Reading the paused match report must not advance play.");
            ClickStandalone(fold);
            yield return null;
            require(!scroll.gameObject.activeSelf && expand.gameObject.activeInHierarchy, "The summary did not return.");
            ClickStandalone(pause);
            yield return null;
            Debug.Log($"Standalone career history {length} characters, {history.text.Count(ch => ch == '\n') + 1} events.");
        }

        private IEnumerable PlayLiveFinal(LegacyPlayerCareer career, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require, ManualPlan plan)
        {
            while (!playerCareer.StandaloneMatchReady) yield return null;
            var match = playerCareer.StandaloneMatch;
            var root = Application.persistentDataPath;
            var checkpoint = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
            int balance = career.Money, fans = career.CareerFans;
            int manual = 0, quick = 0, turns = 0;
            foreach (var frame in WaitForScreen(snapshot("LiveKickoff"))) yield return frame;
            while (match.Result == null && match.TickCount < 2400)
            {
                if (match.PendingEncounter == null)
                {
                    playerCareer.AdvancePracticeMatch(8);
                    yield return null;
                    continue;
                }
                var pending = match.PendingEncounter;
                int tick = match.TickCount;
                bool fast = pending.BoardInput.QuickPass;
                string leg = fast ? $"LiveAuto{++quick:00}" : $"LiveManual{++manual:00}";
                IEnumerable Capture(string label) => WaitForScreen(snapshot(leg + label));
                playerCareer.AdvancePracticeMatch(1);
                yield return null;
                var window = GameObject.Find("Original Player Career Encounter");
                require(window != null && !playerCareer.StandaloneHasBoard, "Missing live encounter at " + tick);
                var start = window.transform.Find("Buttons/" + (pending.CanRetreat ? "BtnAttack" : "BtnConfirm"))
                    .GetComponent<Button>();
                while (!start.IsInteractable()) yield return null;
                foreach (var frame in Capture("Join")) yield return frame;
                ClickStandalone(start);
                yield return null;
                var board = playerCareer.StandaloneBoard;
                require(board != null && board.QuickPass == fast &&
                    board.Capture().Pieces.Count == pending.BoardInput.Blue.Count + pending.BoardInput.Red.Count,
                    "Wrong live lineup or control mode at " + tick);
                if (fast)
                {
                    foreach (var frame in Capture("Resolving")) yield return frame;
                    while (!board.IsComplete) yield return null;
                }
                else
                {
                    for (int page = 1; page <= 3 && button("Confirm Chess Tutorial") != null; page++)
                    {
                        press("Confirm Chess Tutorial");
                        yield return null;
                    }
                    void Command(string id)
                    {
                        if (id is "Player Career Chess Wait" or "Player Career Chess Attack" or
                            "Player Career Chess Move" or "Player Career Chess Retreat" or "Player Career Chess Talent")
                            turns++;
                        press(id);
                    }
                    foreach (var frame in PlayManualTurns(board, playerCareer.StandaloneChess, Command, button,
                        Capture, require, leg, false, plan)) yield return frame;
                }
                const string finish = "Finish Player Career Chess Encounter";
                while (button(finish)?.IsInteractable() != true) yield return null;
                yield return new WaitForSecondsRealtime(.85f);
                foreach (var frame in Capture("Result")) yield return frame;
                var record = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
                require(match.PendingEncounter == pending && match.TickCount == tick && career.Money == balance &&
                    career.CareerFans == fans && record.node == checkpoint.node &&
                    record.practice.simulationSeed == checkpoint.practice.simulationSeed,
                    "The map advanced or the pre-match checkpoint changed while looking at " + leg);
                press(finish);
                require(!playerCareer.StandaloneHasBoard && match.PendingEncounter == null &&
                    !match.TryApplyChessOutcome(board.Outcome), "A live result must apply exactly once.");
                yield return null;
                foreach (var frame in Capture("Return")) yield return frame;
                if (!fast && manual == 1)
                    foreach (var frame in InspectLiveHistory(snapshot, require)) yield return frame;
                Debug.Log($"Standalone {leg} applied once at tick {tick}.");
            }
            require(match.Result.HasValue && manual > 0 && quick > 0 && turns > 0,
                $"Missing live branches. Manual {manual}, auto {quick}, player commands {turns}.");
            yield return null;
            bool won = match.Result.Value.WinnerSide == 0;
            if (won)
            {
                var result = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
                require(career.Node.action == "PracticeResult" && result.node == "may:lg:result" &&
                    result.practiceResult.tick == match.TickCount && result.practiceResult.winnerSide == 0,
                    "The winning city final must first save its scorecard.");
                foreach (var frame in CheckLiveReceipt(career, snapshot, require)) yield return frame;
                press("Confirm Player Career Match Result");
                yield return null;
            }
            // MobaUIController uses the match's loss dialogue in place of a reward screen.
            string branch = won ? "may:lg:win:" : "may:lg:loss:";
            var saved = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
            var score = saved.may.june.lg.result;
            var final = match.Capture();
            require(career.Node.id.StartsWith(branch, StringComparison.Ordinal) &&
                saved.node.StartsWith(branch, StringComparison.Ordinal) &&
                score.tick == match.TickCount && score.winnerSide == match.Result.Value.WinnerSide &&
                score.blueKills == final.Blue.Kills && score.redKills == final.Red.Kills &&
                (won || career.Money == balance && career.CareerFans == fans) &&
                button("Confirm Player Career Match Result") == null,
                $"Live final result did not persist. Expected {branch}, got {career.Node.id} and {saved.node}.");
            foreach (var frame in WaitForScreen(snapshot("LivePostmatch"))) yield return frame;
            Debug.Log($"Standalone live final tick={match.TickCount} winner={match.Result.Value.WinnerSide} " +
                $"manual={manual} auto={quick} commands={turns}.");
        }

        private static IEnumerable CheckEncounterComparison(Button[] source, Action<string> press, Action<bool, string> require)
        {
            var screen = source[0].transform.parent.parent.parent.Find("Career Encounter Comparison");
            var camera = screen.GetComponentInParent<Canvas>().worldCamera;
            Rect Bounds(Transform part)
            {
                var corners = new Vector3[4];
                ((RectTransform)part).GetWorldCorners(corners);
                var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            var start = Bounds(screen.Find("Start Career Encounter"));
            var decision = Bounds(screen.Find("Encounter Decision"));
            require(start.yMin > 0 && decision.yMax < Bounds(screen.Find("BgTitle")).yMin &&
                screen.Find("BgTitle").GetComponent<Image>().sprite != null, "Keep the encounter header clear of the tower decision.");
            for (int side = 0; side < 2; side++)
            {
                string team = side == 0 ? "Blue" : "Red";
                var originals = source.Where(card => card.transform.parent.name == team).ToArray();
                var lineup = screen.Find(team);
                var panel = screen.Find($"Encounter Side {side}");
                var banner = screen.Find($"Encounter Banner {side}");
                var column = Bounds(panel);
                require(column.yMin > start.yMax && Bounds(banner).yMax < decision.yMin &&
                    column.xMin >= 0 && column.xMax <= Screen.width && (side == 0 ? column.xMax < Screen.width / 2f :
                    column.xMin > Screen.width / 2f), $"Keep {team} readouts clear of commands and the other team.");
                Transform Card(int i) => lineup.Find($"Compare Encounter Card {side}-{i}");
                int Selected() => Enumerable.Range(0, originals.Length).Single(i => Card(i).Find("selected").gameObject.activeInHierarchy);
                float right = 0;
                for (int i = 0; i < originals.Length; i++)
                {
                    var card = Card(i);
                    var original = originals[i].transform;
                    var area = Bounds(card);
                    require(area.xMin > right && area.xMax < Screen.width && area.yMin > column.yMax &&
                        area.yMax < Bounds(banner).yMin && !area.Overlaps(Bounds(screen.Find("Bg/BgWarning"))),
                        $"Overlapping or clipped comparison card {card.name}.");
                    right = area.xMax;
                    require(card.Find("Hero/Icon").GetComponent<Image>().sprite == original.Find("Hero/Icon").GetComponent<Image>().sprite &&
                        card.Find("Hero/Level").GetComponent<Text>().text == original.Find("Hero/Level").GetComponent<Text>().text &&
                        card.Find("lv/lv").GetComponent<Text>().text == original.Find("lv/lv").GetComponent<Text>().text &&
                        card.Find("hp/img_hp").localScale == original.Find("hp/img_hp").localScale &&
                        card.Find("selected").GetComponent<Image>().sprite != null, "The compared card must retain the real lineup data.");
                }
                void CheckChoice(int index)
                {
                    Canvas.ForceUpdateCanvases();
                    require(Selected() == index && panel.Find("Hero").GetComponent<Image>().sprite ==
                        Card(index).Find("Hero/Icon").GetComponent<Image>().sprite &&
                        banner.GetComponentInChildren<Text>().text.EndsWith($"{index + 1}/{originals.Length}", StringComparison.Ordinal),
                        $"Refresh only the selected {team} card.");
                    foreach (var label in panel.GetComponentsInChildren<Text>())
                        require(label.text.Length > 0 && label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                            $"Incomplete {label.name} for {team} player {index}.");
                }
                int previous = Selected();
                CheckChoice(previous);
                var next = screen.Find($"Next Encounter Member {side}");
                var back = screen.Find($"Previous Encounter Member {side}");
                if (originals.Length == 1)
                {
                    require(next == null && back == null, "A lone participant needs no paging.");
                    continue;
                }
                require(next.Find("Arrow").GetComponent<Image>().sprite != null && back.Find("Arrow").GetComponent<Image>().sprite != null &&
                    Bounds(back).xMax < Bounds(banner).xMin && Bounds(next).xMin > Bounds(banner).xMax,
                    "Give the two arrows separate hit areas outside the team banner.");
                var other = screen.Find($"Encounter Side {1 - side}/Encounter Member {1 - side}").GetComponent<Text>();
                string untouched = other.text;
                int target = (previous + originals.Length - 1) % originals.Length;
                press(Card(target).name);
                yield return null;
                CheckChoice(target);
                press(next.name);
                yield return null;
                CheckChoice(previous);
                press(back.name);
                yield return null;
                CheckChoice(target);
                press(Card(previous).name);
                yield return null;
                CheckChoice(previous);
                require(other.text == untouched, "Changing one team must preserve the opposing selection.");
            }
        }

        private IEnumerator InspectFullEncounter(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var fixture = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "..", "Samples", "LG.json"));
            var saved = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(fixture);
            const int seed = 693492941;
            // Start independent matches from the same completed draft, leaving the saved game untouched.
            saved.practice.BeginBattle(seed);
            var career = new LegacyPlayerCareer(null, saved);
            LegacyCareerPracticeMatch Find(int key, string route)
            {
                var match = new LegacyCareerPracticeMatch(career, key);
                int moves = 0, attacks = 0;
                while (match.Result == null && match.TickCount < 2400)
                {
                    var pending = match.PendingEncounter;
                    if (pending == null)
                    {
                        if (!match.AdvanceTick() && !match.Result.HasValue) break;
                        continue;
                    }
                    var input = pending.BoardInput;
                    if (route == "Withdraw" ? pending.CanRetreat :
                        route == "Quick" ? input.QuickPass : input.Kind == LegacyCareerChessEventKind.Teamfight &&
                        !input.QuickPass && input.Blue.Count == 5 && input.Red.Count == 5)
                        return match;
                    var result = LegacyCareerBoardValidation.ResolveBoard(match.CreatePendingBoard(), ref moves, ref attacks, true);
                    require(match.TryApplyChessOutcome(result), "Advance through the preceding encounter.");
                }
                return null;
            }
            int timerSides = 0;
            foreach (string route in new[] { "Withdraw", "Quick", "Full" })
            {
                int key = seed;
                LegacyCareerPracticeMatch match = null;
                for (; key < seed + 12; key++)
                {
                    if ((match = Find(key, route)) != null) break;
                    yield return null;
                }
                require(match != null && match.RoleAttributes, "Find a fresh match with route " + route);
                var pending = match.PendingEncounter;
                var input = pending.BoardInput;
                int tick = match.TickCount;
                var map = new LegacyCareerPracticeSpectatorView(transform, status.font, career, match, () => { });
                map.Show(match.Capture());
                yield return null;
                LegacyCareerChessBoard board = null;
                bool escaped = false;
                var window = new LegacyCareerPracticeEncounterView(transform, status.font, career, pending, match.Capture(),
                    () => board = match.CreatePendingBoard(), () => escaped = match.TryRetreatPendingEncounter());
                window.Advance(1);
                IEnumerable Page(string label)
                {
                    yield return null;
                    foreach (var step in WaitForScreen(snapshot("Encounter" + route + label))) yield return step;
                }
                foreach (var step in Page("Start")) yield return step;
                var root = transform.Find("Career Encounter Layer/Original Player Career Encounter");
                var cards = root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Participant ",
                    StringComparison.Ordinal)).ToArray();
                require(cards.Length == input.Blue.Count + input.Red.Count &&
                    root.Find("Buttons/BtnBack").gameObject.activeInHierarchy == pending.CanRetreat &&
                    root.Find("Buttons/BtnConfirm").gameObject.activeInHierarchy != pending.CanRetreat,
                    "The lineup must offer withdrawal only to attackers outside teamfights.");
                if (route != "Quick")
                {
                    var last = input.Red.Last();
                    press($"Participant 2-{last.Position + 1}");
                    foreach (var step in Page("Opponent")) yield return step;
                    press("Inspect Career Combatant");
                    foreach (var step in Page("Player")) yield return step;
                    press("Show Chess Player Talents");
                    foreach (var step in Page("Talents")) yield return step;
                    require(button("Aim Chess Player Talent") == null, "Pre-fight talents are read-only.");
                    if (input.Red.Count > 1)
                    {
                        press("Next Chess Player");
                        yield return null;
                        press("Previous Chess Player");
                        yield return null;
                    }
                    press("Switch Chess Player Team");
                    foreach (var step in Page("Ally")) yield return step;
                    press("Show Chess Player Hero");
                    yield return null;
                    press("Compare Career Combatant");
                }
                else
                    press("Compare Career Encounter");
                foreach (var step in Page("Comparison")) yield return step;
                foreach (var step in CheckEncounterComparison(cards, press, require)) yield return step;
                require((button("Withdraw Career Encounter") != null) == pending.CanRetreat,
                    "Offer the same pre-fight choices on the lineup and comparison.");
                if (route == "Quick")
                    press("Close Career Encounter Comparison");
                else
                    require(window.TryCloseDetails(), "Return to the assembled encounter.");
                yield return null;
                require(root.gameObject.activeInHierarchy && ReferenceEquals(match.PendingEncounter, pending) &&
                    match.TickCount == tick && board == null, "No resolution while browsing participants.");
                ClickStandalone(root.Find("Buttons/" + (route == "Withdraw" ? "BtnBack" :
                    pending.CanRetreat ? "BtnAttack" : "BtnConfirm")).GetComponent<Button>());
                window.Dispose();
                yield return null;
                if (route == "Withdraw")
                {
                    require(escaped && match.PendingEncounter == null && board == null,
                        "Retreat after checking a player's hero and talents.");
                }
                else
                {
                    require(board != null && board.QuickPass == (route == "Quick"), "Respect the selected focus period.");
                    int moves = 0, attacks = 0;
                    var result = LegacyCareerBoardValidation.ResolveBoard(board, ref moves, ref attacks, true);
                    var reference = Find(key, route);
                    int m = 0, a = 0;
                    var control = LegacyCareerBoardValidation.ResolveBoard(reference.CreatePendingBoard(), ref m, ref a, true);
                    require(result.WinnerSide == control.WinnerSide && moves == m && attacks == a && result.Participants
                        .Select(p => (p.Side, p.Position, p.Health, p.Kills, p.Gold, p.Stress, p.Spirit))
                        .SequenceEqual(control.Participants.Select(p => (p.Side, p.Position, p.Health, p.Kills, p.Gold, p.Stress, p.Spirit))),
                        "Inspecting players must preserve the direct-start result.");
                    bool returned = false;
                    var view = new LegacyCareerChessView(transform, status.font,
                        () => returned = match.TryApplyChessOutcome(board.Outcome));
                    view.SetCareer(career);
                    view.SetMatchLogos("PlayerCareer/" + career.Logo, career.ActivePracticeOpponent.logo);
                    view.Show(board, career.TeamName, career.ActivePracticeOpponent.name,
                        (_, member) => member == 0 ? career.PlayerNickname : career.PracticeMember(member).nickname);
                    yield return new WaitForSecondsRealtime(1.1f);
                    foreach (var step in Page("Result")) yield return step;
                    press("Finish Player Career Chess Encounter");
                    require(returned && match.PendingEncounter == null, "Return from the scorecard to the live map.");
                    view.Hide();
                    Debug.Log($"Career route {route}, seed {key}, tick {tick}, members {cards.Length}, moves {moves}, attacks {attacks}.");
                }
                map.Show(match.Capture());
                foreach (var step in Page("Map")) yield return step;
                // Respawn time starts on the first map tick after combat, not on the scorecard.
                match.AdvanceTick();
                var after = match.Capture();
                map.Show(after);
                if (after.Players.Any(player => player.RespawnSeconds > 0))
                    foreach (var step in Page("Timers")) yield return step;
                var hud = transform.Find("Original Player Career Match Spectator");
                var bounds = new Vector3[4];
                for (int i = 0; i < 10; ++i)
                {
                    int team = i / 5 + 1, slot = i % 5;
                    string item = $"PlayerInfo{team}/Player{team}Info" + (slot == 0 ? "" : $" ({slot})");
                    var card = (RectTransform)hud.Find(item);
                    var timer = card.Find("dead/Text").GetComponent<Text>();
                    timer.rectTransform.GetWorldCorners(bounds);
                    float left = RectTransformUtility.WorldToScreenPoint(null, bounds[0]).x;
                    float right = RectTransformUtility.WorldToScreenPoint(null, bounds[2]).x;
                    card.GetWorldCorners(bounds);
                    float edge = RectTransformUtility.WorldToScreenPoint(null, bounds[team == 1 ? 2 : 0]).x;
                    require(left >= 0 && right <= Screen.width && (team == 1 ? left > edge : right < edge),
                        $"{item} countdown must fit on the map side of the card.");
                    var actor = after.Players[i];
                    if (actor.Health > 0 || actor.RespawnSeconds <= 0)
                    {
                        require(!timer.isActiveAndEnabled || timer.text.Length == 0, "Hide expired timers.");
                        continue;
                    }
                    require(timer.isActiveAndEnabled && timer.text == actor.RespawnSeconds.ToString() &&
                        timer.cachedTextGenerator.characterCountVisible == timer.text.Length,
                        $"{item} must show every digit of the respawn time.");
                    timerSides |= team;
                }
                map.Dispose();
                yield return null;
            }
            require(timerSides == 3, $"Expected live respawn timers on both teams, got {timerSides}.");
        }

        private IEnumerable InspectMatchControls(Action<string> press, Action<bool, string> require,
            Func<string, string> snapshot, bool discard)
        {
            var match = playerCareer.StandaloneMatch;
            var before = match.Instructions.ToArray();
            var lanes = match.LaneAssignments.ToArray();
            Transform Panel(string name) => GetComponentsInChildren<Transform>().Single(item => item.name == name);
            void Toggle(string name) => ClickStandalone(GetComponentsInChildren<Toggle>().Single(t => t.name == name));

            var hud = Panel("Original Player Career Match Spectator");
            var terrain = hud.Find("Map Area/Battlefield/Terrain").GetComponent<Image>();
            var backdrop = hud.Find("Battlefield Background").GetComponent<Image>();
            require(terrain.sprite == Resources.Load<Sprite>("PlayerCareer/Practice/map") && terrain.sprite != null &&
                backdrop.sprite != null, "The career must use its original battlefield art.");
            var starters = match.Input.Player.Starters.Concat(match.Input.Opponent.Starters).ToArray();
            var markers = hud.Find("Map Area/Battlefield/Heroes");
            for (int i = 0; i < starters.Length; i++)
            {
                var marker = markers.GetChild(i).Find("Portrait").GetComponent<Image>();
                var icon = Resources.Load<Sprite>($"PlayerCareer/Practice/map_hero_{starters[i].HeroId}");
                require(icon != null && icon == marker.sprite, $"Unexpected career map icon for slot {i}.");
            }
            foreach (var item in InspectMapMovement(hud, "DraftMovement", press,
                         label => WaitForScreen(snapshot(label)), require))
                yield return item;
            var log = hud.Find("Career Match Log");
            string latest = log.Find("Simple/SimpleText").GetComponent<Text>().text;
            ClickStandalone(log.Find("ButtonShow").GetComponent<Button>());
            yield return null;
            var history = log.Find("Detail/Viewport/Content/TextMeshPro Text").GetComponent<Text>();
            require(history.isActiveAndEnabled && latest.Length > 0 && history.text.Contains(latest),
                "The expanded log must include the latest match event.");
            foreach (var item in WaitForScreen(snapshot("LiveLog"))) yield return item;
            ClickStandalone(log.Find("ButtonHide").GetComponent<Button>());
            yield return null;
            require(!history.isActiveAndEnabled, "Folding the log must leave the HUD open.");
            press("Btn_Statistic");
            int tick = match.TickCount;
            yield return null;
            var stats = Panel("Spectator Statistics");
            var portraits = stats.GetComponentsInChildren<Button>().Where(b => b.name == "productIcon").ToArray();
            require(portraits.Length == 10 && portraits.All(icon => icon.GetComponent<Image>().sprite != null),
                "Stats must show the ten actual drafted heroes.");
            ClickStandalone(stats.Find("Touggle/1").GetComponent<Toggle>());
            playerCareer.AdvancePracticeMatch(1);
            require(match.TickCount == tick && !stats.Find("Touggle/1").GetComponent<Toggle>().isOn,
                "Viewing damage must pause the map and accept the filter.");
            foreach (var item in WaitForScreen(snapshot("LiveStats"))) yield return item;
            ClickStandalone(portraits[9]);
            yield return null;
            require(!stats || !stats.gameObject.activeInHierarchy, "Selecting the enemy support must close stats.");

            press("Btn_Economic");
            yield return null;
            var economy = Panel("Spectator Economy");
            var values = economy.Find("MobaPlayers").Cast<Transform>().Take(10)
                .Select(row => int.Parse(row.Find("Slider/Position").GetComponentInChildren<Text>().text)).ToArray();
            var expected = match.Capture().Players.Select(player => (int)player.Gold).OrderByDescending(gold => gold);
            require(values.SequenceEqual(expected), "Economy must list the ten live gold balances in rank order.");
            foreach (var item in WaitForScreen(snapshot("LiveGold"))) yield return item;
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(playerCareer.StandaloneMatchReady && (!economy || !economy.gameObject.activeInHierarchy),
                "Back should close only the economy overlay.");

            press("Btn_Tactic");
            yield return null;
            tick = match.TickCount;
            playerCareer.AdvancePracticeMatch(3);
            require(match.TacticsOpen && !match.TryOpenTactics() && match.TickCount == tick && match.TacticsCooldown == 300,
                "Pause must freeze the clock and prevent re-entry.");
            foreach (var item in WaitForScreen(snapshot("LiveTactics"))) yield return item;
            Toggle("Player Career Tactic Control 0");
            Toggle("Player Career Tactic CustomLane 1");
            yield return null;
            Toggle("Player Career Custom Lane 2 0");
            yield return null;
            for (int lane = 0; lane < 3; lane++)
                for (int slot = 0; slot < 5; slot++)
                {
                    var assignment = Panel($"Player Career Custom Lane {lane} {slot}").GetComponent<Toggle>();
                    bool selected = lane == (slot == 0 ? 2 : lanes[slot]);
                    require(assignment.isOn == selected && assignment.graphic != null &&
                        (assignment.graphic.canvasRenderer.GetAlpha() > .5f) == selected,
                        $"Selected lane and visible highlight differ at {lane}/{slot}.");
                }
            require(match.Instructions.SequenceEqual(before) && match.LaneAssignments.SequenceEqual(lanes),
                "A draft edit changed the live team.");
            foreach (var item in WaitForScreen(snapshot("LiveLanes"))) yield return item;
            press("Cancel Career Live Tactics");
            yield return null;
            var prompt = Panel("Discard Career Tactics Dialogue");
            var speech = prompt.Find("SubtitlesGroup/Speech").GetComponent<Text>();
            var arrow = prompt.Find("SubtitlesGroup/WaitInput");
            var options = prompt.Find("DialogueOptionsGroup").GetComponent<CanvasGroup>();
            var sound = prompt.GetComponent<AudioSource>();
            require(sound.clip != null && sound.clip.name == "UI_字幕出现" && !options.gameObject.activeSelf &&
                !arrow.gameObject.activeSelf && Mathf.Approximately(sound.volume, LegacyTitleSettingsView.EffectVolume),
                "The original subtitle cue plays before any answer can be selected.");
            press("Advance Career Tactic Question");
            require(arrow.gameObject.activeInHierarchy && !options.gameObject.activeSelf && speech.text.Length >= 16,
                "The first pointer should only finish the subtitle.");
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(match.TacticsOpen && !prompt.gameObject.activeSelf && Panel("Cancel Career Live Tactics").GetComponent<Button>().IsInteractable(),
                "Escape from the question must keep the current edit.");
            press("Cancel Career Live Tactics");
            yield return null;
            float promptEnd = Time.realtimeSinceStartup + 14;
            while (speech.text.Length < 3 && Time.realtimeSinceStartup < promptEnd)
                yield return null;
            require(speech.text.Length >= 3 && !arrow.gameObject.activeSelf && !options.gameObject.activeSelf,
                "A partial line is visible before the advance arrow and choices.");
            foreach (var item in WaitForScreen(snapshot("LiveTyping"))) yield return item;
            if (discard && !arrow.gameObject.activeSelf)
                playerCareer.ConfirmPreparationFromKeyboard();
            while (!arrow.gameObject.activeInHierarchy && Time.realtimeSinceStartup < promptEnd)
                yield return null;
            require(!options.gameObject.activeSelf && arrow.gameObject.activeInHierarchy &&
                speech.text.Contains(LegacyTitleGameSettings.Localize("沿用原战术", "previous tactics")),
                "A complete subtitle must wait for input before enabling the choices.");
            foreach (var item in WaitForScreen(snapshot("LivePrompt"))) yield return item;
            if (discard)
                press("Advance Career Tactic Question");
            else
                playerCareer.ConfirmPreparationFromKeyboard();
            while (options.alpha < .999f && Time.realtimeSinceStartup < promptEnd)
                yield return null;
            require(options.gameObject.activeInHierarchy && options.alpha >= .999f && !arrow.gameObject.activeSelf &&
                match.TacticsOpen && match.TickCount == tick && match.Instructions.SequenceEqual(before) &&
                match.LaneAssignments.SequenceEqual(lanes), "Opening the choices must not change the live match.");
            foreach (var item in WaitForScreen(snapshot("LiveDiscard"))) yield return item;
            if (discard)
                press("Discard Career Live Tactics");
            else
            {
                press("Keep Editing Career Tactics");
                yield return null;
                require(match.TacticsOpen, "Keep editing closed the tactic window.");
                press("Apply Career Live Tactics");
                lanes[0] = 2;
                before[(int)LegacyPlayerCareer.PracticeTactic.Control] = 0;
                before[(int)LegacyPlayerCareer.PracticeTactic.CustomLane] = 1;
                before[(int)LegacyPlayerCareer.PracticeTactic.LaneMask] = LegacyPlayerCareer.LaneMask(lanes);
            }
            playerCareer.AdvancePracticeMatch(1);
            yield return null;
            require(!match.TacticsOpen && match.TickCount > tick && match.TacticsCooldown is > 0 and < 300 &&
                !match.TryOpenTactics() && !Panel("Btn_Tactic").GetComponent<Button>().IsInteractable() &&
                match.Instructions.SequenceEqual(before) && match.LaneAssignments.SequenceEqual(lanes),
                "Applied or discarded orders, clock or cooldown mismatch.");
            foreach (var item in WaitForScreen(snapshot("LiveReturn"))) yield return item;
        }

        private IEnumerable InspectCareerSwap(LegacyPlayerCareer career, Action<string> press,
            Action<bool, string> require, Func<string, string> snapshot, bool discard)
        {
            int[] Picks(LegacyPlayerCareer state) => state.PracticeDraftDecisions.Select(d => d.HeroId).ToArray();
            Transform Control(string name) => GetComponentsInChildren<Button>().Single(x => x.name == name).transform;
            var before = Picks(career);
            require(before.Length == 16 && before.Distinct().Count() == 16, "Incomplete or duplicate draft.");
            string root = Application.persistentDataPath;
            string Saved() => JsonUtility.ToJson(LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value);
            string checkpoint = Saved();
            yield return null;
            foreach (var frame in InspectPreparationGuide(press, require, snapshot, dismiss: true)) yield return frame;
            foreach (var frame in WaitForScreen(snapshot("DraftDuty"))) yield return frame;
            press("Player Career Preparation Tab BP");
            yield return null;
            var header = Control("Player Career Preparation Tab BP");
            require(!header.GetComponent<Button>().IsInteractable() && Control("Player Career Preparation Tab Duty").GetComponent<Button>().enabled &&
                !Control("Player Career Preparation Tab Tactic").GetComponent<Button>().enabled,
                "The BP tab is selected and only the unlocked setup stages should be accessible.");
            void CheckDraftMenu(GameObject clickTarget = null) => CheckPracticeReturn(Control("Return from Player Career Practice Tutorial"),
                Control("Return to Player Career Preparation"), require, clickTarget);
            CheckDraftMenu();
            foreach (var frame in WaitForScreen(snapshot("DraftPicks"))) yield return frame;
            // Compare the actual selection rectangle and coach column for every blue player.
            var rows = Enumerable.Range(0, 5).Select(i => Control($"Change Player Career Draft Skill {i}")).ToArray();
            var heading = GetComponentsInChildren<Text>().Single(text => text.name == "Draft Skill Heading");
            var empty = GetComponentsInChildren<Text>(true).Single(text => text.name == "Draft Skill Empty");
            for (int coachSlot = 0; coachSlot < rows.Length; coachSlot++)
            {
                press(rows[coachSlot].name);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var marker = (RectTransform)rows[coachSlot].Find("Select");
                var player = (RectTransform)rows[coachSlot].parent;
                var image = marker.GetComponent<Image>();
                var card = new Vector3[4];
                var frameBounds = new Vector3[4];
                ((RectTransform)rows[coachSlot]).GetWorldCorners(card);
                marker.GetWorldCorners(frameBounds);
                float inset = (card[2].x - card[0].x) * .02f;
                require(rows.Count(row => row.Find("Select").gameObject.activeInHierarchy) == 1 &&
                    marker.gameObject.activeInHierarchy && image.sprite != null && !image.raycastTarget &&
                    !marker.GetComponent<Button>().enabled && !player.Find("Hero/Select").gameObject.activeSelf &&
                    Vector3.Distance(frameBounds[0], card[0]) <= inset && Vector3.Distance(frameBounds[2], card[2]) <= inset,
                    $"The skill selector must outline the full blue player row {coachSlot} without intercepting clicks.");
                bool offers = GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Choose Player Career Draft Skill "));
                require(heading.text.StartsWith(LegacyPlayerCareerPreparationView.Positions[coachSlot]) &&
                    empty.gameObject.activeInHierarchy != offers,
                    "The coach must show this player's role and either the applicable skills or the empty state.");
                foreach (var frame in WaitForScreen(snapshot($"DraftSkill{coachSlot}"))) yield return frame;
            }
            press("Close Player Career Draft Skills");
            yield return null;
            require(rows.All(row => !row.Find("Select").gameObject.activeInHierarchy) &&
                !heading.gameObject.activeInHierarchy && Saved() == checkpoint && Picks(career).SequenceEqual(before),
                "Closing the coach must clear the highlight without modifying the draft or save.");
            var legend = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
            foreach (int source in new[] { 0, 4 })
            {
                string button = $"Exchange Player Career Hero {source}";
                var position = Control(button).position;
                press(button);
                yield return null;
                var initiator = Control($"Receive Player Career Hero {source}");
                var panel = initiator.parent.parent;
                require(panel.name == "HeroExchangePanel" && Vector3.Distance(position, panel.position) < 1,
                    "The original exchange strip must follow the selected player.");
                var pool = career.PracticeDraftPool(0, source);
                float right = -1;
                for (int i = 0; i < 5; i++)
                {
                    var card = Control($"Receive Player Career Hero {i}");
                    var icon = (RectTransform)card.Find("Hero/Icon");
                    var bounds = new Vector3[4];
                    icon.GetWorldCorners(bounds);
                    int stars = pool[career.PracticePick(0, i).HeroId]?.level ?? 0;
                    require(icon.GetComponent<Image>().sprite != null &&
                        card.Find("Hero/Level").GetComponent<Text>().text == legend.MasteryName(stars) &&
                        card.Find("Select").gameObject.activeSelf == (i == source), "Incorrect hero rank or current owner.");
                    require(bounds[0].x > right && bounds[2].x <= Screen.width && bounds[0].y >= 0 && bounds[2].y <= Screen.height,
                        $"Cropped or overlapping exchange cards at {source}/{i}: {bounds[0]} – {bounds[2]}.");
                    right = bounds[2].x;
                }
                foreach (var frame in WaitForScreen(snapshot(source == 0 ? "DraftTop" : "DraftSupport"))) yield return frame;
                if (source == 0)
                {
                    press("Receive Player Career Hero 0");
                    yield return null;
                    require(!heading.gameObject.activeInHierarchy && Saved() == checkpoint && Picks(career).SequenceEqual(before),
                        "Cancelling a swap must not open a closed coach panel or save changes.");
                    continue;
                }
                // The first click outside must dismiss the swap instead of leaving the match.
                const string cancelSwap = "Cancel Player Career Hero Exchange";
                CheckDraftMenu(Control(cancelSwap).gameObject);
                press(cancelSwap);
                yield return null;
                require(!panel.gameObject.activeSelf && !heading.gameObject.activeInHierarchy &&
                    rows.All(row => !row.Find("Select").gameObject.activeInHierarchy) &&
                    Saved() == checkpoint && Picks(career).SequenceEqual(before),
                    "Clicking outside the exchange strip must only dismiss it.");
                CheckDraftMenu();
                foreach (var frame in WaitForScreen(snapshot("DraftDismissed"))) yield return frame;

                press(rows[source].name);
                yield return null;
                press("Exchange From Draft Skills");
                yield return null;
                press(cancelSwap);
                yield return null;
                require(heading.gameObject.activeInHierarchy &&
                    heading.text.StartsWith(LegacyPlayerCareerPreparationView.Positions[source]) &&
                    rows[source].Find("Select").gameObject.activeInHierarchy &&
                    Saved() == checkpoint && Picks(career).SequenceEqual(before),
                    "Dismissal from the coach must return to the same player's skills.");
                foreach (var frame in WaitForScreen(snapshot("DraftCoachReturn"))) yield return frame;
                press(button);
                yield return null;
                var target = Control("Receive Player Career Hero 0");
                ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                require(panel.parent.Find("Tips").GetComponent<Text>().text.Count(c => c == '→') == 2,
                    "Both assignments must be visible before swapping.");
                CheckDraftMenu(Control(cancelSwap).gameObject);
                foreach (var frame in WaitForScreen(snapshot("DraftPreview"))) yield return frame;
                press("Receive Player Career Hero 0");
                yield return null;
            }
            (before[6], before[14]) = (before[14], before[6]);
            var slot = LegacyPlayerCareerStore.Discover(root).First();
            var restored = new LegacyPlayerCareer(slot.Store, slot.Checkpoint.Value);
            require(Picks(career).SequenceEqual(before) && Picks(restored).SequenceEqual(before),
                "Only top and support may exchange heroes, including on reload.");
            foreach (var frame in WaitForScreen(snapshot("DraftSwapped"))) yield return frame;
            press("Player Career Preparation Tab Duty");
            yield return null;
            require(Control("Player Career Preparation Tab BP").GetComponent<Button>().IsInteractable() &&
                !Control("Player Career Preparation Tab Duty").GetComponent<Button>().IsInteractable(), "Return to the active duty stage.");
            foreach (var frame in WaitForScreen(snapshot("DraftReturn"))) yield return frame;
            string currentDuty = Saved();
            for (int side = 0; side < 2; side++)
                for (int slotIndex = 0; slotIndex < 5; slotIndex++)
                {
                    var fighter = career.PrepareCombatant(side, slotIndex, career.PracticePick(side, slotIndex).HeroId);
                    require(fighter.SpiritLimit == 50 && fighter.StressLimit == 90,
                        $"Release opening limits differ for {side}/{slotIndex}: {fighter.SpiritLimit}/{fighter.StressLimit}");
                }
            for (int i = 0; i < 5; i++)
            {
                var card = GetComponentsInChildren<Dropdown>().Single(t => t.name == $"Player Career Duty {i}").transform.parent;
                var fighter = career.PrepareCombatant(0, i, career.PracticePick(0, i).HeroId);
                string stress = $"{career.MatchOpeningStress(fighter.MemberId):0.#}/{fighter.StressLimit:0.#}";
                string spirit = $"{career.MatchOpeningSpirit(fighter.MemberId, fighter.SpiritLimit):0.#}/{fighter.SpiritLimit:0.#}";
                require(card.Find("Role/Spirit").GetComponent<Text>().text == spirit &&
                    card.Find("Role/Stress").GetComponent<Text>().text == stress &&
                    card.Find("HeroIcon/TextLevel").GetComponent<Text>().text == legend.MasteryName(career.PracticeHeroMastery(0, i)),
                    $"Duty card {i} must show current values and live limits.");
            }
            require(Saved() == currentDuty, "Looking up a combatant must not consume the next match seed.");
            Debug.Log($"Career exchange saved top {before[6]}, support {before[14]}. All 16 choices restored.");

            press("Continue Player Career Preparation");
            yield return null;
            require(career.Node.action == "PracticeTalents", "Duty selection must open the talents stage.");
            foreach (var frame in InspectPreparationGuide(press, require, snapshot, dismiss: true)) yield return frame;
            foreach (var frame in WaitForScreen(snapshot("DraftTalents"))) yield return frame;
            CheckPracticeReturn(Control("Return from Player Career Preparation"), Control("Continue Player Career Preparation"), require);
            var talentCheckpoint = Saved();
            var equippedSlot = (RectTransform)Control("Remove Player Career Talent");
            var heroSlot = Control("Cycle Career Talent Hero");
            var pair = Control("Equip Career Talent Pair");
            var originalHero = heroSlot.Find("Icon").GetComponent<Image>().sprite;
            require(originalHero != null && heroSlot.GetComponent<Button>().IsInteractable() &&
                    !pair.GetComponent<Button>().IsInteractable(),
                "The equipped starter must show its hero and another valid teammate without offering to equip twice.");
            press("Cycle Career Talent Hero");
            yield return null;
            require(pair.GetComponent<Button>().IsInteractable() &&
                    heroSlot.Find("Icon").GetComponent<Image>().sprite != originalHero,
                "Preview another eligible hero and enable equipping the pair.");
            foreach (var frame in WaitForScreen(snapshot("DraftTalentPartner"))) yield return frame;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, equippedSlot.TransformPoint(equippedSlot.rect.center))
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == equippedSlot.GetComponent<Button>(),
                "The equipped talent slot must remain reachable above its preview.");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return null;
            require(!pair.GetComponent<Button>().IsInteractable() &&
                    heroSlot.Find("Icon").GetComponent<Image>().sprite == originalHero && talentCheckpoint == Saved(),
                "Hovering the equipped slot must restore the saved pairing without removing it or saving.");
            foreach (var frame in WaitForScreen(snapshot("DraftTalentEquipped"))) yield return frame;
            press("Continue Player Career Preparation");
            yield return null;
            require(career.Node.action == "PracticeTactics", "Move from talents to match tactics.");
            foreach (var frame in InspectPreparationGuide(press, require, snapshot)) yield return frame;
            foreach (var frame in WaitForScreen(snapshot("DraftTactics"))) yield return frame;
            press("Start Player Career Practice Match");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftLoading"))) yield return frame;
            while (!playerCareer.StandaloneMatchReady) yield return null;
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftField"))) yield return frame;
            var ready = Saved();
            foreach (var item in InspectMatchControls(press, require, snapshot, discard)) yield return item;
            require(Saved() == ready, "In-match adjustments must not rewrite the pre-match checkpoint.");
            Button[] Cards() => GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Participant ",
                StringComparison.Ordinal)).ToArray();
            // Use the normal clock, processing one second per frame up to the first encounter.
            for (int n = 0; n < 180 && Cards().Length == 0; n++)
            {
                playerCareer.AdvancePracticeMatch(1f);
                yield return null;
            }
            playerCareer.AdvancePracticeMatch(1f);
            yield return null;
            var cards = Cards();
            require(cards.Length >= 2, "Both teams must take part in the first encounter.");
            var feed = GetComponentsInChildren<Transform>().Single(t => t.name == "Career Match Log");
            string report = feed.Find("Simple/SimpleText").GetComponent<Text>().text;
            require(report.Contains("forming") || report.Contains("集结"), "The scheduler must announce the live gank.");
            foreach (var card in cards)
            {
                int side = card.name[^3] - '1', slotIndex = card.name[^1] - '1';
                var hero = card.transform.Find("Hero");
                var rank = legend.MasteryName(career.PracticeHeroMastery(side, slotIndex));
                require(hero.Find("Level").GetComponent<Text>().text == rank &&
                    int.TryParse(card.transform.Find("lv/lv").GetComponent<Text>().text, out int level) && level > 0 &&
                    card.transform.Find("hp/img_hp").localScale.x is >= 0 and <= 1 &&
                    card.transform.Find("Statuts/Spirit/Progress/SpiritValue").localScale.x is >= 0 and <= 1 &&
                    card.transform.Find("Statuts/Stress/Progress/StressValue").localScale.y is >= 0 and <= 1,
                    "Each combatant needs separate mastery, in-match level and remaining health.");
            }
            foreach (var frame in WaitForScreen(snapshot("DraftEncounter"))) yield return frame;
            press("Compare Career Encounter");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftCompare"))) yield return frame;
            foreach (var step in CheckEncounterComparison(cards, press, require)) yield return step;
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(cards.All(card => card.isActiveAndEnabled) && Saved() == ready,
                "Escape from the comparison should restore the same lineup without resolving it.");
            press("Compare Career Encounter");
            yield return null;
            press("Inspect Encounter Hero 0");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftAlly"))) yield return frame;
            press("Switch Career Combatant Team");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftOpponent"))) yield return frame;
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(Saved() == ready, "Inspecting the first encounter must not settle a match.");
            press("Start Career Encounter");
            yield return null;
            require(playerCareer.StandaloneHasBoard && Saved() == ready, "Enter the original board before settling the match.");
            foreach (var frame in WaitForScreen(snapshot("DraftBoard"))) yield return frame;
            Debug.Log($"Practice live encounter entered for {cards.Length} participants without changing the match save.");
            // Inject only the error condition. All navigation, save and match state belong to the live scrim.
            var stopped = playerCareer.StandaloneMatch;
            int beforeFailure = stopped.TickCount;
            bool unsupported = Screen.width == 1920;
            playerCareer.SimulateEncounterFailure(unsupported);
            playerCareer.AdvancePracticeMatch(8);
            yield return null;
            foreach (var frame in WaitForScreen(snapshot(unsupported ? "DraftUnsupported" : "DraftMissing"))) yield return frame;
            var message = feed.Find("Simple/SimpleText").GetComponent<Text>();
            string expectedNotice = unsupported ? LegacyTitleGameSettings.Localize("规则", "rules")
                : LegacyTitleGameSettings.Localize("战斗数据", "battle data");
            require(message.isActiveAndEnabled && message.text.Contains(expectedNotice) &&
                message.cachedTextGenerator.characterCountVisible >= message.text.Length &&
                !Control("Btn_Tactic").GetComponent<Button>().IsInteractable() &&
                !Control("Btn_Statistic").GetComponent<Button>().IsInteractable() &&
                !Control("Btn_Economic").GetComponent<Button>().IsInteractable() &&
                stopped.TickCount == beforeFailure && stopped.Result == null && Saved() == ready,
                "Explain the failure without advancing the stopped match or rewriting the checkpoint.");
            var hud = GetComponentsInChildren<Transform>().Single(t => t.name == "Original Player Career Match Spectator");
            ClickStandalone(hud.GetComponentsInChildren<Button>().Single(b => b.name == "Btn_Back"));
            yield return null;
            require(!playerCareer.StandaloneMatchReady && Saved() == ready, "Leave the interrupted encounter.");
            foreach (var frame in WaitForScreen(snapshot("DraftBackToCareer"))) yield return frame;
            press("Continue Player Career");
            while (loadingProfile) yield return null;
            yield return null;
            float reloadLimit = Time.realtimeSinceStartup + 12;
            while (!playerCareer.StandaloneMatchReady && Time.realtimeSinceStartup < reloadLimit) yield return null;
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftReload"))) yield return frame;
            require(playerCareer.StandaloneMatchReady && playerCareer.StandaloneMatch != stopped &&
                playerCareer.StandaloneMatch.Result == null &&
                playerCareer.StandaloneMatch.TickCount < beforeFailure && Saved() == ready,
                "Restart the same scrim from the unchanged pre-match save.");
        }
    }
}
#endif
