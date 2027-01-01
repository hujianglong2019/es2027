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
        public bool Hit { get; }
        public bool Killed { get; }
        public bool IsTower => AttackerSlot < 0;
        internal bool IsMagic { get; }
        internal float ShieldAbsorbed { get; }
        internal bool DealsDamage { get; }
        internal bool Advantage { get; }

        internal LegacyCareerChessAttack(int attackerSide, int attackerSlot, Vector2Int attackerPosition,
            int targetSide, int targetSlot, Vector2Int targetPosition, uint skillId, float damage, bool killed,
            float incoming, bool magic, bool hit = true, bool dealsDamage = true, bool advantage = false)
        {
            AttackerSide = attackerSide;
            AttackerSlot = attackerSlot;
            AttackerPosition = attackerPosition;
            TargetSide = targetSide;
            TargetSlot = targetSlot;
            TargetPosition = targetPosition;
            SkillId = skillId;
            Damage = damage;
            IsMagic = magic;
            ShieldAbsorbed = Mathf.Max(0, incoming - damage);
            DealsDamage = dealsDamage;
            Advantage = advantage;
            Hit = hit;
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
            actionChanges.Clear();
            var attack = attacker.Participant.Combat.Attack;
            ActivateTechnique(attacker, defender, LegacyCareerChessTechnique.Phase.BeforeAttack);
            bool hit = (float)random.NextDouble() <= attack.success;
            bool magic = attack.kind == 0 ? attacker.Participant.Combat.IsMagic : attack.kind % 2 == 0;
            float matchup = hit ? MatchupMultiplier(attacker.Participant.Combat, defender.Participant.Combat) : 1;
            float incoming = hit ? CalculateDamage(attacker, defender, matchup) : 0;
            float damage = hit ? DamageAfterTalentShields(defender, incoming, magic) : 0;
            bool dealsDamage = attack.kind == 0 || attacker.Side != defender.Side;
            bool killed = hit && dealsDamage && ApplyDamage(attacker, defender, damage);

            LastAttack = new LegacyCareerChessAttack(attacker.Side, attacker.Participant.Position, attacker.Location,
                defender.Side, defender.Participant.Position, defender.Location, attack.id, damage, killed, incoming, magic, hit, dealsDamage,
                attack.kind != 0 && matchup > 1);
            ActivateTechnique(attacker, defender, LegacyCareerChessTechnique.Phase.AfterAttack);
            FinishTurn(0);
            CheckForOutcome();
            return true;
        }

        public const int RetreatSafeRounds = 2;
        internal const int GankRetreatStress = 20, GankDefenseSpirit = 20;

        public LegacyCareerChessRetreatBlocker GetRetreatBlocker(int side)
        {
            if (!CanFight || IsComplete || !HasSurvivors(0) || !HasSurvivors(1))
                return LegacyCareerChessRetreatBlocker.Unavailable;
            if (input.Kind == LegacyCareerChessEventKind.Teamfight)
                return LegacyCareerChessRetreatBlocker.Teamfight;
            if (side != input.AttackingSide)
                return LegacyCareerChessRetreatBlocker.DefendingSide;
            foreach (Actor actor in actors)
                if (actor.Side == side && actor.IsAlive && actor.SafeRounds < RetreatSafeRounds)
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

        internal (int Kills, int Assists, float Dealt, float Taken, float Gold, float Speed) InspectEncounter(int index)
        {
            var actor = actors[index];
            return (actor.Kills, actor.Assists, actor.DamageDealt, actor.DamageTaken, actor.Gold, actor.ActionSpeed);
        }

        // RefreshCollocation checks the other living roles, not the entire draft.
        // Derive this on demand so a death inside an area attack takes effect immediately.
        internal int LinkedParticipant(int index, bool ally)
        {
            var actor = actors[index];
            var combat = actor.Participant.Combat;
            if (combat == null)
                return -1;
            int hero = (ally ? combat.Ally : combat.Enemy).Hero;
            for (int i = 0; i < actors.Count; i++)
                if (i != index && (actors[i].Side == actor.Side) == ally && actors[i].Participant.HeroId == hero)
                    return i;
            return -1;
        }

        private bool TryGetLiveLink(Actor actor, Actor other, out LegacyCareerChessCombatStats.Link link)
        {
            link = default;
            var combat = actor.Participant.Combat;
            if (!HeroLinksEnabled || !actor.IsAlive || !other.IsAlive || actor == other || combat == null)
                return false;
            link = actor.Side == other.Side ? combat.Ally : combat.Enemy;
            return link.Hero == other.Participant.HeroId;
        }

        private float LinkBonus(Actor actor, int ability)
        {
            if (!HeroLinksEnabled || !actor.IsAlive)
                return 0;
            float bonus = 0;
            foreach (var other in actors)
                if (TryGetLiveLink(actor, other, out var link) && link.Ability == ability)
                    bonus += link.Value;
            return bonus;
        }

        // EMMobaWarChessRole.GetChampionAbility applies one combined percentage to base stats,
        // followed by flat bonuses. Penetration is capped, even if a temporary effect stacks.
        private float RoleAbility(Actor actor, int ability)
        {
            float scale = 1, flat = 0;
            SumTechniqueModifiers(actor, ability, ref scale, ref flat);
            SumTalentModifiers(actor, ability, ref scale, ref flat);
            float value = actor.BaseAbility(ability, actor.Level) * scale + flat + LinkBonus(actor, ability);
            return ability is 5 or 6 ? Mathf.Clamp01(value) : Mathf.Max(0, value);
        }

        // TakeTalentSkillEffect reads GetBaseAbility. Timed effects belong to the panel,
        // resistance and penetration, not to the attack power in the original formula.
        private float ChessAttack(Actor actor, int ability)
        {
            float power = actor.BaseAbility(ability, actor.Level);
            return input.RoleAttributes ? power : Mathf.Max(0, TalentAdjustedAbility(actor, ability, power));
        }

        private float ChessPenetration(Actor actor, int ability)
        {
            if (input.RoleAttributes)
                return RoleAbility(actor, ability);
            float value = TechniqueAdjustedAbility(actor, ability, actor.BaseAbility(ability, actor.Level));
            return HeroLinksEnabled ? Mathf.Clamp01(value + LinkBonus(actor, ability)) : value;
        }

        internal (float Attack, float Power, float Armor, float Resist, float PhysicalPen, float MagicPen)
            InspectCombat(LegacyCareerChessPiece piece)
        {
            var actor = actors.Find(item => item.Side == piece.Side && item.Participant == piece.Participant);
            if (input.RoleAttributes)
                return (RoleAbility(actor, 1), RoleAbility(actor, 2), RoleAbility(actor, 3),
                    RoleAbility(actor, 4), RoleAbility(actor, 5), RoleAbility(actor, 6));
            return (Mathf.Max(0, ChessAttack(actor, 1) + LinkBonus(actor, 1)),
                Mathf.Max(0, ChessAttack(actor, 2) + LinkBonus(actor, 2)), ChessDefense(actor, 3), ChessDefense(actor, 4),
                ChessPenetration(actor, 5), ChessPenetration(actor, 6));
        }

        // The retail TS_Common_901 expression uses (AD + AP) * 4.8. The editable
        // legacy asset uses 5 instead. Read current stats without rolling a hit or
        // applying BeforeAttack triggers when the player inspects a skill.
        internal (float Power, float Factor, bool Magic) InspectAttack(int index) => AttackFormula(actors[index]);

        private (float Power, float Factor, bool Magic) AttackFormula(Actor attacker)
        {
            var from = attacker.Participant.Combat;
            var attack = from.Attack;
            if (attack.kind == 0)
            {
                const float common = 4.8f;
                return ((ChessAttack(attacker, 1) + ChessAttack(attacker, 2)) * common, common, from.IsMagic);
            }
            bool magic = attack.kind % 2 == 0;
            int stars = attacker.Participant.SkillStars;
            bool protect = SkillMatchupsEnabled ? from.AttackKind == 4 : attack.tag == 4;
            float factor = protect ? ProtectPower[stars] : AttackPower[stars];
            return (ChessAttack(attacker, magic ? 2 : 1) * factor, factor, magic);
        }

        private float CalculateDamage(Actor attacker, Actor target, float? matchup = null, bool forecast = false)
        {
            var from = attacker.Participant.Combat;
            if (from.Attack.kind != 0 && attacker.Side == target.Side)
                return 0;
            var formula = AttackFormula(attacker);
            float incoming = ScaleChessDamage(attacker, target, formula.Power, formula.Magic,
                matchup ?? MatchupMultiplier(from, target.Participant.Combat));
            return forecast ? ExpectedAfterShields(target, incoming, formula.Magic) : incoming;
        }

        private float ScaleChessDamage(Actor attacker, Actor target, float power, bool magic, float restraint)
        {
            var from = attacker.Participant.Combat;
            var to = target.Participant.Combat;
            int resistance = magic ? 4 : 3;
            int penetration = magic ? 6 : 5;
            float defense = ChessDefense(target, resistance);
            float pierce = ChessPenetration(attacker, penetration);
            float mitigation = 100 / (100 + defense * (1 - pierce));
            // DamageInWarChess uses the integer stress-adjusted player attribute before shield absorption.
            // Leave the raw attributes available to effects that use GetPlayerAttribute instead.
            float playerAttribute = input.Kind == LegacyCareerChessEventKind.Teamfight ? from.Teamfight : from.Solo;
            if (input.OriginalDamageAttributes)
                playerAttribute = Mathf.Max(0, (int)playerAttribute);
            float attribute = 1 + playerAttribute / 100 * 0.3f;
            float roleLevel = 1;
            if (from.RoleLevel.HasValue && to.RoleLevel.HasValue)
            {
                int difference = from.RoleLevel.Value - to.RoleLevel.Value;
                roleLevel = Mathf.Clamp(1 + Mathf.Sign(difference) * Mathf.Pow(Mathf.Abs(difference), 1.4f) * 0.025f, 0.55f, 2);
            }
            float mastery = 1 + Mathf.Min(0, attacker.Participant.SkillStars - target.Participant.SkillStars) * 0.1f;
            return power * mitigation * attribute * restraint * roleLevel * mastery;
        }

        // BeRestrainCoef uses MemberSkill.type (EMMobaSkillType). Asset tags only distinguish AD/AP.
        // The ordinary attack skips the check, but can itself be countered.
        internal float MatchupMultiplier(LegacyCareerChessCombatStats from, LegacyCareerChessCombatStats to)
        {
            if (!SkillMatchupsEnabled)
                return from.Attack.kind == 0 ? 1 : LegacyLadderMultiplier(from.Attack.tag, to.Attack.tag);
            int defender = to.AttackKind;
            switch (from.AttackKind)
            {
                case 1: return defender == 3 ? 0.9f : defender is 2 or 5 ? 1.2f : 1; // Melee
                case 2: return defender == 1 ? 0.9f : defender is 3 or 5 ? 1.2f : 1; // Dart
                case 3: return defender == 2 ? 0.9f : defender is 1 or 5 ? 1.2f : 1; // RemotePoke
                default: return 1;
            }
        }

        // Preserve the tag-based calculation only for ladder encounters started under rules 0–3.
        private static float LegacyLadderMultiplier(int attacker, int defender) => attacker switch
        {
            0 => defender != 0 && defender != 4 ? .9f : 1,
            1 => defender == 2 ? .9f : defender is 0 or 3 ? 1.2f : 1,
            2 => defender == 3 ? .9f : defender is 0 or 1 ? 1.2f : 1,
            3 => defender == 1 ? .9f : defender is 0 or 2 ? 1.2f : 1,
            _ => 1
        };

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

            float maximum = actor.BaseAbility(0, level);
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
            // EMMobaWarChessManager skips the post-victory danger-zone check in QuickPass.
            if (!input.QuickPass && input.Kind != LegacyCareerChessEventKind.Teamfight && winningSide == input.AttackingSide)
                foreach (Actor actor in actors)
                    if (actor.IsAlive && actor.Side == winningSide && InDanger(actor.Location))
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
                            spirit += GankDefenseSpirit;
                        else
                            stress += GankRetreatStress;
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
