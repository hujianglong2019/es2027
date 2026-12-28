using System;
using System.Collections.Generic;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Simulation
{
    public readonly struct LegacyMobaAttackModifiers
    {
        public readonly float PlayerAttributes, ChampionRole, Gold, StrongPeriod, Coordination, Mastery, SkillCounter;
        internal readonly float TeammateContribution; // Already included in PlayerAttributes.

        public LegacyMobaAttackModifiers(float playerAttributes, float championRole, float gold,
            float strongPeriod, float coordination, float mastery, float skillCounter, float teammateContribution = 0)
        {
            PlayerAttributes = playerAttributes;
            ChampionRole = championRole;
            Gold = gold;
            StrongPeriod = strongPeriod;
            Coordination = coordination;
            Mastery = mastery;
            SkillCounter = skillCounter;
            TeammateContribution = teammateContribution;
        }
    }

    public readonly struct LegacyMobaDefenseModifiers
    {
        public readonly float Protection;
        public readonly bool IsRestrained;

        public LegacyMobaDefenseModifiers(float protection, bool isRestrained) =>
            (Protection, IsRestrained) = (protection, isRestrained);
    }

    public interface ILegacyMobaQuickBattleRules
    {
        float IgnoreAttractionChance(LegacyMobaFighter attacker, Role target);
        float AttractionChance(LegacyMobaFighter target);
        LegacyMobaAttackModifiers AttackModifiers(LegacyMobaFighter attacker, LegacyMobaFighter target,
            IReadOnlyList<LegacyMobaFighter> allies, IReadOnlyList<LegacyMobaFighter> enemies,
            LegacyMobaEventType? attackType);
        LegacyMobaDefenseModifiers DefenseModifiers(LegacyMobaFighter target, LegacyMobaFighter attacker,
            IReadOnlyList<LegacyMobaFighter> attackingAllies);
        void AdvanceOptionRound(LegacyMobaFighter fighter);
    }

    public readonly struct LegacyMobaBattleHit
    {
        public readonly LegacyMobaFighter Attacker, Target;
        public readonly float RolledDamage, ReceivedDamage;
        public readonly bool GankInitiative;
        internal readonly LegacyMobaAttackModifiers Attack;
        internal readonly LegacyMobaDefenseModifiers Defense;

        internal LegacyMobaBattleHit(LegacyMobaFighter attacker, LegacyMobaFighter target, float rolledDamage,
            float receivedDamage, bool gankInitiative, LegacyMobaAttackModifiers attack, LegacyMobaDefenseModifiers defense)
        {
            Attacker = attacker;
            Target = target;
            RolledDamage = rolledDamage;
            ReceivedDamage = receivedDamage;
            GankInitiative = gankInitiative;
            Attack = attack;
            Defense = defense;
        }
    }

    public readonly struct LegacyMobaBattleOutcome
    {
        public readonly int WinningSide;
        public readonly bool DefenderRetreated;

        internal LegacyMobaBattleOutcome(int winningSide, bool defenderRetreated) =>
            (WinningSide, DefenderRetreated) = (winningSide, defenderRetreated);
    }

    // UIMobaSimBattle.BattleCo. The runtime selects the original tactical option before starting these rounds.
    public sealed class LegacyMobaQuickBattle
    {
        private const int KillGold = 250;
        private const int AssistGold = 100;
        private const int GankInitiativeExperience = 800;
        private readonly LegacyMobaScheduledEvent encounter;
        private readonly LegacyMobaFighter[][] roster;
        private readonly ILegacyMobaQuickBattleRules rules;
        private readonly Random random;
        private readonly List<LegacyMobaFighter>[] available = { new(5), new(5) };
        private readonly List<LegacyMobaFighter> turnOrder = new(10);
        private int roundsUntilDefenderRetreat;
        private bool gankInitiative;

        public LegacyMobaQuickBattle(LegacyMobaScheduledEvent encounter, IReadOnlyList<LegacyMobaFighter> blue,
            IReadOnlyList<LegacyMobaFighter> red, Random sharedRandom, ILegacyMobaQuickBattleRules rules,
            int roundsUntilDefenderRetreat = -1)
        {
            this.encounter = encounter ?? throw new ArgumentNullException(nameof(encounter));
            this.random = sharedRandom ?? throw new ArgumentNullException(nameof(sharedRandom));
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (roundsUntilDefenderRetreat < -1)
                throw new ArgumentOutOfRangeException(nameof(roundsUntilDefenderRetreat));

            this.roundsUntilDefenderRetreat = roundsUntilDefenderRetreat;
            roster = new[] { CopyRoster(blue, 0), CopyRoster(red, 1) };
            gankInitiative = encounter.Type == LegacyMobaEventType.Gank;
            foreach (var side in roster)
                foreach (var fighter in side)
                    fighter.StartScheduledBattle(encounter);

            if (roundsUntilDefenderRetreat == 0)
                Outcome = new LegacyMobaBattleOutcome(encounter.AttackingSide, true);
        }

        public LegacyMobaBattleOutcome? Outcome { get; private set; }
        public int CompletedRounds { get; private set; }
        public event Action<LegacyMobaBattleHit> Hit;
        internal event Action<LegacyMobaFighter, float, int> Reward;

        public bool AdvanceRound()
        {
            if (Outcome.HasValue)
                return false;

            RefreshSurvivors();
            if (gankInitiative)
            {
                RunGankInitiative();
                gankInitiative = false;
                CompleteIfEliminated();
                return true;
            }

            CompleteIfEliminated();
            if (Outcome.HasValue)
                return false;

            turnOrder.Clear();
            turnOrder.AddRange(available[0]);
            turnOrder.AddRange(available[1]);
            // The original reads randomized agility inside the comparator.
            LegacyMobaOrdering.Sort(turnOrder, (left, right) => left.Agility.CompareTo(right.Agility));
            foreach (var fighter in turnOrder)
            {
                if (fighter.IsDead)
                    continue;
                if (available[1 - fighter.Side].Count == 0)
                    break;
                Attack(fighter, false);
            }

            CompletedRounds++;
            CompleteIfEliminated();
            if (!Outcome.HasValue && roundsUntilDefenderRetreat > 0 && --roundsUntilDefenderRetreat == 0)
                Outcome = new LegacyMobaBattleOutcome(encounter.AttackingSide, true);

            for (int side = 1; side >= 0; side--)
                foreach (var fighter in roster[side])
                    rules.AdvanceOptionRound(fighter);
            return true;
        }

        public static float ComputeRolledDamage(float attack, bool gank, LegacyMobaAttackModifiers modifiers, Random random)
        {
            float damageFactor = 1f;
            damageFactor += modifiers.PlayerAttributes;
            damageFactor += modifiers.ChampionRole;
            damageFactor += modifiers.Gold;
            damageFactor += modifiers.StrongPeriod;
            damageFactor += modifiers.Coordination;
            float restraint = 1f;
            restraint += modifiers.Mastery;
            restraint += modifiers.SkillCounter;
            float fluctuation = 0.9f + (float)random.NextDouble() * (1.1f - 0.9f);
            float damage = attack * ((gank ? 1.2f : 2.5f) + damageFactor) * restraint * fluctuation;
            return damage < 10f ? 10f : damage;
        }

        public static float ComputeDefendedDamage(float damage, int championLevel, LegacyMobaDefenseModifiers modifiers)
        {
            float protection = modifiers.IsRestrained ? 0f : Math.Min(0.6f, modifiers.Protection);
            float levelFactor = 100f / (100f + (championLevel - 1) * 4.5f);
            damage *= (1f - protection) * levelFactor;
            return damage > 10f ? damage : 10f;
        }

        private void RunGankInitiative()
        {
            foreach (var fighter in roster[encounter.AttackingSide])
            {
                if (available[1 - fighter.Side].Count == 0)
                    break;
                if (!fighter.HasLaneTask(encounter.Lane))
                    Attack(fighter, true);
            }
        }

        private void Attack(LegacyMobaFighter fighter, bool initiative)
        {
            var allies = available[fighter.Side];
            var enemies = available[1 - fighter.Side];
            var target = ChooseTarget(fighter, enemies);
            LegacyMobaEventType? attackType = encounter.Type == LegacyMobaEventType.Gank && !initiative ? null : encounter.Type;
            var modifiers = rules.AttackModifiers(fighter, target, allies, enemies, attackType);
            float rolled = ComputeRolledDamage(fighter.GetAttack(), initiative, modifiers, random);
            // MobaCorePlayer.Attack passes its own live allies to the target's protection query.
            var defense = rules.DefenseModifiers(target, fighter, allies);
            float defended = ComputeDefendedDamage(rolled, target.ChampionLevel, defense);
            float received = target.ReceiveDamage(fighter, defended);
            fighter.RecordAttack();

            if (target.IsDead)
            {
                AwardKill(fighter, target, allies, initiative);
                enemies.Remove(target);
            }

            Hit?.Invoke(new LegacyMobaBattleHit(fighter, target, rolled, received, initiative, modifiers, defense));
        }

        private LegacyMobaFighter ChooseTarget(LegacyMobaFighter attacker, List<LegacyMobaFighter> enemies)
        {
            if (enemies.Count == 1)
                return enemies[0];

            for (int role = 0; role < 5; role++)
            {
                float chance = rules.IgnoreAttractionChance(attacker, (Role)role);
                if (chance <= 0f)
                    continue;

                foreach (var enemy in enemies)
                    if ((int)enemy.Role == role && (float)random.NextDouble() <= chance)
                        return enemy;
            }

            foreach (var enemy in enemies)
            {
                float chance = rules.AttractionChance(enemy);
                if ((float)random.NextDouble() <= chance)
                    return enemy;
            }

            return enemies[random.Next() % enemies.Count];
        }

        private void AwardKill(LegacyMobaFighter fighter, LegacyMobaFighter target, List<LegacyMobaFighter> allies,
            bool initiative)
        {
            if (allies.Count > 0)
            {
                float experience = (initiative ? GankInitiativeExperience : target.ExperienceToNextLevel * 0.75f) / allies.Count;
                foreach (var ally in allies)
                {
                    ally.AddExperience(experience);
                    Reward?.Invoke(ally, experience, 0);
                }
            }

            fighter.AddGold(KillGold);
            Reward?.Invoke(fighter, 0, KillGold);
            foreach (LegacyMobaCombatActor contributor in target.DamageByPlayer.Keys)
                if (contributor is LegacyMobaFighter assistant && assistant.Role != fighter.Role &&
                    Array.IndexOf(roster[fighter.Side], assistant) >= 0)
                {
                    assistant.AddGold(AssistGold);
                    Reward?.Invoke(assistant, 0, AssistGold);
                }
        }

        private void RefreshSurvivors()
        {
            for (int side = 0; side < 2; side++)
            {
                available[side].Clear();
                foreach (var fighter in roster[side])
                    if (!fighter.IsDead)
                        available[side].Add(fighter);
            }
        }

        private void CompleteIfEliminated()
        {
            if (available[1].Count == 0 || available[0].Count == 0)
                Outcome = new LegacyMobaBattleOutcome(available[1].Count == 0 ? 0 : 1, false);
        }

        private LegacyMobaFighter[] CopyRoster(IReadOnlyList<LegacyMobaFighter> players, int side)
        {
            var expected = side == encounter.AttackingSide ? encounter.Attackers : encounter.Defenders;
            if (players == null || players.Count == 0 || players.Count != expected.Count)
                throw new ArgumentException("The battle roster must match the scheduled encounter.");

            var copy = new LegacyMobaFighter[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                var fighter = players[i];
                if (fighter == null || fighter.Side != side || fighter.Role != expected[i])
                    throw new ArgumentException("Battle roster order must match the event participant order.");
                copy[i] = fighter;
            }

            return copy;
        }
    }
}
