using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal readonly struct AppearanceDialogue
        {
            internal readonly Member Member;
            internal readonly DateTime Day;
            internal readonly Concern Kind;
            internal readonly long Salary;
            internal readonly MoodTransition Transition;
            internal readonly int ClaimId, CupLevel;
            internal readonly bool Reopened;
            internal readonly LegacyOpeningTraining.PotentialEntry? Potential;

            internal AppearanceDialogue(Member member, DateTime day, Concern kind = Concern.Appearance, long salary = 0,
                MoodTransition transition = null, int claimId = 0, int cupLevel = 0, bool reopened = false,
                LegacyOpeningTraining.PotentialEntry? potential = null) =>
                (Member, Day, Kind, Salary, Transition, ClaimId, CupLevel, Reopened, Potential) =
                    (member, day, kind, salary, transition, claimId, cupLevel, reopened, potential);
        }

        private const int AppearanceMinimumContractDays = 30;
        private const int AppearanceCooldown = 30;
        private const int ConcernDuration = 60;

        internal IEnumerable<AppearanceDialogue> AppearanceDialogues =>
            league.AllPlayerMembers.Where(member => players.TryGetValue(member.Id, out var state) &&
                    state.appearancePending && !state.angry && state.concern == Concern.Appearance)
                .Select(member => new AppearanceDialogue(member, new DateTime(players[member.Id].appearanceComplaintTicks)))
                .OrderByDescending(item => item.Day).ThenByDescending(item => item.Member.Id);

        internal bool TryAnswerAppearance(AppearanceDialogue dialogue, bool promise)
        {
            if (!CurrentLineupReply(dialogue, Concern.Appearance))
                return false;
            var player = players[dialogue.Member.Id];
            player.appearancePending = false;
            if (promise)
            {
                player.appearancePromise = true;
                player.waitingUntilTicks = through.AddDays(ConcernDuration).Ticks;
            }
            return true;
        }

        private static float ExpectedAppearance(LegacyOpeningContracts.Terms terms) =>
            terms.IsStarting ? ActivityRules.Value.StarterAppearance : ActivityRules.Value.ReserveAppearance;

        private static string AppearanceTarget(LegacyOpeningContracts.Terms terms) =>
            FormattableString.Invariant($"{ExpectedAppearance(terms) * 100:0.##}%");

        private static int StartsInFinalGames(int[][] lineups, int id) =>
            lineups.Count(starters => starters.Contains(id));

        internal string AppearanceHint(Member member, DateTime day)
        {
            string target = AppearanceTarget(league.ContractAt(member, day));
            string current = Rate(league.GetMonthLineups(day));
            string previous = Rate(league.GetLastMonthLineups(day));
            return Localize($"合同要求出场率 ≥ {target}（系列赛末局）\n本月 {current}\n上月 {previous}",
                $"Contract ≥ {target} final-game starts\nThis month · {current}\nLast month · {previous}");

            string Rate(int[][] lineups)
            {
                if (lineups == null) return Localize("记录不全", "Incomplete records");
                if (lineups.Length == 0) return Localize("无比赛", "No matches");
                int count = StartsInFinalGames(lineups, member.Id);
                return $"{100L * count / lineups.Length}% ({count}/{lineups.Length})";
            }
        }

        private string AppearanceProgress(Member member)
        {
            string target = AppearanceTarget(league.ContractAt(member, through));
            var cards = league.GetLastMonthLineups(through);
            string count = cards == null ? Localize("记录不全", "Incomplete records") :
                cards.Length == 0 ? Localize("无比赛", "No matches") : $"{StartsInFinalGames(cards, member.Id)}/{cards.Length}";
            return Localize($"上月系列赛末局首发 {count} · 至少 {target}",
                $"Last month · Final-game starts {count} · Minimum {target}");
        }

        private void UpdateAppearanceConcerns(IReadOnlyDictionary<int, Member> owned)
        {
            if (through.Day != 1 && !players.Any(item => owned.ContainsKey(item.Key) &&
                    item.Value is { concern: Concern.Appearance, appearancePromise: true, angry: false }))
                return;
            var lineups = league.GetLastMonthLineups(through);
            // A legacy result without the deciding lineup cannot prove the promised appearance rate.
            if (lineups == null || lineups.Length == 0)
                return;
            foreach (var member in owned.Values)
            {
                var terms = league.ContractAt(member, through);
                float expected = ExpectedAppearance(terms);
                float actual = (float)StartsInFinalGames(lineups, member.Id) / lineups.Length;
                players.TryGetValue(member.Id, out var state);
                if (state is { concern: Concern.Appearance, appearancePromise: true, angry: false } && actual >= expected)
                {
                    ClearConcern(member.Id, state);
                    continue;
                }
                if (through.Day != 1 || through < terms.StartDate.AddDays(AppearanceMinimumContractDays) ||
                    through > terms.EndDate || actual >= expected || state is { concern: not Concern.None } ||
                    (salaryConcerns.TryGetValue(member.Id, out var salary) && salary.angry) ||
                    (state != null && state.appearanceComplaintTicks != 0 &&
                        through <= new DateTime(state.appearanceComplaintTicks).AddDays(AppearanceCooldown)))
                    continue;
                var player = Player(member.Id);
                player.concern = Concern.Appearance;
                player.discontentUntilTicks = through.AddDays(ConcernDuration).Ticks;
                player.appearanceComplaintTicks = through.Ticks;
                player.appearancePending = true;
            }
        }

        private void ClearConcern(int memberId, PlayerState player)
        {
            AddMoodTransition(memberId, player.concern, MoodChange.Relieved);
            if (player.concern == Concern.Teammate)
            {
                player.teammate.resolvedTicks = through.Ticks;
                player.teammate.pending = false;
            }
            player.concern = Concern.None;
            player.waitingUntilTicks = player.discontentUntilTicks = 0;
            player.salaryDemand = 0;
            if (!salaryConcerns.TryGetValue(memberId, out var salary) || !salary.Active)
                player.successfulMediations = 0;
            player.angry = player.appearancePromise = player.appearancePending = false;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        // EMMatch.SimMatch calls EMTeam.EndMatch only after a series is decided.
        // Both result dictionaries hold the deciding game. A replay can supply the
        // original five for older FPS scores, without reconstructing a battle.
        internal int[][] GetLastMonthLineups(DateTime day) => GetMonthLineups(day.AddDays(-day.Day));

        internal int[][] GetMonthLineups(DateTime through)
        {
            var start = new DateTime(through.Year, through.Month, 1);
            bool Played(PlayerFixture fixture) => fixture.Date >= start && fixture.Date.Date <= through.Date;
            var lineups = GameType == LegacyOpeningConfig.Game.FPS
                ? fpsPlayerResults.Values.Where(result => Played(result.Fixture))
                    .Select(result => result.Statistics?.Players.Where(player => player.Side == 0)
                        .Select(player => player.MemberId).ToArray() ??
                        result.Replay?.Input.First.Select(player => player.MemberId).ToArray()).ToArray()
                : matchResults.Values.Where(result => Played(result.Fixture))
                    .Select(result => result.Statistics?.Player.Select(player => player.MemberId).ToArray()).ToArray();
            return lineups.Any(starters => starters == null || starters.Length != 5) ? null : lineups;
        }
    }
}
