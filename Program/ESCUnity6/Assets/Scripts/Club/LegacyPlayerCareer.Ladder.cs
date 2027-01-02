using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal const int LadderStaminaCost = 10, LadderStressCost = 10;
        private const int TalentTechniqueLadderRules = 7;
        private const int RoleAttributeLadderRules = 8;
        private const int FinishingLadderRules = 9;
        private const int GuardLadderRules = 10;
        private const int AutoTargetLadderRules = 11;
        private const int WaitJudgementLadderRules = 12;
        private const int DamageAttributeLadderRules = 13;
        private const int ReleasedEffectLadderRules = 14;

        internal enum LadderBattleKind { None, DefendGank, StartGank, Skirmish, Teamfight }
        internal enum LadderControl { None, Team, Player, Automatic }

        [Serializable]
        internal struct LadderAttempt
        {
            public int hero, seed, relationRules;
            public LadderBattleKind kind;
            public LadderControl control;
        }

        [Serializable]
        internal struct LadderReceipt
        {
            public int hero, winnerSide, points, goalFlags, mealBonusDay;
            // Zero historically meant no meal. An imported April 10 lunch expires
            // that evening, even when later ladder receipts also have day zero.
            public bool thirdEveningMeal;
            public float experience;
            public int understanding;
            internal bool Won => winnerSide == 0;
        }

        [Serializable]
        internal struct LadderProgress
        {
            public LadderAttempt attempt;
            public LadderReceipt result;
            public bool pendingRetreat;
            public LadderReceipt[] history;
            public int replayVersion;
            public LegacyCareerChessBoard.Command[] commands;
        }

        private static readonly int[] LadderThresholds = { 0, 3001, 4001, 5001, 6001, 7001 };
        private static readonly int[] LadderEnemyLevels = { 2, 4, 14, 24, 34, 44 };
        private static readonly int[] LadderEnemyMaxLevels = { 3, 10, 20, 30, 40, 50 };
        private LegacyCareerChessBoard ladderBoard;
        private LegacyMobaRandom ladderRandom;
        private LadderReceipt? ladderReceipt;

        internal LadderAttempt ActiveLadderAttempt => current.ladder.attempt;
        internal bool HasPendingLadder => ActiveLadderAttempt.hero != 0;
        internal LadderReceipt? PendingLadderResult => current.ladder.result.hero == 0 ? null : current.ladder.result;
        internal bool PendingLadderRetreat => current.ladder.pendingRetreat;
        internal int LadderScore => Score(current);
        internal IReadOnlyList<LadderReceipt> LadderHistory => current.ladder.history ?? Array.Empty<LadderReceipt>();
        internal int LadderSpentStamina => (LadderHistory.Count - CalendarLadderBaseline +
            (PendingLadderResult.HasValue ? 1 : 0)) * LadderStaminaCost;
        internal int LadderAccumulatedStress => (LadderHistory.Count + (PendingLadderResult.HasValue ? 1 : 0)) * LadderStressCost;
        internal float LadderReceiptExperience(LadderReceipt receipt, int member) => LadderExperienceValue(current, receipt, member);
        internal int LadderReceiptUnderstanding(LadderReceipt receipt) => LadderUnderstandingValue(current, receipt);

        private static MealKind LadderMeal(Checkpoint save, LadderReceipt receipt) =>
            receipt.mealBonusDay == 0 && !receipt.thirdEveningMeal ? MealKind.None : MealOn(save, receipt.mealBonusDay);

        private static float LadderExperienceValue(Checkpoint save, LadderReceipt receipt, int member) =>
            member == 0 && LadderMeal(save, receipt) == MealKind.Noodles ? receipt.experience * 2 : receipt.experience;

        private static int LadderUnderstandingValue(Checkpoint save, LadderReceipt receipt) =>
            LadderMeal(save, receipt) == MealKind.FastFood ? receipt.understanding * 2 : receipt.understanding;
        internal IEnumerable<ThirdEveningReward> LadderRewards => RewardsFromFlags(current.thirdEvening.claimedGoals);

        // Dropping below a threshold does not revoke its rewards. Do not show future months' goals.
        internal ThirdEveningGoal[] EarnedLadderGoals => LadderGoals(current.thirdEvening)
            .Where((_, index) => HasFlag(current.thirdEvening.claimedGoals, index)).ToArray();

        internal bool CanResearchLadderReward(ThirdEveningReward reward) =>
            CanOpenResearch && !PendingResearch.HasValue && reward != null && LadderRewards.Contains(reward) &&
            (reward.kind == ThirdEveningRewardKind.SkillEffect && ResearchEffectUnlocked(reward.itemId) ||
             reward.kind == ThirdEveningRewardKind.HeroUnderstanding && reward.common &&
             ResearchRules.roles.Any(role => role.character == reward.character));

        internal string LadderRewardDetail(ThirdEveningReward reward, bool earned)
        {
            switch (reward.kind)
            {
                case ThirdEveningRewardKind.TrainingPlan when TrainingPlanFor(reward.itemId) is { } plan:
                    return LegacyTitleGameSettings.Localize(
                        $"晨练 · Lv.{plan.level} · 每次消耗 {plan.stamina} 行动力\n基础经验 +{plan.exp}，所选英雄理解 +{plan.understand}\n领取后从下次晨练起可反复使用。",
                        $"Morning training · Lv. {plan.level} · {plan.stamina} stamina per session\n+{plan.exp} base XP, +{plan.understand} knowledge for the chosen hero\nReusable from the next morning session after claiming.");
                case ThirdEveningRewardKind.HeroUnderstanding when reward.common:
                    int balance = ResearchUnderstanding(0, reward.character);
                    return LegacyTitleGameSettings.Localize(
                        $"用于研发该职业的通用技巧。\n当前可用理解 {balance}" + (earned ? "" : $" → 领取后 {balance + reward.amount}"),
                        $"For researching common skills for this class.\nAvailable knowledge: {balance}" +
                        (earned ? "" : $" → {balance + reward.amount} after claiming"));
                case ThirdEveningRewardKind.SkillEffect:
                    var effect = ResearchRules.effects.Single(item => item.id == reward.itemId);
                    return effect.DisplayDescription + LegacyTitleGameSettings.Localize(
                        "\n可用于技巧研发。只有本局使用对应技巧时才生效。",
                        "\nChoose this effect in research. It applies only when the skill is used in battle.");
                default:
                    return reward.Description;
            }
        }

        internal (int Level, float Experience) LadderMemberProgress(int member) => MemberProgress(member, 0f);

        private static bool HasLadderStressCapacity(Checkpoint save, float stress) => stress + LadderStressCost <= StressLimitFor(save);

        internal string LadderStartBlock => Node.action != "ThirdEveningFree" || !current.thirdEvening.unlocked
            ? LegacyTitleGameSettings.Localize("天梯尚未开放", "Ladder unavailable")
            : !HasLadderStressCapacity(current, Stress) ? LegacyTitleGameSettings.Localize("压力将超过上限", "Stress would exceed the limit")
            : Stamina < LadderStaminaCost ? LegacyTitleGameSettings.Localize("行动力不足", "Not enough stamina") : null;

        internal bool TrySelectLadderHero(int heroId, int seed)
        {
            if (HasPendingLadder || LadderStartBlock != null || seed <= 0 || !Training.heroes.Any(hero => hero.id == heroId))
                return false;
            var next = current;
            next.ladder.attempt = new LadderAttempt
            {
                hero = heroId, seed = seed, kind = BattleKind(seed), relationRules = ReleasedEffectLadderRules
            };
            Commit(next, Node.id);
            return true;
        }

        internal LegacyCareerChessBoard TryStartLadderBoard(LadderControl control)
        {
            var attempt = ActiveLadderAttempt;
            if (!HasPendingLadder || PendingLadderResult.HasValue || LadderStartBlock != null ||
                control is < LadderControl.Team or > LadderControl.Automatic ||
                (attempt.control != LadderControl.None && attempt.control != control))
                return null;
            if (ladderBoard != null)
                return ladderBoard;
            if (attempt.control == LadderControl.None)
            {
                attempt.control = control;
                var next = current;
                next.ladder.attempt = attempt;
                Commit(next, Node.id);
            }
            var board = BuildLadderBoard(attempt, current.ladder.commands, out ladderRandom);
            if (board == null)
                throw new InvalidDataException("The saved ladder commands do not match the encounter.");
            return ladderBoard = board;
        }

        private LegacyCareerChessBoard BuildLadderBoard(LadderAttempt attempt, LegacyCareerChessBoard.Command[] commands,
            out LegacyMobaRandom random)
        {
            var matchmaking = new LegacyMobaRandom(attempt.seed);
            matchmaking.Next(); // The offer has already drawn the encounter type.
            random = new LegacyMobaRandom(matchmaking.Next());
            var input = CreateLadderInput(attempt, matchmaking, random);
            // A different damage rule can invalidate the next recorded target or finish the encounter early.
            var board = new LegacyCareerChessBoard(random, input, heroLinks: attempt.relationRules >= 2,
                goldBonuses: attempt.relationRules >= 3, skillMatchups: attempt.relationRules >= 4,
                originalDuties: attempt.relationRules >= 5);
            return board.BeginRecording(commands) && !board.IsComplete ? board : null;
        }

        internal bool TrySaveLadderProgress()
        {
            if (ladderBoard == null || ladderBoard.IsComplete || PendingLadderResult.HasValue)
                return false;
            var commands = ladderBoard.CaptureCommands();
            if (commands.Length > LegacyCareerChessBoard.CommandLimit)
                throw new IOException("The ladder command journal exceeds the saved encounter format.");
            var next = current;
            next.ladder.replayVersion = commands.Length == 0 ? 0 : LegacyCareerChessBoard.CommandVersion;
            next.ladder.commands = commands;
            Commit(next, Node.id);
            return true;
        }

        internal bool TryRecordLadderResult(LegacyCareerChessBoard board)
        {
            if (!HasPendingLadder || PendingLadderResult.HasValue || board == null || board != ladderBoard ||
                board.Outcome is not { } outcome)
                return false;
            var next = current;
            if (!ladderReceipt.HasValue)
            {
                int points = outcome.WinnerSide == 0 ? Roll(ladderRandom, 15, 20) : Roll(ladderRandom, -5, -10);
                var reached = next.thirdEvening;
                SettleThirdEveningLadderGoals(ref reached, Math.Max(0, LadderScore + points));
                bool meal = outcome.WinnerSide == 0 && MealOn(next, CareerDayOffset) is MealKind.FastFood or MealKind.Noodles;
                ladderReceipt = new LadderReceipt
                {
                    hero = ActiveLadderAttempt.hero,
                    winnerSide = outcome.WinnerSide,
                    points = points,
                    experience = outcome.WinnerSide == 0 ? 1 : 0,
                    understanding = outcome.WinnerSide == 0 ? 1 : 0,
                    mealBonusDay = meal ? CareerDayOffset : 0,
                    thirdEveningMeal = meal && CareerDayOffset == 0,
                    goalFlags = reached.claimedGoals & ~next.thirdEvening.claimedGoals
                };
            }
            next.ladder.result = ladderReceipt.Value;
            next.ladder.pendingRetreat = outcome.AttackerEscaped;
            next.ladder.replayVersion = 0;
            next.ladder.commands = null;
            Commit(next, Node.id);
            ladderReceipt = null;
            return true;
        }

        internal bool TryConfirmLadderResult()
        {
            if (PendingLadderResult is not { } result)
                return false;
            var next = current;
            next.thirdEvening.claimedGoals |= result.goalFlags;
            next.ladder = new LadderProgress { history = LadderHistory.Append(result).ToArray() };
            Commit(next, Node.id, AllocationSource.Ladder);
            ladderBoard = null;
            ladderRandom = null;
            return true;
        }

        internal static IEnumerable<ThirdEveningReward> RewardsFromFlags(int flags) => JuneLadderGoals.Value
            .Where((_, index) => (flags & (1 << index)) != 0)
            .SelectMany(goal => goal.rewards);

        internal static bool CanRestoreSavedLadder(Checkpoint save)
        {
            if (save.ladder.commands is not { Length: > 0 } commands)
                return true;
            var model = new LegacyPlayerCareer(null) { current = save };
            return model.BuildLadderBoard(save.ladder.attempt, commands, out _) != null;
        }

        private static LadderBattleKind BattleKind(int seed) => (LadderBattleKind)Roll(new LegacyMobaRandom(seed), 1, 5);
        private static int ImportedGoals(Checkpoint save) => HasImportedBaseline(save) ? save.imported.claimedGoals : 0;
        private static int InitialLadderScore(Checkpoint save) => HasImportedBaseline(save) && save.imported.hasLadderScore
            ? save.imported.ladderScore : Original.ladderScore;

        private static int Score(Checkpoint save) => (save.ladder.history ?? Enumerable.Empty<LadderReceipt>())
            .Aggregate(InitialLadderScore(save), (score, result) => Math.Max(0, score + result.points));

        // Utility.Random does a modulo even for descending bounds. The original asset's (-5,-10)
        // therefore yields -5 through -1. GetLadderOutput loops downward without breaking at a match,
        // so its last applicable row is the first (one experience and one understanding on a win).
        private static int Roll(System.Random random, int min, int max) => min == max ? min : min + random.Next() % (max - min);

        private static bool ValidLadder(Checkpoint save)
        {
            var ladder = save.ladder;
            if (ladder.pendingRetreat)
            {
                // Rules 0–4 only recorded a manual withdrawal from a player-initiated gank.
                // With duty AI either attacking side can withdraw, including in automatic play.
                bool manual = ladder.attempt.control is LadderControl.Team or LadderControl.Player;
                bool valid = ladder.attempt.kind switch
                {
                    LadderBattleKind.StartGank => !ladder.result.Won && (manual || ladder.attempt.relationRules >= 5),
                    LadderBattleKind.DefendGank => ladder.result.Won && ladder.attempt.relationRules >= 5,
                    _ => false
                };
                if (!valid || ladder.result.hero == 0)
                    return false;
            }
            var history = ladder.history ?? Array.Empty<LadderReceipt>();
            var commands = ladder.commands ?? Array.Empty<LegacyCareerChessBoard.Command>();
            if (commands.Length == 0 ? ladder.replayVersion != 0 :
                ladder.replayVersion != LegacyCareerChessBoard.CommandVersion || commands.Length > LegacyCareerChessBoard.CommandLimit ||
                ladder.attempt.control == LadderControl.None || ladder.result.hero != 0 || commands.Any(command => !command.Valid))
                return false;
            if (ladder.attempt.Equals(default(LadderAttempt)) && ladder.result.Equals(default(LadderReceipt)) && history.Length == 0)
                return true;
            bool trainedToday = save.calendar.dayOffset > 0 ? save.calendar.training.charged : save.morningTraining.charged;
            int trainingStamina = trainedToday ? TrainingPlanFor(save.calendar.dayOffset > 0 ? save.calendar.training.plan : save.morningTraining.plan).stamina : 0;
            int playedToday = history.Length - save.calendar.ladderBaseline;
            int trainedDailyMaximum = (Original.startingStamina - Training.plan.stamina) / LadderStaminaCost;
            int priorUntrainedDays = save.calendar.dayOffset > SalaryDayOffset
                ? save.calendar.dayOffset - 1 - PriorCalendarTrainingCount(save.calendar.dayOffset)
                : 0;
            int priorMaximum = trainedDailyMaximum * (save.calendar.dayOffset - priorUntrainedDays) +
                Original.startingStamina / LadderStaminaCost * priorUntrainedDays;
            if (save.calendar.dayOffset > 0 && save.imported?.fromThirdEvening == true)
                priorMaximum += save.imported.stamina / LadderStaminaCost - trainedDailyMaximum;
            if (save.calendar.priorTrainingPlans is { Length: > 0 } plans)
                priorMaximum += plans.Sum(id =>
                    (Original.startingStamina - TrainingPlanFor(id).stamina) / LadderStaminaCost - trainedDailyMaximum);
            foreach (var meal in save.calendar.noonRests ?? Array.Empty<NoonRest>())
            {
                if (meal.kind == MealKind.None || meal.day >= save.calendar.dayOffset ||
                    meal.day > CareerCalendar.authoredDays.Length && !AprilTrainingDay(meal.day))
                    continue;
                int cost = PriorTrainingPlan(save.calendar, TrainingHistoryCount(save, meal.day)).stamina;
                priorMaximum += StaminaAfterMorning(save, meal.day, cost) / LadderStaminaCost -
                    (Original.startingStamina - cost) / LadderStaminaCost;
            }

            int dailyStamina = StaminaAfterMorning(save, save.calendar.dayOffset, trainingStamina);
            if (!EveningUnlockedAt(save.node) || !save.thirdEvening.unlocked ||
                save.calendar.ladderBaseline > priorMaximum ||
                playedToday > dailyStamina / LadderStaminaCost)
                return false;
            var phase = save.thirdEvening;
            phase.claimedGoals = ImportedGoals(save);
            int score = InitialLadderScore(save);
            for (int index = 0; index < history.Length; index++)
            {
                phase.mayUnlocked = save.thirdEvening.mayUnlocked && index >= save.may.ladderHistoryBeforeUnlock;
                phase.juneUnlocked = save.thirdEvening.juneUnlocked && index >= save.may.june.ladderHistoryBeforeUnlock;
                if (!ReceiptValid(history[index], ref phase, ref score) || !LadderMealBonusValid(save, history[index], index))
                    return false;
            }
            phase.mayUnlocked = save.thirdEvening.mayUnlocked;
            phase.juneUnlocked = save.thirdEvening.juneUnlocked;
            if (phase.claimedGoals != save.thirdEvening.claimedGoals)
                return false;
            var attempt = ladder.attempt;
            if (attempt.hero == 0)
                return attempt.Equals(default(LadderAttempt)) && ladder.result.Equals(default(LadderReceipt));
            if (save.node != "evening3:free" || !Training.heroes.Any(hero => hero.id == attempt.hero) || attempt.seed <= 0 ||
                attempt.kind != BattleKind(attempt.seed) || attempt.relationRules is < 0 or > ReleasedEffectLadderRules ||
                attempt.control is < LadderControl.None or > LadderControl.Automatic)
                return false;
            float beforeStress = ThirdEveningBaseStress(save) + history.Length * LadderStressCost;
            int beforeStamina = dailyStamina - playedToday * LadderStaminaCost;
            if (!HasLadderStressCapacity(save, beforeStress) || beforeStamina < LadderStaminaCost)
                return false;
            return ladder.result.hero == 0 ? ladder.result.Equals(default(LadderReceipt)) : attempt.control != LadderControl.None &&
                ladder.result.hero == attempt.hero && ReceiptValid(ladder.result, ref phase, ref score) &&
                LadderMealBonusValid(save, ladder.result, history.Length);
        }

        private static bool LadderMealBonusValid(Checkpoint save, LadderReceipt receipt, int index)
        {
            int day = receipt.mealBonusDay;
            if (receipt.thirdEveningMeal)
                return day == 0 && receipt.Won && save.imported?.fromThirdEvening == true &&
                    save.imported.eveningMeal is MealKind.FastFood or MealKind.Noodles &&
                    index < save.imported.stamina / LadderStaminaCost &&
                    (save.calendar.dayOffset == 0 || index < save.calendar.ladderBaseline);
            if (day == 0)
                return true;
            if (!receipt.Won || day < 0 || day > save.calendar.dayOffset ||
                (day == save.calendar.dayOffset) != (index >= save.calendar.ladderBaseline))
                return false;
            if (day == ImportDay(save) && !save.imported.startAtNoon)
                return save.imported.eveningMeal is MealKind.FastFood or MealKind.Noodles;
            if (save.calendar.noonRests == null)
                return false;
            var meal = Array.Find(save.calendar.noonRests, item => item.day == day);
            return meal.kind is MealKind.FastFood or MealKind.Noodles && index >= meal.priorLadderGames;
        }

        private static bool ReceiptValid(LadderReceipt result, ref ThirdEveningProgress phase, ref int score)
        {
            if (!Training.heroes.Any(hero => hero.id == result.hero) || (uint)result.winnerSide > 1 ||
                (result.Won ? result.points is < 15 or > 19 : result.points is < -5 or > -1) ||
                result.experience != (result.Won ? 1f : 0f) || result.understanding != (result.Won ? 1 : 0))
                return false;
            int previous = phase.claimedGoals;
            score = Math.Max(0, score + result.points);
            SettleThirdEveningLadderGoals(ref phase, score);
            return result.goalFlags == (phase.claimedGoals & ~previous);
        }
    }
}
