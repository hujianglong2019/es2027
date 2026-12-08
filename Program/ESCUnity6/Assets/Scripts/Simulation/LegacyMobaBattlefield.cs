using System;
using System.Collections.Generic;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using StarterInput = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

namespace ESportsClub.Simulation
{
    public abstract class LegacyMobaBattlefieldPlayer : LegacyMobaCombatActor
    {
        protected LegacyMobaBattlefieldPlayer(int side, StarterInput starter, float health, float attack)
            : base(health, attack, isPlayer: true)
        {
            if ((uint)side >= 2)
                throw new ArgumentOutOfRangeException(nameof(side));
            Side = side;
            Starter = starter ?? throw new ArgumentNullException(nameof(starter));
        }

        public int Side { get; }
        public StarterInput Starter { get; }
        public int MemberId => Starter.MemberId;
        public Role Role => Starter.Lane;
        public Vector2Int Position { get; protected set; }
        public virtual bool IsInTeamFight => false;
        public abstract float BattlePower { get; }
        public abstract float Agility { get; }
        public abstract float Spirit { get; }
        public abstract void Tick(int tick);
        public abstract void ChangeSpirit(float delta);
        public abstract void AwardCreepExperience(float sharedExperience, float experiencePerMinion);
        public abstract void AwardCreepLastHits(IReadOnlyList<LegacyMobaCreepType> minions, int spawnGameSeconds);
        public abstract void AddGold(float value);
        public abstract void AddExperience(float value);
        public abstract float GetFarmBonus(IReadOnlyList<LegacyMobaBattlefieldPlayer> nearbyAllies);
        public abstract void AddMonsterBuff(LegacyMobaMonsterType type, LegacyMobaMonsterBuff? buff);

        internal virtual void BindBattlefield(LegacyMobaBattlefield field) { }
    }

    public sealed class LegacyMobaBattlefield
    {
        private static readonly int TowerCount = Enum.GetValues(typeof(LegacyMobaTowerType)).Length;
        private readonly IReadOnlyList<LegacyMobaBattlefieldPlayer>[] players;
        private readonly LegacyMobaTowerCombat[,] towers = new LegacyMobaTowerCombat[2, TowerCount];
        private readonly LegacyMobaMonsterCombat[,] monsters = new LegacyMobaMonsterCombat[2, LegacyMobaBalance.Monsters.Count];
        private readonly LegacyMobaTowerCombat[,] towersByTile;
        private readonly int[] towerKills = new int[2];
        private readonly int[] dragonKills = new int[2];
        private readonly LegacyMobaLaneCreeps creeps;

        public LegacyMobaBattlefield(LegacyMobaMap map,
            IReadOnlyList<LegacyMobaBattlefieldPlayer> blue, IReadOnlyList<LegacyMobaBattlefieldPlayer> red)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            players = new[] { CopySide(blue, 0), CopySide(red, 1) };
            Navigation = new LegacyMobaNavigation(Map);
            towersByTile = new LegacyMobaTowerCombat[Map.Columns, Map.Rows];
            creeps = new LegacyMobaLaneCreeps(this);

            for (int side = 0; side < 2; side++)
            {
                for (int index = 0; index < TowerCount; index++)
                {
                    var tower = new LegacyMobaTowerCombat((LegacyMobaTowerType)index, side,
                        target => DefendersInScheduledCombat(target.Side),
                        target => HasPlayerAt(target.Side, new Vector2Int(target.Position.X, target.Position.Y)));
                    towers[side, index] = tower;
                    var (x, y) = tower.Position;
                    towersByTile[x, y] ??= tower;
                    tower.Killed += attacker => RecordTowerKill(tower, attacker);
                }

                foreach (var balance in LegacyMobaBalance.Monsters)
                {
                    var monster = new LegacyMobaMonsterCombat(balance.Type, side, level: 0);
                    monsters[side, (int)balance.Type] = monster;
                    monster.Killed += attacker => RecordMonsterKill(monster, attacker);
                }
                foreach (var player in players[side])
                    player.BindBattlefield(this);
            }
        }

        public LegacyMobaMap Map { get; }
        public LegacyMobaNavigation Navigation { get; }
        public int TickCount { get; private set; } = LegacyMobaMatchClock.StartingTick;
        public int WaveNumber => creeps.WaveNumber;
        public bool Early { get; private set; } = true;
        public bool InLate { get; private set; }
        public bool DeepLate { get; private set; }
        public int InferiorSide { get; private set; }

        public event Action<LegacyMobaTowerCombat> TowerDestroyed;

        public LegacyMobaTowerCombat GetTower(int side, LegacyMobaTowerType tower) => towers[side, (int)tower];
        public LegacyMobaMonsterCombat GetMonster(int side, LegacyMobaMonsterType monster) => monsters[side, (int)monster];
        public IReadOnlyList<LegacyMobaBattlefieldPlayer> GetPlayers(int side) => players[side];
        public int TowerKills(int side) => towerKills[side];
        public int DragonKills(int side) => dragonKills[side];

        public void ApplyPeriod(bool early, bool inLate, bool deepLate, int inferiorSide)
        {
            if ((uint)inferiorSide >= 2)
                throw new ArgumentOutOfRangeException(nameof(inferiorSide));
            Early = early;
            InLate = inLate;
            DeepLate = deepLate;
            InferiorSide = inferiorSide;
        }

        // Tick the environment before the team and player decisions, as in MobaCoreGame.Tick.
        public void Tick(int tickCount)
        {
            if (tickCount != TickCount + 1)
                throw new ArgumentOutOfRangeException(nameof(tickCount), "The battlefield requires consecutive match ticks.");
            TickCount = tickCount;
            creeps.Tick(tickCount);

            int seconds = tickCount * LegacyMobaMatchClock.SecondsPerTick;
            foreach (var monster in monsters)
                monster.Tick(seconds, LegacyMobaMatchClock.SecondsPerTick, () => PlayersOnMonsterTile(monster));

            foreach (var tower in towers)
            {
                if (tower.IsDead)
                    continue;
                var position = new Vector2Int(tower.Position.X, tower.Position.Y);
                int enemy = 1 - tower.Side;
                tower.Tick(PlayersWithin(enemy, position, 0),
                    () => creeps.FindTarget(enemy, tower.Lane, position, 0));
            }
        }

        public Vector2Int GetLaneFront(int side, LegacyMobaLane lane) => creeps.FrontPosition(side, lane);

        public LegacyMobaEventWave GetLaneWave(int side, LegacyMobaLane lane)
        {
            if ((uint)lane >= 3)
                throw new ArgumentOutOfRangeException(nameof(lane));
            var front = GetLaneFront(side, lane);
            var tower = OuterLiveTower(side, lane);
            int coordinateSum = front.x + front.y;
            bool inOwnHalf = side == 0 ? coordinateSum <= 19 : coordinateSum >= 14;
            bool atEnemyInhibitor = side == 0 ? front.x >= 14 && front.y >= 14 : front.x <= 3 && front.y <= 3;
            // The campaign wave roster contains three melee and three ranged minions.
            return new LegacyMobaEventWave(inOwnHalf, creeps.FrontWaveCount(side, lane, front), false,
                atEnemyInhibitor, ThreatensOuterTower(tower, front), front == ReturnPoint(side, lane, tower));
        }

        public void ClearCreeps(int side, Vector2Int position, int range) => creeps.Clear(side, position, range);

        internal LegacyMobaCombatActor FindLaneCreep(int side, LegacyMobaLane lane, Vector2Int position, int range) =>
            creeps.FindTarget(side, lane, position, range);

        public static int GridDistance(Vector2Int a, Vector2Int b) =>
            Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

        internal IReadOnlyList<LegacyMobaLaneCreeps.Wave> Waves => creeps.Waves;

        internal LegacyMobaTowerCombat TowerAt(Vector2Int position) => (uint)position.x < Map.Columns &&
            (uint)position.y < Map.Rows ? towersByTile[position.x, position.y] : null;

        internal LegacyMobaTowerCombat OuterLiveTower(int side, LegacyMobaLane lane)
        {
            if ((uint)lane >= 3)
                return GetTower(side, LegacyMobaTowerType.Nexus);
            for (int index = (int)lane; index < 9; index += 3)
                if (!towers[side, index].IsDead)
                    return towers[side, index];
            return GetTower(side, LegacyMobaTowerType.Nexus);
        }

        internal Vector2Int Fountain(int side) =>
            side == 0 ? Vector2Int.zero : new Vector2Int(Map.Columns - 1, Map.Rows - 1);

        private Vector2Int ReturnPoint(int side, LegacyMobaLane lane, LegacyMobaTowerCombat outer)
        {
            if (outer.Type <= LegacyMobaTowerType.OuterTowerBot)
                return new Vector2Int(outer.Position.X, outer.Position.Y);

            var inner = GetTower(side, LegacyMobaTowerType.InnerTowerTop + (int)lane).Position;
            var step = lane switch
            {
                LegacyMobaLane.TopLane => side == 0 ? Vector2Int.up : Vector2Int.left,
                LegacyMobaLane.MidLane => side == 0 ? Vector2Int.one : -Vector2Int.one,
                _ => side == 0 ? Vector2Int.right : Vector2Int.down
            };
            return new Vector2Int(inner.X, inner.Y) + step;
        }

        private static bool ThreatensOuterTower(LegacyMobaTowerCombat tower, Vector2Int position)
        {
            if (tower.Type == LegacyMobaTowerType.Nexus)
                return tower.Side == 0 ? position.x <= 3 || position.y <= 3 : position.x >= 14 || position.y >= 14;

            return tower.Type switch
            {
                LegacyMobaTowerType.InhibTowerTop => tower.Side == 0 ? position.y <= 7 : position.x >= 11,
                LegacyMobaTowerType.InhibTowerMid => tower.Side == 0 ? position.y <= 5 : position.x >= 12,
                LegacyMobaTowerType.InhibTowerBot => tower.Side == 0 ? position.x <= 7 : position.y >= 10,
                LegacyMobaTowerType.InnerTowerTop => tower.Side == 0 ? position.y <= 10 : position.x >= 7,
                LegacyMobaTowerType.InnerTowerMid => tower.Side == 0 ? position.y <= 7 : position.x >= 10,
                LegacyMobaTowerType.InnerTowerBot => tower.Side == 0 ? position.x <= 10 : position.y >= 7,
                _ => false
            };
        }

        internal bool HasPlayerAt(int side, Vector2Int position)
        {
            foreach (var player in players[side])
                if (!player.IsDead && player.Position == position)
                    return true;
            return false;
        }

        internal List<LegacyMobaBattlefieldPlayer> PlayersWithin(int side, Vector2Int position, int range)
        {
            var nearby = new List<LegacyMobaBattlefieldPlayer>();
            foreach (var player in players[side])
                if (!player.IsDead && GridDistance(player.Position, position) <= range)
                    nearby.Add(player);
            return nearby;
        }

        private bool DefendersInScheduledCombat(int side)
        {
            foreach (var player in players[side])
                if (player is LegacyMobaFighter fighter && fighter.ScheduledEvent?.Type == LegacyMobaEventType.Combat)
                    return true;
            return false;
        }

        private IReadOnlyList<LegacyMobaCombatActor> PlayersOnMonsterTile(LegacyMobaMonsterCombat monster)
        {
            var targets = new List<LegacyMobaCombatActor>();
            var position = new Vector2Int(monster.Position.X, monster.Position.Y);
            foreach (var side in players)
                foreach (var player in side)
                    if (player.Position == position)
                        targets.Add(player);
            return targets;
        }

        private void RecordTowerKill(LegacyMobaTowerCombat tower, LegacyMobaCombatActor attacker)
        {
            RefreshNavigation(Early, InferiorSide);
            TowerDestroyed?.Invoke(tower);
            if (attacker is LegacyMobaLaneCreeps.Wave wave)
                towerKills[wave.Side]++;
            if (attacker is LegacyMobaBattlefieldPlayer player)
            {
                towerKills[player.Side]++;
                var reward = tower.Balance.Reward;
                player.AddGold(reward.Gold);
                player.AddExperience(reward.Experience);
                // MobaCoreTower pays each share to the attacking player.
                foreach (var ally in players[player.Side])
                {
                    player.AddGold(reward.TeamGold);
                    player.AddExperience(reward.TeamExperience);
                }
            }
        }

        private void RecordMonsterKill(LegacyMobaMonsterCombat monster, LegacyMobaCombatActor attacker)
        {
            if (attacker is not LegacyMobaBattlefieldPlayer player)
                return;

            var reward = monster.Balance.Reward;
            if (monster.Type is LegacyMobaMonsterType.Dragon or LegacyMobaMonsterType.RiftHerald or LegacyMobaMonsterType.BaronNashor)
            {
                player.AddGold(reward.Gold);
                player.AddExperience(reward.Experience);
                foreach (var ally in players[player.Side])
                {
                    ally.AddMonsterBuff(monster.Type, monster.Balance.Buff);
                    player.AddGold(reward.TeamGold * (1 + player.GetFarmBonus(PlayersWithin(player.Side, player.Position, 1))));
                    player.AddExperience(reward.TeamExperience);
                }
            }
            else
            {
                player.AddMonsterBuff(monster.Type, monster.Balance.Buff);
                player.AddGold(reward.Gold * (1 + player.GetFarmBonus(PlayersWithin(player.Side, player.Position, 1))));
                player.AddExperience(reward.Experience);
            }
            if (monster.Type == LegacyMobaMonsterType.Dragon)
                dragonKills[player.Side]++;
        }

        // The map rebuilds on tower destruction and ChangeStrategy. A phase change alone does not open the river.
        internal void RefreshNavigation(bool early, int inferiorSide) => Navigation.UpdateAccess(
            early ? null : 1 - inferiorSide, (side, tower) => GetTower(side, tower).IsDead);

        private static IReadOnlyList<LegacyMobaBattlefieldPlayer> CopySide(
            IReadOnlyList<LegacyMobaBattlefieldPlayer> roster, int side)
        {
            if (roster == null)
                throw new ArgumentNullException(nameof(roster));
            var copy = new LegacyMobaBattlefieldPlayer[roster.Count];
            for (int index = 0; index < copy.Length; index++)
            {
                var player = roster[index];
                if (player == null || player.Side != side)
                    throw new ArgumentException("The battlefield roster contains a player assigned to the wrong side.", nameof(roster));
                copy[index] = player;
            }
            return Array.AsReadOnly(copy);
        }
    }
}
