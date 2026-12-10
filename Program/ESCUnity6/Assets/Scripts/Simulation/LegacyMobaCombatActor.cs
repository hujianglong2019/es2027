using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ESportsClub.Simulation
{
    public class LegacyMobaCombatActor
    {
        private Dictionary<LegacyMobaCombatActor, float> damageByPlayer;

        public float MaximumHealth { get; protected set; }
        public float CurrentHealth { get; set; }
        public float Attack { get; protected set; }
        public float DamageTaken { get; private set; }
        public float DamageDealt { get; private set; }
        public IReadOnlyDictionary<LegacyMobaCombatActor, float> DamageByPlayer { get; private set; }
        public bool IsDead => CurrentHealth <= 0;
        public bool IsPlayer { get; }
        public virtual bool IsInMobaEvent => false;

        public event Action<LegacyMobaCombatActor> Damaged;
        public event Action<LegacyMobaCombatActor> Destroyed;

        public LegacyMobaCombatActor(float maximumHealth, float attack, bool isPlayer = false)
        {
            MaximumHealth = maximumHealth;
            Attack = attack;
            IsPlayer = isPlayer;
            ResetHealth();
        }

        public void ResetHealth()
        {
            CurrentHealth = MaximumHealth;
            damageByPlayer = new Dictionary<LegacyMobaCombatActor, float>();
            DamageByPlayer = new ReadOnlyDictionary<LegacyMobaCombatActor, float>(damageByPlayer);
        }

        public virtual float ReceiveDamage(LegacyMobaCombatActor attacker, float damage)
        {
            CurrentHealth -= damage;

            if (attacker?.IsPlayer == true)
            {
                if (IsPlayer)
                {
                    // The original records the full incoming amount, including overkill.
                    DamageTaken += damage;
                    attacker.DamageDealt += damage;
                }

                damageByPlayer[attacker] = damageByPlayer.TryGetValue(attacker, out float previousDamage)
                    ? previousDamage + damage
                    : damage;
            }

            if (CurrentHealth <= 0)
            {
                CurrentHealth = 0;
                Destroyed?.Invoke(this);
            }
            else
            {
                Damaged?.Invoke(this);
            }

            return damage;
        }

        public virtual float GetAttack() => Attack;

        public virtual float GetDps() => CurrentHealth * GetAttack();

        internal void RecordEncounterDamage(float dealt, float taken)
        {
            DamageDealt += dealt;
            DamageTaken += taken;
        }
    }
}
