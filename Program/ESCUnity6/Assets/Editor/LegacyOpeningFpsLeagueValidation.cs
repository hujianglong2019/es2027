using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFpsLeagueValidation
    {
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

            var moba = new LegacyOpeningLeague(LegacyOpeningConfig.Load("CHN", Game.MOBA, 2, Finance.Normal), identity, 17729, 38467);
            moba.SelectLeague(231);
            moba.ConfirmTeam();
            var (old, oldDay) = Reload(moba, moba.OpeningDate);
            Require(oldDay == old.OpeningDate && old.GameType == Game.MOBA &&
                old.GetDuePlayerFixture(day, _ => false).Date.Hour == 11,
                "A mode-less v1 MOBA checkpoint must still restore the normal China league and its original hour.");
            Debug.Log("Original FPS opening validated: Asian league and roles, 22 rounds, 08:00 fixtures, AI standings, FPS checkpoint and legacy MOBA.");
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

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
