using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningSummer2022RegionalValidation
    {
        [MenuItem("Tools/ESports Club/Validate 2022 Summer Regional Cup Completion")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateSummer2022RegionalCompletion();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateSummer2022RegionalCompletion()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            RegisterRegionalCups(league, new DateTime(2017, 2, 1), 501);
            PlayYouthCup(league, 2017);
            ClaimYouthCup(league, 2017);

            var seasonStarts = new[] { league.OpeningDate, league.NextSeasonStartDate, league.WinterSeasonStartDate,
                league.Summer2018StartDate, league.Spring2019StartDate, league.Summer2019StartDate,
                league.Spring2020StartDate, league.Summer2020StartDate, league.Spring2021StartDate, league.Summer2021StartDate,
                league.Spring2022StartDate };
            var seasons = new HashSet<int>();
            foreach (var start in seasonStarts)
            {
                var schedule = (IReadOnlyList<LegacyRegularSchedule.Fixture>)InvokeRegionalCup(league, "GetActiveRegularFixtures", start);
                Require(schedule.Count == 132 && seasons.Add(schedule[0].SeasonId),
                    "Every actual prior season must supply its own schedule before the 2022 summer invites.");
                SettleControlledSeason(league, schedule, 12);
            }

            var july = league.Summer2022StartDate;
            Require(july == new DateTime(2022, 7, 1), "The summer registration must occur on the original July 1 exchange.");
            var oldDomestic = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july.AddDays(-1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            (league, _) = Reload(league, july);
            var newDomestic = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(oldDomestic.Length == 12 && newDomestic.Length == 12 && oldDomestic.Except(newDomestic).Any(),
                "The 2022 phase must use the actual exchanged Chinese league invitation pool.");
            long startingCash = league.Balance;
            int startingPoints = league.CupPoints;

            RegisterRegionalCups(league, july, 21, 22);
            VerifyRegionalInvitationPool(league, july, 21, "CN2", "CN3", "KR2", "KR2", "KR2", "KR2", "WC3");
            var keyboard = new DateTime(2022, 7, 12);
            PlayRegionalDays(league, july, keyboard.AddDays(-1));
            league = PlaySmallGroupPlayoff(league, 21, keyboard, groupCount: 2, opponentGroup: 0, playoffRounds: 2, nativeFirst: true);
            ClaimRegionalAward(league, 21, keyboard.AddDays(3), 28000, 10);
            PlayRegionalDays(league, keyboard.AddDays(3), new DateTime(2022, 7, 23));
            ClaimRegionalAward(league, 22, new DateTime(2022, 7, 24), 30000, 10);
            PlayRegionalDays(league, new DateTime(2022, 7, 24), new DateTime(2022, 7, 31));

            var august = new DateTime(2022, 8, 1);
            RegisterRegionalCups(league, august, 25);
            var national = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN", august))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(national.Length == 48 && national.Distinct().Count() == 48 && newDomestic.All(national.Contains) &&
                national.Contains(RegionalCupEntrants(league, 2022, 25)[12]),
                "Madrid's first D-group slot must draw from all four actual Chinese MOBA grades.");
            var madrid = new DateTime(2022, 8, 23);
            PlayRegionalDays(league, august, madrid.AddDays(-1));
            league = PlaySmallGroupPlayoff(league, 25, madrid, groupCount: 4, opponentGroup: 2, playoffRounds: 3, playoffBestOf: 1);
            ClaimRegionalAward(league, 25, madrid.AddDays(4), 60000, 40);
            PlayRegionalDays(league, madrid.AddDays(4), new DateTime(2022, 8, 31));

            var september = new DateTime(2022, 9, 1);
            RegisterRegionalCups(league, september, 28);
            VerifyRegionalInvitationPool(league, september, 28, "KR2", "EU2", "NA2", "NA2", "KR3", "EU3", "NA3");
            var washington = new DateTime(2022, 9, 9);
            PlayRegionalDays(league, september, washington.AddDays(-1));
            league = PlayCastleRegionalGroup(league, washington, nativeFirst: false, id: 28);
            ClaimRegionalAward(league, 28, washington.AddDays(3), 28000, 10);
            PlayRegionalDays(league, washington.AddDays(3), new DateTime(2022, 9, 30));

            var october = new DateTime(2022, 10, 1);
            RegisterRegionalCups(league, october, 33, 32, 30, 31);
            VerifyRegionalInvitationPool(league, october, 33, "CN2", "CN3", "KR2", "KR2", "KR2", "KR2", "NA3");
            var allStars = october.AddDays(1);
            PlayRegionalDays(league, october, october);
            league = PlaySmallGroupPlayoff(league, 33, allStars, groupCount: 2, opponentGroup: 0, playoffRounds: 2, playoffBestOf: 1);
            ClaimRegionalAward(league, 33, allStars.AddDays(3), 30000, 10);
            PlayRegionalDays(league, allStars.AddDays(3), new DateTime(2022, 10, 9));
            ClaimRegionalAward(league, 32, new DateTime(2022, 10, 10), 28000, 10);
            var flight = new DateTime(2022, 10, 16);
            PlayRegionalDays(league, new DateTime(2022, 10, 10), flight.AddDays(-1));
            VerifyRegionalInvitationPool(league, october, 30, "CN2", "CN2", "WC2");
            league = PlayThreeRoundRegionalGroup(league, 30, flight, nativeFirst: false);
            ClaimRegionalAward(league, 30, flight.AddDays(1), 8400, 5);
            var swift = new DateTime(2022, 10, 23);
            PlayRegionalDays(league, flight.AddDays(1), swift.AddDays(-1));
            VerifyRegionalInvitationPool(league, october, 31, "CN2", "NA2", "NA2");
            league = PlayTwoRoundRegionalCup(league, 31, swift, nativeFinal: false);
            ClaimRegionalAward(league, 31, swift.AddDays(1), 14000, 5);
            PlayRegionalDays(league, swift.AddDays(1), new DateTime(2022, 10, 31));

            var november = new DateTime(2022, 11, 1);
            RegisterRegionalCups(league, november, 34, 35);
            VerifyRegionalInvitationPool(league, november, 34, "EU2", "EU2", "WC2");
            VerifyRegionalInvitationPool(league, november, 35, "KR2", "WC2", "WC2");
            var beauty = new DateTime(2022, 11, 20);
            PlayRegionalDays(league, november, beauty.AddDays(-1));
            league = PlayThreeRoundRegionalGroup(league, 34, beauty, nativeFirst: false);
            ClaimRegionalAward(league, 34, beauty.AddDays(1), 8400, 5);
            PlayRegionalDays(league, beauty.AddDays(1), beauty.AddDays(1));
            var lightning = new DateTime(2022, 11, 22);
            league = PlayTwoRoundRegionalCup(league, 35, lightning, nativeFinal: false);
            var checkpoint = lightning.AddDays(1);
            ClaimRegionalAward(league, 35, checkpoint, 14000, 5);

            (league, _) = Reload(league, checkpoint);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", checkpoint);
            var keyboardSemi = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", keyboard.AddDays(1)))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(fixture => fixture.CompetitionId == 21);
            Require(league.GetMobaGames(keyboardSemi)[0].Statistics != null &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2017, 501))?.WinnerSide == 0 &&
                new[] { 21, 22, 25, 28, 30, 31, 32, 33, 34, 35 }.All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, 2022), "FinalRank") == 1) &&
                league.Balance == startingCash + 248800 && league.CupPoints == startingPoints + 110,
                "The November checkpoint must retain all ten titles, the native Keyboard game, the old Youth record and every prize exactly once.");
            Debug.Log("2022 summer regional completion passed: all eight new cups, genuine nationwide draw, exact month choices, original BO1/BO3 brackets, native scorecard and eleven-season checkpoints.");
        }
    }
}
