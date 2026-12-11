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
        internal static void ValidateFpsTacticProgress()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS Tactics Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var (openingSave, _) = Reload(league, league.OpeningDate);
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
                    .Invoke(null, new object[] { canvas.transform, league, fixture, null, (Action)(() => changes++), day });
                SaleButton(page.transform, "FPS Tactic Tab").onClick.Invoke();
                SaleButton(page.transform, "Tactic Map 4").onClick.Invoke();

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
                var prepared = (LegacyFpsStarter)typeof(LegacyOpeningLeague)
                    .GetMethod("CreateFpsStarter", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { reserve, swapSlot });
                Require(prepared.Abilities.SequenceEqual(reserve.Draft.Abilities.Select(ability => ability * 0.9f)),
                    "The original 0.9 penalty must apply to all five off-role match abilities.");
                SaleButton(page.transform, "FPS Overview Tab").onClick.Invoke();
                var lineup = page.transform.Find($"content/FPS Overview/TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter {swapSlot}");
                Require(!profile.gameObject.activeSelf &&
                    lineup.Find("person/Name").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname,
                    "Reopening the original overview must show the substituted starter.");

                var ratings = (LegacyFpsTacticRating[])InvokeRetirement(league, "FpsMatchTacticRatings", fixture, mapId);
                Require(ratings.Length == 20 && Math.Abs(ratings.Single(rating => rating.side == 0 && rating.tacticId == id).power -
                    improvedPower) < 0.00001f, "The live FPS lineup must receive the improved tactical rating.");
                const int seed = 6289;
                LegacyFpsStarter[] ToStarters(System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> leagueLineup)
                {
                    var create = typeof(LegacyOpeningLeague).GetMethod("CreateFpsStarter", BindingFlags.NonPublic | BindingFlags.Static);
                    return leagueLineup.Select((member, index) => (LegacyFpsStarter)create.Invoke(null, new object[] { member, index })).ToArray();
                }
                first = InvokeRetirement(league, "GetMatchTeam", fixture.Team1Id) as LegacyOpeningLeague.LeagueTeam;
                var input = new LegacyFpsMatchInput(seed, ToStarters(starters), ToStarters(opponent), mapId: mapId, tacticRatings: ratings);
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
