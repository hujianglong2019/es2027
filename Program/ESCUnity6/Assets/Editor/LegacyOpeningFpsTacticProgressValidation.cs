using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFpsTacticProgressValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateFpsTacticProgress();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static float FpsExpectedAbility(float ability, int tier) => tier switch
        {
            2 => ability + (ability >= 90 ? 3 : 5),
            1 => ability + (ability >= 90 ? 1 : 3),
            -1 when ability > 5 => ability - 5,
            -2 when ability > 5 => Math.Max(5, ability - 10),
            _ => ability
        };

        private static void CheckStartingMorale(LegacyOpeningLeague league)
        {
            var team = (LegacyOpeningLeague.LeagueTeam)RetireProperty(league, "PlayerTeam");
            var member = team.Members[0];
            var relations = RetireProperty(league, "TeamRelations");
            float initial = (float)InvokeRetirement(relations, "GetMorale", member.Id);
            var player = InvokeRetirement(relations, "Player", member.Id);
            var field = player.GetType().GetField("baseMorale", BindingFlags.Instance | BindingFlags.NonPublic);
            float basis = (float)field.GetValue(player);
            var natural = member.Draft.Abilities.ToArray();
            string[] positions = { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
            float overall = (float)InvokeRetirement(member.Draft, "GetOverallRating", RetireProperty(league, "RatingMagnification"));
            foreach (var (score, tier) in new[] { (7f, 2), (3f, 1), (-2f, 0), (-3f, -1), (-5f, -2) })
            {
                field.SetValue(player, basis + score - initial);
                for (int slot = 0; slot < 5; slot++)
                {
                    var starter = (LegacyFpsStarter)InvokeRetirement(league, "CreateFpsStarter", member, slot);
                    float factor = member.Draft.Positions.Contains(positions[slot]) ? 1f : 0.9f;
                    Require(starter.Abilities.SequenceEqual(natural.Select(value => FpsExpectedAbility(value, tier) * factor)) &&
                        starter.OverallRating == overall && member.Draft.Abilities.SequenceEqual(natural),
                        "Morale must affect all five FPS stats before the position penalty, leaving base stats and overall intact.");
                }
            }
            field.SetValue(player, basis);
        }

        internal static void ValidateFpsTacticProgress()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS Tactics Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var (openingSave, _) = Reload(league, league.OpeningDate);
            CheckStartingMorale(openingSave);
            Require((int)InvokeRetirement(RetireProperty(openingSave, "FpsTactics"), "Experience", 4) == 1000,
                "A first-day save without a tactic journal must open with the original map balance.");
            var day = league.FriendlyFixtures[0].Date.Date;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            var (own, opponent) = league.GetFpsLineups(fixture);
            var first = InvokeRetirement(league, "GetMatchTeam", fixture.Team1Id) as LegacyOpeningLeague.LeagueTeam;
            var second = InvokeRetirement(league, "GetMatchTeam", fixture.Team2Id) as LegacyOpeningLeague.LeagueTeam;
            var canvas = new GameObject("FPS tactics validation", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var presentation = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsPresentation");
                int changes = 0;
                var page = (GameObject)presentation.GetMethod("ShowPregame", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { canvas.transform, league, fixture, null, (Action)(() => changes++), day, null, null });
                SaleButton(page.transform, "Map 4").onClick.Invoke();
                Require(!SaleButton(page.transform, "Tactic Map 4").interactable && changes == 0,
                    "Opening Train must not spend XP or checkpoint a veto.");

                const int mapId = 4;
                var model = RetireProperty(league, "FpsTactics");
                int exp = (int)InvokeRetirement(model, "Experience", mapId);
                var row = page.GetComponentsInChildren<Transform>().First(item => item.name.StartsWith("Tactic Rating ") &&
                    item.Find("Btn_Levelup").GetComponent<Button>().interactable);
                int id = int.Parse(row.name.Substring("Tactic Rating ".Length));
                float initialPower = (float)InvokeRetirement(league, "FpsTacticPower", first, mapId, id);
                int cost = ((int)(initialPower * 100) + 1) * 12;
                row.Find("Btn_Levelup").GetComponent<Button>().onClick.Invoke();
                float improvedPower = (float)InvokeRetirement(league, "FpsTacticPower", first, mapId, id);
                Require(exp == 1000 && changes == 1 && Math.Abs(improvedPower - initialPower - 0.01f) < 0.00001f &&
                    (int)InvokeRetirement(model, "Experience", mapId) == exp - cost &&
                    (int)InvokeRetirement(model, "Experience", 1) == 1000,
                    "The original tactic tab must improve only its own map and persist exactly one price.");
                SaleButton(page.transform, "FPS Overview Tab").onClick.Invoke();
                string mapTitle = page.transform.Find("content/FPS Overview/Map/title").GetComponent<Text>().text;
                Require(mapTitle == $"Train · 战术经验 {exp - cost}" || mapTitle == $"Train · {exp - cost} tactic XP",
                    "Returning to the map grid must show the remaining Train XP.");
                var (beforeVeto, _) = Reload(league, day);
                var dueBeforeVeto = beforeVeto.GetDuePlayerFixture(day, _ => false);
                Require(dueBeforeVeto != null && InvokeRetirement(beforeVeto, "PendingFpsVeto", dueBeforeVeto) == null &&
                    InvokeRetirement(beforeVeto, "NextFpsSeriesMap", dueBeforeVeto) == null &&
                    (int)InvokeRetirement(RetireProperty(beforeVeto, "FpsTactics"), "Experience", mapId) == exp - cost &&
                    Math.Abs((float)InvokeRetirement(beforeVeto, "FpsTacticPower",
                        InvokeRetirement(beforeVeto, "GetMatchTeam", fixture.Team1Id), mapId, id) - improvedPower) < 0.00001f,
                    "Reloading before the veto must preserve only the upgrade.");
                SaleButton(page.transform, "Map 1").onClick.Invoke();
                Require(!SaleButton(page.transform, "Tactic Map 1").interactable && changes == 1,
                    "Another card must retarget the existing tactic tab without charging again.");
                SaleButton(page.transform, "Tactic Map 4").onClick.Invoke();
                var market = RetireProperty(league, "Recruitment");
                var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                    Internal, null, new object[] { 3, 0, 0, 0 }, null);
                Require(HistoryItems(InvokeRetirement(market, "Market", league.OpeningDate))
                    .Any(candidate => (bool)InvokeRetirement(market, "TrySign", candidate, league.OpeningDate, choice)),
                    "An opening free-agent signing must supply an actual reserve.");
                var reserve = HistoryItems(RetireProperty(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
                var role = new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
                int swapSlot = Array.FindIndex(role, position => !reserve.Draft.Positions.Contains(position));
                Require(swapSlot >= 0, "The reserve must have a position outside its familiar roles.");
                var slot = SaleButton(page.transform, $"Fps Lineup Slot {swapSlot}");
                slot.onClick.Invoke();
                var candidateButton = SaleButton(page.transform, "Fps Lineup Candidate 5");
                Require(candidateButton.image.color == (Color)new Color32(34, 34, 34, 255) &&
                    candidateButton.transform.Find("nickname").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname,
                    "The original selector must distinguish reserves and show their names.");
                candidateButton.onClick.Invoke();
                var profile = page.transform.Find("FPS Lineup Profile");
                Require(profile.Find("Title/Text").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname,
                    "The original side profile must show the newly selected starter.");
                var starters = league.GetFpsLineups(fixture).Player;
                Require(starters[swapSlot].Id == reserve.Id && HistoryItems(RetireProperty(league, "Reserves"))
                    .Cast<LegacyOpeningLeague.LeagueMember>().Single().Id == own[swapSlot].Id &&
                    slot.transform.parent.Find("positionDebuffer").gameObject.activeSelf && changes == 2,
                    "Selecting the reserve must trade positions in the match roster and show the off-role warning.");
                var prepared = (LegacyFpsStarter)InvokeRetirement(league, "CreateFpsStarter", reserve, swapSlot);
                int tier = (int)InvokeRetirement(RetireProperty(league, "TeamRelations"), "GetMoraleState", reserve.Id);
                Require(prepared.Abilities.SequenceEqual(reserve.Draft.Abilities.Select(ability => FpsExpectedAbility(ability, tier) * 0.9f)),
                    "The original 0.9 penalty must apply to all five off-role match abilities.");
                float rating = (float)InvokeRetirement(reserve.Draft, "GetOverallRating", RetireProperty(league, "RatingMagnification"));
                Require(prepared.OverallRating == rating, "The off-role penalty must leave the roster's overall rating intact.");
                SaleButton(page.transform, "FPS Overview Tab").onClick.Invoke();
                var lineup = page.transform.Find($"content/FPS Overview/TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter {swapSlot}");
                Require(!profile.gameObject.activeSelf &&
                    lineup.Find("person/Name").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname,
                    "Reopening the original overview must show the substituted starter.");

                var overview = page.transform.Find("content/FPS Overview");
                var benchName = overview.Find("TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter 5/person/Name");
                benchName.GetComponent<Button>().onClick.Invoke();
                var benchCard = overview.Find("FPS Overview Profile");
                Require(benchName.GetComponent<Text>().text == own[swapSlot].Draft.PlayerIdentity.Nickname &&
                    benchCard.Find("Title/Text").GetComponent<Text>().text == own[swapSlot].Draft.PlayerIdentity.Nickname &&
                    benchCard.Find("Edit Starting Slot").gameObject.activeSelf, "The displaced starter can now choose a slot as a reserve.");
                benchCard.Find("Edit Starting Slot").GetComponent<Button>().onClick.Invoke();
                Require(!SaleButton(page.transform, "Start Reserve").interactable, "A reserve still needs a starting slot.");
                SaleButton(page.transform, "Cancel Reserve").onClick.Invoke();
                Require(changes == 2 && league.GetFpsLineups(fixture).Player[swapSlot] == reserve,
                    "Cancel must keep the chosen starter without writing another checkpoint.");
                SaleButton(page.transform, "FPS Overview Tab").onClick.Invoke();
                lineup.Find("person/Name").GetComponent<Button>().onClick.Invoke();
                Require(benchCard.Find("Title/Text").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname &&
                    benchCard.Find("Edit Starting Slot").gameObject.activeSelf, "Rebinding must inspect the new starter.");
                benchCard.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();

                var ratings = (LegacyFpsTacticRating[])InvokeRetirement(league, "FpsMatchTacticRatings", fixture, mapId);
                Require(ratings.Length == 20 && Math.Abs(ratings.Single(rating => rating.side == 0 && rating.tacticId == id).power -
                    improvedPower) < 0.00001f, "The live FPS lineup must receive the improved tactical rating.");
                const int seed = 6289;
                LegacyFpsStarter[] ToStarters(System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> leagueLineup) =>
                    leagueLineup.Select((member, index) => (LegacyFpsStarter)InvokeRetirement(league, "CreateFpsStarter", member, index)).ToArray();
                first = InvokeRetirement(league, "GetMatchTeam", fixture.Team1Id) as LegacyOpeningLeague.LeagueTeam;
                var input = new LegacyFpsMatchInput(seed, ToStarters(starters), ToStarters(opponent), mapId: mapId,
                    tacticRatings: ratings, rules: LegacyFpsRulesVersion.V9);
                var simulation = new LegacyFpsMatchSimulation(input);
                var lead = ratings.Where(rating => rating.side == 0 && rating.tacticId >= 10000).OrderByDescending(rating => rating.power).First();
                Require(Math.Abs(simulation.GetCurrentTacticPower(0, lead.tacticId).Value - lead.power * 0.8f) < 0.00001f,
                    "The most prepared opening tactic must have already spent twenty percent.");
                for (int tick = 0; tick < 2000 && simulation.Capture().LastRound == null; tick++)
                    simulation.AdvanceTick();
                Require(Math.Abs(simulation.Capture().LastRound.FirstTacticPower.Value - lead.power) < 0.00001f,
                    "The review must show the selected tactic's power before the round consumed it.");

                var panelType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsRoundTacticsView");
                Activator.CreateInstance(panelType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, league, first, second, simulation, true, (Action<bool>)(_ => {}), false }, null);
                var setting = canvas.transform.Find("FPS Round Tactics");
                setting.Find("Button_Yellow").GetComponent<Button>().onClick.Invoke();
                var compare = canvas.transform.Find("FPS Tactic Comparison");
                Require(compare.gameObject.activeSelf && !setting.gameObject.activeSelf &&
                    !string.IsNullOrEmpty(compare.Find("TacticOverAll/team1_value").GetComponent<Text>().text),
                    "The original comparison button must open the actual two-team tactical ratings.");
                compare.Find("Button_T").GetComponent<Button>().onClick.Invoke();
                compare.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Require(setting.gameObject.activeSelf, "Closing comparison must return to the paused settings.");

                Object.DestroyImmediate(setting.gameObject);
                for (int tick = 0; tick < 10000 && simulation.Rounds.Count < 15; tick++)
                    simulation.AdvanceTick();
                Require(simulation.Rounds.Count == 15 && simulation.NextRound == 16 && simulation.NextRoundResetsEconomy &&
                    simulation.IsNextRoundDefense(0) != simulation.Capture().FirstOnDefense,
                    "The regulation half must end with a side switch and a fresh budget.");
                Require(!(bool)InvokeRegionalCup(simulation, "CanReuseFirstTeamTactic", simulation.Rounds[0],
                    simulation.GetNextRoundTactics(0).First().Id),
                    "Even a valid incoming ID must not allow reusing a round from the opposite side.");
                Activator.CreateInstance(panelType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, league, first, second, simulation, true, (Action<bool>)(_ => {}), false }, null);
                var halftime = canvas.transform.Find("FPS Round Tactics");
                string halftimePlan = halftime.Find("Plan Preview").GetComponent<Text>().text;
                Require((halftimePlan.Contains("换边 · 每人 $800") || halftimePlan.Contains("Side switch · $800 each")) &&
                    halftimePlan.Contains(simulation.GetNextRoundTactic(0).Name) &&
                    halftime.Find("Eco/team1_value").GetComponent<Text>().text == "800" &&
                    halftime.Find("Eco/team2_value").GetComponent<Text>().text == "800" &&
                    halftime.Find("BuyTendency_Setting/Custom").GetComponent<Button>().IsInteractable(),
                    "The frozen halftime preview must use the incoming side and per-player budget for both teams.");

                halftime.Find("BuyTendency_Setting/ECO").GetComponent<Button>().onClick.Invoke();
                halftime.Find("Button_Yellow").GetComponent<Button>().onClick.Invoke();
                var comparison = canvas.transform.Cast<Transform>().Single(child =>
                    child.name == "FPS Tactic Comparison" && child.gameObject.activeSelf);
                var incoming = simulation.GetNextRoundTactics(0).First(option => option.Id != simulation.GetNextRoundTactic(0).Id);
                var ownRows = comparison.Find("TacticScroll View 1/Viewport/Content");
                var enemyRows = comparison.Find("TacticScroll View 2/Viewport/Content");
                Require(enemyRows.GetComponentsInChildren<Button>().All(button => !button.interactable),
                    "Opponent tactics must stay read-only.");
                comparison.Find(incoming.IsDefense ? "Button_T" : "Button_CT").GetComponent<Button>().onClick.Invoke();
                Require(ownRows.GetComponentsInChildren<Button>().All(button => !button.interactable),
                    "The outgoing side cannot set a halftime tactic.");
                comparison.Find(incoming.IsDefense ? "Button_CT" : "Button_T").GetComponent<Button>().onClick.Invoke();
                ownRows.Find($"Tactic {incoming.Id}").GetComponent<Button>().onClick.Invoke();
                Require(halftime.gameObject.activeSelf && simulation.GetPendingNextRoundPlan(0) == null &&
                    halftime.Find("Plan Preview").GetComponent<Text>().text.Contains(incoming.Name) &&
                    halftime.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {incoming.Id}/select").gameObject.activeSelf,
                    "Switching tabs must rebind the correct draft tactic without submitting it.");
                var defaultRoute = simulation.GetNextRoundTactic(0);
                halftime.Find("Auto Tactic").GetComponent<Button>().onClick.Invoke();
                Require(halftime.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {defaultRoute.Id}/select").gameObject.activeSelf &&
                    !halftime.Find("BuyTendency_Setting/ECO").GetComponent<Button>().interactable &&
                    !halftime.Find("Auto Tactic").GetComponent<Button>().interactable &&
                    defaultRoute.IsDefense == incoming.IsDefense && simulation.GetPendingNextRoundPlan(0) == null,
                    "Returning to auto at halftime must keep the eco preset and use the new faction.");
                halftime.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {incoming.Id}").GetComponent<Button>().onClick.Invoke();
                halftime.Find("Btn_Back").GetComponent<Button>().onClick.Invoke();
                var savedPlan = simulation.GetPendingNextRoundPlan(0);
                Require(savedPlan?.Round == 16 && savedPlan.TacticId == incoming.Id && savedPlan.IsDefense == incoming.IsDefense &&
                    savedPlan.BuyMode == LegacyFpsBuyMode.Eco, "Save and return must preserve both the new route and the purchase.");
                for (int tick = 0; tick < 2000 && simulation.Capture().Round < 16; tick++)
                    simulation.AdvanceTick();
                Require(simulation.Capture().Round == 16 && simulation.Capture().FirstTactic == incoming.Name,
                    "The actual first round after halftime must run the route picked in comparison.");

                for (int tick = 0; tick < 100000 && !simulation.Capture().WinnerSide.HasValue; tick++)
                    simulation.AdvanceTick();
                var frame = simulation.Capture();
                var replay = LegacyOpeningFpsReplay.Capture(input, first, second, simulation.TacticCommands, simulation.ElapsedTicks);
                Require(frame.WinnerSide.HasValue && league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, replay),
                    "A real game must award map experience on settlement.");
                int after = (int)InvokeRetirement(model, "Experience", mapId);
                Require(after - (exp - cost) is >= 200 and < 2000 &&
                    !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, replay) &&
                    (int)InvokeRetirement(model, "Experience", mapId) == after,
                    "A duplicate match must leave the original experience reward intact.");

                var (loaded, _) = Reload(league, day);
                var reloaded = RetireProperty(loaded, "FpsTactics");
                var dayFixtures = (System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)
                    InvokeRetirement(loaded, "GetScheduledPlayerFixtures", day);
                var savedFixture = dayFixtures.Single(match => match.Team2Id == fixture.Team2Id);
                var history = loaded.GetFpsMatchResult(savedFixture);
                Require((int)InvokeRetirement(reloaded, "Experience", mapId) == after && history?.Replay != null &&
                    history.Replay.Commands.Single(command => command.Round == 16 && command.Side == 0).TacticId == incoming.Id &&
                    loaded.GetFpsLineups(savedFixture).Player[swapSlot].Id == reserve.Id,
                    "Reading a checkpoint must restore proficiency, the swapped starter and a single kickoff record.");
                var playback = history.Replay.CreatePlayback(frame.FirstScore, frame.SecondScore);
                for (int tick = 0; tick < replay.FinishedTick && !playback.Capture().WinnerSide.HasValue; tick++)
                    playback.AdvanceTick();
                var end = playback.Capture();
                Require(end.WinnerSide == frame.WinnerSide && end.FirstScore == frame.FirstScore && end.SecondScore == frame.SecondScore,
                    "The snapshot must reproduce the old result after the live player club has spent its experience.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            Debug.Log("FPS tactic progression validation passed for the original lineup selector, off-role abilities, upgrades, comparison and replay.");
        }
    }
}
