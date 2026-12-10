using System;
using System.Collections;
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

            var days = league.FriendlyFixtures.Select(fixture => fixture.Date.Date).Append(new DateTime(2017, 2, 3)).ToArray();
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
                league.AdvanceAiMatchesThrough(days[2]);
                var official = PlayFpsMailFixture(league, days[2], 20274);
                Require(!official.Fixture.IsFriendly && FpsMailCount(league, days[2]) == 2,
                    "After re-enabling 801 the actual first league match must produce its own separate letter.");
                Show(league, days[2]);
                yield return null;
                yield return null;
                Require(!(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending"),
                    "The original automatic response must confirm the FPS league result after opening it.");
                (league, _) = Reload(league, days[2]);
                Require(FpsMailCount(league, days[2]) == 2 && !(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending"),
                    "The automatic reply and both distinct results must survive the later checkpoint.");
                Debug.Log("Original FPS 801 passed: native friendly and league results, archived score click, mandatory and automatic confirmation, disabled settings, and old Train save.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningFpsMatchResult PlayFpsMailFixture(LegacyOpeningLeague league, DateTime day, int seed)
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
            Require(frame.WinnerSide.HasValue && !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, 6) &&
                league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore) &&
                !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore),
                "The native final may settle the correct FPS fixture only once, on an original map.");
            return league.GetFpsMatchResult(fixture);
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
