using System;
using System.Collections.Generic;
using UnityEngine;
using LineupPosition = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

namespace ESportsClub.Simulation
{
    public interface ILegacyMobaHeroActions
    {
        void TickDecision(LegacyMobaHeroActor hero, int tick);
        void TickSkills(LegacyMobaHeroActor hero);
        bool HasLaneTask(LegacyMobaHeroActor hero, LegacyMobaLane lane);
        float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold);
    }

    public sealed class LegacyMobaHeroActor : LegacyMobaFighter
    {
        public enum Ability { Solo, Teamfight, Farm, Consciousness, Judgement }

        private readonly LegacyMobaRandom random;
        private readonly LegacyMobaHeroStats stats;
        private readonly ILegacyMobaHeroActions actions;
        private LegacyMobaBattlefield battlefield;
        private int? respawnTicks;
        private float spirit;
        private float stress;

        public LegacyMobaHeroActor(int side, Starter starter, LegacyMobaHeroCatalog catalog,
            LegacyMobaRandom random, ILegacyMobaHeroActions actions)
            : this(side, starter, new LegacyMobaHeroStats((catalog ?? throw new ArgumentNullException(nameof(catalog)))
                .Get((starter ?? throw new ArgumentNullException(nameof(starter))).HeroId)), random, actions)
        {
        }

        internal LegacyMobaHeroActor(int side, Starter starter, LegacyMobaHeroStats stats,
            LegacyMobaRandom random, ILegacyMobaHeroActions actions, Action afterTreeInitialization = null)
            : base(side, starter, stats.MaximumHealth, stats.Attack)
        {
            this.stats = stats;
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
            // The original tree enables its jungle task twice before rolling the combat health floor.
            // Each OnAwake reads a route index and a camp index; camp targeting itself uses nearest distance.
            for (int enable = 0; enable < 2; enable++)
            {
                random.Next();
                random.Next();
            }
            afterTreeInitialization?.Invoke();
            MinimumCombatHealthFraction = 0.7f + (float)random.NextDouble() * (0.8f - 0.7f);
        }

        public LegacyMobaHeroTravel Travel { get; private set; }
        public LegacyMobaHeroProfile Profile => stats.Hero;
        public float Gold => stats.Gold;
        internal LegacyMobaHeroStats SpectatorStats => stats;
        public int LastHits { get; private set; }
        internal int RespawnSeconds => (respawnTicks ?? 0) * LegacyMobaMatchClock.SecondsPerTick;
        public float Stress => stress;
        public float SpiritLimit { get; set; }
        public float StressLimit { get; set; } = 100;
        public override float BattlePower => GetAttack() * CurrentHealth;
        public override float Agility => GetAbility(Ability.Judgement) * (0.9f + (float)random.NextDouble() * (1.1f - 0.9f));
        public override float Spirit => spirit;
        public override int ChampionLevel => stats.Level;
        public override float ExperienceToNextLevel
        {
            get
            {
                // Hero kill rewards use the full level span, including at the level cap.
                int level = Math.Min(17, stats.Level);
                return LegacyMobaHeroStats.ExperienceThreshold(level + 1) -
                    LegacyMobaHeroStats.ExperienceThreshold(level);
            }
        }
        public override bool InLatePhase => battlefield.InLate;
        public override float MinimumCombatHealthFraction { get; }
        public override float GetAttack() => stats.Attack;
        public override bool HasLaneTask(LegacyMobaLane lane) => actions.HasLaneTask(this, lane);

        internal override void BindBattlefield(LegacyMobaBattlefield field)
        {
            if (battlefield != null)
                throw new InvalidOperationException("This hero is already in a match.");
            battlefield = field;
            Travel = new LegacyMobaHeroTravel(field.Navigation, Side, field.Fountain(Side));
            Position = Travel.Position;
        }

        public override void Tick(int tick)
        {
            Travel.AdvanceMovement(IsDead, RestoreAtFountain,
                position => battlefield.PlayersWithin(1 - Side, position, 2).Count > 0);
            Position = Travel.Position;
            if (IsDead)
            {
                respawnTicks ??= GetRespawnDelayTicks(tick * LegacyMobaMatchClock.SecondsPerTick);
                if (respawnTicks <= 0)
                    ReturnToFountain();
                else
                    respawnTicks--;
            }
            else
            {
                respawnTicks = null;
                actions.TickDecision(this, tick);
            }

            stats.Tick(LegacyMobaMatchClock.SecondsPerTick);
            actions.TickSkills(this);
        }

        public void ReturnToFountain()
        {
            RestoreAtFountain();
            LeaveAmbientFight();
            Travel.ReturnToFountain();
            Position = Travel.Position;
            respawnTicks = null;
        }

        public bool EscapeFlash()
        {
            if (!Travel.EscapeFlash())
                return false;
            Position = Travel.Position;
            LeaveAmbientFight();
            return true;
        }

        public float GetAbility(Ability ability)
        {
            if (StressLimit == 0)
                StressLimit = 100;
            float ratio = stress / StressLimit;
            float multiplier = ratio switch
            {
                >= 1f => 0.45f,
                >= 0.75f => 0.6f,
                >= 0.5f => 0.75f,
                >= 0.25f => 0.9f,
                _ => 1f
            };
            return Starter.Abilities[(int)ability] * multiplier;
        }

        public override void ChangeSpirit(float delta) => spirit = Mathf.Min(SpiritLimit, Mathf.Max(0, spirit + delta));
        public void ChangeStress(float delta) => stress = Mathf.Min(StressLimit, Mathf.Max(0, stress + delta));

        internal void ApplyCareerEncounter(LegacyCareerChessParticipantResult result)
        {
            RecordCareerEncounter(result);
            // RoleDie awards XP before gold. Only LevelUp / ResetHp refresh the HP
            // pool, so keep the board's maximum even if the last kill crossed a band.
            AddExperience(result.Experience);
            AddGold(result.Gold);
            spirit = result.Spirit;
            stress = result.Stress;
            stats.RestoreCareerMaximum(result.MaximumHealth);
            MaximumHealth = stats.MaximumHealth;
            CurrentHealth = Mathf.Clamp(result.Health, 0, MaximumHealth);
        }

        public override void AddGold(float value) => stats.AddGold(value);

        public override void AddExperience(float value)
        {
            CurrentHealth = stats.AddExperience(value, CurrentHealth);
            MaximumHealth = stats.MaximumHealth;
        }

        public override void AddMonsterBuff(LegacyMobaMonsterType type, LegacyMobaMonsterBuff? buff) =>
            stats.AddMonsterBuff(type, buff);

        public override void AwardCreepExperience(float sharedExperience, float experiencePerMinion)
        {
            var enemies = battlefield.PlayersWithin(1 - Side, Position, 1);
            float lost = actions.LostCreeps(this, enemies, forGold: false);
            var phase = battlefield.Early ? LegacyMobaEventPhase.Early :
                battlefield.InLate ? LegacyMobaEventPhase.Late : LegacyMobaEventPhase.Middle;
            AddExperience(LegacyMobaHeroStats.CreepExperience(sharedExperience, experiencePerMinion, lost, phase));
        }

        public override void AwardCreepLastHits(IReadOnlyList<LegacyMobaCreepType> minions, int spawnGameSeconds)
        {
            var enemies = battlefield.PlayersWithin(1 - Side, Position, 1);
            int lost = Mathf.Clamp((int)actions.LostCreeps(this, enemies, forGold: true), 0, minions.Count);
            int count = minions.Count - lost;
            LastHits += count;
            float farmMultiplier = 1 + GetFarmBonus(battlefield.PlayersWithin(Side, Position, 1));
            for (int index = 0; index < count; index++)
                AddGold(LegacyMobaCreepRules.GetMinionStats(minions[index], spawnGameSeconds).Gold * farmMultiplier);
        }

        public override float GetFarmBonus(IReadOnlyList<LegacyMobaBattlefieldPlayer> nearbyAllies) =>
            LegacyMobaHeroStats.FarmBonus(GetAbility(Ability.Farm), GetTeammateBoost(Ability.Farm, nearbyAllies));

        public float GetTeammateBoost(Ability ability, IReadOnlyList<LegacyMobaBattlefieldPlayer> allies)
        {
            if (ability == Ability.Judgement || Role is not (LineupPosition.Adc or LineupPosition.Support))
                return 0;
            LineupPosition counterpart = Role == LineupPosition.Adc ? LineupPosition.Support : LineupPosition.Adc;
            foreach (var ally in allies)
            {
                if (!ally.IsDead && ally.Role == counterpart && ally is LegacyMobaHeroActor hero)
                    return Role == LineupPosition.Adc
                        ? hero.GetAbility(ability) * hero.GetAbility(Ability.Judgement) / 100 / 4
                        : -GetAbility(ability) * GetAbility(Ability.Judgement) / 100 / 4;
            }
            return 0;
        }

        protected override void OnAmbientFightChanged(LegacyMobaTeamFight fight)
        {
            if (fight != null)
                Travel.MovementEnabled = false;
        }

        private void RestoreAtFountain()
        {
            MaximumHealth = stats.ResetHealth();
            ResetHealth();
        }
    }
}
