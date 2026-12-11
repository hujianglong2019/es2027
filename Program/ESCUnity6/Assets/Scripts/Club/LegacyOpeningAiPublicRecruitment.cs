using System;
using System.Collections.Generic;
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

        private int PublicMarketGrade(DateTime day) =>
            LeagueOptions.FirstOrDefault(option => option.Id == GetEnrolledLeagueId(day))?.Level ?? 0;

        private bool IsSamePublicMarketGrade(int clubId, DateTime day)
        {
            int competition = RegisteredTransferLeague(clubId, day);
            int grade = PublicMarketGrade(day);
            return grade > 0 && AiRetirementLeagues().Any(league =>
                league.Definition.LeagueId == competition && league.Definition.Level == grade);
        }

        private IEnumerable<(LeagueTeam Team, DateTime Baseline)> DailyAiPublicClubs(DateTime day)
        {
            int grade = PublicMarketGrade(day);
            if (grade <= 0)
                yield break;
            foreach (var (division, world) in AiRetirementLeagues())
            {
                if (division.Level != grade)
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
                yield return (team, baseline);
            }
        }

        private void AdvanceDailyAiPublicSignings(DateTime day)
        {
            var rules = PublicRecruitmentRules.Value;
            foreach (var (team, baseline) in DailyAiPublicClubs(day))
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
                    var candidate = Recruitment.Market(day)
                        .Where(item => item.Player.Positions[0] == current.Positions[0])
                        .Select(item => (Candidate: item, Difference: AiPlayerDifference(item.Player, current)))
                        .Where(item => item.Difference >= rules.MinimumDifference)
                        .OrderByDescending(item => item.Difference).FirstOrDefault().Candidate;
                    if (candidate != null)
                        SignPublicAiCandidate(team.Id, 0, candidate, day, AiFreeAgentSource.PublicDaily);
                }
            }
        }

        private void SignPublicAiCandidate(int clubId, int replacement, LegacyOpeningRecruitment.Candidate candidate,
            DateTime day, AiFreeAgentSource source)
        {
            var contracts = GetTransferSellerConfig(clubId).Contracts;
            RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
            {
                clubId = clubId, replacementId = replacement, memberId = RecruitedMemberId(candidate.Sequence),
                dayTicks = day.Ticks, freeSinceTicks = candidate.AvailableSince.Ticks, source = source,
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
