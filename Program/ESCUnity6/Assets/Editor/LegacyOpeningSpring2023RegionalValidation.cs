using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningSpring2023RegionalValidation
    {
        [MenuItem("Tools/ESports Club/Validate 2023 Spring Regional Cups")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateSpring2023Regionals();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateSpring2023Regionals()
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
                    "A real past season must supply each set of league slots for 2023.");
                SettleControlledSeason(league, schedule, 12);
            }

            var summer = league.GetSummer2022Fixtures(231, league.Summer2022StartDate);
            Require(seasons.Add(summer[0].SeasonId), "The 2022 summer schedule must be the twelfth distinct season.");
            var metroDay = new DateTime(2022, 9, 18);
            foreach (var day in summer.Select(fixture => fixture.Date.Date).Distinct().Where(day => day < metroDay))
            {
                league.AdvanceAiMatchesThrough(day);
                PlayRegionalGame(league, day, native: false, win: true);
            }
            RegisterRegionalCups(league, new DateTime(2022, 9, 1), 26);
            league = PlayThreeRoundRegionalGroup(league, 26, metroDay, nativeFirst: true);
            int metroRank = (int)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 26, 2022), "FinalRank");
            ClaimRegionalAward(league, 26, metroDay.AddDays(1), metroRank == 1 ? 8400 : metroRank == 2 ? 3600 : 0,
                metroRank == 1 ? 5 : metroRank == 2 ? 2 : 0);
            foreach (var day in summer.Select(fixture => fixture.Date.Date).Distinct().Where(day => day >= metroDay))
            {
                league.AdvanceAiMatchesThrough(day);
                if (league.GetDuePlayerFixture(day, _ => false) is { IsCup: false })
                    PlayRegionalGame(league, day, native: false, win: true);
            }

            var close = summer[^1].Date.Date.AddDays(1);
            league.AdvanceAiMatchesThrough(close);
            var table = league.GetSummer2022Standings(231, close);
            Require(table.SettledMatches == 132 && table.Rows.Single(row => row.IsPlayer).Rank == 1,
                "The player's actual 231 summer title must qualify for January promotion.");
            var december = new DateTime(2022, 12, 31);
            (league, _) = Reload(league, december);
            var previousClubs = DomesticCupClubIds(league, "CN2", december);
            Require(league.GetEnrolledLeagueId(december) == 231 && previousClubs.Length == 12 &&
                table.Rows.SequenceEqual(league.GetSummer2022Standings(231, close).Rows),
                "December must preserve the actual 2022 title before applying the January exchange.");
            var january = new DateTime(2023, 1, 1);
            (league, _) = Reload(league, january);
            var promoted = league.GetSpring2023Membership(january);
            var summerSlots = DomesticCupClubIds(league, "CN2", january);
            var secondTier = DomesticCupClubIds(league, "CN3", january);
            Require(promoted is { LeagueId: 221 } && league.GetEnrolledLeagueId(january) == 221 &&
                previousClubs.Except(summerSlots).Any() && summerSlots.Length == 12 && secondTier.Length == 12,
                "January invites must see both actual 2023 divisions and the player's promotion to 221.");
            Require(RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCups", 2023))
                    .Count(cup => ((DateTime)ReadRegionalCup(cup, "FirstDay")).Month <= 6) == 19,
                "All nineteen original regional or youth events must recur within the 2023 spring calendar.");
            long startBalance = league.Balance;
            int startPoints = league.CupPoints;

            InvokeRegionalCup(league, "ProcessWinterTransferWindow", january);
            var registration = ReadRegionalCup(league, "CupRegistration");
            InvokeRegionalCup(registration, "ProcessDay", january);
            var mail = RegionalCupRegistrationMail(registration, january);
            int[] chosen = { 1, 2, 3, 4 };
            Require(chosen.All(id => (bool)InvokeRegionalCup(registration, "Toggle", mail, id, january)),
                "The January letter must permit all four non-overlapping original cups.");
            (league, _) = Reload(league, january);
            registration = ReadRegionalCup(league, "CupRegistration");
            mail = RegionalCupRegistrationMail(registration, january);
            var notice = InvokeRegionalCup(league, "GetWinterTransferNotice", january);
            Require(notice != null && (bool)InvokeRegionalCup(notice, "TryAcknowledge") &&
                chosen.All(id => (bool)InvokeRegionalCup(mail, "IsSelected", id)) &&
                (string)InvokeRegionalCup(registration, "Confirm", mail, january) == "",
                "January must restore its winter notice and all four pending cup choices independently.");
            var world = league.GetWorldMobaTeams().ToDictionary(team => team.Id);
            Require(RegionalCupEntrants(league, 2023, 1).Select(team => world[team].ClubId)
                    .SequenceEqual(new[] { 2043, 2049, 2040 }) &&
                RegionalCupEntrants(league, 2023, 3).Select(team => world[team].ClubId)
                    .SequenceEqual(new[] { 1040, 2044, 3046, 1020, 2024, 3026, 1026 }),
                "The original fixed invitations must retain named clubs and the real 2040 substitute after promotion.");
            var storm = new DateTime(2023, 1, 7);
            league = PlayThreeRoundRegionalGroup(league, 1, storm, nativeFirst: false);
            ClaimRegionalAward(league, 1, storm.AddDays(1), 8400, 5);
            var singapore = new DateTime(2023, 1, 12);
            PlayRegionalDays(league, singapore, singapore.AddDays(2));
            ClaimRegionalAward(league, 3, singapore.AddDays(3), 28000, 10);
            var vanguard = new DateTime(2023, 1, 16);
            league = PlayTwoRoundRegionalCup(league, 2, vanguard, nativeFinal: false);
            ClaimRegionalAward(league, 2, vanguard.AddDays(1), 14000, 5);
            var cruise = new DateTime(2023, 1, 21);
            PlayRegionalDays(league, cruise, cruise.AddDays(2));
            ClaimRegionalAward(league, 4, cruise.AddDays(3), 30000, 10);

            var february = new DateTime(2023, 2, 1);
            RegisterRegionalCups(league, february, 501, 7);
            PlayYouthCup(league, 2023);
            ClaimYouthCup(league, 2023);
            var london = new DateTime(2023, 2, 23);
            league = PlaySmallGroupPlayoff(league, 7, london, groupCount: 4, opponentGroup: 2, playoffRounds: 3);
            ClaimRegionalAward(league, 7, london.AddDays(4), 60000, 40);

            var march = new DateTime(2023, 3, 1);
            RegisterRegionalCups(league, march, 11, 9);
            var castle = new DateTime(2023, 3, 7);
            league = PlayCastleRegionalGroup(league, castle, nativeFirst: false);
            ClaimRegionalAward(league, 11, castle.AddDays(3), 30000, 10);
            var charge = new DateTime(2023, 3, 28);
            league = PlayTwoRoundRegionalCup(league, 9, charge, nativeFinal: false);
            ClaimRegionalAward(league, 9, charge.AddDays(1), 14000, 5);

            var april = new DateTime(2023, 4, 1);
            RegisterRegionalCups(league, april, 14, 12);
            VerifyRegionalInvitationPool(league, april, 14, "CN2", "EU2", "NA2", "CN3", "EU3", "NA3", "CN4");
            VerifyRegionalInvitationPool(league, april, 12, "CN2", "CN2", "EU2");
            var sydney = new DateTime(2023, 4, 9);
            PlayRegionalDays(league, sydney, sydney.AddDays(2));
            ClaimRegionalAward(league, 14, sydney.AddDays(3), 28000, 10);
            var bee = new DateTime(2023, 4, 18);
            league = PlayThreeRoundRegionalGroup(league, 12, bee, nativeFirst: false);
            ClaimRegionalAward(league, 12, bee.AddDays(1), 8400, 5);

            RegisterRegionalCups(league, new DateTime(2023, 5, 1), 16, 17);
            var shark = new DateTime(2023, 5, 23);
            league = PlayThreeRoundRegionalGroup(league, 16, shark, nativeFirst: false);
            ClaimRegionalAward(league, 16, shark.AddDays(1), 8400, 5);
            var knight = new DateTime(2023, 5, 25);
            league = PlayTwoRoundRegionalCup(league, 17, knight, nativeFinal: false);
            var checkpoint = knight.AddDays(1);
            ClaimRegionalAward(league, 17, checkpoint, 14000, 5);

            (league, _) = Reload(league, checkpoint);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", checkpoint);
            var metro = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", metroDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().First(fixture => fixture.CompetitionId == 26);
            var londonQuarter = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", london.AddDays(1)))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(fixture => fixture.CompetitionId == 7);
            Require(league.GetEnrolledLeagueId(checkpoint) == 221 &&
                table.Rows.SequenceEqual(league.GetSummer2022Standings(231, close).Rows) &&
                league.GetMobaResult(metro)?.Statistics != null && league.GetMobaGames(londonQuarter)[0].Statistics != null &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2017, 501))?.WinnerSide == 0 &&
                chosen.Concat(new[] { 501, 7, 11, 9, 14, 12, 16, 17 }).All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, 2023), "FinalRank") == 1) &&
                league.Balance == startBalance + 273200 && league.CupPoints == startPoints + 120,
                "The May 2023 checkpoint must retain the active promotion, twelve titles, native reports, pre-2023 archives and exact prizes.");
            Debug.Log("2023 spring regional cups passed: 231–221 promotion, original winter and cup mail, fixed club and signed-roster invites, same-day replay and twelve persisted prizes.");
        }

        private static int[] DomesticCupClubIds(LegacyOpeningLeague league, string division, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", division, day))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
    }
}
