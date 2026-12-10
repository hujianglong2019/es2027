using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateFpsMatchMail()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS mail", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            league.WelcomeMail.MarkRead();
            league.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            league.Settings.SetEmailAutoConfirmed(Email.MatchResult, false);
            league.Settings.SetEmailEnabled(Email.MatchPreAnalyze, true);
            league.Settings.SetEmailAutoConfirmed(Email.MatchPreAnalyze, false);

            var days = league.FriendlyFixtures.Select(fixture => fixture.Date.Date).Append(new DateTime(2017, 2, 3)).ToArray();
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "AdvanceThrough", days[0].AddDays(-1));
            var friendly = PlayFpsMailFixture(league, days[0], 20272);
            Require(friendly.Fixture.IsFriendly && friendly.MapId == 4 && FpsMailCount(league, days[0].AddDays(-1)) == 0 &&
                FpsMailCount(league, days[0]) == 1 && (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                "The original 801 must be sent once on the played friendly date and await a response.");
            var (old, oldDay) = LoadPreMailFpsCheckpoint(league, days[0]);
            Require(oldDay == days[0] && FpsArchivedResult(old, oldDay).MapId == 4 && FpsMailCount(old, oldDay) == 0 &&
                !(bool)ReadRegionalCup(old, "MandatoryClubMailPending"),
                "Old FPS results must recover Train without generating mail for a historical fixture.");

            (league, _) = Reload(league, days[0]);
            var restoredFriendly = FpsArchivedResult(league, days[0]);
            Require(restoredFriendly.PlayerRounds == friendly.PlayerRounds && restoredFriendly.OpponentRounds == friendly.OpponentRounds &&
                restoredFriendly.Seed == friendly.Seed && (bool)ReadRegionalCup(FpsLetter(league, days[0]), "Pending"),
                "Both the match and pending letter must reopen from the current FPS checkpoint.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Show(LegacyOpeningLeague state, DateTime day) => InvokeRegionalCup(home, "Show", state, day);

                Show(league, days[0]);
                Require(home.GetComponentsInChildren<Text>().Any(label => label.text == $"{friendly.PlayerRounds} - {friendly.OpponentRounds}") &&
                    ButtonNamed("Confirm Match Result Mail").IsInteractable() &&
                    !home.GetComponentsInChildren<Button>().Any(button => button.name == "GameVideo"),
                    "The original FPS 801 row must show its round detail and the available saved-score action.");
                ButtonNamed("GameStat").onClick.Invoke();
                var page = host.transform.Find("FPS Match Result");
                Require(page != null && page.Find("Score1").GetComponent<Text>().text == friendly.PlayerRounds.ToString() &&
                    page.Find("Score2").GetComponent<Text>().text == friendly.OpponentRounds.ToString(),
                    "Opening the FPS match from the restored 801 must show both archived scores.");
                page.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                yield return null;
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "currentDate") == days[0],
                    "The unconfirmed FPS 801 must stop calendar advancement.");
                ButtonNamed("Confirm Match Result Mail").onClick.Invoke();
                (league, _) = Reload(league, days[0]);
                Require(!(bool)ReadRegionalCup(FpsLetter(league, days[0]), "Pending") &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Confirming the letter must persist and remove the calendar stop.");

                league.Settings.SetEmailEnabled(Email.MatchResult, false);
                PlayFpsMailFixture(league, days[1], 20273);
                Require(FpsMailCount(league, days[1]) == 1, "Email settings must suppress sending the next 801.");

                league.Settings.SetEmailEnabled(Email.MatchResult, true);
                league.Settings.SetEmailAutoConfirmed(Email.MatchResult, true);
                var analysisDay = days[2].AddDays(-1);
                var upcoming = league.GetDuePlayerFixture(days[2], _ => false);
                Show(league, analysisDay.AddDays(-1));
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8.0;
                while ((DateTime)ReadRegionalCup(home, "currentDate") < analysisDay && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require((DateTime)ReadRegionalCup(home, "currentDate") == analysisDay &&
                    (bool)ReadRegionalCup(FpsLetter(league, analysisDay), "Pending"),
                    "The real FPS calendar must stop on the day-prior analysis created by the Continue button.");
                (league, _) = Reload(league, analysisDay);
                Show(league, analysisDay);
                var preview = home.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Content_PreGameAnelyze");
                string title = preview.Find("NextTeam/value").GetComponent<Text>().text;
                Require(title == $"下一场比赛 {league.Teams.Single(team => team.Id == upcoming.Team2Id).Name}" &&
                    Enumerable.Range(0, 5).All(slot => preview.Find("DetailMember/bg").GetChild(slot).Find("head").GetComponent<Image>().sprite != null) &&
                    preview.Find("KeyPlayer/bg/UICompetitionKDA/Kill/Value").GetComponent<Text>().text == "0.0" &&
                    ButtonNamed("Confirm Match Analysis Mail").IsInteractable(),
                    "The original 800 must open exactly one day before league play with the actual opponent, five portraits and no prior league kills.");
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "currentDate") == analysisDay,
                    "The original FPS analysis must pause progression before the fixture until its confirmation.");
                ButtonNamed("Confirm Match Analysis Mail").onClick.Invoke();
                league.AdvanceAiMatchesThrough(days[2]);
                var official = PlayFpsMailFixture(league, days[2], 20274, archiveStatistics: true);
                Require(!official.Fixture.IsFriendly && FpsMailCount(league, days[2]) == 3,
                    "After re-enabling 801 the actual first league match must produce its own separate letter.");
                Show(league, days[2]);
                yield return null;
                yield return null;
                Require(!(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending"),
                    "The original automatic response must confirm the FPS league result after opening it.");
                (league, _) = Reload(league, days[2]);
                Require(FpsMailCount(league, days[2]) == 3 && !(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending") &&
                    !(bool)ReadRegionalCup(FpsLetter(league, analysisDay), "Pending"),
                    "Both replies and their separate analysis and result letters must survive the later checkpoint.");
                var statistics = FpsArchivedResult(league, days[2]).Statistics;
                Require(statistics.FirstTeam.Name == club.Name && statistics.FirstTeam.BadgeFigure == club.BadgeFigure &&
                    statistics.Players.Select(FpsMailPlayerKey).SequenceEqual(official.Statistics.Players.Select(FpsMailPlayerKey)) &&
                    FpsArchivedResult(league, days[0]).Statistics == null,
                    "The checkpoint must restore all ten native statistic rows and preserve the earlier score-only fixture.");
                Show(league, days[2]);
                InvokeRegionalCup(home, "OpenEmail");
                ButtonNamed("GameStat").onClick.Invoke();
                page = host.transform.Find("FPS Match Result");
                var player = statistics.Players[0];
                var statisticsRow = page.Find("Common/Statistics/team1/player1");
                Require(statisticsRow.gameObject.activeInHierarchy && statisticsRow.Find("k").GetComponent<Text>().text == player.Kills.ToString() &&
                    statisticsRow.Find("Rating").GetComponent<Text>().text == player.Rating.ToString("0.00", CultureInfo.InvariantCulture),
                    "The 801 data button must reopen actual round statistics from the checkpoint without playing the match again.");
                page.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                ValidateFpsAnalysisAi(league, days[2], 17729);
                var formerOpponent = statistics.Players.First(item => item.Side == 1);
                var sameOpponentKda = ((int, int, int))InvokeRegionalCup(league, "GetFpsMailSeasonKda",
                    FpsArchivedResult(league, days[2]).Fixture, formerOpponent.MemberId, days[2]);
                Require(sameOpponentKda == (formerOpponent.Kills / 2, formerOpponent.Deaths / 2, formerOpponent.Assists / 2),
                    "When the opposing starter played our club, the season forecast must use that actual archived result.");
                Debug.Log("Original FPS 800/801 passed: linked native scorecard, series-day forecast and confirmation, original AI K/D/A, persisted replies, and old score-only Train save.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningFpsMatchResult PlayFpsMailFixture(LegacyOpeningLeague league, DateTime day, int seed,
            bool archiveStatistics = false)
        {
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture != null, $"An original FPS fixture must be due on {day:yyyy-MM-dd}.");
            var (player, opponent) = league.GetFpsLineups(fixture);
            LegacyFpsStarter[] Side(System.Collections.Generic.IEnumerable<LegacyOpeningLeague.LeagueMember> members) =>
                members.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname, member.Draft.Abilities)).ToArray();
            var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(seed, Side(player), Side(opponent)));
            var frame = simulation.Capture();
            for (int tick = 0; tick < 25000 && !frame.WinnerSide.HasValue; tick++)
            {
                simulation.AdvanceTick();
                if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                    frame = simulation.Capture();
            }
            var first = league.Teams.Single(team => team.Id == fixture.Team1Id);
            var second = league.Teams.Single(team => team.Id == fixture.Team2Id);
            var statistics = archiveStatistics ? LegacyOpeningFpsScorecard.Capture(frame, first, second) : null;
            Require(frame.WinnerSide.HasValue && !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, 6) &&
                league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, statistics: statistics) &&
                !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore),
                "The native final may settle the correct FPS fixture only once, on an original map.");
            if (statistics != null)
                foreach (var pair in frame.Players.Zip(statistics.Players, (live, saved) => (live, saved)))
                    Require((pair.live.Kills, pair.live.Deaths, pair.live.Assists, pair.live.Shots, pair.live.Hits,
                        pair.live.Headshots, pair.live.HeadshotKills, pair.live.TotalSpend, pair.live.Damage, pair.live.Rating) ==
                        (pair.saved.Kills, pair.saved.Deaths, pair.saved.Assists, pair.saved.Shots, pair.saved.Hits,
                        pair.saved.Headshots, pair.saved.HeadshotKills, pair.saved.TotalSpend, pair.saved.Damage, pair.saved.Rating),
                        "The scorecard must retain each 801 stat directly from the actual final frame.");
            return league.GetFpsMatchResult(fixture);
        }

        private static (int, int, string, string, string, int, int, int, int, int, int, int, int, float, float)
            FpsMailPlayerKey(LegacyOpeningFpsScorecard.Player player) =>
            (player.MemberId, player.Slot, player.Nickname, player.Figure, player.CustomFigure, player.Kills, player.Deaths, player.Assists,
                player.Shots, player.Hits, player.Headshots, player.HeadshotKills, player.TotalSpend, player.Damage, player.Rating);

        private static void ValidateFpsAnalysisAi(LegacyOpeningLeague league, DateTime settled, int gameSeed)
        {
            var next = league.GetNextPlayerFixture(settled, _ => false);
            var opposition = league.Teams.Single(team => team.Id == next.Team2Id);
            var aiFixture = league.GetAiFixturesOn(settled).Single(fixture => fixture.ScheduledClub1Id == opposition.OriginalSlotClubId ||
                fixture.ScheduledClub2Id == opposition.OriginalSlotClubId);
            var sourceRandom = new LegacyMobaRandom(unchecked((gameSeed * 397 ^ aiFixture.SeasonId ^ (aiFixture.MatchId + 1)) & int.MaxValue));
            sourceRandom.Next();
            sourceRandom.Next();
            if (aiFixture.ScheduledClub2Id == opposition.OriginalSlotClubId)
                for (int i = 0; i < 3; i++)
                    sourceRandom.Next();
            var expected = ((10 + sourceRandom.Next() % 30) / 2, sourceRandom.Next() % 30 / 2, sourceRandom.Next() % 20 / 2);
            var restored = ((int, int, int))InvokeRegionalCup(league, "GetFpsMailSeasonKda", next, opposition.Members[0].Id, settled);
            Require(expected == restored && restored.Item1 > 0,
                $"The next opponent's AI K/D/A must replay original FPS bounds, draw order and season divisor after reload. {expected} vs {restored}.");
        }

        private static LegacyOpeningFpsMatchResult FpsArchivedResult(LegacyOpeningLeague league, DateTime day) =>
            league.GetFpsMatchResult((LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", day));

        private static int FpsMailCount(LegacyOpeningLeague league, DateTime day) => RegionalCupItems(
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day)).Count();

        private static object FpsLetter(LegacyOpeningLeague league, DateTime day) => RegionalCupItems(
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day))
            .Single(letter => (DateTime)ReadRegionalCup(letter, "Day") == day.Date);

        private static (LegacyOpeningLeague, DateTime) LoadPreMailFpsCheckpoint(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            string data = JsonUtility.ToJson(checkpoint);
            data = Regex.Replace(data, ",\"matchMail\":\\[[^\\]]*\\]", string.Empty).Replace(",\"mapId\":4", string.Empty);
            return ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(JsonUtility.FromJson(data, checkpoint.GetType()), "Restore");
        }
    }
}
