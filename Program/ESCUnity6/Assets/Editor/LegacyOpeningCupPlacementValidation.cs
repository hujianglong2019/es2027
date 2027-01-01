using System;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Scorecard = ESportsClub.Club.LegacyOpeningMobaResult.Scorecard;
using PlayerStatistics = ESportsClub.Club.LegacyOpeningMobaResult.PlayerStatistics;
using Side = ESportsClub.Club.LegacyOpeningMobaMatchInput.Side;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningCupPlacementValidation
    {
        [MenuItem("Tools/ESports Club/Validate Cup Placements and Saved Rewards")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateCupPlacements();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateCupPlacements()
        {
            const int london = 7;
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            RegisterRegionalCup(league, new DateTime(2017, 2, 1), london);
            var group = new DateTime(2017, 2, 23);
            var semifinal = group.AddDays(2);
            var final = group.AddDays(3);
            var delivery = final.AddDays(1);
            PlayRegionalDays(league, group, semifinal.AddDays(-1));
            OpenRegionalCupRound(league, semifinal);
            var (low, _) = Reload(league, semifinal);

            int Rank(LegacyOpeningLeague state) => (int)InvokeRegionalCup(
                InvokeRegionalCup(state, "GetOpeningCupEdition", london, semifinal.Year), "FinalRank");
            foreach (var branch in new[] { (Club: league, FirstMapKills: 120, ExpectedRank: 3),
                (Club: low, FirstMapKills: 0, ExpectedRank: 4) })
            {
                Require(branch.Club.GetDuePlayerFixture(semifinal, _ => false) is { CompetitionId: london, BestOf: 3 },
                    "Both checkpoint branches must start the same London semifinal.");
                PlayRankingGame(branch.Club, semifinal, branch.FirstMapKills);
                var (resumed, _) = Reload(branch.Club, semifinal);
                PlayRankingGame(resumed, semifinal, 0);
                PlayRegionalDays(resumed, final, final);
                Require(Rank(resumed) == branch.ExpectedRank,
                    "The exact third and fourth places must consider the first map even when the last maps are identical.");
                CheckJourneyFinish(resumed, final, london, (2017, 3), (2017, 3), 1);

                if (branch.ExpectedRank == 4)
                {
                    // The earlier game stored third place for every semifinal loss.
                    var (legacy, _) = Reload(resumed, final);
                    Require((bool)InvokeRegionalCup(legacy, "QueueCupRewards", london, 3, delivery),
                        "The compatibility branch must contain an archived award issued by the earlier rule.");
                    ClaimRegionalAward(legacy, london, delivery, 12000, 10);
                    var (legacyArchive, _) = Reload(legacy, delivery);
                    Require(Rank(legacyArchive) == 3 && legacyArchive.Balance == legacy.Balance &&
                        legacyArchive.CupPoints == legacy.CupPoints && !(bool)ReadRegionalCup(legacyArchive, "HasPendingCupRewards"),
                        "An earlier award must keep its historical rank and balance without a second payment.");
                }

                ClaimRegionalAward(resumed, london, delivery, 12000, 10);
                var (archived, _) = Reload(resumed, delivery);
                CheckJourneyFinish(archived, delivery, london, (2017, 3), (2017, 3), 1);
                Require(Rank(archived) == branch.ExpectedRank && archived.Balance == resumed.Balance && archived.CupPoints == resumed.CupPoints &&
                    !(bool)ReadRegionalCup(archived, "HasPendingCupRewards"),
                    "The latest issued award must keep its exact rank and balance across reload.");
            }
            Debug.Log("Regional cup placements passed: all BO3 maps decide third or fourth and recorded rewards remain intact.");
        }

        private static void CheckJourneyFinish(LegacyOpeningLeague league, DateTime day, int cupId,
            (int Year, int Rank) best, (int Year, int Rank) recent, int times)
        {
            var entries = RegionalCupItems(InvokeRegionalCup(league, "CupJourneyThrough", day));
            int Id(object entry) => (int)ReadRegionalCup(ReadRegionalCup(entry, "Cup"), "Id");
            var finished = entries.Single(entry => Id(entry) == cupId);
            Require(entries.Length == 39 && entries.Select(Id).Distinct().Count() == 39 && entries[0] == finished &&
                ReadRegionalCup(finished, "Best").Equals(best) && ReadRegionalCup(finished, "Recent").Equals(recent) &&
                (int)ReadRegionalCup(finished, "Times") == times,
                "Journey must list the completed cup first, keep the earliest best finish and count each edition once.");
        }

        private static void PlayRankingGame(LegacyOpeningLeague club, DateTime day, int playerKills)
        {
            var input = DraftWorldGame(club, day, 20221218);
            PlayerStatistics[] Players(Side side, int kills) => side.Starters.Select(starter =>
                (PlayerStatistics)Activator.CreateInstance(typeof(PlayerStatistics), Internal, null,
                    new object[] { starter.MemberId, starter.Nickname, starter.HeroId, kills, 0, 0, 0, 0f }, null)).ToArray();
            var report = (Scorecard)Activator.CreateInstance(typeof(Scorecard), Internal, null,
                new object[] { Players(input.Player, playerKills), Players(input.Opponent, 0) }, null);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(true, false, 0, 0);
            Require(club.TryRecordMobaResult(input, clock, new LegacyOpeningMobaResult.TeamTotals(5 * playerKills, 0, 0),
                default, report), "The semifinal test must record both full lineups via the normal results path.");
        }
    }
}
