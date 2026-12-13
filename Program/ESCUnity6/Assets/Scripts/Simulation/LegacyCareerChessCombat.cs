using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public enum LegacyCareerChessRetreatBlocker { None, Teamfight, DefendingSide, RecentlyHurt, Unavailable }

    public sealed class LegacyCareerChessAttack
    {
        public int AttackerSide { get; }
        public int AttackerSlot { get; }
        public Vector2Int AttackerPosition { get; }
        public int TargetSide { get; }
        public int TargetSlot { get; }
        public Vector2Int TargetPosition { get; }
        public uint SkillId { get; }
        public float Damage { get; }
        public bool Killed { get; }
        public bool IsTower => AttackerSlot < 0;

        internal LegacyCareerChessAttack(int attackerSide, int attackerSlot, Vector2Int attackerPosition,
            int targetSide, int targetSlot, Vector2Int targetPosition, uint skillId, float damage, bool killed)
        {
            AttackerSide = attackerSide;
            AttackerSlot = attackerSlot;
            AttackerPosition = attackerPosition;
            TargetSide = targetSide;
            TargetSlot = targetSlot;
            TargetPosition = targetPosition;
            SkillId = skillId;
            Damage = damage;
            Killed = killed;
        }
    }

    public sealed class LegacyCareerChessParticipantResult
    {
        public int Side { get; }
        public int Position { get; }
        public int MemberId { get; }
        public int HeroId { get; }
        public int HeroLevel { get; }
        public float Health { get; }
        public float MaximumHealth { get; }
        public bool IsAlive => Health > 0;
        public int Kills { get; }
        public int Assists { get; }
        public float DamageDealt { get; }
        public float DamageTaken { get; }
        public float Experience { get; }
        public float Gold { get; }
        public int SpiritChange { get; }
        public int StressChange { get; }
        public float Spirit { get; }
        public float Stress { get; }

        internal LegacyCareerChessParticipantResult(int side, LegacyCareerChessParticipant player, int heroLevel,
            float health, float maximumHealth, int kills, int assists, float damageDealt, float damageTaken,
            float experience, float gold, int spiritChange, int stressChange, float spirit, float stress)
        {
            Side = side;
            Position = player.Position;
            MemberId = player.MemberId;
            HeroId = player.HeroId;
            HeroLevel = heroLevel;
            Health = health;
            MaximumHealth = maximumHealth;
            Kills = kills;
            Assists = assists;
            DamageDealt = damageDealt;
            DamageTaken = damageTaken;
            Experience = experience;
            Gold = gold;
            SpiritChange = spiritChange;
            StressChange = stressChange;
            Spirit = spirit;
            Stress = stress;
        }
    }

    public sealed class LegacyCareerChessOutcome
    {
        public LegacyCareerChessEventKind Kind { get; }
        public int AttackingSide { get; }
        public int WinnerSide { get; }
        public bool AttackerEscaped { get; }
        public IReadOnlyList<LegacyCareerChessParticipantResult> Participants { get; }

        internal LegacyCareerChessOutcome(LegacyCareerChessEventKind kind, int attackingSide, int winnerSide,
            LegacyCareerChessParticipantResult[] participants, bool attackerEscaped)
        {
            Kind = kind;
            AttackingSide = attackingSide;
            WinnerSide = winnerSide;
            AttackerEscaped = attackerEscaped;
            Participants = Array.AsReadOnly(participants);
        }
    }

    public sealed partial class LegacyCareerChessBoard
    {
        // Original MobaDataConfig active attack coefficients for the two nonzero column values.
        private static readonly float[] AttackPower = { 5.5f, 5.8f, 6.1f, 6.4f, 6.7f, 7.2f };
        private static readonly float[] ProtectPower = { 2.5f, 2.6f, 2.7f, 2.8f, 2.9f, 3f };
        private const int KillExperience = 800;
        private const int KillGold = 250;
        private const int AssistGold = 100;

        public bool CanFight { get; }
        public bool IsComplete => Outcome != null;
        public LegacyCareerChessOutcome Outcome { get; private set; }
        public LegacyCareerChessAttack LastAttack { get; private set; }

        public IReadOnlyList<Vector2Int> GetLegalAttackTargets()
        {
            if (!CanFight || activeIndex < 0 || IsComplete)
                return Array.Empty<Vector2Int>();

            Actor attacker = actors[activeIndex];
            var targets = new List<Vector2Int>();
            foreach (Actor target in actors)
                if (CanTarget(attacker, target, attacker.Location))
                    targets.Add(target.Location);
            return targets.AsReadOnly();
        }

        public bool TryAttack(Vector2Int target)
        {
            if (!CanFight || activeIndex < 0 || IsComplete)
                return false;
            Actor attacker = actors[activeIndex];
            Actor defender = Occupant(target);
            if (defender == null || !CanTarget(attacker, defender, attacker.Location))
                return false;

            TrackCommand(CommandKind.Attack, target);
            var attack = attacker.Participant.Combat.Attack;
            ActivateTechnique(attacker, defender, LegacyCareerChessTechnique.Phase.BeforeAttack);
            bool hit = (float)random.NextDouble() <= attack.success;
            float damage = hit ? DamageAfterTalentShields(defender, CalculateDamage(attacker, defender),
                attack.kind == 0 ? attacker.Participant.Combat.IsMagic : attack.kind % 2 == 0) : 0;
            bool killed = hit && (attack.kind == 0 || attacker.Side != defender.Side) && ApplyDamage(attacker, defender, damage);

            LastAttack = new LegacyCareerChessAttack(attacker.Side, attacker.Participant.Position, attacker.Location,
                defender.Side, defender.Participant.Position, defender.Location, attack.id, damage, killed);
            ActivateTechnique(attacker, defender, LegacyCareerChessTechnique.Phase.AfterAttack);
            FinishTurn(0);
            CheckForOutcome();
            return true;
        }

        public LegacyCareerChessRetreatBlocker GetRetreatBlocker(int side)
        {
            if (!CanFight || IsComplete || !HasSurvivors(0) || !HasSurvivors(1))
                return LegacyCareerChessRetreatBlocker.Unavailable;
            if (input.Kind == LegacyCareerChessEventKind.Teamfight)
                return LegacyCareerChessRetreatBlocker.Teamfight;
            if (side != input.AttackingSide)
                return LegacyCareerChessRetreatBlocker.DefendingSide;
            foreach (Actor actor in actors)
                if (actor.Side == side && actor.IsAlive && actor.SafeRounds < 2)
                    return LegacyCareerChessRetreatBlocker.RecentlyHurt;
            return LegacyCareerChessRetreatBlocker.None;
        }

        public bool TryRetreat(int side)
        {
            if (GetRetreatBlocker(side) != LegacyCareerChessRetreatBlocker.None)
                return false;
            TrackCommand(CommandKind.Retreat, new Vector2Int(side, 0));
            EndEncounter(1 - side, true);
            return true;
        }

        private static bool CanTarget(Actor attacker, Actor target, Vector2Int origin)
        {
            if (!target.IsAlive)
                return false;
            LegacyCareerChessCombatStats stats = attacker.Participant.Combat;
            if (stats.Attack.target == 1 && target.Side == attacker.Side)
                return false;
            // ShowSkill uses GetEnemyInMoveRange: Euclidean distance with no terrain or unit line-of-sight gate.
            Vector2Int offset = target.Location - origin;
            return offset.sqrMagnitude <= stats.AttackRange * stats.AttackRange;
        }

        private float CalculateDamage(Actor attacker, Actor target)
        {
            LegacyCareerChessCombatStats from = attacker.Participant.Combat;
            LegacyCareerChessCombatStats to = target.Participant.Combat;
            var attack = from.Attack;
            bool common = attack.kind == 0;
            if (!common && attacker.Side == target.Side)
                return 0;

            bool magic = common ? from.IsMagic : attack.kind % 2 == 0;
            int offense = magic ? 2 : 1;
            int stars = attacker.Participant.SkillStars;
            float power = common ? (AttackAbility(1) * 5 + AttackAbility(2) * 5)
                : AttackAbility(offense) * (attack.tag == 4 ? ProtectPower[stars] : AttackPower[stars]);
            return ScaleChessDamage(attacker, target, power, magic, common ? 1 : Restraint(attack.tag, to.Attack.tag));

            float AttackAbility(int ability) =>
                Mathf.Max(0, TalentAdjustedAbility(attacker, ability, from.Ability(ability, attacker.Level)));
        }

        private float ScaleChessDamage(Actor attacker, Actor target, float power, bool magic, float restraint)
        {
            var from = attacker.Participant.Combat;
            var to = target.Participant.Combat;
            int resistance = magic ? 4 : 3;
            int penetration = magic ? 6 : 5;
            float defense = ChessDefense(target, resistance);
            float pierce = TechniqueAdjustedAbility(attacker, penetration, from.Ability(penetration, attacker.Level));
            float mitigation = 100 / (100 + defense * (1 - pierce));
            float attribute = 1 + (input.Kind == LegacyCareerChessEventKind.Teamfight ? from.Teamfight : from.Solo) / 100 * 0.3f;
            float roleLevel = 1;
            if (from.RoleLevel.HasValue && to.RoleLevel.HasValue)
            {
                int difference = from.RoleLevel.Value - to.RoleLevel.Value;
                roleLevel = Mathf.Clamp(1 + Mathf.Sign(difference) * Mathf.Pow(Mathf.Abs(difference), 1.4f) * 0.025f, 0.55f, 2);
            }
            float mastery = 1 + Mathf.Min(0, attacker.Participant.SkillStars - target.Participant.SkillStars) * 0.1f;
            return power * mitigation * attribute * restraint * roleLevel * mastery;
        }

        // MobaCorePlayerChampionNew.BeRestrainCoef. Tags are the original attack asset tags.
        private static float Restraint(int attacker, int defender)
        {
            switch (attacker)
            {
                case 0: return defender != 0 && defender != 4 ? 0.9f : 1;
                case 1: return defender == 2 ? 0.9f : defender == 0 || defender == 3 ? 1.2f : 1;
                case 2: return defender == 3 ? 0.9f : defender == 0 || defender == 1 ? 1.2f : 1;
                case 3: return defender == 1 ? 0.9f : defender == 0 || defender == 2 ? 1.2f : 1;
                default: return 1;
            }
        }

        private bool ApplyDamage(Actor attacker, Actor defender, float damage)
        {
            if (attacker != null)
            {
                defender.LastAttacker = attacker;
                defender.Attackers.Add(attacker);
                attacker.DamageDealt += damage;
                defender.DamageTaken += damage;
            }

            defender.SafeRounds = 0;
            defender.Health = Mathf.Max(0, defender.Health - damage);
            if (defender.IsAlive)
                return false;
            AwardKill(defender.LastAttacker, defender);
            return true;
        }

        private void AwardKill(Actor attacker, Actor victim)
        {
            int remaining = 0;
            foreach (Actor actor in actors)
                if (actor.Side != victim.Side && actor.IsAlive)
                    remaining++;

            if (remaining > 0)
                foreach (Actor actor in actors)
                    if (actor.Side != victim.Side && actor.IsAlive)
                        GainExperience(actor, (float)KillExperience / remaining);

            if (attacker != null)
            {
                attacker.Kills++;
                attacker.Gold += KillGold;
            }

            // Original RoleDie credits the 100 participation gold to each recorded attacker, including the killer.
            foreach (Actor actor in victim.Attackers)
            {
                actor.Gold += AssistGold;
                if (actor != attacker)
                    actor.Assists++;
            }
        }

        private static void GainExperience(Actor actor, float value)
        {
            actor.GainedExperience += value;
            float experience = actor.Participant.Combat.HeroExperience + actor.GainedExperience;
            int[] thresholds = LegacyCareerChessCombatStats.ExperienceThresholds;
            int level = actor.Level;
            while (level < thresholds.Length && experience > thresholds[level])
                level++;
            if (level == actor.Level)
                return;

            float maximum = actor.Participant.Combat.Ability(0, level);
            actor.Health *= maximum / actor.MaximumHealth;
            actor.MaximumHealth = maximum;
            actor.Level = level;
        }

        private void CheckForOutcome()
        {
            if (!CanFight || IsComplete)
                return;

            bool blueAlive = HasSurvivors(0);
            bool redAlive = HasSurvivors(1);
            if (blueAlive && redAlive)
                return;

            int winningSide = redAlive ? 1 : 0;
            if (input.Kind != LegacyCareerChessEventKind.Teamfight && winningSide == input.AttackingSide)
                foreach (Actor actor in actors)
                    if (actor.IsAlive && actor.Side == winningSide && InDanger(actor, actor.Location))
                        return;

            EndEncounter(winningSide, false);
        }

        private void EndEncounter(int winningSide, bool attackerEscaped)
        {
            var results = new LegacyCareerChessParticipantResult[actors.Count];
            for (int index = 0; index < results.Length; index++)
            {
                Actor actor = actors[index];
                int spirit = 0;
                int stress = 0;
                if (input.Kind == LegacyCareerChessEventKind.Teamfight)
                    spirit = actor.Side == winningSide ? 20 : 0;
                else if (input.Kind == LegacyCareerChessEventKind.Gank)
                {
                    spirit = actor.Kills * (actor.Side == input.AttackingSide ? 20 : 30);
                    stress = !actor.IsAlive && actor.Side != input.AttackingSide ? 10 : 0;
                    if (attackerEscaped)
                    {
                        if (actor.Side == winningSide)
                            spirit += 20;
                        else
                            stress += 20;
                    }
                }
                else if (winningSide == input.AttackingSide)
                {
                    spirit = actor.Side == winningSide ? 30 : 0;
                    stress = actor.Side == winningSide ? 0 : 20;
                }
                else if (!attackerEscaped && actor.Side != winningSide)
                    spirit = 50;

                results[index] = new LegacyCareerChessParticipantResult(actor.Side, actor.Participant, actor.Level,
                    actor.Health, actor.MaximumHealth, actor.Kills, actor.Assists, actor.DamageDealt, actor.DamageTaken,
                    actor.GainedExperience, actor.Gold, spirit - actor.SkillSpiritSpent, stress,
                    Mathf.Clamp(actor.Spirit + spirit, 0, actor.Participant.SpiritLimit),
                    Mathf.Clamp(actor.Stress + stress, 0, actor.Participant.StressLimit));
            }

            activeIndex = -1;
            Outcome = new LegacyCareerChessOutcome(input.Kind, input.AttackingSide, winningSide, results, attackerEscaped);
        }

        private bool HasSurvivors(int side)
        {
            foreach (Actor actor in actors)
                if (actor.Side == side && actor.IsAlive)
                    return true;
            return false;
        }
    }
}
