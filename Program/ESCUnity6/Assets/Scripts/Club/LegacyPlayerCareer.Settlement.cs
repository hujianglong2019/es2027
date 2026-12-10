using System;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct PracticeResultProgress
        {
            public int tick, winnerSide, blueKills, redKills;
            public float playerStress;
            public LegacyMobaMatchClock.EndReason reason;
            internal bool Won => winnerSide == 0;
            internal int GameSeconds => tick * LegacyMobaMatchClock.SecondsPerTick;
        }

        internal PracticeResultProgress? CurrentPracticeResult => current.practiceResult.tick > 0 ? current.practiceResult : null;
        internal int PracticeMoneyReward => CurrentPracticeResult is { Won: true } ? 100 : 0;
        internal int PracticeUnderstandingReward => CurrentPracticeResult is { Won: true } && PracticeRewardHero != 0 ? 1 : 0;
        internal int Money => Original.startingMoney + (IsThirdDay(Node.id) ? PracticeMoneyReward : 0);

        internal int PracticeRewardHero
        {
            get
            {
                int seat = Array.IndexOf(current.practice.lineup, 0);
                return seat is >= 0 and < 5 ? PracticePick(0, seat).HeroId : 0;
            }
        }

        internal static bool IsThirdDay(string node) =>
            node.StartsWith("morning3:", StringComparison.Ordinal) || IsThirdNoon(node) || IsThirdEvening(node);

        internal bool RecordPracticeResult(LegacyCareerPracticeMatch match)
        {
            if (Node.action != "PracticeChess" || CurrentPracticeResult.HasValue ||
                match?.Result is not { } finish || match.Input.Seed != current.practice.simulationSeed ||
                match.Input.Opponent.TeamId != Practice.id ||
                !match.Input.Player.Starters.Select(player => player.MemberId).SequenceEqual(TeamMembers().Take(5)))
                return false;

            var frame = match.Capture();
            float stress = match.PlayerSlot is { } slot && match.Battlefield.GetPlayers(0)[(int)slot] is LegacyMobaHeroActor player
                ? player.Stress : 0f;
            var next = current;
            next.practiceResult = new PracticeResultProgress
            {
                tick = match.TickCount,
                winnerSide = finish.WinnerSide,
                reason = finish.Reason,
                blueKills = frame.Blue.Kills,
                redKills = frame.Red.Kills,
                playerStress = stress
            };
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool ConfirmPracticeResult()
        {
            if (Node.action != "PracticeResult" || !CurrentPracticeResult.HasValue)
                return false;
            Commit(current, Node.next[0]);
            return true;
        }

        internal bool ContinueThirdDayTransition()
        {
            if (Node.action is not ("PracticeNextMorning" or "PracticeNextNoon" or "PracticeNextEvening"))
                return false;
            Commit(current, Node.next[0]);
            return true;
        }

        internal float PracticeExperienceReward(int member)
        {
            if (CurrentPracticeResult is not { } result)
                return 0f;
            var starters = TeamMembers().Take(5);
            if (!starters.Contains(member))
                return 0f;
            // UICareerMatchResult divides the opponents' output among eligible starters.
            float maximumLevel = Practice.opponents.Average(opponent => (float)opponent.level) + 5f;
            int Level(int id) => id == 0 ? PlayerRole.level : PracticeMember(id).level;
            if (Level(member) > maximumLevel)
                return 0f;
            float perOpponent = result.Won ? 5f : 2f;
            return Practice.opponents.Sum(opponent => perOpponent * Mathf.Pow(1.1f, opponent.level - 1)) /
                starters.Count(id => Level(id) <= maximumLevel);
        }

        internal static float ExperienceForLevel(int level) => Mathf.CeilToInt(18f * Mathf.Pow(1.1f, level - 1));

        private static bool ValidPracticeResult(Checkpoint save)
        {
            var result = save.practiceResult;
            if (save.node != "practice:result" && !IsThirdDay(save.node))
                return result.tick == 0 && result.winnerSide == 0 && result.reason == 0 &&
                    result.blueKills == 0 && result.redKills == 0 && result.playerStress == 0f;

            const int lastTick = 7200 / LegacyMobaMatchClock.SecondsPerTick;
            if (save.practice.simulationSeed <= 0 || result.tick <= LegacyMobaMatchClock.StartingTick ||
                result.tick > lastTick || (uint)result.winnerSide >= 2 || result.blueKills < 0 || result.redKills < 0 ||
                !(result.playerStress >= 0f && result.playerStress <= Training.startingStressLimit))
                return false;
            return result.reason switch
            {
                LegacyMobaMatchClock.EndReason.NexusDestroyed => result.tick < lastTick,
                LegacyMobaMatchClock.EndReason.TimeLimit => result.tick == lastTick &&
                    result.winnerSide == (result.blueKills >= result.redKills ? 0 : 1),
                _ => false
            };
        }
    }
}
