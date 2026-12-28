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
            int count = game.history?.Length ?? 0;
            if (count == 0 || count > fixture.BestOf || game.ticks?.Length != count || game.score?.Length != 2 ||
                game.history.Any(side => side is < 0 or > 1) || game.score[0] != game.history.Count(side => side == 0) ||
                game.score[1] != game.history.Count(side => side == 1) || game.score.Max() != fixture.BestOf / 2 + 1 ||
                game.one?.Length != 5 * count || game.two?.Length != 5 * count)
                throw new InvalidDataException("Incomplete original player match.");
            for (int index = 0; index < count; index++)
            {
                LegacyOpeningMobaResult.TeamTotals Totals(Original.Performance[] rows) =>
                    new(rows.Skip(index * 5).Take(5).Sum(row => row.kills), 0, 0);
                var result = new LegacyOpeningMobaResult(fixture, 0, game.history[index], game.ticks[index],
                    LegacyMobaMatchClock.EndReason.OriginalRecord, Totals(game.one), Totals(game.two), gameNumber: index + 1);
                // The saved balance, player development and fans already include this game.
                if (!RecordMobaGame(result))
                    throw new InvalidDataException("Duplicate original player match.");
            }
        }

        // Only the first conversion seeds these systems. Later loads replay their native, mutable records.
        private void StartOriginalCalendar()
        {
            var source = OriginalManager;
            var day = new DateTime(source.day);
            foreach (var item in source.cups.OrderBy(cup => cup.firstDay))
            {
                if (LegacyOpeningWorldCup.Supports(GameType, item.id))
                {
                    RestoreOriginalWorldDraw(item, day);
                    continue;
                }
                var cup = GetOpeningCupEdition(item.id, day.Year);
                if (day < cup.RegistrationOpen ||
                    (item.finished ? !source.HasSeasons || day < cup.LastDay : item.locked || day > cup.FirstDay) ||
                    !cup.RegisterOriginal(item))
                    throw new InvalidDataException($"Unsupported original cup registration {item.id}.");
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

        private void RestoreOriginalWorldDraw(Original.Cup source, DateTime day)
        {
            var definition = LegacyOpeningWorldCup.Load(source.id, day.Year);
            if (!OriginalManager.HasSeasons || source.finished || source.locked ||
                day < definition.QualificationDate || day > definition.FirstMatch.Date ||
                definition.FirstMatch.DayOfYear != source.firstDay || source.clubs.Count(id => id == 0) != 1)
                throw new InvalidDataException("Invalid original world tournament registration.");
            var teams = GetWorldClubTeams().ToDictionary(team => team.ClubId, team => team.Id);
            int[] participants = source.clubs.Select(club => club == 0 ? PlayerTeam.Id :
                teams.TryGetValue(club, out int id) ? id : throw new InvalidDataException("Missing world entrant.")).ToArray();
            LoadWorldCupCareer(new[] { new WorldCupCareer.Saved
            {
                year = day.Year, cupId = source.id, participants = participants,
                results = Array.Empty<LegacyOpeningAiMatchResult.Saved>()
            } }, day);
            FinishRestoringWorldCupCareer(day);
            var status = GetWorldCupStatus(source.id, day);
            if (status.Entry != WorldCupEntry.PlayerQualified ||
                !source.groupSizes.SequenceEqual(status.Groups.Select(group => group.Count)) ||
                !participants.SequenceEqual(status.Groups.SelectMany(group => group.Select(team => team.Id))))
                throw new InvalidDataException("Original world draw does not match the saved groups.");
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
                // Multiple group games can be played on the same day. The result message
                // contains the actual match, independently of the season registration.
                var fixture = GetScheduledPlayerFixtures(date).SingleOrDefault(candidate =>
                    entry.cup > 0 ? candidate.IsCup && candidate.CompetitionId == entry.cup && candidate.MatchId == entry.matchId :
                    candidate.IsFriendly ? source.friendlies.Any(match => match.date == date.Ticks &&
                        match.season == entry.season && match.number == entry.matchId) :
                    !candidate.IsCup && candidate.SeasonId == entry.season && (preview || candidate.MatchId == entry.matchId));
                if (fixture == null || !preview && !entry.answered)
                    throw new InvalidDataException($"Unmatched original match letter on {date:yyyy-MM-dd}.");
                letters.Add(new LegacyOpeningMatchMail.Notice
                {
                    type = (Mail)entry.type, fixtureTicks = fixture.Date.Ticks, seasonId = fixture.SeasonId,
                    matchId = fixture.MatchId, read = entry.read, acknowledged = entry.answered
                });
            }
            MatchMail.Restore(letters.ToArray(), day);
            StartOriginalResultMail(day);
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
