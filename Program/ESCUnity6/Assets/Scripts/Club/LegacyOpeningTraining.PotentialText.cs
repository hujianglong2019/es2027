using System;
using System.Globalization;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTraining
    {
        internal string DescribePotential(Member player, PotentialEntry state)
        {
            var (type, target) = PotentialRule(state.goal);
            int count = target[0];
            string Cup()
            {
                string tier = LegacyOpeningTeamRelations.CupTarget(count);
                int times = target.Length > 3 ? target[3] : 1;
                string result = target[2] == 1 ? Localize("夺冠", "Win") :
                    Localize($"进入前 {target[2]} 名", $"Finish in the top {target[2]} of");
                string repeat = times == 1 ? "" : Localize($" {times} 次", $" {times} times");
                return Localize($"在{tier}或更高级别的杯赛{result}{repeat}。",
                    $"{result} {tier} or higher{repeat}.");
            }

            string goal = type switch
            {
                "LeagueRank" or "CoachAbility" => league.ContractMarket.RenewalRequirement(player, state.goal),
                "ToGetCupRank" or "ToGetCupRankTimes" => Cup(),
                "ToGetLeagueKDARank" => Localize($"跻身超级联赛选手 KDA 榜前 {target[1]} 名。",
                    $"Reach the top {target[1]} in the Super League KDA table."),
                "ToGetKills" or "ToGetKillsInDays" => Localize($"取得 {count} 次击杀。", $"Get {count} kills."),
                "ToGetWinMatchTimes" or "ToGetWinMatchTimesInDays" =>
                    Localize($"赢下 {count} 局比赛。", $"Win {count} games."),
                "ToGetMatchTimesInDays" => Localize($"参加 {count} 局比赛。", $"Play {count} games."),
                _ => throw new InvalidOperationException($"Unsupported potential goal {state.goal}.")
            };
            if (!type.EndsWith("InDays", StringComparison.Ordinal))
                return goal;
            if (PotentialDeadline(state) is { } due)
                return Localize($"{goal}截至 {FormatDate(due)}。", $"{goal} Deadline {FormatDate(due)}.");
            return Localize($"{target[1]} 天内{goal}", $"{goal.TrimEnd('.')} in {target[1]} days.");
        }

        internal string ProgressText(PotentialEntry state)
        {
            var (type, target) = PotentialRule(state.goal);
            int required = type switch
            {
                "ToGetCupRankTimes" => target[3],
                "ToGetCupRank" => 1,
                "LeagueRank" or "CoachAbility" or "ToGetLeagueKDARank" => 0,
                _ => target[0]
            };
            return required > 0 ? $"{state.count}/{required}" : Localize("进行中", "Active");
        }

        internal static string GainStars(Member member, int amount) =>
            (amount / (float)member.Draft.Abilities.Count / 20f).ToString("0.0", CultureInfo.InvariantCulture);
    }
}
