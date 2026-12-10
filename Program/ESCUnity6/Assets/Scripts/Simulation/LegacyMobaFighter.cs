using System;
using UnityEngine;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

namespace ESportsClub.Simulation
{
    public abstract class LegacyMobaFighter : LegacyMobaBattlefieldPlayer
    {
        private static readonly int[] RespawnSeconds = { 10, 13, 16, 19, 22, 25, 34, 44, 55, 67, 80, 95, 111, 128, 146, 165, 186, 208 };

        protected LegacyMobaFighter(int side, Starter starter, float health, float attack)
            : base(side, starter, health, attack)
        {
        }

        public abstract int ChampionLevel { get; }
        public abstract float ExperienceToNextLevel { get; }
        public abstract bool InLatePhase { get; }
        public abstract float MinimumCombatHealthFraction { get; }
        public abstract bool HasLaneTask(LegacyMobaLane lane);

        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public int ConsecutiveAttacks { get; private set; }
        public LegacyMobaScheduledEvent ScheduledEvent { get; private set; }
        public LegacyMobaTeamFight AmbientFight { get; private set; }
        public bool IsScheduledBattleReady { get; private set; }
        public override bool IsInMobaEvent => ScheduledEvent != null;
        public override bool IsInTeamFight => AmbientFight != null;

        public event Action<LegacyMobaFighter, LegacyMobaFighter> KilledPlayer;

        public void SetScheduledEvent(LegacyMobaScheduledEvent encounter)
        {
            if (ScheduledEvent == encounter)
                return;
            ScheduledEvent = encounter;
            IsScheduledBattleReady = false;
        }

        // MPlayerDead starts the timer on the first dead behavior update.
        public int GetRespawnDelayTicks(int gameSeconds) =>
            gameSeconds <= 1 ? 0 : RespawnSeconds[ChampionLevel - 1] / LegacyMobaMatchClock.SecondsPerTick;

        public void LeaveAmbientFight() => SetAmbientFight(null);

        internal void SetAmbientFight(LegacyMobaTeamFight fight)
        {
            if (AmbientFight == fight)
                return;
            AmbientFight = fight;
            OnAmbientFightChanged(fight);
        }

        protected virtual void OnAmbientFightChanged(LegacyMobaTeamFight fight)
        {
        }

        internal void StartScheduledBattle(LegacyMobaScheduledEvent encounter)
        {
            SetScheduledEvent(encounter);
            IsScheduledBattleReady = true;
        }

        internal void RecordAttack() => ConsecutiveAttacks++;

        public void ResetAttackChain() => ConsecutiveAttacks = 0;

        internal void RecordCareerEncounter(LegacyCareerChessParticipantResult result)
        {
            Kills += result.Kills;
            Assists += result.Assists;
            if (!result.IsAlive)
            {
                Deaths++;
                LeaveAmbientFight();
            }
            RecordEncounterDamage(result.DamageDealt, result.DamageTaken);
        }

        public override float ReceiveDamage(LegacyMobaCombatActor attacker, float damage)
        {
            if (IsDead)
                return 0f;

            if (!IsScheduledBattleReady)
            {
                damage = Mathf.Max(0f, damage >= CurrentHealth ? CurrentHealth - 1f : damage);
                if (InLatePhase)
                {
                    float minimum = MaximumHealth * MinimumCombatHealthFraction;
                    if (CurrentHealth - damage < minimum)
                        CurrentHealth = minimum + damage;
                }
            }

            base.ReceiveDamage(attacker, damage);
            if (!IsDead)
                return damage;

            if (attacker is LegacyMobaFighter killer)
            {
                killer.Kills++;
                killer.KilledPlayer?.Invoke(killer, this);
                foreach (LegacyMobaCombatActor contributor in DamageByPlayer.Keys)
                    if (contributor is LegacyMobaFighter assistant && assistant != killer)
                        assistant.Assists++;
            }

            Deaths++;
            return damage;
        }
    }
}
