#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable CheckFpsMapReport(Transform report, LegacyOpeningFpsMatchResult result,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var card = result.DisplayStatistics();
            var common = report.Find("Common");
            var mvp = common.Find("MVP");
            var winners = card.Players.Where(player => player.Side == card.WinnerSide).ToArray();
            var best = winners.OrderByDescending(player => player.Rating).ThenByDescending(player => player.Kills).First();
            if (best.Rating == 0 && best.Kills == 0)
                best = winners.Last();
            var member = league.CurrentFpsParticipant(result.Fixture, best.MemberId, home.CurrentDate).Member;
            require(member != null && best.Positions.Count == 0 && string.IsNullOrEmpty(best.Nation),
                "Use the older map fixture without saved roles or nationality.");
            var identity = member.Draft.PlayerIdentity;
            string Caption(Transform parent, string path) => parent.Find(path).GetComponent<Text>().text;
            require(Caption(mvp, "nation/img_nation/nationName") == LegacyRegionLabels.Origin(
                league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation), identity.Nation, identity.Region) &&
                mvp.Find("nation/img_nation").GetComponent<Image>().sprite != null &&
                Caption(mvp, "Position/Position/Position1/Text") == LegacyOpeningFpsPresentation.RoleLabel(member.Draft.Positions[0]) &&
                Caption(mvp, "start/Text") == LegacyTitleGameSettings.Localize("首发", "Starter") &&
                Caption(common, "MvpKDA/Kill/Value") == best.Kills.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                "Recover the winning player by ID with the correct native captions.");
            if (result.GameNumber != 1)
                yield break;
            IEnumerable Capture(string name)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsReport" + name))) yield return step;
            }
            var stats = common.Find("Statistics");
            var accuracy = stats.Find("team1/title/Accuracy").GetComponent<Button>();
            ClickStandalone(accuracy);
            foreach (var step in Capture("Counts")) yield return step;
            var lead = card.Players.OrderByDescending(player => player.Shots == 0 ? 0f :
                (float)player.Hits / player.Shots).First();
            var cell = stats.Find($"team{lead.Side + 1}/player{lead.Slot + 1}/Accuracy").GetComponent<Text>();
            string units = $"{lead.Hits}/{lead.Shots}";
            require(cell.text == units && cell.color == Color.yellow, "Mark the hit-rate leader in count mode.");
            ClickStandalone(mvp.Find("Head").GetComponent<Button>());
            foreach (var step in Capture("Mvp")) yield return step;
            var detail = report.Find("FPS Report Profile");
            string Selected() => Caption(detail, "Map Player/Nickname");
            require(Selected() == best.Nickname && !accuracy.IsInteractable(), "Open this MVP, not the same slot on the other team.");
            ClickStandalone(detail.Find("Map Player/Next Player").GetComponent<Button>());
            foreach (var step in Capture("Next")) yield return step;
            require(Selected() == card.Players[(best.Side * 5 + best.Slot + 1) % card.Players.Count].Nickname,
                "Next player must follow the original map order.");
            ClickStandalone(detail.Find("Map Player/Previous Player").GetComponent<Button>());
            yield return null;
            foreach (string tab in new[] { "Fights", "Utility" })
            {
                ClickStandalone(detail.Find("Map Player/Player " + tab).GetComponent<Button>());
                yield return null;
                var viewer = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Replay");
                var history = viewer.Find("FPS Round History/Rounds");
                require(history != null && !report.gameObject.activeInHierarchy, "Open the selected player's history.");
                yield return new WaitForSecondsRealtime(.45f);
                foreach (var step in Capture(tab)) yield return step;
                ClickStandalone(history.Find("Return").GetComponent<Button>());
                yield return null;
                require(detail.gameObject.activeInHierarchy && Selected() == best.Nickname && cell.text == units,
                    "Keep the same report, MVP, and units when leaving player history.");
            }
            ClickStandalone(detail.Find("Current Player/Btn_Close").GetComponent<Button>());
            yield return null;
            ClickStandalone(stats.Find("team2/title/Accuracy").GetComponent<Button>());
            yield return null;
            require(cell.text.Contains("%"), "The other team header restores percentages.");
            ClickStandalone(report.Find("FPS Map Development").GetComponent<Button>());
            foreach (var step in Capture("ReadOnly")) yield return step;
            require(report.Find("FPS Growth Panel/Apply FPS Lineup") == null, "An archived report cannot change the lineup.");
            ClickStandalone(report.Find("FPS Growth Panel/Close FPS Growth").GetComponent<Button>());
            yield return null;

            foreach (int number in new[] { 2, 1 })
            {
                ClickStandalone(report.Find("FPS Report Map " + number).GetComponent<Button>());
                foreach (var step in Capture("Map" + number)) yield return step;
                report = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                var current = report.Find("FPS Report Map " + number).GetComponent<Button>();
                require(!current.IsInteractable() && current.GetComponentInChildren<Text>().color == (Color)new Color32(255, 210, 104, 255) &&
                    report.Find("Prepare Next FPS Map") == null, "Indicate just the active map on the archived report.");
            }
        }

        private IEnumerable CheckFpsIntermission(LegacyOpeningFpsMatchResult game, Action<string> press,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            // Reopen the completed second map as a live intermission only inside this isolated product.
            int[] Order() => league.GetFpsLineups(game.Fixture).Player.Select(member => member.Id).ToArray();
            var before = Order();
            var card = game.DisplayStatistics();
            string oldName = card.Players.First(p => p.Side == 0 && p.Slot == 0).Nickname;
            int originalId = card.Players.First(p => p.Side == 0 && p.Slot == 0).MemberId;
            var report = home.CheckFpsIntermission(game);
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsIntermission" + page))) yield return step;
            }
            foreach (var step in Capture("Report")) yield return step;
            press("FPS Map Development");
            foreach (var step in Capture("Growth")) yield return step;
            var panel = report.Find("FPS Growth Panel");
            string Value(string path) => panel.Find(path).GetComponent<Text>().text;
            string bonus = Value("Series Win Bonus");
            string history = Value("Growth " + originalId);
            require(Value("Player " + originalId) == oldName && !report.Find("Btn_Finish").gameObject.activeSelf,
                "Keep the played map separate from the new lineup.");
            press("Change FPS Slot 0");
            foreach (var step in Capture("Select")) yield return step;
            string first = Value("Slot Abilities");
            press("Switch FPS Slot");
            foreach (var step in Capture("Other")) yield return step;
            require(Order().SequenceEqual(before) && first != Value("Slot Abilities") &&
                Value("Series Win Bonus") == bonus && Value("Growth " + originalId) == history,
                "Previewing the other position must not change history, bonuses, or starters.");
            press("Apply FPS Lineup");
            foreach (var step in Capture("Changed")) yield return step;
            require(Order()[0] == before[1] && Order()[1] == before[0] && Value("Series Win Bonus") == bonus &&
                Value("Growth " + originalId) == history && Value("Player " + originalId) == oldName,
                "A starter swap must not change the archived growth or count win bonuses twice.");
            press("Close FPS Growth");
            yield return null;
            ClickStandalone(report.Find("Common/Statistics/team1/player1/name").GetComponent<Button>());
            foreach (var step in Capture("Played")) yield return step;
            var profile = report.Find("FPS Report Profile");
            require(profile.Find("Map Player/Nickname").GetComponent<Text>().text == oldName,
                "The match report followed the new starter into a past map.");
            ClickStandalone(profile.Find("Current Player/Btn_Close").GetComponent<Button>());
            yield return null;
            press("FPS Map Development");
            yield return null;
            press("Change FPS Slot 0");
            yield return null;
            press("Apply FPS Lineup");
            yield return null;
            require(Order().SequenceEqual(before) && Value("Series Win Bonus") == bonus, "Restore the opening lineup.");
            press("Close FPS Growth");
            yield return null;
            press("Prepare Next FPS Map");
            foreach (var step in Capture("Prepare")) yield return step;
            require(!report || !report.gameObject.activeInHierarchy, "Return from the intermission to preparation.");
        }

        private IEnumerable CheckFpsBonusTab(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            for (int i = league.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                require(league.Recruitment.Market(day).Any(c => league.Recruitment.TrySign(c, day, terms)),
                    "Fill the FPS bench from the free market.");

            var before = league.ProjectFpsBonuses(fixture).ToArray();
            var reserve = before.Last();
            var outgoing = before[0];
            long funds = league.Balance;
            string Row(int id) => "Bonus Player " + id;
            string Value(int id, string label) => button(Row(id)).transform.Find(label).GetComponent<Text>().text;
            string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount, true);
            bool Starts(int id) => league.GetFpsLineups(fixture).Player[0].Id == id;
            require(reserve.FirstMap == 0 && reserve.Bonus > 0 && outgoing.FirstMap == 1, "Expected an unused paid reserve.");
            const LegacyOpeningSettings.EmailType resultMail = LegacyOpeningSettings.EmailType.MatchResult;
            bool originalMail = league.Settings.IsEmailEnabled(resultMail);
            league.Settings.SetEmailEnabled(resultMail, false);
            foreach (string tab in new[] { "Cup", "Overview", "Tactic", "Bonus" })
            {
                press("FPS " + tab + " Tab");
                yield return null;
                var active = (RectTransform)button("FPS " + tab + " Tab").transform;
                var marker = (RectTransform)active.parent.Find("Btn_Select");
                require(Vector2.Distance(active.anchoredPosition, marker.anchoredPosition) < 1f, "Wrong FPS tab highlight.");
            }
            press(Row(reserve.Member.Id));
            yield return null;
            require(button("Start Reserve").transform.parent.Find("Estimated Net").GetComponent<Text>().text ==
                LegacyOpeningFpsPresentation.BlockedResultMessage &&
                Value(outgoing.Member.Id, "Action") == LegacyTitleGameSettings.Localize("换下此人", "Replace"),
                "Blocked result mail must hide any net and bonus changes.");
            foreach (var frame in capture("Blocked")) yield return frame;
            press("Cancel Reserve");
            yield return null;
            league.Settings.SetEmailEnabled(resultMail, true);
            press("FPS Overview Tab");
            yield return null;
            press("FPS Bonus Tab");
            yield return null;
            foreach (var frame in capture("Budget")) yield return frame;
            foreach (var entry in before)
            {
                var card = button(Row(entry.Member.Id));
                var face = card.transform.Find("Head");
                require(face.GetComponent<LegacyRosterFaceView>().isActiveAndEnabled &&
                    face.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    card.transform.Find("Player").GetComponent<Text>().text == entry.Member.Draft.PlayerIdentity.Nickname,
                    "Each bonus row needs its own non-blocking lineup portrait and name.");
            }
            press(Row(reserve.Member.Id));
            yield return null;
            require(!button("Start Reserve").interactable && before.Take(5).All(p =>
                Value(p.Member.Id, "Action") == Money(reserve.Bonus)), "Keep all previous participants in the estimate.");
            for (int i = 0; i < 5; i++)
                require(Value(before[i].Member.Id, "Role").Contains("−10%") != LegacyOpeningLeague.MatchesFpsRole(reserve.Member, i),
                    "Show a position penalty only where the selected reserve has one.");
            foreach (var frame in capture("Compare")) yield return frame;
            press(Row(outgoing.Member.Id));
            foreach (var frame in capture("Replace")) yield return frame;
            string Summary() => button("Start Reserve").transform.parent.Find("Change Summary").GetComponent<Text>().text;
            long projected = before.Where(p => p.Starts || p.FirstMap > 0).Sum(p => p.Bonus) + reserve.Bonus;
            require(Starts(outgoing.Member.Id) && Summary().Contains(Money(league.MatchRevenue(fixture, true) - projected)),
                "Preview the new net before committing.");
            press("Cancel Reserve");
            yield return null;
            require(Starts(outgoing.Member.Id) && button("Start Reserve") == null, "Cancel must discard the choice.");
            press(Row(reserve.Member.Id));
            yield return null;
            press(Row(outgoing.Member.Id));
            yield return null;
            press("Start Reserve");
            yield return null;
            require(Starts(reserve.Member.Id), "Confirm the reserved starting slot.");
            press(Row(outgoing.Member.Id));
            yield return null;
            require(Value(reserve.Member.Id, "Action") == Money(-reserve.Bonus) &&
                Value(before[1].Member.Id, "Action") == LegacyTitleGameSettings.Localize("不变", "No change"),
                "Only replacing the unused reserve may reduce the bonus.");
            press(Row(reserve.Member.Id));
            foreach (var frame in capture("Restore")) yield return frame;
            press("Start Reserve");
            yield return null;
            league.Settings.SetEmailEnabled(resultMail, originalMail);
            require(Starts(outgoing.Member.Id) && funds == league.Balance, "Restoring the lineup must not charge the estimate.");
            press("FPS Cup Tab");
            yield return null;
        }

        private IEnumerable InspectManagerMatchLoading(LegacyOpeningLeague.PlayerFixture fixture, bool fps,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var screen = home.transform.parent.Find("UILoadingMatch");
            require(screen != null && screen.gameObject.activeInHierarchy, "Missing original match loading panel.");
            var board = screen.Find("GameBoard");
            var slider = board.Find("progress").GetComponent<Slider>();
            float first = Time.realtimeSinceStartup;
            while (slider != null && slider.value < .8f && Time.realtimeSinceStartup - first < 5)
                yield return null;
            Canvas.ForceUpdateCanvases();
            Text Read(string path) => board.Find(path).GetComponent<Text>();
            require(slider != null && slider.value >= .8f && !slider.IsInteractable() &&
                Read("txt_loading").text.Contains(LegacyTitleGameSettings.English ? "Loading" : "载入") &&
                Read("txt_hintInfo").cachedTextGenerator.characterCountVisible > 0 &&
                screen.Find("img_bg").GetComponent<Image>().raycastTarget,
                "The loading tip and progress must be visible with input blocked.");
            var rivals = league.GetMatchTeam(fixture.Team2Id);
            var corners = new Vector3[4];
            float right = float.NegativeInfinity;
            var lineups = fps ? league.GetFpsLineups(fixture) : default;
            for (int side = 1; side <= 2; side++)
            {
                var team = side == 1 ? league.PlayerTeam : rivals;
                require(Read($"txt_team{side}").text == team.Name &&
                    board.Find($"clubicon{side}").GetComponent<LegacyClubBadgeView>() != null,
                    "Load the active clubs in player-first order.");
                for (int i = 0; i < 5; i++)
                {
                    var player = (RectTransform)board.Find($"players_team{side}").GetChild(i);
                    player.GetWorldCorners(corners);
                    require(corners[0].x > right && corners[2].x > corners[0].x,
                        "Both rows need five separate, left-to-right player portraits.");
                    right = corners[2].x;
                    var head = player.Find("Head");
                    var name = head.Find("name").GetComponent<Text>();
                    var identity = (fps ? side == 1 ? lineups.Player[i] : lineups.Opponent[i] : team.Members[i]).Draft.PlayerIdentity;
                    require(name.text == (string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname) &&
                        name.cachedTextGenerator.characterCountVisible >= name.text.Length && head.Find("head").GetComponent<Image>().sprite != null,
                        $"Loading lineup mismatch for team {side}, slot {i}.");
                }
            }
            foreach (var step in capture("Loading")) yield return step;
            while (screen != null && screen.gameObject.activeInHierarchy && Time.realtimeSinceStartup - first < 5)
                yield return null;
            require(screen == null || !screen.gameObject.activeInHierarchy, "Loading must give input back to the match.");
        }
        private static LegacyOpeningLeague CreateShopClub(int teamSeed = 17729, int playerSeed = 1729)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS,
                2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, teamSeed, playerSeed);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            return source;
        }

        private IEnumerator InspectFpsPeriods(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            careerMenu.Hide();
            league = CreateShopClub(17740, 1740);
            league.ManagerTutorial.SetEnabled(false);
            var fixture = league.GetNextPlayerFixture(league.OpeningDate, _ => false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, fixture.Date);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            var (first, second) = league.GetFpsLineups(fixture);
            const int map = LegacyFpsBattlefield.DefaultMapId;
            // These two generated lineups reach 15-15 with the normal rules.
            const int seed = 38474;
            int settlements = 0;
            var viewer = new LegacyOpeningFpsSpectatorView(home.transform, league, fixture, first, second,
                seed, map, _ => settlements++, () => { });
            var hud = home.transform.Find("FPS Spectator");
            void Click(string path) => ClickStandalone(hud.Find(path).GetComponent<Button>());
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsPeriods" + page))) yield return step;
            }
            IEnumerable WatchRound(int round)
            {
                const string picker = "FPS Round History/Rounds/Round picker";
                Click(picker + "/Round " + round);
                for (int i = 0; i < 160 && home.transform.Find("FPS Instant Replay") == null; i++)
                {
                    viewer.Advance(0.1f);
                    yield return null;
                }
                var clip = home.transform.Find("FPS Instant Replay");
                string label = LegacyTitleGameSettings.Localize($"回看第 {round} 回合", $"Replay R{round}");
                require(clip != null && clip.Find("Player 2-1/selected").gameObject.activeSelf &&
                    clip.Find("GameController/txt_timer").GetComponent<Text>().text.StartsWith(label),
                    "Replay must follow the pinned opponent in round " + round);
                foreach (var item in Capture("Replay" + round)) yield return item;
                ClickStandalone(clip.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(hud.Find(picker).gameObject.activeInHierarchy && hud.Find("Player 2-1/selected").gameObject.activeSelf,
                    "Return to the round picker with the live selection unchanged.");
            }
            void CheckClocks(LegacyFpsMatchFrame frame)
            {
                int round = frame.RoundTicksRemaining / 2, board = frame.TicksRemaining / 2;
                require(hud.Find("GameController/txt_timer").GetComponent<Text>().text == $"{round / 60:00}:{round % 60:00}" &&
                    hud.Find("GameScoreBoard/txt_roundTime").GetComponent<Text>().text == $"{board / 60:00}'{board % 60:00}''",
                    $"Both FPS clocks must follow their own counters in round {frame.Round}.");
            }
            try
            {
                yield return null;
                Click("Player 2-1");
                bool clockChecked = false, startedOnDefense = viewer.DisplayedRound.FirstOnDefense;
                for (int round = 1; round <= 120; round++)
                {
                    for (int step = 0; step < 48 && !viewer.ReviewingRound; step++)
                    {
                        viewer.Advance(3f);
                        var frame = viewer.DisplayedRound;
                        if (step == 0)
                        {
                            CheckClocks(frame);
                            if (round is 16 or 31 or 34)
                            {
                                require(frame.Round == round && frame.FirstOnDefense == (round == 34 ? startedOnDefense : !startedOnDefense) &&
                                    frame.Overtime == (round > 30 ? 1 : 0), "Switch at 16 and 34 and retain sides into round 31.");
                                foreach (var item in Capture("Live" + round)) yield return item;
                            }
                        }
                        if (clockChecked || !frame.BombPlanted || frame.TicksRemaining < 24 ||
                            frame.LastRound?.Round == round || viewer.ReviewingRound) continue;
                        CheckClocks(frame);
                        Click("GameController/Btn_Play");
                        viewer.Advance(2f);
                        require(viewer.DisplayedRound.RoundTick == frame.RoundTick, "Pause must stop both clocks.");
                        foreach (var item in Capture("Plant")) yield return item;
                        Click("GameController/Btn_Play");
                        viewer.Advance(1f);
                        var next = viewer.DisplayedRound;
                        if (next.LastRound?.Round == round) continue;
                        CheckClocks(next);
                        require(frame.RoundTicksRemaining == next.RoundTicksRemaining && next.TicksRemaining < frame.TicksRemaining,
                            "The bomb countdown runs while the regulation clock stays at planting time.");
                        foreach (var item in Capture("Running")) yield return item;
                        clockChecked = true;
                    }
                    require(viewer.ReviewingRound && viewer.DisplayedRound.Round == round, "Missing review for round " + round);
                    var score = viewer.DisplayedRound;
                    var review = hud.Find("FPS Round Review");
                    if (round is 15 or 30 or 33)
                    {
                        foreach (var item in Capture("Reset" + round)) yield return item;
                        string phase = round == 30 ? LegacyTitleGameSettings.Localize("加时", "Overtime")
                            : LegacyTitleGameSettings.Localize("换边", "Side switch");
                        var summary = review.Find("txt_roundDesc").GetComponent<Text>();
                        require(summary.text.Contains(phase) && summary.text.Contains("$800") &&
                            summary.cachedTextGenerator.characterCountVisible >= summary.text.Length,
                            $"Next-round economy missing at {round}: {summary.text}");
                    }
                    bool final = score.WinnerSide.HasValue;
                    if (final)
                    {
                        require(clockChecked && round >= 34 && score.Overtime > 0, "Complete an overtime map with a plant.");
                        foreach (var item in Capture("Final")) yield return item;
                        Click("FPS Round Review/Round history");
                        yield return null;
                        const string records = "FPS Round History/Rounds/";
                        Click(records + "Page/Pick round");
                        foreach (var item in Capture("Overtime")) yield return item;
                        require(hud.Find(records + "Round picker/Round " + round) != null, "Keep absolute overtime round numbers.");
                        for (int stage = score.Overtime - 1; stage >= 0; stage--)
                        {
                            Click(records + "Round picker/Previous stage");
                            yield return null;
                            int firstRound = stage == 0 ? 1 : 31 + (stage - 1) * LegacyFpsMatchSimulation.OvertimeRounds;
                            require(hud.Find(records + "Round picker/Round " + firstRound) != null,
                                "Return through every overtime period back to regulation.");
                        }
                        foreach (var item in Capture("Previous")) yield return item;
                        foreach (var item in WatchRound(16)) yield return item;
                        for (int stage = 1; stage <= score.Overtime; stage++)
                        {
                            Click(records + "Round picker/Next stage");
                            yield return null;
                            int firstRound = 31 + (stage - 1) * LegacyFpsMatchSimulation.OvertimeRounds;
                            foreach (var item in WatchRound(firstRound)) yield return item;
                        }
                        Click(records + "Round picker/Rounds");
                        yield return null;
                        Click(records + "Return");
                        yield return null;
                        require(settlements == 0 && viewer.DisplayedRound == score, "History cannot settle or advance the match.");
                    }
                    yield return null;
                    Click("FPS Round Review/Btn_Finish");
                    yield return null;
                    if (!final) continue;
                    require(settlements == 1, "Settle the last overtime round once.");
                    Debug.Log($"Standalone overtime completed {score.FirstScore}-{score.SecondScore} in {round} rounds");
                    yield break;
                }
                require(false, "The seeded overtime fixture did not settle.");
            }
            finally { viewer.Dispose(); }
        }

        private IEnumerator InspectFpsMatch(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require, bool manual)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var source = CreateShopClub();
            if (!manual)
            {
                var roster = source.AllPlayerMembers.ToArray();
                var edits = roster.Select(member => new LegacyOpeningLeague.PlayerEdit(member.Draft.PlayerIdentity)).ToArray();
                for (int slot = 0; slot < 2; slot++)
                {
                    var old = edits[slot];
                    edits[slot] = new LegacyOpeningLeague.PlayerEdit(slot == 0 ? "NightWatch88" : "CrossRoad99",
                        old.FirstName, old.LastName, old.Nation, old.CustomFigure);
                }
                require(source.ApplyCurrentPlayerEdits(roster, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                    "Carry edited names through the role swap, knife feed and purchase receipt.");
            }
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var day = fixture.Date;
            league = source;
            source.ManagerTutorial.SetEnabled(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(source, day);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot((manual ? "FpsOpening" : "FpsMatch") + page))) yield return step;
            }
            require(home.TryShowMatchDay(day, _ => false), "Open the regular match from the FPS calendar.");
            foreach (var step in Capture("Overview")) yield return step;
            var starters = source.GetFpsLineups(fixture).Player;
            var original = starters[0].Id;
            var alternate = starters[1].Id;
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            void CheckLabel(Transform parent, string path, string expected = null)
            {
                var number = parent.Find(path).GetComponent<Text>();
                require(number.isActiveAndEnabled && !string.IsNullOrEmpty(number.text) &&
                    (expected == null || number.text == expected) &&
                    number.cachedTextGenerator.vertexCount >= number.text.Count(c => !char.IsWhiteSpace(c)) * 4,
                    $"Missing glyphs in {parent.name}/{path} for {number.text}.");
            }

            for (int slot = 0; slot < 5; slot++)
                CheckLabel(button($"Fps Lineup Slot {slot}").transform.parent, "t1/index", (slot + 1).ToString());
            var manager = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Tactic Manager");
            var rows = manager.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Tactic Rating ")).ToArray();
            require(rows.Length == 10, "Show five defensive and five attacking tactics.");
            CheckLabel(manager, "LineUp/title");
            CheckLabel(manager, "Tactic/TacticExp/Title");
            CheckLabel(manager, "Tactic/T_Overall/Image/Text");
            CheckLabel(manager, "Tactic/CT_Overall/Image/Text");
            foreach (var row in rows)
            {
                CheckLabel(row, "Image/Text");
                CheckLabel(row, "Btn_Levelup/Text", "+1");
            }
            require(source.PendingFpsVeto(fixture) == null, "Viewing tactics must not open the veto.");
            press("Fps Lineup Slot 0");
            yield return null;
            press("Fps Lineup Candidate 1");
            foreach (var step in Capture("Starter")) yield return step;
            var profile = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
            if (LegacyTitleGameSettings.English)
            {
                var captions = profile.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                require(new[] { "Potential", "Current rating", "Potential rating", "Condition", "Traits" }
                    .All(captions.Contains) && captions.All(s => !s.Any(c => c >= '一' && c <= '鿿')),
                    "The English FPS profile must localize all visible labels.");
            }
            foreach (string section in new[] { "status", "characteristic" })
            {
                var header = profile.GetComponentsInChildren<Transform>().Single(t =>
                    t.name == section && t.Find("Title") != null);
                CheckLabel(header, "Title");
            }
            require(source.GetFpsLineups(fixture).Player[0].Id == alternate, "Swap two starters.");
            press("Fps Lineup Candidate 1");
            require(source.GetFpsLineups(fixture).Player[0].Id == original, "Restore the original starter.");
            press("Btn_StartMatch");
            foreach (var step in Capture("Veto")) yield return step;

            Transform Cards() => transform.Find("FPS Map Draft/MapSelect/Content");
            var cards = Cards();
            Button Available() => cards.Cast<Transform>().Select(card => card.Find("btnBan").GetComponent<Button>())
                .FirstOrDefault(b => b.isActiveAndEnabled && b.IsInteractable());
            float deadline = Time.realtimeSinceStartup + 10;
            while (Available() == null && Time.realtimeSinceStartup < deadline) yield return null;
            foreach (var step in InspectVetoLineup(source, fixture, Capture, require)) yield return step;
            var ban = Available();
            require(ban != null, "The local club must be able to ban a map.");
            string banned = ban.transform.parent.name;
            ClickStandalone(ban);
            yield return null;
            press("Pause FPS Veto");
            foreach (var step in Capture("Paused")) yield return step;
            var veto = source.PendingFpsVeto(fixture);
            require(veto != null && veto.Turn > 0, "Return to preparation with a saved ban.");
            int turns = veto.Turn;
            press("Btn_StartMatch");
            yield return null;
            require(Cards().Find(banned + "/Ban").gameObject.activeInHierarchy && turns == veto.Turn,
                "Resuming must go directly to the same veto.");
            ClickStandalone(Cards().GetChild(0).Find("btnVS").GetComponent<Button>());
            foreach (var step in Capture("Comparison")) yield return step;
            var comparison = transform.Find("FPS Tactic Comparison");
            var attack = comparison.Find("Button_T").GetComponent<Button>();
            var defend = comparison.Find("Button_CT2").GetComponent<Button>();
            ClickStandalone(attack);
            ClickStandalone(defend);
            foreach (var step in Capture("VetoOtherSide")) yield return step;
            require(!attack.interactable && !defend.interactable && source.PendingFpsVeto(fixture).Turn == turns,
                "Review the reverse sides without advancing veto.");
            ClickStandalone(comparison.Find("Btn_Finish").GetComponent<Button>());
            yield return null;
            press("BtnPass");
            foreach (var step in Capture("Selection")) yield return step;
            require(Cards().Cast<Transform>().Count(c => c.Find("Ban").gameObject.activeInHierarchy) == 3,
                "A BO1 map selection requires exactly three bans.");
            press("Confirm FPS Maps and Prepare");
            foreach (var step in Capture("Locked")) yield return step;
            var picked = source.NextFpsSeriesMap(fixture);
            require(picked.HasValue, "Confirming a map must lock its order before entering the knife round.");
            press("Btn_StartMatch");
            yield return null;
            foreach (var step in InspectManagerMatchLoading(fixture, true, Capture, require)) yield return step;
            var knife = transform.Find("FPS Knife Round");
            var map = LegacyFpsBattlefield.AvailableMaps.Single(m => m.MapId == picked.Value);
            require(knife != null && transform.Find("Knife Arena/Battlefield").GetComponent<Image>().sprite ==
                Resources.Load<Sprite>(map.TextureResourcePath), "Show the locked map during the knife round.");
            yield return new WaitForSecondsRealtime(2.8f);
            foreach (var step in Capture("Knife")) yield return step;
            var play = knife.Find("ChooseSidePanel/Start").GetComponent<Button>();
            deadline = Time.realtimeSinceStartup + 30;
            while (!(play.isActiveAndEnabled && play.IsInteractable()) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Sides")) yield return step;
            string openingTactic = null;
            foreach (var step in InspectDaggerComparison(knife, Capture, require, manual ? name => openingTactic = name : null))
                yield return step;
            ClickStandalone(play);
            deadline = Time.realtimeSinceStartup + 10;
            while (transform.Find("FPS Spectator") == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (manual)
            {
                foreach (var step in Capture("OpeningPlan")) yield return step;
                var opening = transform.Find("FPS Spectator/FPS Round Tactics");
                require(opening != null && opening.GetComponentsInChildren<Button>().Any(row =>
                    row.name == openingTactic && row.transform.Find("select").gameObject.activeInHierarchy),
                    "Carry the specific knife-round choice through into the first-round plan.");
                ClickStandalone(opening.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(!opening || !opening.gameObject.activeSelf, "Start round 1 with the proposed plan.");
            }
            foreach (var step in Capture("Live")) yield return step;
            require(transform.Find("Knife Arena") == null &&
                transform.Find("FPS Spectator/Battlefield").GetComponent<Image>().sprite ==
                Resources.Load<Sprite>(map.TextureResourcePath), "The observer must run the confirmed map.");
            var live = transform.Find("FPS Spectator");
            var field = live.Find("Battlefield");
            var slots = Enumerable.Range(0, 10).Select(i => field.Find($"Player {i / 5 + 1}-{i % 5 + 1}")).ToArray();
            bool Aiming(Transform slot) => slot.Find("Facing").gameObject.activeInHierarchy;
            deadline = Time.realtimeSinceStartup + 6f;
            while (!slots.Any(Aiming) && Time.realtimeSinceStartup < deadline) yield return null;
            require(slots.Any(Aiming), "The live round must show player headings.");
            foreach (var slot in slots)
            {
                var body = slot.Find("Body").GetComponent<Image>();
                var light = slot.Find("Facing").GetComponent<Image>();
                var digit = slot.Find("Number").GetComponent<Image>();
                require(!light.raycastTarget && !body.raycastTarget && !digit.raycastTarget &&
                    light.sprite.name == "fps_player_view" && slot.Find("Shadow").GetComponent<Image>().sprite.name == "fps_player_shadow" &&
                    (!Aiming(slot) || (body.rectTransform.rect.width > 41 && body.rectTransform.rect.width < 42 &&
                        Vector2.Dot(light.rectTransform.anchoredPosition.normalized, body.rectTransform.up) > .99f &&
                        Quaternion.Angle(digit.transform.localRotation, Quaternion.identity) < .01f)),
                    "Facing, shadow, digit or heading layer is wrong for " + slot.name);
            }
            var feed = live.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMPro.TMP_Text>();
            foreach (var step in Capture("Headings")) yield return step;
            string verb = LegacyTitleGameSettings.Localize(" 使用了战术 ", " used tactic ");
            int Occurrences(string value) => feed.text.Split(new[] { value }, StringSplitOptions.None).Length - 1;
            if (manual)
            {
                var chosen = LegacyOpeningFpsTactics.ForMap(picked.Value).Single(option => $"Tactic {option.Id}" == openingTactic);
                require(Occurrences(LegacyOpeningFpsRoundTacticsView.TacticLabel(chosen.Name, false)) == 1,
                    "The first-round feed must name the chosen opening tactic exactly once.");
            }
            require(feed.richText && feed.spriteAsset != null && feed.spriteAsset.spriteCharacterTable.Count == 42 &&
                Occurrences(verb) == (manual ? 1 : 2) &&
                feed.text.Contains("<color=#22a9ff>") && feed.text.Contains("<color=#ff4b2d>"),
                "The opening feed must report each automatic tactic once, using the current CT and T colors.");
            // TMP overwrites its parsed sprite count with a zero field after layout.
            // Check the actual atlas quad emitted by the opening transfer instead.
            bool DrawnWeapon(TMPro.TMP_CharacterInfo entry)
            {
                if (entry.elementType != TMPro.TMP_TextElementType.Sprite || !entry.isVisible)
                    return false;
                var mesh = feed.textInfo.meshInfo[entry.materialReferenceIndex];
                int vertex = entry.vertexIndex;
                return mesh.material.mainTexture == feed.spriteAsset.spriteSheet && vertex + 3 < mesh.vertexCount &&
                    mesh.colors32[vertex].a > 0 && mesh.vertices[vertex + 2].x > mesh.vertices[vertex].x &&
                    mesh.vertices[vertex + 2].y > mesh.vertices[vertex].y;
            }
            require(feed.textInfo.characterInfo.Take(feed.textInfo.characterCount).Any(DrawnWeapon),
                "The opening transfer in this match must show a visible weapon sprite.");
            var call = live.Find("Btn_Setting").GetComponent<Button>();
            var hint = call.transform.Find("SettingDesc").GetComponent<Text>();
            require(!hint.gameObject.activeSelf, "No pending instruction on a new map.");
            var openingBalances = new int[5];
            foreach (var step in InspectOpeningReceipt(live, openingBalances, Capture, require)) yield return step;
            ClickStandalone(call);
            yield return null;
            var tacticsPanel = live.Find("FPS Round Tactics");
            void Plan(string path) => ClickStandalone(tacticsPanel.Find(path).GetComponent<Button>());
            Plan("BuyTendency_Setting/HalfForceBuy");
            Plan("BuyTendency_Setting/Custom");
            foreach (var step in Capture("Queue")) yield return step;
            Plan("Btn_Finish");
            foreach (var step in Capture("Queued")) yield return step;
            require(hint.gameObject.activeInHierarchy && hint.text.Contains(LegacyTitleGameSettings.Localize("第 2 回合", "Round 2")) &&
                hint.text.Contains(LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(LegacyFpsBuyMode.HalfForceBuy)) &&
                hint.text.Contains(LegacyTitleGameSettings.Localize("打开商店", "Shop")), "The confirmed plan and reservation must coexist.");
            var beforeCancel = hint.text;
            ClickStandalone(call);
            yield return null;
            tacticsPanel = live.Find("FPS Round Tactics");
            Plan("BuyTendency_Setting/Custom");
            Plan("Btn_Back");
            yield return null;
            require(hint.text == beforeCancel && hint.gameObject.activeInHierarchy, "Cancel must keep the existing order.");
            var speed = live.Find("GameController/Btn_PlaySpeed").GetComponent<Button>();
            var grid = new LegacyFpsBattlefield(picked.Value);
            float pitch = ((RectTransform)field).rect.width / grid.Width;
            bool InMotion(Transform slot)
            {
                if (!slot.Find("Number").gameObject.activeSelf)
                    return false;
                float x = ((RectTransform)slot).anchoredPosition.x + ((RectTransform)field).rect.width * .5f;
                float dx = x - Mathf.Round(x / pitch) * pitch;
                return dx > 1f && dx < 3.29f;
            }
            bool Fallen(Transform slot) => !slot.Find("Number").gameObject.activeSelf &&
                slot.Find("Body").gameObject.activeSelf && !slot.GetComponent<Image>().raycastTarget;
            bool moved = false, fallen = false;
            for (int i = 0; i < 3; i++) ClickStandalone(speed);
            deadline = Time.realtimeSinceStartup + 50;
            while (live.Find("FPS Custom Equipment") == null && Time.realtimeSinceStartup < deadline)
            {
                if (!moved && slots.Any(InMotion))
                {
                    moved = true;
                    foreach (var step in Capture("Combat")) yield return step;
                }
                if (!fallen && slots.Any(Fallen))
                {
                    fallen = true;
                    foreach (var step in Capture("Fallen")) yield return step;
                }
                yield return null;
            }
            require(moved && fallen, "See combat motion and a click-through fallen marker before the next shop.");
            foreach (var step in Capture("Shop")) yield return step;
            var shop = live.Find("FPS Custom Equipment");
            require(shop != null && shop.gameObject.activeInHierarchy && !speed.IsInteractable() &&
                !call.transform.Find("Text").GetComponent<Text>().text.Contains(LegacyTitleGameSettings.Localize("已预约", "queued")),
                "A confirmed reservation must open the shop once the first round settles.");
            foreach (var step in InspectEquipmentShop(shop, Capture, require)) yield return step;
            ClickStandalone(shop.Find("Panel/Back to tactics").GetComponent<Button>());
            foreach (var step in Capture("Settled")) yield return step;
            tacticsPanel = live.Find("FPS Round Tactics");
            require(tacticsPanel.gameObject.activeInHierarchy && !tacticsPanel.Find("BuyTendency_Setting/HalfForceBuy")
                .GetComponent<Button>().interactable, "Keep the pending economy order on return from the shop.");
            foreach (var step in InspectLastRoundOrders(live, tacticsPanel, openingBalances, Capture, require)) yield return step;
            foreach (var step in ConfirmEquipmentOrder(live, live.Find("FPS Round Tactics"), Capture, require)) yield return step;
            Debug.Log($"Standalone FPS fixture passed: {day:yyyy-MM-dd}, {banned} banned, veto resumed after {turns}, {map.Name} live.");
        }
    }
}
#endif
