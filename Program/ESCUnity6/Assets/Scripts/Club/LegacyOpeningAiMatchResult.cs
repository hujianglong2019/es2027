using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningAiMatchResult
    {
        public enum WinType { WinBig, Win, WinSmall, LoseBig = 4, Lose, LoseSmall }

        public readonly struct MemberKda
        {
            public readonly int MemberId, Kills, Deaths, Assists;

            internal MemberKda(int memberId, int kills, int deaths, int assists, bool fps = false)
            {
                if (memberId <= 0 || (uint)kills >= (fps ? 40 : 30) || (uint)deaths >= 30 || (uint)assists >= 30)
                    throw new InvalidDataException("Invalid AI match player statistics.");
                (MemberId, Kills, Deaths, Assists) = (memberId, kills, deaths, assists);
            }
        }

        public LegacyRegularSchedule.Fixture Fixture { get; }
        public int WinnerSide { get; }
        public int LosingWins { get; }
        public WinType Team1WinType { get; }
        public IReadOnlyList<MemberKda> Team1Players { get; }
        public IReadOnlyList<MemberKda> Team2Players { get; }

        internal LegacyOpeningAiMatchResult(LegacyRegularSchedule.Fixture fixture, int winnerSide, WinType type,
            MemberKda[] team1, MemberKda[] team2, int losingWins = 0, bool fps = false)
        {
            bool winCategory = winnerSide == 0 || (!fps && losingWins > 0);
            int minType = winCategory ? (int)WinType.WinBig : (int)WinType.LoseBig;
            int maxType = winCategory ? (int)WinType.WinSmall : (int)WinType.LoseSmall;
            if (!LegacyOpeningLeague.SupportsMobaSeries(fixture.MatchType) || (uint)losingWins > fixture.MatchType / 2 ||
                (uint)winnerSide > 1 || (int)type < minType || (int)type > maxType ||
                team1.Length != LegacyOpeningMobaTactics.StarterCount || team2.Length != LegacyOpeningMobaTactics.StarterCount ||
                team1.Concat(team2).Select(member => member.MemberId).Distinct().Count() != team1.Length + team2.Length)
                throw new InvalidDataException("Invalid regular-season AI match result.");
            (Fixture, WinnerSide, Team1WinType) = (fixture, winnerSide, type);
            LosingWins = losingWins;
            Team1Players = Array.AsReadOnly(team1);
            Team2Players = Array.AsReadOnly(team2);
        }

        [Serializable]
        internal struct Saved
        {
            public long fixtureTicks;
            public int seasonId, matchId, club1Id, club2Id, winnerSide, losingWins;
            public WinType winType;
            public int[] team1, team2;

            internal Saved(LegacyOpeningAiMatchResult result)
            {
                var fixture = result.Fixture;
                (fixtureTicks, seasonId, matchId, club1Id, club2Id) =
                    (fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId, fixture.ScheduledClub1Id, fixture.ScheduledClub2Id);
                (winnerSide, winType) = (result.WinnerSide, result.Team1WinType);
                losingWins = result.LosingWins;
                team1 = Pack(result.Team1Players);
                team2 = Pack(result.Team2Players);
            }

            internal LegacyOpeningAiMatchResult Restore(LegacyRegularSchedule.Fixture fixture, bool fps = false)
            {
                if (fixture.Date.Ticks != fixtureTicks || fixture.SeasonId != seasonId || fixture.MatchId != matchId ||
                    fixture.ScheduledClub1Id != club1Id || fixture.ScheduledClub2Id != club2Id)
                    throw new InvalidDataException("The saved AI result does not match the regular fixture.");
                return new LegacyOpeningAiMatchResult(fixture, winnerSide, winType, Unpack(team1, fps), Unpack(team2, fps), losingWins, fps);
            }

            private static int[] Pack(IEnumerable<MemberKda> players) =>
                players.SelectMany(player => new[] { player.MemberId, player.Kills, player.Deaths, player.Assists }).ToArray();

            private static MemberKda[] Unpack(int[] stats, bool fps)
            {
                if (stats?.Length != LegacyOpeningMobaTactics.StarterCount * 4)
                    throw new InvalidDataException("A saved AI match needs both five-player lineups.");
                var players = new MemberKda[LegacyOpeningMobaTactics.StarterCount];
                for (int i = 0; i < players.Length; i++)
                {
                    int index = i * 4;
                    players[i] = new MemberKda(stats[index], stats[index + 1], stats[index + 2], stats[index + 3], fps);
                }
                return players;
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<(int SeasonId, int MatchId), LegacyOpeningAiMatchResult> aiMatchResults = new();

        public IEnumerable<LegacyRegularSchedule.Fixture> GetAiFixturesOn(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            return GetActiveRegularFixtures(day).Where(fixture => fixture.Date.Date == day.Date && IsAiFixture(fixture));
        }

        public LegacyOpeningAiMatchResult GetAiResult(LegacyRegularSchedule.Fixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            return aiMatchResults.TryGetValue((fixture.SeasonId, fixture.MatchId), out var result) && result.Fixture.Equals(fixture) ? result : null;
        }

        public int AdvanceAiMatchesThrough(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GameType == LegacyOpeningConfig.Game.FPS)
                return AdvanceFpsAiMatchesThrough(day);
            int counted = AdvanceMobaOpeningAiMatchesThrough(day);
            var active = GetActiveRegularFixtures(day);
            foreach (var schedule in GetSummerWorldSchedules(day).Concat(GetSpring2018WorldSchedules(day))
                .Concat(GetSummer2018WorldSchedules(day)).Concat(GetSpring2019WorldSchedules(day))
                .Concat(GetSummer2019WorldSchedules(day)).Concat(GetSpring2020WorldSchedules(day))
                .Concat(GetSummer2020WorldSchedules(day)).Concat(GetSpring2021WorldSchedules(day))
                .Concat(GetSummer2021WorldSchedules(day)).Concat(GetSpring2022WorldSchedules(day))
                .Concat(GetSummer2022WorldSchedules(day)).Concat(GetSpring2023WorldSchedules(day))
                .Concat(GetSummer2023WorldSchedules(day)))
            {
                int advanced = AdvanceAiMatchesThrough(schedule, day);
                if (ReferenceEquals(schedule, active))
                    counted += advanced;
            }
            AdvanceSpring2018PromotionThrough(day);
            AdvanceSummer2018PromotionThrough(day);
            AdvanceSpring2019PromotionThrough(day);
            AdvanceSummer2019PromotionThrough(day);
            AdvanceSpring2020PromotionThrough(day);
            AdvanceSummer2020PromotionThrough(day);
            AdvanceSpring2021PromotionThrough(day);
            AdvanceSummer2021PromotionThrough(day);
            AdvanceSpring2022PromotionThrough(day);
            AdvanceSummer2022PromotionThrough(day);
            AdvanceSpring2023PromotionThrough(day);
            AdvanceSummer2023PromotionThrough(day);
            counted += AdvanceCareerAiMatchesThrough(day);
            AdvanceWorldCupCareerThrough(day);
            return counted;
        }

        private int AdvanceMobaOpeningAiMatchesThrough(DateTime day)
        {
            int counted = AdvanceAiMatchesThrough(RegularFixtures, day);
            if (StartsInHigherLeague)
                foreach (var schedule in GetDomesticRegularSchedules(GetDomesticFixturesOn, OpeningDate))
                    if (!ReferenceEquals(schedule, RegularFixtures))
                        AdvanceAiMatchesThrough(schedule, day);
            return counted;
        }

        internal void RestoreMobaOpeningAiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day)
        {
            if (StartsInHigherLeague)
                RestoreWorldAiResults(GetDomesticRegularSchedules(GetDomesticFixturesOn, OpeningDate), saved, day);
            else
                RestoreAiResults(RegularFixtures, saved, day);
        }

        private int AdvanceAiMatchesThrough(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, DateTime day)
        {
            int count = 0;
            foreach (var fixture in schedule)
            {
                if (fixture.Date.Date > day.Date)
                    break;
                var key = (fixture.SeasonId, fixture.MatchId);
                if (IsAiFixture(fixture) && !aiMatchResults.ContainsKey(key))
                {
                    aiMatchResults.Add(key, SimulateAiMatch(fixture));
                    count++;
                }
            }
            return count;
        }

        internal LegacyOpeningAiMatchResult.Saved[] CaptureAiResults(DateTime day) =>
            aiMatchResults.Values.Where(result => result.Fixture.Date.Date <= day.Date)
                .OrderBy(result => result.Fixture.SeasonId).ThenBy(result => result.Fixture.MatchId)
                .Select(result => new LegacyOpeningAiMatchResult.Saved(result)).ToArray();

        internal void RestoreAiResults(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule,
            IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day)
        {
            if (saved != null)
                foreach (var record in saved)
                {
                    if ((uint)record.matchId >= schedule.Count)
                        throw new InvalidDataException("The saved AI match is outside the active schedule.");
                    var fixture = schedule[record.matchId];
                    if (fixture.Date.Date > day.Date || !IsAiFixture(fixture) ||
                        !aiMatchResults.TryAdd((fixture.SeasonId, fixture.MatchId), record.Restore(fixture)))
                        throw new InvalidDataException("The saved AI match is early, duplicated, or includes the player.");
                }

            // Older checkpoints may predate AI simulation. Only generate fixtures without a stored result.
            AdvanceAiMatchesThrough(schedule, day);
        }

        internal void RestoreSummerWorldAiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummerWorldSchedules(day), saved, day);

        internal void RestoreSpring2018AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2018WorldSchedules(day), saved, day);

        internal void RestoreSummer2018AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2018WorldSchedules(day), saved, day);

        internal void RestoreSpring2019AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2019WorldSchedules(day), saved, day);

        internal void RestoreSummer2019AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2019WorldSchedules(day), saved, day);

        internal void RestoreSpring2020AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2020WorldSchedules(day), saved, day);

        internal void RestoreSummer2020AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2020WorldSchedules(day), saved, day);

        internal void RestoreSpring2021AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2021WorldSchedules(day), saved, day);

        internal void RestoreSummer2021AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2021WorldSchedules(day), saved, day);

        internal void RestoreSpring2022AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2022WorldSchedules(day), saved, day);

        internal void RestoreSummer2022AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2022WorldSchedules(day), saved, day);

        internal void RestoreSpring2023AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSpring2023WorldSchedules(day), saved, day);

        internal void RestoreSummer2023AiResults(IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day) =>
            RestoreWorldAiResults(GetSummer2023WorldSchedules(day), saved, day);

        private void RestoreWorldAiResults(IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> schedules,
            IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day)
        {
            var bySeason = saved?.ToLookup(result => result.seasonId);
            var resolved = new HashSet<int>();
            foreach (var schedule in schedules)
            {
                int seasonId = schedule[0].SeasonId;
                RestoreAiResults(schedule, bySeason?[seasonId], day);
                resolved.Add(seasonId);
            }
            if (bySeason != null && bySeason.Any(group => !resolved.Contains(group.Key)))
                throw new InvalidDataException("The saved AI match is outside the active league schedules.");
        }

        private bool IsAiFixture(LegacyRegularSchedule.Fixture fixture) =>
            fixture.ScheduledClub1Id != PlayerTeam.OriginalSlotClubId && fixture.ScheduledClub2Id != PlayerTeam.OriginalSlotClubId;

        private LegacyOpeningAiMatchResult SimulateAiMatch(LegacyRegularSchedule.Fixture fixture) =>
            SimulateAiMatch(fixture, ResolveFixtureClub(fixture.ScheduledClub1Id), ResolveFixtureClub(fixture.ScheduledClub2Id));

        private LegacyOpeningAiMatchResult SimulateAiMatch(LegacyRegularSchedule.Fixture fixture, LeagueTeam first, LeagueTeam second) =>
            SimulateAiMatchWithRules(fixture, first, second, false);

        private LegacyOpeningAiMatchResult SimulateAiMatchWithRules(LegacyRegularSchedule.Fixture fixture, LeagueTeam first,
            LeagueTeam second, bool fpsCup)
        {
            first = GetAiRosterOn(first, fixture.Date.Date.AddDays(-1));
            second = GetAiRosterOn(second, fixture.Date.Date.AddDays(-1));
            // Isolate the migrated season's random streams from UI and match-player random draws.
            int FixtureSeed(int seed) => unchecked((seed * 397 ^ fixture.SeasonId ^ (fixture.MatchId + 1)) & int.MaxValue);
            var gameRandom = new LegacyMobaRandom(FixtureSeed(gameSeed));
            var originalUnityState = UnityRandom.state;
            try
            {
                UnityRandom.InitState(FixtureSeed(unitySeed));
                float firstStrength = AiStrength(first, fixture.Date);
                float secondStrength = AiStrength(second, fixture.Date);
                int winnerSide = UnityRandom.Range(0f, firstStrength + secondStrength) < firstStrength ? 0 : 1;

                // EMMatch.EndAIMatch consumes one Utility.Random(0, WinCount), even for BO1's only losing score of zero.
                int losingWins = gameRandom.Next() % (fixture.MatchType / 2 + 1);
                if (fpsCup)
                {
                    // FPS BO1 draws a win category. Series use the signed map margin.
                    int margin = fixture.MatchType / 2 + 1 - losingWins;
                    int category = fixture.MatchType == 1 ? gameRandom.Next() % 3 : Math.Min(margin, 3) % 3;
                    int outcome = (winnerSide == 0 ? 0 : 4) + (category == 0 ? 0 : 3 - category);
                    var stats = SimulateFpsAiKda(fixture, first.Members, second.Members).Select(row =>
                        new LegacyOpeningAiMatchResult.MemberKda(row.MemberId, row.Kills, row.Deaths, row.Assists, fps: true)).ToArray();
                    return new LegacyOpeningAiMatchResult(fixture, winnerSide, (LegacyOpeningAiMatchResult.WinType)outcome,
                        stats[..5], stats[5..], losingWins, fps: true);
                }
                if (winnerSide == 0)
                    UnityRandom.Range(0, 3); // The original rolls a provisional win type before assigning the final one.
                var winType = (LegacyOpeningAiMatchResult.WinType)(winnerSide == 0 || losingWins > 0
                    ? UnityRandom.Range(0, 3) : UnityRandom.Range(4, 7));

                var team1 = new LegacyOpeningAiMatchResult.MemberKda[LegacyOpeningMobaTactics.StarterCount];
                var team2 = new LegacyOpeningAiMatchResult.MemberKda[team1.Length];
                LegacyOpeningAiMatchResult.MemberKda RollKda(LeagueMember member) =>
                    new(member.Id, gameRandom.Next() % 30, gameRandom.Next() % 30, gameRandom.Next() % 30);
                for (int i = 0; i < team1.Length; i++)
                {
                    team1[i] = RollKda(first.Members[i]);
                    team2[i] = RollKda(second.Members[i]);
                }
                return new LegacyOpeningAiMatchResult(fixture, winnerSide, winType, team1, team2, losingWins);
            }
            finally
            {
                UnityRandom.state = originalUnityState;
            }
        }

        private float AiStrength(LeagueTeam team, DateTime kickoff)
        {
            // EMTeam.GetTeamOverall sums the first five raw ability aggregates in starter order.
            float ability = 0;
            foreach (var member in team.Members.Take(LegacyOpeningMobaTactics.StarterCount))
                ability += GetAiAgedMember(member, kickoff).Draft.GetOverallAbility();
            float squared = ability * ability;
            return squared * squared;
        }
    }
}
