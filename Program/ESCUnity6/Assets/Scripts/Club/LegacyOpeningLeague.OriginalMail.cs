using System;
using System.IO;
using System.Linq;
using Mail = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Original = ESportsClub.Club.LegacyOriginalManager;
using Results = ESportsClub.Club.LegacyOpeningLeagueResultMail;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        // A pre-conversion payment is already in the source wallet. A letter which is
        // still pending on import can instead be claimed normally after conversion.
        internal Original.Letter OriginalPrize(int cupId, DateTime day) =>
            OriginalManager?.mail?.SingleOrDefault(item => item.type == (int)Mail.CupSecretaryEnd &&
                item.cup == cupId && item.date == day.Date.Ticks);

        private void StartOriginalResultMail(DateTime day)
        {
            var mail = OriginalManager.mail;
            var rewards = mail.Where(item => item.type == (int)Mail.CupSecretaryEnd).Select(item =>
            {
                DateTime delivery = new(item.date);
                var cup = GetOpeningCupEdition(item.cup, delivery.Year);
                if (!cup.Completed || cup.LastDay.Date.AddDays(1) != delivery || cup.FinalRank() is not int rank ||
                    item.answered && !item.read)
                    throw new InvalidDataException("Original prize letter has no matching final.");
                return new LegacyOpeningCupRewards.Saved
                {
                    cupId = item.cup, rank = rank, dayTicks = item.date,
                    read = item.read, claimed = item.answered, claimedTicks = item.answered ? item.date : 0
                };
            }).ToArray();
            CupRewards.Restore(rewards, day);
            if (GameType != LegacyOpeningConfig.Game.MOBA)
                return;

            var rounds = mail.Where(item => item.type == (int)Mail.LeagueRoundResult).Select(item =>
            {
                DateTime delivered = new(item.date);
                var round = CreateLeagueRoundMail(delivered);
                if (round == null || round.Id != (item.season, item.round) ||
                    item.standings == null || item.standings.Distinct().Count() != round.Standings.Count ||
                    item.standings.Length != round.Standings.Count)
                    throw new InvalidDataException("Original round letter does not match the schedule.");

                // Rebuild scores from the actual fixtures but retain the original ordering of tied teams.
                var clubs = GetActiveRegularFixtures(delivered.AddDays(-1))
                    .SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id })
                    .Distinct().Select(ResolveFixtureClub).ToDictionary(team => team.ClubId, team => team.Id);
                var entry = round.Capture();
                entry.standings = item.standings.Select(id => clubs.TryGetValue(id, out int team)
                    ? round.Standings.Single(row => row.teamId == team)
                    : throw new InvalidDataException("Unknown club in original round letter.")).ToArray();
                if (!entry.standings.Select(row => row.Points).SequenceEqual(round.Standings.Select(row => row.Points)))
                    throw new InvalidDataException("Original round letter and points disagree.");
                entry.read = item.read;
                return entry;
            }).ToArray();
            var seasons = mail.Where(item => item.type == (int)Mail.LeagueSeasonResult).Select(item =>
            {
                if (CreateLeagueSeasonMail(new DateTime(item.date)) is not { } entry || entry.season != item.season)
                    throw new InvalidDataException("Original season letter has no matching postseason.");
                entry.read = item.read;
                return entry;
            }).ToArray();
            LeagueResultMail.Restore(new Results.Saved { throughTicks = day.Ticks, rounds = rounds, seasons = seasons }, day);
        }
    }
}
