using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFpsLeagueValidation
    {
        public static void RunSeason()
        {
            var config = LegacyOpeningConfig.Load("CHN", Game.FPS, 2, Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS season", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            int played = 0, friendlies = 0, settledAi = 0;
            var scores = new List<string>();
            for (DateTime day = league.OpeningDate; day <= league.RegularSeasonEndDate; day = day.AddDays(1))
            {
                settledAi += league.AdvanceAiMatchesThrough(day);
                if (league.GetDuePlayerFixture(day, _ => false) is not { } fixture)
                    continue;
                var lineup = league.GetFpsLineups(fixture);
                int seed = unchecked((int)fixture.Date.Ticks ^ fixture.Team1Id * 397 ^ fixture.Team2Id ^ (int)Read(fixture, "MatchId"));
                var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(seed,
                    SimulationRoster(lineup.Player), SimulationRoster(lineup.Opponent)));
                var frame = simulation.Capture();
                for (int tick = 0; !frame.WinnerSide.HasValue && tick < 25000; tick++)
                {
                    simulation.AdvanceTick();
                    if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                        frame = simulation.Capture();
                }
                Require(frame.WinnerSide.HasValue && league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore) &&
                    league.GetDuePlayerFixture(day, _ => false) == null,
                    $"A native FPS match must settle once on {day:yyyy-MM-dd}.");
                if (fixture.IsFriendly)
                    friendlies++;
                else
                    played++;
                scores.Add($"{frame.FirstScore}-{frame.SecondScore}");
            }

            var closing = league.RegularSeasonEndDate;
            var standings = league.GetStandings(closing);
            Require(played == 22 && friendlies == 2 && settledAi == 110 && standings.SettledMatches == 132 &&
                standings.Rows.All(row => row.Wins + row.Losses == 22),
                "The first Asian FPS split must complete its 22 native player rounds and 110 background fixtures.");
            var (loaded, loadedDay) = Reload(league, closing);
            Require(loadedDay == closing && loaded.GetStandings(closing).Rows.SequenceEqual(standings.Rows) &&
                loaded.GetStandings(closing).SettledMatches == 132 && loaded.AdvanceAiMatchesThrough(closing) == 0,
                "The completed FPS split must restore its exact final standings with no duplicate settlement.");
            foreach (var date in league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
            {
                var original = league.GetFpsMatchResult((LegacyOpeningLeague.PlayerFixture)Invoke(league, "GetScheduledPlayerFixture", date));
                var restored = loaded.GetFpsMatchResult((LegacyOpeningLeague.PlayerFixture)Invoke(loaded, "GetScheduledPlayerFixture", date));
                Require(restored != null && (original.Seed, original.PlayerRounds, original.OpponentRounds) ==
                    (restored.Seed, restored.PlayerRounds, restored.OpponentRounds),
                    $"The archived FPS score and replay seed must survive reloading {date:yyyy-MM-dd}.");
            }
            Debug.Log($"Original FPS season validated: {friendlies} native friendlies, {played} native league matches, " +
                $"{settledAi} background results, final date {closing:yyyy-MM-dd}. Scores {string.Join(", ", scores)}.");
        }

        private static LegacyFpsStarter[] SimulationRoster(IEnumerable<LegacyOpeningLeague.LeagueMember> members) =>
            members.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname, member.Draft.Abilities)).ToArray();

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", Game.FPS, 2, Finance.Normal);
            Require(config.GameType == Game.FPS && config.Division == "AS" && config.LeagueId == 31 &&
                config.ClubSlots.Count == 12 && config.PlayerSlot.ClubId == 6043,
                "The original China FPS opening must preserve the Asian second division and replaced club slot.");
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            Require(league.LeagueOptions.Select(option => option.Id).SequenceEqual(new[] { 31, 21, 11 }) &&
                league.RegularFixtures.Count == 132 &&
                league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().Count() == 22 &&
                league.RegularFixtures.All(fixture => fixture.Date.Hour == 8 && fixture.MatchType == 1),
                "The original FPS calendar must contain 22 rounds, 132 BO1s and an 08:00 start.");
            league.SelectLeague(31);
            league.Reroll();
            league.RerollCoach();
            league.RerollObserver();
            league.ConfirmTeam();
            var day = new DateTime(2017, 2, 3);
            Require(league.FriendlyFixtures.Select(fixture => fixture.Date).SequenceEqual(new[]
            {
                new DateTime(2017, 1, 22, 8, 0, 0), new DateTime(2017, 1, 26, 8, 0, 0)
            }), "Both original FPS welcome friendlies must remain available.");
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture is { BestOf: 1, IsFriendly: false } && fixture.Date == day.AddHours(8),
                "February 3 must resolve the first real Asian league fixture.");
            var lineup = league.GetFpsLineups(fixture);
            var expected = new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
            Require(lineup.Player.Select(member => member.Draft.Positions[0]).SequenceEqual(expected) &&
                lineup.Opponent.Select(member => member.Draft.Positions[0]).SequenceEqual(expected) &&
                lineup.Player.Concat(lineup.Opponent).All(member => member.Draft.Abilities.Count == 5),
                "Both actual starting squads must retain the five original roles and five original raw inputs.");
            Require(league.AdvanceAiMatchesThrough(day) == 5 && league.AdvanceAiMatchesThrough(day) == 0 &&
                league.GetStandings(day).SettledAiMatches == 5,
                "The five first-round Asian AI fixtures must settle exactly once.");

            // This exercises checkpoint acceptance and rejection, independently of the match runner.
            Require(!league.TryRecordFpsMatch(fixture, 17, 15, 15) && !league.TryRecordFpsMatch(fixture, 17, 16, 15) &&
                league.TryRecordFpsMatch(fixture, 17, 19, 17) && !league.TryRecordFpsMatch(fixture, 17, 16, 14) &&
                league.GetStandings(day).SettledMatches == 6 && league.GetDuePlayerFixture(day, _ => false) == null,
                "Only a terminal original regulation or overtime score can settle the current fixture once.");

            var (restored, restoredDay) = Reload(league, day);
            var replayedFixture = restored.GetDuePlayerFixture(day, _ => false);
            var archived = (LegacyOpeningLeague.PlayerFixture)Invoke(restored, "GetScheduledPlayerFixture", day);
            var restoredResult = restored.GetFpsMatchResult(archived);
            var restoredRoster = restored.GetFpsLineups(archived);
            Require(restoredDay == day && restored.GameType == Game.FPS && replayedFixture == null &&
                restored.GetStandings(day).Rows.SequenceEqual(league.GetStandings(day).Rows) &&
                restoredResult is { Seed: 17, PlayerRounds: 19, OpponentRounds: 17 } &&
                lineup.Player.Select(member => member.Id).SequenceEqual(restoredRoster.Player.Select(member => member.Id)) &&
                lineup.Player.SelectMany(member => member.Draft.Abilities)
                    .SequenceEqual(restoredRoster.Player.SelectMany(member => member.Draft.Abilities)),
                "The FPS checkpoint must restore the mode, seeded lineup, result and standings without creating another match.");
            ValidateCalendar(restored, day, restoredResult);
            ValidatePlayerDetail(restored, restoredRoster.Player[0], day);
            ValidateClubBusiness(restored, day.AddDays(13));

            var moba = new LegacyOpeningLeague(LegacyOpeningConfig.Load("CHN", Game.MOBA, 2, Finance.Normal), identity, 17729, 38467);
            moba.SelectLeague(231);
            moba.ConfirmTeam();
            var (old, oldDay) = Reload(moba, moba.OpeningDate);
            Require(oldDay == old.OpeningDate && old.GameType == Game.MOBA &&
                old.GetDuePlayerFixture(day, _ => false).Date.Hour == 11,
                "A mode-less v1 MOBA checkpoint must still restore the normal China league and its original hour.");
            Debug.Log("Original FPS opening validated: Asian league and roles, 22 rounds, 08:00 fixtures, calendar results, FPS checkpoint and legacy MOBA.");
        }

        private static void ValidateClubBusiness(LegacyOpeningLeague league, DateTime day)
        {
            var player = (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");
            int rival = league.Teams.First(team => team != player).Members[0].Id;
            var scouting = Read(league, "Scouting");
            Require((bool)Invoke(scouting, "TryAssign", rival, day), "The FPS analysis staff must accept a real rival investigation.");
            var relationships = Read(league, "TeamRelations");
            var attendees = player.Members.Take(2).Select(member => member.Id).ToArray();
            Require((bool)Invoke(relationships, "TryStart", 6, attendees, day),
                "The original shared team activity must be available to FPS players.");
            Invoke(Read(league, "Training"), "AdvanceThrough", day);
            var member = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members[0];
            var abilities = member.Draft.Abilities.ToArray();
            abilities[0] -= 1f;
            Invoke(league, "ReplaceTrainingMember", member, member.Experience, Array.AsReadOnly(abilities), member.Draft.Endurance);
            var developed = PlayerAbilities(league).ToArray();

            var (loaded, loadedDay) = Reload(league, day);
            Require(loadedDay == day && (int)Invoke(Read(loaded, "Scouting"), "ActiveCount", day) == 1 &&
                ((IEnumerable)Read(Read(loaded, "TeamRelations"), "ActivePlans")).Cast<object>().Count() == 1 &&
                PlayerAbilities(loaded).SequenceEqual(developed),
                "An FPS checkpoint must retain the investigation, confirmed team activity and developed ability values.");
        }

        private static IEnumerable<float> PlayerAbilities(LegacyOpeningLeague league) =>
            ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members.SelectMany(member => member.Draft.Abilities);

        private static void ValidateCalendar(LegacyOpeningLeague league, DateTime day, LegacyOpeningFpsMatchResult settled)
        {
            var canvas = new GameObject("FPS calendar validation", typeof(RectTransform), typeof(Canvas));
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningScheduleView", true);
                LegacyOpeningFpsMatchResult selected = null;
                int cupRequests = 0;
                var view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null,
                        (Action)(() => cupRequests++),
                        (Func<LegacyOpeningFpsMatchResult, bool>)(result => (selected = result) != null), null }, null);
                Invoke(view, "Show", league, day);
                var buttons = canvas.GetComponentsInChildren<Button>(true);
                var cups = buttons.Single(button => button.name == "Open Club Cup");
                Require(buttons.Single(button => button.name == "Open World Cups").gameObject.activeInHierarchy &&
                    cups.gameObject.activeInHierarchy && cups.IsInteractable(),
                    "FPS supports world qualification and club cup registration from the calendar.");
                cups.onClick.Invoke();
                Require(cupRequests == 1 && selected == null, "The cup button must request only the cup browser.");
                var score = canvas.GetComponentsInChildren<Text>().Single(label =>
                    label.name == "Text_Score" && label.text == "19-17");
                var kickoff = score.transform.parent.Find("Kickoff").GetComponent<Text>();
                Require(!kickoff.text.Contains(score.text) && kickoff.text.Contains(":"),
                    "Keep the start time and display the final round score only once.");
                var ai = score.transform.parent.GetComponentsInChildren<Text>()
                    .Single(label => label.name == "AI Coverage");
                Require(ai.text == "其他 5/5", "The completed date must show its five resolved AI matches.");
                ai.GetComponentInParent<Button>().onClick.Invoke();
                var aiScores = canvas.transform.Find("Club Schedule/Schedule Panel/AI Match Results")
                    .GetComponent<ScrollRect>().content.GetComponentsInChildren<Text>().Where(label =>
                        label.name == "score" && label.transform.parent.name == "VS").ToArray();
                Require(aiScores.Length == 5 && aiScores.All(label => label.text is "1-0" or "0-1"),
                    "FPS background results must show the map winner of each original fixture.");
                Invoke(view, "Show", league, day);
                var cell = score.GetComponentInParent<Button>();
                Require(cell.IsInteractable(), "A completed FPS fixture must allow opening its saved result.");
                cell.GetComponent<UnityEngine.EventSystems.EventTrigger>().OnPointerEnter(null);
                var detail = canvas.transform.Find("Club Schedule/Schedule Panel/Match Detail");
                Require(detail != null && detail.Find("bg/team/vs").GetComponent<Text>().text == "19-17" &&
                    detail.Find("bg/fighthistory/Scroll View/Viewport/Content/Meeting 0/vs").GetComponent<Text>().text == "19-17" &&
                    detail.Find("bg/fighthistory/Scroll View/Viewport/Content/Meeting 0/Text").GetComponent<Text>().text.Length > 0 &&
                    detail.Find("bg/fighthistory/Scroll View/Viewport/Content/Meeting 0/Text (2)").GetComponent<Text>().text.Length > 0 &&
                    !detail.Find("bg/fighthistory/Scroll View/Viewport/Content/Meeting 1").gameObject.activeInHierarchy &&
                    !detail.Find("bg/fighthistory/No meetings").gameObject.activeInHierarchy && selected == null,
                    "A loaded BO1 must appear once with its round score, without opening the result on hover.");
                cell.onClick.Invoke();
                Require(!detail.gameObject.activeInHierarchy, "The report must dismiss the preview.");
                Require(selected == settled, "The calendar click must reopen the exact results from the loaded checkpoint.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        private static void ValidatePlayerDetail(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember member, DateTime day)
        {
            var team = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/team_init"));
            try
            {
                var detail = team.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                Invoke(detail, "Show", member, league, (Func<string, string>)(position => position), day, false);
                detail.GetType().GetMethod("ShowAbility", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(detail, new object[] { true });
                var ability = detail.GetType().GetField("ability", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(detail);
                var values = (Text[])ability.GetType().GetField("values", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ability);
                var heroes = (LegacyOpeningHeroPool)ability.GetType().GetField("heroPool", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ability);
                Require(values.Select(value => value.transform.parent.GetComponent<Text>().text)
                        .SequenceEqual(new[] { "枪法", "身法", "意识", "反应", "战术能力" }) && !heroes.gameObject.activeSelf,
                    "The original five FPS captions must be shown and the hero pool must stay closed on the ability tab.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(team);
            }
        }

        private static (LegacyOpeningLeague, DateTime) Reload(LegacyOpeningLeague league, DateTime day)
        {
            var saved = Invoke(league, "CaptureCheckpoint", day);
            var encoded = JsonUtility.ToJson(saved);
            var restored = JsonUtility.FromJson(encoded, saved.GetType());
            return ((LegacyOpeningLeague, DateTime))Invoke(restored, "Restore");
        }

        private static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
