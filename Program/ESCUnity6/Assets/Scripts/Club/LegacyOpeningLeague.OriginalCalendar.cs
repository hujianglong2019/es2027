using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Mail = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Original = ESportsClub.Club.LegacyOriginalManager;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private IReadOnlyList<FriendlyFixture> AlignOriginalFriendlies(IReadOnlyList<FriendlyFixture> fixtures)
        {
            if (OriginalManager == null || OriginalManager.friendlies.Length == 0)
                return fixtures;
            var schedule = fixtures.ToArray();
            foreach (var game in OriginalManager.friendlies)
            {
                int index = Array.FindIndex(schedule, match => match.Date.Date.Ticks == game.date);
                if (index < 0 || game.date > OriginalManager.day || game.first != OriginalManager.seasonSlot ||
                    game.second == game.first || (uint)game.second >= OpeningSlots.Length)
                    throw new InvalidDataException("Invalid original friendly teams.");
                int opponent = OpeningSlots[OpeningSlots.Length - 1 - game.second].Id;
                schedule[index] = new FriendlyFixture(schedule[index].Team1Id, opponent, schedule[index].Date);
            }
            return Array.AsReadOnly(schedule);
        }

        private void RestoreOriginalFriendlies()
        {
            foreach (var game in OriginalManager.friendlies)
            {
                var fixture = firstPlayerFixtureByDay[new DateTime(game.date)];
                if (!fixture.IsFriendly || game.score?.Length != 2 || game.score.Sum() != 1 ||
                    game.history?.Length != 1 || game.history[0] != game.score[1])
                    throw new InvalidDataException("Invalid original friendly result.");
                if (GameType == LegacyOpeningConfig.Game.FPS)
                {
                    if (game.rounds?.Length != 2 || !IsFinishedFpsScore(game.rounds[0], game.rounds[1]) ||
                        (game.rounds[0] > game.rounds[1]) != (game.score[0] == 1))
                        throw new InvalidDataException("Invalid original friendly score.");
                    // The original FPS save has the rounds, but no map ID, replay or random seed.
                    fpsPlayerResults.Add(fixture, new LegacyOpeningFpsMatchResult(fixture, 0, game.rounds[0],
                        game.rounds[1], 0, null, null));
                }
                else
                    RestoreOriginalMobaGame(fixture, game);
            }
        }

        private void RestoreOriginalMobaGame(PlayerFixture fixture, Original.Game game)
        {
            if (game.ticks?.Length != 1 || game.history?.Length != 1 || game.history[0] != game.score[1] ||
                game.one?.Length != 5 || game.two?.Length != 5)
                throw new InvalidDataException("Incomplete original player match.");
            var result = new LegacyOpeningMobaResult(fixture, 0, game.score[1], game.ticks[0],
                LegacyMobaMatchClock.EndReason.OriginalRecord,
                new LegacyOpeningMobaResult.TeamTotals(game.one.Sum(row => row.kills), 0, 0),
                new LegacyOpeningMobaResult.TeamTotals(game.two.Sum(row => row.kills), 0, 0));
            // The saved balance, player development and fans already include this game.
            if (!RecordMobaGame(result))
                throw new InvalidDataException("Duplicate original player match.");
        }

        // Only the first conversion seeds these systems. Later loads replay their native, mutable records.
        private void StartOriginalCalendar()
        {
            var source = OriginalManager;
            var day = new DateTime(source.day);
            foreach (var item in source.cups.OrderBy(cup => cup.firstDay))
            {
                var cup = GetOpeningCupEdition(item.id, day.Year);
                if (item.finished || item.locked || day < cup.RegistrationOpen || day > cup.FirstDay ||
                    !cup.RegisterOriginal(item))
                    throw new InvalidDataException("Unsupported original cup registration.");
            }
            var registrations = source.mail.Where(item => item.type == (int)Mail.CupRegister).Select(item =>
                new LegacyOpeningCupRegistration.Saved
                {
                    dayTicks = item.date, read = item.read, confirmed = item.answered,
                    selected = CalendarCupEntries(day.Year).Where(cup => cup.RegistrationOpen.Ticks == item.date)
                        .Select(cup => cup.Id).ToArray()
                }).ToArray();
            CupRegistration.Restore(registrations, day);
            StartOriginalDevelopment(day);
            StartOriginalSponsors(day);
            StartOriginalCorrespondence(day);
        }

        private void StartOriginalSponsors(DateTime day)
        {
            var source = OriginalManager;
            if (source.sponsor > 0 && LeagueSponsors.ContractOn(day).Ends.Ticks != source.expires)
                throw new InvalidDataException("Original sponsorship expiry changed.");
            if (source.deals.Length != 2 || source.remaining.Length != 2)
                throw new InvalidDataException("Invalid original cup contracts.");
            CupSponsors.Restore(new LegacyOpeningCupSponsors.Saved
            {
                monthTicks = new DateTime(day.Year, day.Month, 1).Ticks,
                contracts = source.deals.Select((id, index) => new LegacyOpeningCupSponsors.Contract
                {
                    id = id, remaining = source.remaining[index]
                }).ToArray(),
                firstOffers = source.deals[0] == 0 ? source.firstOffers : Array.Empty<int>(),
                secondOffers = source.deals[1] == 0 ? source.secondOffers : Array.Empty<int>()
            }, day);
        }

        private void StartOriginalCorrespondence(DateTime day)
        {
            var source = OriginalManager;
            var letters = new List<LegacyOpeningMatchMail.Notice>();
            foreach (var entry in source.mail.Where(item => item.type is (int)Mail.MatchPreAnalyze or (int)Mail.MatchResult))
            {
                bool preview = entry.type == (int)Mail.MatchPreAnalyze;
                var date = new DateTime(entry.date).AddDays(preview ? 1 : 0);
                if (!firstPlayerFixtureByDay.TryGetValue(date, out var fixture) ||
                    preview && entry.season != fixture.SeasonId || !preview && !entry.answered)
                    throw new InvalidDataException("Unmatched original match letter.");
                letters.Add(new LegacyOpeningMatchMail.Notice
                {
                    type = (Mail)entry.type, fixtureTicks = fixture.Date.Ticks, seasonId = fixture.SeasonId,
                    matchId = fixture.MatchId, read = entry.read, acknowledged = entry.answered
                });
            }
            MatchMail.Restore(letters.ToArray(), day);
            RestoreCupNotices(source.mail.Where(entry => entry.type is (int)Mail.CupOfficialBegin or
                (int)Mail.CupOfficialEnd or (int)Mail.CupSecretaryBegin).Select(entry => new CupNotice
            {
                type = (Mail)entry.type, cupId = entry.cup, dayTicks = entry.date, read = entry.read,
                confirmed = entry.required && entry.answered
            }).ToArray(), day, importing: true);
            if (GameType != LegacyOpeningConfig.Game.MOBA)
                return;
            Communication.Restore(new LegacyOpeningCommunication.Saved
            {
                latestDay = day.Ticks, week = source.week, tradeWeekday = source.tradeDay, trainingWeekday = source.trainingDay,
                understanding = OriginalUnderstanding(),
                offers = source.training.Select((invite, index) =>
                {
                    if (invite.status != 0 || invite.days is < 1 or > 30)
                        throw new InvalidDataException("Joint training is already in progress.");
                    return new LegacyOpeningCommunication.SavedOffer
                    {
                        id = index + 1, club = invite.club, name = invite.name, kind = LegacyOpeningCommunication.OfferKind.Training,
                        status = LegacyOpeningCommunication.OfferStatus.Waiting, created = day.AddDays(invite.days - 30).Ticks,
                        position = invite.position, role = invite.role, read = invite.read, deferred = invite.deferred
                    };
                }).ToArray()
            }, day);
        }
    }
}
