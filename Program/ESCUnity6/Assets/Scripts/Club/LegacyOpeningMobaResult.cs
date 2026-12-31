using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaResult
    {
        [Serializable]
        internal struct MoraleEntry
        {
            public int memberId;
            public float amount;
            public bool hasMood;
            public LegacyOpeningTeamRelations.EmotionState beforeMood, afterMood;

            internal string MoodText => !hasMood ? "" : beforeMood == afterMood
                ? LegacyOpeningTeamRelations.MoodName(afterMood)
                : $"{LegacyOpeningTeamRelations.MoodName(beforeMood)} → {LegacyOpeningTeamRelations.MoodName(afterMood)}";
        }

        // Only the deciding game carries a receipt. The team state already includes these changes.
        internal MoraleEntry[] MatchMorale { get; set; } = Array.Empty<MoraleEntry>();

        public readonly struct TeamTotals
        {
            public readonly int Kills, Towers, Dragons;

            public TeamTotals(int kills, int towers, int dragons)
            {
                if (kills < 0)
                    throw new ArgumentOutOfRangeException(nameof(kills));
                if (towers < 0)
                    throw new ArgumentOutOfRangeException(nameof(towers));
                if (dragons < 0)
                    throw new ArgumentOutOfRangeException(nameof(dragons));
                (Kills, Towers, Dragons) = (kills, towers, dragons);
            }
        }

        public readonly struct PlayerStatistics
        {
            public readonly int MemberId, HeroId, Kills, Deaths, Assists, LastHits;
            public readonly float Gold;
            public readonly bool HasDamage;
            public readonly float DamageDealt, DamageTaken;
            public float Rating => LegacyOpeningTraining.MatchRating(Kills, Deaths, Assists);
            public readonly string Nickname;

            internal PlayerStatistics(int memberId, string nickname, int heroId, int kills, int deaths, int assists,
                int lastHits, float gold)
                : this(memberId, nickname, heroId, kills, deaths, assists, lastHits, gold, false, 0, 0) { }

            internal PlayerStatistics(int memberId, string nickname, int heroId, int kills, int deaths, int assists,
                int lastHits, float gold, bool hasDamage, float damageDealt, float damageTaken)
            {
                if (heroId <= 0 || kills < 0 || deaths < 0 ||
                    assists < 0 || lastHits < 0 || !float.IsFinite(gold) || gold < 0f)
                    throw new ArgumentException("Invalid post-match player statistics.");

                if (!float.IsFinite(damageDealt) || !float.IsFinite(damageTaken) || damageDealt < 0 || damageTaken < 0 ||
                    (!hasDamage && (damageDealt != 0 || damageTaken != 0)))
                    throw new ArgumentException("Invalid post-match damage statistics.");

                (HasDamage, DamageDealt, DamageTaken) = (hasDamage, damageDealt, damageTaken);
                (MemberId, Nickname, HeroId, Kills, Deaths, Assists, LastHits, Gold) =
                    (memberId, nickname ?? string.Empty, heroId, kills, deaths, assists, lastHits, gold);
            }
        }

        public sealed class Scorecard
        {
            public IReadOnlyList<PlayerStatistics> Player { get; }
            public IReadOnlyList<PlayerStatistics> Opponent { get; }

            internal Scorecard(IEnumerable<PlayerStatistics> player, IEnumerable<PlayerStatistics> opponent)
            {
                Player = Array.AsReadOnly(player.ToArray());
                Opponent = Array.AsReadOnly(opponent.ToArray());
                if (Player.Count != LegacyOpeningMobaTactics.StarterCount ||
                    Opponent.Count != LegacyOpeningMobaTactics.StarterCount)
                    throw new ArgumentException("Post-match statistics require both complete starting lineups.");
                if (Player.Concat(Opponent).Any(row => row.HasDamage != Player[0].HasDamage))
                    throw new ArgumentException("Damage statistics require both complete starting lineups.");
            }

            // UICompetitionKDA selects the winning team's MVP independently of the column leaders.
            internal int MvpSlot(int winnerSide)
            {
                var winners = winnerSide == 0 ? Player : Opponent;
                int best = 0;
                for (int i = 1; i < winners.Count; i++)
                {
                    var row = winners[i];
                    var leader = winners[best];
                    if (row.Rating > leader.Rating ||
                        (row.Rating == leader.Rating && (row.Rating == 0
                            ? (int)row.Gold >= (int)leader.Gold
                            : row.Kills > leader.Kills)))
                        best = i;
                }
                return best;
            }
        }

        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int Seed { get; }
        public int GameNumber { get; }
        public int WinnerSide { get; }
        public int WinnerTeamId => WinnerSide == 0 ? Fixture.Team1Id : Fixture.Team2Id;
        public int FinishedTick { get; }
        public LegacyMobaMatchClock.EndReason Reason { get; }
        public TeamTotals Player { get; }
        public TeamTotals Opponent { get; }
        public Scorecard Statistics { get; }
        public IReadOnlyList<LegacyOpeningMatchDevelopment> Development { get; internal set; } =
            Array.Empty<LegacyOpeningMatchDevelopment>();
        internal LegacyOpeningMobaReplay Replay { get; set; }
        internal bool CanReplay => Replay?.MatchesResult(this) == true;

        // Older games have no club snapshots. They still open using the current club.
        internal LegacyOpeningLeague.RecordedClub FirstClub { get; set; }
        internal LegacyOpeningLeague.RecordedClub SecondClub { get; set; }
        internal LegacyOpeningLeague.RecordedClub Club(LegacyOpeningLeague league, int side) =>
            side == 0 ? FirstClub.ForTeam(league, Fixture.Team1Id) : SecondClub.ForTeam(league, Fixture.Team2Id);

        internal LegacyOpeningMobaResult(LegacyOpeningLeague.PlayerFixture fixture, int seed, int winnerSide,
            int finishedTick, LegacyMobaMatchClock.EndReason reason, TeamTotals player, TeamTotals opponent,
            Scorecard statistics = null, int gameNumber = 1)
        {
            if (!LegacyOpeningLeague.SupportsMobaSeries(fixture.BestOf) || gameNumber < 1 || gameNumber > fixture.BestOf ||
                winnerSide is < 0 or > 1 ||
                finishedTick <= LegacyMobaMatchClock.StartingTick ||
                reason is not (LegacyMobaMatchClock.EndReason.NexusDestroyed or LegacyMobaMatchClock.EndReason.TimeLimit or
                    LegacyMobaMatchClock.EndReason.OriginalRecord))
                throw new ArgumentException("The opening result is not a completed game in this match.");
            if (reason == LegacyMobaMatchClock.EndReason.TimeLimit && winnerSide != (player.Kills >= opponent.Kills ? 0 : 1))
                throw new ArgumentException("The result at the time limit does not match the final kills.");

            (Fixture, Seed, WinnerSide, FinishedTick, Reason, Player, Opponent) =
                (fixture, seed, winnerSide, finishedTick, reason, player, opponent);
            Statistics = statistics;
            GameNumber = gameNumber;
        }
    }
}
