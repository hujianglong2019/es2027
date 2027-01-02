using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct PracticeMemberPressure
        {
            public int member;
            public float stress;
        }

        [Serializable]
        internal struct PracticeMemberSpirit
        {
            public int member;
            public float spirit;
        }

        [Serializable]
        internal struct PracticeResultProgress
        {
            public int tick, winnerSide, blueKills, redKills;
            public float playerStress;
            public PracticeMemberPressure[] teamPressure;
            public PracticeMemberSpirit[] teamSpirit;
            public LegacyMobaMatchClock.EndReason reason;
            internal bool Won => winnerSide == 0;
            internal int GameSeconds => tick * LegacyMobaMatchClock.SecondsPerTick;
            internal bool IsEmpty => tick == 0 && winnerSide == 0 && reason == 0 && blueKills == 0 && redKills == 0 &&
                playerStress == 0f && (teamPressure?.Length ?? 0) == 0 && (teamSpirit?.Length ?? 0) == 0;
        }

        internal PracticeResultProgress? CurrentPracticeResult => current.practiceResult.tick > 0 ? current.practiceResult : null;
        internal int PracticeMoneyReward => CurrentPracticeResult is { Won: true } ? (IsQualifierMatch ? QualifierMoney : 100) : 0;
        internal int PracticeUnderstandingReward => CurrentPracticeResult is { Won: true } && PracticeRewardHero != 0
            ? IsEveningPractice && MealOn(current, CareerDayOffset) == MealKind.FastFood ? 2 : 1 : 0;
        internal int Money => MoneyFor(current);

        internal static int MoneyFor(Checkpoint save)
        {
            if (!IsThirdDay(save.node))
                return Original.startingMoney;
            var opening = IsFollowUpMatchNode(save.node) ? save.eveningPractice.openingResult : save.practiceResult;
            return (HasImportedBaseline(save) ? save.imported.money : Original.startingMoney) +
                (opening.Won && opening.tick > 0 ? 100 : 0) +
                (save.eveningPractice.receipts?.Count(receipt => receipt.result.Won) ?? 0) * 100 +
                (save.qualifier.seed != 0 && save.qualifier.result.Won ? QualifierMoney : 0) +
                (save.april.preliminary.seed != 0 && save.april.preliminary.result.Won ? QualifierMoney : 0) +
                (save.may.knockout.seed != 0 && save.may.knockout.result.Won ? QualifierMoney : 0) +
                (save.may.acGame.seed != 0 && save.may.acGame.result.Won ? QualifierMoney : 0) +
                (save.may.june.ibox.seed != 0 && save.may.june.ibox.result.Won ? QualifierMoney : 0) +
                (save.may.june.lg.seed != 0 && save.may.june.lg.result.Won ? QualifierMoney : 0) +
                (save.salaryPaid ? AprilSalary(save) : 0) + save.may.salaryPaidAmount + save.may.june.salaryPaidAmount -
                MealSpending(save) + (int)OutingTotal(save, OutingEffect.Cash) + FoodCash(save) - TrainingShopCash(save) + CityCash(save);
        }

        internal int PracticeRewardHero
        {
            get
            {
                int seat = Array.IndexOf(current.practice.lineup, 0);
                return seat is >= 0 and < 5 ? PracticePick(0, seat).HeroId : 0;
            }
        }

        private static bool IsFirstScrimReview(string node) => node is "morning3:review:2" or "morning3:review:4";

        internal static bool IsThirdDay(string node) =>
            node.StartsWith("morning3:", StringComparison.Ordinal) || IsThirdNoon(node) || IsThirdEvening(node) ||
            IsCareerCalendarNode(node) || IsQualifierStory(node) || IsInterviewNode(node) || IsSalaryNode(node) || IsAprilStory(node) || IsMayStory(node);

        internal bool RecordPracticeResult(LegacyCareerPracticeMatch match)
        {
            if (Node.action != "PracticeChess" || CurrentPracticeResult.HasValue ||
                match?.Result is not { } finish || match.Input.Seed != current.practice.simulationSeed ||
                match.OriginalDuties != UsesOriginalChessDuties || match.ReleasedBalance != UsesReleasedHeroStats ||
                match.TalentTechniques != UsesTalentTechniques || match.RoleAttributes != UsesRoleAttributes ||
                match.PredictShields != UsesFinishingPrediction || match.GuardPriorities != UsesGuardPriorities ||
                match.OriginalAutoTargets != UsesOriginalAutoTargets || match.OriginalWaitJudgement != UsesOriginalWaitJudgement ||
                match.OriginalDamageAttributes != UsesOriginalDamageAttributes || match.ReleasedEffects != UsesReleasedEffects ||
                match.Input.Opponent.TeamId != ActivePracticeOpponent.id ||
                !match.Input.Player.Starters.Select(player => player.MemberId).SequenceEqual(TeamMembers().Take(5)) ||
                !match.Input.Opponent.Starters.Select(player => player.MemberId).SequenceEqual(ActivePracticeOpponent.opponents.Select(member => member.id)))
                return false;

            var frame = match.Capture();
            var players = match.Battlefield.GetPlayers(0).OfType<LegacyMobaHeroActor>().ToArray();
            float stress = match.PlayerSlot is { } slot && match.Battlefield.GetPlayers(0)[(int)slot] is LegacyMobaHeroActor player
                ? player.Stress : IsFollowUpMatch ? Stress : 0f;
            var next = current;
            // Keep the pre-match checkpoint unchanged until the whole result commits.
            if (match.TacticsChanged)
            {
                next.teamInstructions = next.practice.tactics = match.Instructions.ToArray();
                next.teamLanes = next.practice.customLanes = match.LaneAssignments.ToArray();
            }
            next.practiceResult = new PracticeResultProgress
            {
                tick = match.TickCount,
                winnerSide = finish.WinnerSide,
                reason = finish.Reason,
                blueKills = frame.Blue.Kills,
                redKills = frame.Red.Kills,
                playerStress = stress,
                teamPressure = current.teamPressureVersion == 0 && !UsedFood ? null : players.Where(hero => hero.MemberId != 0)
                    .Select(hero => new PracticeMemberPressure { member = hero.MemberId, stress = hero.Stress }).ToArray(),
                teamSpirit = current.teamPressureVersion == 2 || UsedFood ? players
                    .Select(hero => new PracticeMemberSpirit { member = hero.MemberId, spirit = hero.Spirit }).ToArray() : null
            };
            if (IsQualifierMatch && !next.practiceResult.Won)
                ArchiveQualifier(next);
            else
                Commit(next, Node.next[0]);
            return true;
        }

        internal bool ConfirmPracticeResult()
        {
            if (Node.action != "PracticeResult" || !CurrentPracticeResult.HasValue)
                return false;
            if (IsEveningPractice)
                return ConfirmEveningPracticeResult();
            if (IsQualifierMatch)
            {
                ArchiveQualifier(current);
                return true;
            }
            Commit(current, UsesOpeningSchedule ? "morning3:review:2" : Node.next[0], AllocationSource.OpeningMatch);
            return true;
        }

        internal bool ContinueThirdDayTransition()
        {
            if (FirstScrimTransition)
            {
                Commit(current, "evening:2");
                return true;
            }
            if (Node.action == "CareerCalendarTransition")
                return TryContinueCareerCalendarTransition();
            if (Node.action is not ("PracticeNextMorning" or "PracticeNextNoon" or "PracticeNextEvening"))
                return false;
            Commit(current, UsesOpeningSchedule && current.node == "morning3:transition" ?
                "morning3:coach:2" : Node.next[0]);
            return true;
        }

        internal float PracticeExperienceReward(int member) => BasePracticeExperienceReward(member) *
            (IsEveningPractice && member == 0 && MealOn(current, CareerDayOffset) == MealKind.Noodles ? 2 : 1);

        private float BasePracticeExperienceReward(int member) => CurrentPracticeResult is { } result
            ? PracticeExperienceFor(ActivePracticeOpponent, result.Won, current.practice, member,
                IsFollowUpMatch ? SettledMemberLevel : OriginalMemberLevel) : 0f;

        private static float SettledPracticeExperience(Checkpoint save, int member)
        {
            bool followUp = IsFollowUpMatchNode(save.node);
            var opening = followUp ? save.eveningPractice.openingPractice : save.practice;
            var firstResult = followUp ? save.eveningPractice.openingResult : save.practiceResult;
            float openingXp = firstResult.tick != 0
                ? PracticeExperienceFor(Practice, firstResult.Won, opening, member, id => OriginalMemberLevel(save, id)) : 0f;
            return openingXp + EveningPracticeExperience(save, member) + QualifierExperience(save.qualifier, member) +
                QualifierExperience(save.april.preliminary, member) + QualifierExperience(save.may.knockout, member) + QualifierExperience(save.may.acGame, member) +
                QualifierExperience(save.may.june.ibox, member) + QualifierExperience(save.may.june.lg, member);
        }

        private static int OriginalMemberLevel(Checkpoint save, int id) =>
            id == 0 ? Original.roles[save.position].level : Practice.squad.Single(member => member.id == id).level;

        private int OriginalMemberLevel(int id) => OriginalMemberLevel(current, id);

        internal int SettledMemberLevel(int member) => CheckpointMemberLevel(current, member);

        internal static int CheckpointMemberLevel(Checkpoint save, int member) =>
            LevelAfterExperience(OriginalMemberLevel(save, member), AccumulatedExperience(save, member));

        private static int LevelAfterExperience(int level, float experience) => LevelProgress(level, experience).Level;

        internal (int Level, float Experience) MemberProgress(int member, float pending) =>
            LevelProgress(OriginalMemberLevel(member), AccumulatedExperience(member) + pending);

        private static (int Level, float Experience) LevelProgress(int level, float experience)
        {
            while (experience >= ExperienceForLevel(level))
            {
                experience -= ExperienceForLevel(level);
                level++;
            }
            return (level, experience);
        }

        private static float PracticeExperienceFor(PracticeDefinition opponent, bool won, PracticeProgress practice,
            int member, Func<int, int> level)
        {
            var starters = practice.lineup.Take(5);
            float maximumLevel = opponent.opponents.Average(enemy => (float)enemy.level) + 5f;
            if (!starters.Contains(member) || level(member) > maximumLevel)
                return 0f;
            return PracticeExperiencePool(opponent, won) / starters.Count(id => level(id) <= maximumLevel);
        }

        private static float PracticeExperiencePool(PracticeDefinition opponent, bool won) =>
            opponent.opponents.Sum(member => (won ? 5f : 2f) * Mathf.Pow(1.1f, member.level - 1));

        internal static float ExperienceForLevel(int level) => Mathf.CeilToInt(18f * Mathf.Pow(1.1f, level - 1));

        private static bool ValidPracticeResult(Checkpoint save)
        {
            var result = save.practiceResult;
            bool followUp = IsFollowUpMatchNode(save.node);
            bool needsResult = followUp ? save.node is "evening3:result" or "qualifier:result" or AprilPrelimResult or MayKnockoutResult or MayAcGameResult or JuneIBoxResult or FinalResult
                : save.node == "practice:result" || IsThirdDay(save.node);
            if (!needsResult)
                return result.IsEmpty;

            return (save.node is not ("qualifier:result" or AprilPrelimResult or MayKnockoutResult or MayAcGameResult or JuneIBoxResult or FinalResult) || result.Won) &&
                ValidFinishedPractice(result, save.practice.simulationSeed, followUp ? float.MaxValue : PlayerStressLimit);
        }

        private static bool ValidFinishedPractice(PracticeResultProgress result, int seed, float stressLimit)
        {
            const int lastTick = 7200 / LegacyMobaMatchClock.SecondsPerTick;
            if (seed <= 0 || result.tick <= LegacyMobaMatchClock.StartingTick ||
                result.tick > lastTick || (uint)result.winnerSide >= 2 || result.blueKills < 0 || result.redKills < 0 ||
                !(result.playerStress >= 0f && result.playerStress <= stressLimit) ||
                result.teamPressure is { Length: > 0 } team && (team.Length is < 4 or > 5 ||
                    team.Select(member => member.member).Distinct().Count() != team.Length ||
                    team.Any(member => !Original.roster.Contains(member.member) || !(member.stress >= 0f) || float.IsInfinity(member.stress))) ||
                result.teamSpirit is { Length: > 0 } spirit && (spirit.Length != 5 ||
                    spirit.Select(member => member.member).Distinct().Count() != spirit.Length ||
                    spirit.Any(member => member.member != 0 && !Original.roster.Contains(member.member) ||
                        !(member.spirit >= 0f) || float.IsInfinity(member.spirit))))
                return false;
            return result.reason switch
            {
                LegacyMobaMatchClock.EndReason.NexusDestroyed => result.tick < lastTick,
                LegacyMobaMatchClock.EndReason.TimeLimit => result.tick == lastTick &&
                    result.winnerSide == (result.blueKills >= result.redKills ? 0 : 1),
                _ => false
            };
        }

        internal float MatchOpeningStress(int member)
        {
            if (member == 0)
                return Stress;
            return TeammateStressWithFood(current, member);
        }

        private float TeammateStressWithFood(Checkpoint save, int member)
        {
            if (save.teamPressureVersion == 0 && !HasFoodGifts(save))
                return 0;

            foreach (var (day, result) in MatchesByDate())
                foreach (var pressure in result.teamPressure ?? Array.Empty<PracticeMemberPressure>())
                    if (pressure.member == member)
                        return Mathf.Max(0f, pressure.stress +
                            TeamStressChanges(save).Where(receipt => receipt.day >= day).Sum(receipt => receipt.amount) +
                            FoodGiftsAfter(save, member, day).Sum(receipt => FoodFor(receipt.id).stress));
            if (HasImportedBaseline(save))
                return Mathf.Max(0f, ImportedPlayer(save, member).stress +
                    TeamStressChanges(save).Where(receipt => receipt.day >= ImportDay(save)).Sum(receipt => receipt.amount) +
                    FoodGiftsAfter(save, member, ImportDay(save)).Sum(receipt => FoodFor(receipt.id).stress));
            return 0;
        }

        internal float MatchOpeningSpirit(int member, float limit) => SpiritWithFood(current, member, limit);

        private float SpiritWithFood(Checkpoint save, int member, float limit)
        {
            foreach (var (day, result) in MatchesByDate())
                foreach (var spirit in result.teamSpirit ?? Array.Empty<PracticeMemberSpirit>())
                    if (spirit.member == member)
                        return Mathf.Clamp(spirit.spirit + FoodGiftsAfter(save, member, day).Sum(receipt => receipt.spiritDelta), 0f, limit);
            float initial = HasImportedBaseline(save) ? ImportedPlayer(save, member).spirit : limit;
            return Mathf.Clamp(initial + FoodGiftsAfter(save, member, -1).Sum(receipt => receipt.spiritDelta), 0f, limit);
        }

        private bool UsedFood => HasFoodGifts(current);
        private static bool HasFoodGifts(Checkpoint save) => FoodReceipts(save).Any(receipt => receipt.trade == FoodTrade.Gift);

        private IEnumerable<(int Day, PracticeResultProgress Result)> MatchesByDate() =>
            EveningPracticeReceipts.Select(receipt => (Day: receipt.dayOffset, Result: receipt.result))
                .Concat(new (int Day, PracticeResultProgress Result)[]
            {
                (0, OpeningPracticeResult), (QualifierDayOffset, current.qualifier.result),
                (AprilPrelimDay, current.april.preliminary.result), (MayKnockoutDay, current.may.knockout.result),
                (MayAcGameDay, current.may.acGame.result), (JuneIBoxDay, current.may.june.ibox.result), (FinalDay, current.may.june.lg.result)
            }).OrderByDescending(match => match.Day);
    }
}
