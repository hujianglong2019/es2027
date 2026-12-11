using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private static readonly string[] MobaStarterRoles = { "Top", "Jungle", "Mid", "Adc", "Support" };
        private static readonly Lazy<((float MaximumLoss, float Chance)[] Levels, float MinimumDifference)> PublicRecruitmentRules =
            new(LoadAiPublicRecruitmentRules);
        private DateTime? aiPublicMarketPhasesFrom;
        private DateTime AiPublicMarketPhasesFrom => aiPublicMarketPhasesFrom ?? OpeningDate.AddDays(1);

        internal long CaptureAiPublicMarketPhases() => AiPublicMarketPhasesFrom.Ticks;

        internal void RestoreAiPublicMarketPhases(long savedTicks, DateTime checkpoint)
        {
            if (savedTicks != 0 && (savedTicks <= OpeningDate.Ticks || savedTicks > checkpoint.Date.AddDays(1).Ticks ||
                savedTicks % TimeSpan.TicksPerDay != 0))
                throw new InvalidDataException("Invalid public free-agent market phase date.");
            aiPublicMarketPhasesFrom = savedTicks == 0 ? checkpoint.Date.AddDays(1) : new DateTime(savedTicks);
        }

        internal bool UsesAiPublicMarketPhases(DateTime day) => day.Date >= AiPublicMarketPhasesFrom;

        private static ((float MaximumLoss, float Chance)[] Levels, float MinimumDifference) LoadAiPublicRecruitmentRules()
        {
            const string path = "Configuration/LegacyOpening/CfgTransferSetting.lua";
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(path));
            using var original = LegacyOpeningConfig.Table(scope, "CfgBuyNewA", path);
            var levels = new (float MaximumLoss, float Chance)[original.Length];
            for (int index = 0; index < levels.Length; index++)
            {
                using var entry = LegacyOpeningConfig.Table(original, index + 1, path);
                levels[index] = ((float)LegacyOpeningConfig.Number(entry, "maxAvgReduce", path),
                    (float)LegacyOpeningConfig.Number(entry, "probability", path));
            }
            using var misc = LegacyOpeningConfig.Table(scope, "CfgBuyNewMisc", path);
            using var minimum = LegacyOpeningConfig.Table(misc, "minCompareValue", path);
            return (levels, (float)LegacyOpeningConfig.Number(minimum, "value", path));
        }

        internal int PublicMarketGrade(DateTime day) => PublicMarketLeagueGrade(GetEnrolledLeagueId(day));

        private int PublicMarketLeagueGrade(int competition) =>
            LeagueOptions.FirstOrDefault(option => option.Id == competition)?.Level ??
            AiRetirementLeagues().FirstOrDefault(league => league.Definition.LeagueId == competition).Definition?.Level ?? 0;

        private bool IsFreeAgentPoolForClub(int poolLeague, int clubLeague, DateTime day) =>
            UsesAiPublicMarketPhases(day)
                ? PublicMarketLeagueGrade(poolLeague) == PublicMarketLeagueGrade(clubLeague)
                : poolLeague == clubLeague;

        private IEnumerable<(LeagueTeam Team, DateTime Baseline, int Grade)> DailyAiPublicClubs(DateTime day)
        {
            int grade = PublicMarketGrade(day);
            bool phased = UsesAiPublicMarketPhases(day);
            foreach (var (division, world) in AiRetirementLeagues())
            {
                if (!phased && division.Level != grade)
                    continue;
                var schedule = GetAiRetirementFixtures(division, world, day);
                var clubs = GetSignedClubIds(schedule).ToArray();
                if (clubs.Length == 0)
                    continue;
                var team = ResolveAiRetirementClub(world, clubs[(day.DayOfYear + 1) % clubs.Length]);
                if (team.Id == PlayerTeam.Id)
                    continue;
                int season = schedule[0].SeasonId / 1000 % 1000;
                DateTime baseline = new DateTime(day.Year, 1, 1).AddDays(division.SeasonStartDays[season] - 1);
                yield return (team, baseline, division.Level);
            }
        }

        private void AdvanceDailyAiPublicSignings(DateTime day)
        {
            var rules = PublicRecruitmentRules.Value;
            var hidden = new Lazy<(int Id, DateTime Day, int League, bool Youth, LegacyStarterRoster.Starter Draft)[]>(
                () => HiddenFreeAgentsForAi(day).ToArray());
            foreach (var (team, baseline, grade) in DailyAiPublicClubs(day))
            {
                // The original uses a fresh random source here. Use a stable daily sample for career replay.
                var random = AuctionRandom(day, team.Id ^ 0x563);
                var lineup = GetAiRosterOn(team, day).Members.Take(LegacyOpeningMobaTactics.StarterCount).ToArray();
                foreach (var starter in lineup)
                {
                    if (IsAiPendingRetirement(starter.Id, day))
                        continue;
                    var current = GetAiAgedMember(starter, day.AddDays(1)).Draft;
                    float loss = (GetAiAgedMember(starter, baseline).Draft.GetOverallAbility() -
                        current.GetOverallAbility()) / current.Abilities.Count;
                    float chance = rules.Levels.FirstOrDefault(entry => loss <= entry.MaximumLoss).Chance;
                    if (chance <= 0 || random.NextDouble() > chance)
                        continue;
                    var available = Recruitment.MarketForAi(day, grade)
                        .Where(item => item.Player.Positions[0] == current.Positions[0])
                        .Select(item => (Candidate: item, Difference: AiPlayerDifference(item.Player, current)))
                        .Where(item => item.Difference >= rules.MinimumDifference)
                        .OrderByDescending(item => item.Difference).FirstOrDefault();
                    if (UsesAiPublicMarketPhases(day))
                    {
                        var undiscovered = hidden.Value.Where(item => PublicMarketLeagueGrade(item.League) == grade &&
                                item.Draft.Positions[0] == current.Positions[0] && !WasHiddenFreeAgentSigned(item.Id, day, item.Day))
                            .Select(item => (Candidate: item, Difference: AiPlayerDifference(item.Draft, current)))
                            .Where(item => item.Difference >= rules.MinimumDifference)
                            .OrderByDescending(item => item.Difference).ThenBy(item => item.Candidate.Day).FirstOrDefault();
                        if (undiscovered.Candidate.Id != 0 && (available.Candidate == null ||
                            undiscovered.Difference > available.Difference ||
                            (undiscovered.Difference == available.Difference &&
                                undiscovered.Candidate.Day < available.Candidate.AvailableSince)))
                        {
                            var candidate = undiscovered.Candidate;
                            RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
                            {
                                clubId = team.Id, memberId = candidate.Id, poolGrade = grade, dayTicks = day.Ticks,
                                freeSinceTicks = candidate.Day.Ticks, source = AiFreeAgentSource.HiddenDaily,
                                youth = candidate.Youth, price = GetTransferSellerConfig(team.Id).Contracts.PlayerValue(candidate.Draft) / 2
                            });
                            continue;
                        }
                    }
                    if (available.Candidate != null)
                        SignPublicAiCandidate(team.Id, 0, available.Candidate, day, grade, AiFreeAgentSource.PublicDaily);
                }
            }
        }

        private void SignPublicAiCandidate(int clubId, int replacement, LegacyOpeningRecruitment.Candidate candidate,
            DateTime day, int grade, AiFreeAgentSource source)
        {
            var contracts = GetTransferSellerConfig(clubId).Contracts;
            RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
            {
                clubId = clubId, replacementId = replacement, memberId = RecruitedMemberId(candidate.Sequence),
                dayTicks = day.Ticks, freeSinceTicks = candidate.AvailableSince.Ticks, source = source,
                poolGrade = UsesAiPublicMarketPhases(day) ? grade : 0,
                // A generated free agent has no listing fee. EMTeam records player value / 2 + TransactionFee.
                price = contracts.PlayerValue(candidate.Player) / 2
            });
        }

        private static float AiPlayerDifference(LegacyStarterRoster.Starter candidate, LegacyStarterRoster.Starter current)
        {
            float difference = 0;
            for (int index = 0; index < current.Abilities.Count; index++)
                difference += (candidate.Abilities[index] - current.Abilities[index]) * current.Abilities[index];
            return difference;
        }

        private void SelectAiPublicRecruitmentStarters(List<LeagueMember> roster, DateTime day)
        {
            string[] positions = GameType == LegacyOpeningConfig.Game.FPS ? LegacyStarterRoster.FpsSlots : MobaStarterRoles;
            for (int seat = 0; seat < positions.Length; seat++)
            {
                int chosenIndex = seat;
                var chosen = GetAiAgedMember(roster[seat], day.AddDays(1)).Draft;
                float best = 0;
                for (int index = positions.Length; index < roster.Count; index++)
                {
                    if (IsAiPendingRetirement(roster[index].Id, day))
                        continue;
                    var reserve = GetAiAgedMember(roster[index], day.AddDays(1)).Draft;
                    if (reserve.Positions[0] != positions[seat])
                        continue;
                    float difference = AiPlayerDifference(reserve, chosen);
                    if (chosen.Positions[0] == positions[seat] && difference <= best)
                        continue;
                    chosen = reserve;
                    chosenIndex = index;
                    best = difference;
                }
                if (chosenIndex != seat)
                {
                    var previous = roster[seat];
                    roster[seat] = roster[chosenIndex];
                    roster.RemoveAt(chosenIndex);
                    roster.Add(previous);
                }
            }
        }
    }
}
