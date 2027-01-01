using System;
using System.Collections.Generic;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Lane = ESportsClub.Simulation.LegacyMobaLane;
using Tower = ESportsClub.Simulation.LegacyMobaTowerType;
using Camp = ESportsClub.Simulation.LegacyMobaMonsterType;

namespace ESportsClub.Simulation
{
    // Club-mode behavior actions. Scheduled battle assembly and resolution belong to the match runtime.
    public sealed class LegacyMobaLaneActions : ILegacyMobaHeroActions
    {
        private static readonly float[] TowerLevelMultipliers =
        {
            1, 1, 1, 1, 1, 1, 1, 1, 1.2f, 1.4f, 1.6f, 1.8f, 2, 2.4f, 2.8f, 3.2f, 3.6f, 4
        };
        private static readonly Camp[] JungleCamps =
        {
            Camp.Gromp, Camp.Wolf, Camp.BlueSentinel, Camp.CrimsonRaptor, Camp.RedBrambleback, Camp.Krugs
        };

        private const float ContestedTowerMultiplier = 0.1f;
        private const float ConsumeAttackMultiplier = 0.12f;
        private readonly Dictionary<LegacyMobaHeroActor, HeroDecision> decisions = new();
        private readonly LegacyMobaRandom random;
        private readonly LegacyMobaLaneSkills skills;
        private readonly ILegacyMobaQuickBattleRules battleRules;
        private LegacyMobaBattlefield world;

        public LegacyMobaLaneActions(LegacyMobaRandom sharedRandom, ILegacyMobaQuickBattleRules battleRules = null)
        {
            random = sharedRandom ?? throw new ArgumentNullException(nameof(sharedRandom));
            this.battleRules = battleRules;
            skills = LegacyMobaLaneSkills.LoadOriginal(sharedRandom);
        }

        public void BindBattlefield(LegacyMobaBattlefield battlefield)
        {
            if (world != null)
                throw new InvalidOperationException("These hero actions already belong to a match.");
            world = battlefield ?? throw new ArgumentNullException(nameof(battlefield));
        }

        public Lane GetAssignedLane(LegacyMobaHeroActor hero) => State(hero).Lane;

        // A pending request can still be walking to safety. Only the channel
        // started by MPlayerBackBase.OnStart shows the return effect.
        internal bool ChannelingRecall(LegacyMobaHeroActor hero) =>
            !hero.IsDead && decisions.TryGetValue(hero, out var state) && state.ChannelingRecall;

        // MobaCorePlayer.IsConsume displays a lane trade until the target dies
        // or moves beyond one tile. This reference is never used to select a hit.
        internal bool IsConsuming(LegacyMobaHeroActor hero) =>
            !hero.IsDead && !hero.IsInTeamFight && decisions.TryGetValue(hero, out var state) &&
            state.ConsumeTarget is { IsDead: false } target &&
            LegacyMobaBattlefield.GridDistance(hero.Position, target.Position) <= 1;

        internal void UpdateConsumeTarget(LegacyMobaHeroActor hero)
        {
            if (decisions.TryGetValue(hero, out var state) && state.ConsumeTarget is { } target &&
                (hero.IsDead || target.IsDead || LegacyMobaBattlefield.GridDistance(hero.Position, target.Position) > 1))
                state.ConsumeTarget = null;
        }

        public void AssignLane(LegacyMobaHeroActor hero, Lane lane)
        {
            if ((uint)lane >= 3)
                throw new ArgumentOutOfRangeException(nameof(lane));
            HeroDecision state = State(hero);
            state.Lane = lane;
            state.JungleTarget = null;
        }

        public void AssignTemporaryLane(LegacyMobaHeroActor hero, Lane lane, int ticks)
        {
            if ((uint)lane >= 3)
                throw new ArgumentOutOfRangeException(nameof(lane));
            if (ticks <= 0)
                throw new ArgumentOutOfRangeException(nameof(ticks));
            HeroDecision state = State(hero);
            state.TemporaryLane = lane;
            state.TemporaryTicks = ticks;
        }

        public void SetStrategy(LegacyMobaHeroActor hero, bool defending, float pushMultiplier, bool refreshDefence = true)
        {
            HeroDecision state = State(hero);
            if (refreshDefence)
                state.Defending = defending;
            state.PushMultiplier = pushMultiplier;
            hero.Travel.MovementEnabled = true;
        }

        public bool HasLaneTask(LegacyMobaHeroActor hero, Lane lane) => (uint)lane < 3 && State(hero).Lane == lane;

        // Standalone actors advance their own temporary route. The match runtime also needs to
        // advance it when a scheduled battle takes the place of the lane action.
        public void TickDecision(LegacyMobaHeroActor hero, int tick)
        {
            AdvanceTemporaryLane(hero);
            TickDecision(hero, tick, suspendEvent: false);
        }

        internal void AdvanceTemporaryLane(LegacyMobaHeroActor hero)
        {
            var state = State(hero);
            if (state.TemporaryTicks > 0)
                state.TemporaryTicks = hero.IsDead ? 0 : state.TemporaryTicks - 1;
        }

        internal void TickDecision(LegacyMobaHeroActor hero, int tick, bool suspendEvent)
        {
            var state = State(hero);
            // MPlayerJungle.OnStart selects a camp again after an event interrupts the jungle branch.
            if (state.LastLaneDecisionTick != tick - 1)
                state.JungleTarget = null;
            state.LastLaneDecisionTick = tick;

            if (TickRecall(hero))
                return;

            if ((!suspendEvent && hero.IsInMobaEvent) || hero.IsInTeamFight)
            {
                state.JungleTarget = null;
                return;
            }

            if (TryDefendNexus(hero, state))
                return;

            Lane lane = state.TemporaryTicks > 0 ? state.TemporaryLane : state.Lane;
            if ((uint)lane < 3)
            {
                PushLane(hero, state, lane);
                return;
            }

            if (hero.Role == Role.Jungle)
                Jungle(hero, state);
            else
                DefendDefaultTower(hero, DefaultLane(hero.Role), state);
        }

        public void TickSkills(LegacyMobaHeroActor hero)
        {
            if (hero.IsDead)
            {
                var state = State(hero);
                if (state.TemporaryTicks > 0)
                    state.TemporaryTicks = 0;
                state.JungleTarget = null;
                state.Recalling = false;
                state.ChannelingRecall = false;
                state.ConsumeTarget = null;
            }
            skills.Tick(hero);
        }

        public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold) =>
            skills.LostCreeps(hero, enemies, forGold);

        public bool TickRecall(LegacyMobaHeroActor hero)
        {
            var state = State(hero);
            if (!state.Recalling)
            {
                bool lowHealth = !hero.IsInMobaEvent && !hero.IsInTeamFight &&
                    hero.CurrentHealth / hero.MaximumHealth <= hero.Starter.RecallHealthFraction;
                if (!hero.Travel.RecallRequested && (!lowHealth || CountLiving(1 - hero.Side) == 0))
                    return false;

                state.JungleTarget = null;
                state.Recalling = true;
            }

            if (!state.ChannelingRecall)
            {
                // MPlayerMoveToSavePosition precedes MPlayerBackBase in the original tree.
                var tile = hero.Position;
                bool atBaseGate = tile == new Vector2Int(1, 1) || tile == new Vector2Int(16, 16);
                if (!atBaseGate)
                {
                    if (world.PlayersWithin(1 - hero.Side, tile, 2).Count > 0)
                    {
                        MoveTo(hero, world.Fountain(hero.Side));
                        return true;
                    }
                    hero.LeaveAmbientFight();
                }

                hero.Travel.BeginRecall();
                state.ChannelingRecall = true;
            }

            if (hero.Travel.AdvanceRecall(hero.ReturnToFountain))
            {
                state.Recalling = false;
                state.ChannelingRecall = false;
                state.ConsumeTarget = null;
            }
            return true;
        }

        private bool TryDefendNexus(LegacyMobaHeroActor hero, HeroDecision state)
        {
            Vector2Int nexus = Tile(world.GetTower(hero.Side, Tower.Nexus).Position);
            if (world.PlayersWithin(1 - hero.Side, nexus, 1).Count == 0)
                return false;

            state.JungleTarget = null;
            MoveTo(hero, nexus);
            Lane lane = world.GetTower(hero.Side, Tower.InhibTowerTop).IsDead ? Lane.TopLane :
                world.GetTower(hero.Side, Tower.InhibTowerBot).IsDead ? Lane.BotLane : Lane.MidLane;
            if (!Consume(hero))
                AttackCreeps(hero, lane, state.PushMultiplier);
            return true;
        }

        private void PushLane(LegacyMobaHeroActor hero, HeroDecision state, Lane lane)
        {
            int enemySide = 1 - hero.Side;
            if (state.Defending || (world.InLate && WaitForLaneGroup(hero, state, lane)))
            {
                var friendlyTower = world.OuterLiveTower(hero.Side, lane);
                Vector2Int position = state.Defending ? DefensiveLine(hero.Side, lane, friendlyTower) : Tile(friendlyTower.Position);
                MoveTo(hero, position);
                if (!Consume(hero) || world.InLate)
                    AttackCreeps(hero, lane, state.PushMultiplier);
                return;
            }

            MoveTo(hero, world.GetLaneFront(hero.Side, lane));

            // With opponents alive, a hero at the Nexus with minimum combat health focuses on minions.
            Vector2Int blueNexus = Tile(world.GetTower(0, Tower.Nexus).Position);
            Vector2Int redNexus = Tile(world.GetTower(1, Tower.Nexus).Position);
            if (world.InLate && CountLiving(enemySide) != 0 &&
                hero.CurrentHealth <= hero.MaximumHealth * hero.MinimumCombatHealthFraction &&
                (hero.Position == blueNexus || hero.Position == redNexus))
            {
                AttackCreeps(hero, lane, state.PushMultiplier);
                return;
            }

            bool consumed = Consume(hero);
            if (!consumed || world.InLate)
                AttackCreeps(hero, lane, state.PushMultiplier);

            if (!consumed)
                AttackTower(hero, state.PushMultiplier);
            else if (world.InLate && !world.DeepLate)
                AttackTower(hero, state.PushMultiplier * ContestedTowerMultiplier);
        }

        private bool WaitForLaneGroup(LegacyMobaHeroActor hero, HeroDecision state, Lane lane)
        {
            int required = 0;
            int nearby = 0;
            int range = state.WaitingForGroup ? 1 : 3;
            foreach (var player in world.GetPlayers(hero.Side))
            {
                if (player is not LegacyMobaHeroActor ally || !HasLaneTask(ally, lane))
                    continue;
                required++;
                if (!ally.IsDead && LegacyMobaBattlefield.GridDistance(hero.Position, ally.Position) <= range)
                    nearby++;
            }

            if (nearby < required && nearby < CountLiving(1 - hero.Side))
            {
                state.WaitingForGroup = true;
                return true;
            }

            if (state.WaitingForGroup)
                foreach (var player in world.GetPlayers(hero.Side))
                    if (player is LegacyMobaHeroActor ally && HasLaneTask(ally, lane))
                        State(ally).WaitingForGroup = false;
            return false;
        }

        private Vector2Int DefensiveLine(int side, Lane lane, LegacyMobaTowerCombat tower)
        {
            if (world.DeepLate || tower.Type <= Tower.OuterTowerBot)
                return Tile(tower.Position);

            var inner = Tile(world.GetTower(side, Tower.InnerTowerTop + (int)lane).Position);
            Vector2Int point = lane switch
            {
                Lane.TopLane => side == 0 ? new Vector2Int(inner.x, Math.Min(inner.y + 1, 12)) :
                    new Vector2Int(Math.Max(inner.x - 1, 5), inner.y),
                Lane.MidLane => side == 0 ? Vector2Int.one * Math.Min(inner.y + 1, 8) :
                    Vector2Int.one * Math.Max(inner.x - 1, 9),
                _ => side == 0 ? new Vector2Int(Math.Min(inner.x + 1, 12), inner.y) :
                    new Vector2Int(inner.x, Math.Max(inner.y - 1, 5))
            };
            Vector2Int front = world.GetLaneFront(side, lane);
            bool covered = (side, lane) switch
            {
                (0, Lane.TopLane) => point.x == 1 && point.y <= front.y,
                (1, Lane.TopLane) => point.y == 16 && point.x >= front.x,
                (0, Lane.MidLane) => point.x == point.y && point.x <= front.x,
                (1, Lane.MidLane) => point.x == point.y && point.x >= front.x,
                (0, Lane.BotLane) => point.y == 1 && point.x <= front.x,
                _ => point.x == 16 && point.y >= front.y
            };
            return covered ? point : Tile(tower.Position);
        }

        private void DefendDefaultTower(LegacyMobaHeroActor hero, Lane lane, HeroDecision state)
        {
            Vector2Int front = world.GetLaneFront(hero.Side, lane);
            var enemies = world.PlayersWithin(1 - hero.Side, front, 1);
            float enemyPower = 0;
            foreach (var enemy in enemies)
                enemyPower += enemy.BattlePower;
            var allies = world.PlayersWithin(hero.Side, front, 1);
            foreach (var ally in world.PlayersWithin(hero.Side, hero.Position, 1))
                if (!allies.Contains(ally))
                    allies.Add(ally);
            if (!allies.Contains(hero))
                allies.Add(hero);

            float friendlyPower = 0;
            foreach (var ally in allies)
                friendlyPower += ally.BattlePower;
            int steps = friendlyPower <= 0 ? 0 : Math.Min((int)(enemyPower / (friendlyPower * 1.2f)), enemies.Count + 1);
            MoveTo(hero, steps > 0 ? RetreatAlongLane(hero.Side, lane, front, steps) : front);
            if (Consume(hero))
                return;
            AttackTower(hero, state.PushMultiplier);
            AttackCreeps(hero, lane, state.PushMultiplier);
        }

        private Vector2Int RetreatAlongLane(int side, Lane lane, Vector2Int position, int steps)
        {
            var route = world.Map.GetLanePath(lane);
            for (int index = 0; index < route.Count; index++)
                if (route[index] == position)
                    return route[Mathf.Clamp(index + (side == 0 ? -steps : steps), 0, route.Count - 1)];
            return position;
        }

        private void Jungle(LegacyMobaHeroActor hero, HeroDecision state)
        {
            var target = state.JungleTarget ??= PickCamp(hero);
            MoveTo(hero, Tile(target.Position));
            if (!hero.Travel.AtTarget)
                return;

            if (!target.IsDead)
                target.ReceiveDamage(hero, hero.GetAttack() * 3f);
            if (target.IsDead)
                state.JungleTarget = PickCamp(hero);
        }

        private LegacyMobaMonsterCombat PickCamp(LegacyMobaHeroActor hero)
        {
            var live = new List<LegacyMobaMonsterCombat>();
            var waiting = new List<LegacyMobaMonsterCombat>();
            foreach (Camp type in JungleCamps)
            {
                var monster = world.GetMonster(hero.Side, type);
                var candidates = monster.IsDead ? waiting : live;
                // Both original lookups use the jungler's side, including the duplicate in the sort.
                candidates.Add(monster);
                candidates.Add(monster);
            }

            var pool = live.Count > 0 ? live : waiting;
            LegacyMobaOrdering.Sort(pool, (left, right) =>
                LegacyMobaBattlefield.GridDistance(hero.Position, Tile(left.Position)).CompareTo(
                    LegacyMobaBattlefield.GridDistance(hero.Position, Tile(right.Position))));
            return pool[0];
        }

        private bool Consume(LegacyMobaHeroActor hero)
        {
            var enemies = world.PlayersWithin(1 - hero.Side, hero.Position, 1);
            if (enemies.Count == 0)
                return false;

            var target = SelectConsumeTarget(hero, enemies);
            var state = State(hero);
            state.ConsumeTarget = target;
            if (target.IsInMobaEvent)
                return false;

            var allies = world.PlayersWithin(hero.Side, hero.Position, 1);
            float attack = hero.GetAttack() * ConsumeAttackMultiplier;
            float bonus = skills.ConsumeBonusHits(hero, target, world);
            float restraint = skills.ConsumeHeroModifier(hero, target);
            float fluctuation = 0.9f + (float)random.NextDouble() * (1.1f - 0.9f);
            float rolled = attack * (1 + restraint) * fluctuation + attack * bonus;
            var defense = battleRules != null && target is LegacyMobaFighter fighter
                ? battleRules.DefenseModifiers(fighter, hero, allies.ConvertAll(player => player as LegacyMobaFighter).FindAll(player => player != null))
                : new LegacyMobaDefenseModifiers(0, skills.IsRestrained(target, hero));
            int level = target is LegacyMobaFighter targetFighter ? targetFighter.ChampionLevel : 1;
            float defended = LegacyMobaQuickBattle.ComputeDefendedDamage(rolled, level, defense);
            bool hit = target.ReceiveDamage(hero, defended) > 0;
            if (target.IsDead || target.Position != hero.Position)
                state.ConsumeTarget = null;
            return hit;
        }

        private LegacyMobaBattlefieldPlayer SelectConsumeTarget(LegacyMobaHeroActor hero, List<LegacyMobaBattlefieldPlayer> enemies)
        {
            if (enemies.Count == 1)
                return enemies[0];

            for (int role = 0; role < 5; role++)
            {
                float chance = battleRules?.IgnoreAttractionChance(hero, (Role)role) ?? 0;
                if (chance <= 0)
                    continue;
                var target = enemies.Find(enemy => (int)enemy.Role == role);
                if (target != null && (float)random.NextDouble() <= chance)
                    return target;
            }

            foreach (var enemy in enemies)
            {
                float chance = enemy is LegacyMobaFighter fighter ? battleRules?.AttractionChance(fighter) ?? 0 : 0;
                if ((float)random.NextDouble() <= chance)
                    return enemy;
            }

            return enemies[random.Next() % enemies.Count];
        }

        private void AttackTower(LegacyMobaHeroActor hero, float multiplier)
        {
            var tower = world.TowerAt(hero.Position);
            if (tower != null && tower.Side != hero.Side && !tower.IsDead)
                tower.ReceiveDamage(hero, hero.GetAttack() * TowerLevelMultipliers[hero.ChampionLevel - 1] * multiplier);
        }

        private void AttackCreeps(LegacyMobaHeroActor hero, Lane lane, float multiplier)
        {
            var wave = world.FindLaneCreep(1 - hero.Side, lane, hero.Position, 0);
            if (wave != null)
                wave.ReceiveDamage(hero, hero.GetAttack() * (1 + (hero.ChampionLevel - 1) * 0.5f) * multiplier);
        }

        private int CountLiving(int side)
        {
            int count = 0;
            foreach (var player in world.GetPlayers(side))
                if (!player.IsDead)
                    count++;
            return count;
        }

        private HeroDecision State(LegacyMobaHeroActor hero)
        {
            if (!decisions.TryGetValue(hero, out var state))
                decisions.Add(hero, state = new HeroDecision { Lane = DefaultLane(hero.Role) });
            return state;
        }

        private static Lane DefaultLane(Role role) => role switch
        {
            Role.Top => Lane.TopLane,
            Role.Mid => Lane.MidLane,
            Role.Adc or Role.Support => Lane.BotLane,
            _ => Lane.None
        };

        private static void MoveTo(LegacyMobaHeroActor hero, Vector2Int tile)
        {
            hero.Travel.MovementEnabled = true;
            hero.Travel.Target = tile;
        }

        private static Vector2Int Tile((int X, int Y) point) => new(point.X, point.Y);

        private sealed class HeroDecision
        {
            public Lane Lane, TemporaryLane;
            public int TemporaryTicks, LastLaneDecisionTick = -1;
            public bool WaitingForGroup, Defending, Recalling, ChannelingRecall;
            public LegacyMobaMonsterCombat JungleTarget;
            public LegacyMobaBattlefieldPlayer ConsumeTarget;
            public float PushMultiplier = 1;
        }
    }
}
