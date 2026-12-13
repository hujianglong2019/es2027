using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        private const float TowerRange = 2.5f;
        private const float TowerSpeed = 100;
        private const float TowerPower = 100;
        private Actor towerTarget;
        private float towerAction = MaximumAction;

        private void UpdateTower(float deltaSeconds)
        {
            if (!CanFight || !terrain.TowerOrigin.HasValue)
                return;

            Vector2Int tower = terrain.TowerOrigin.Value;
            Vector2 center = (Vector2)tower + Vector2.one * 0.5f;
            if (towerTarget == null || !towerTarget.IsAlive
                || ((Vector2)towerTarget.Location - center).sqrMagnitude > TowerRange * TowerRange)
            {
                towerTarget = null;
                float limit = TowerRange * TowerRange;
                foreach (Actor actor in actors)
                {
                    if (!actor.IsAlive || actor.Side != input.AttackingSide)
                        continue;
                    float distance = ((Vector2)actor.Location - center).sqrMagnitude;
                    if (distance > limit || (towerTarget != null && distance == limit))
                        continue;
                    limit = distance;
                    towerTarget = actor;
                }
            }

            if (towerAction < MaximumAction)
            {
                towerAction += deltaSeconds * TowerSpeed;
                return;
            }
            if (towerTarget == null)
                return;

            // Original tower firing suspends the queue during its animation. Only the damage and ready gauge survive it.
            towerAction = 0;
            float defense = Mathf.Max(0,
                TalentAdjustedAbility(towerTarget, 3, towerTarget.Participant.Combat.Ability(3, towerTarget.Level)));
            float damage = DamageAfterTalentShields(towerTarget, TowerPower * (100 / (100 + defense)), false);
            bool killed = ApplyDamage(null, towerTarget, damage);
            LastAttack = new LegacyCareerChessAttack(1 - input.AttackingSide, -1, tower, towerTarget.Side,
                towerTarget.Participant.Position, towerTarget.Location, 0, damage, killed);
            CheckForOutcome();
        }

        private bool InDanger(Actor actor, Vector2Int cell)
        {
            bool safeArea = actor.Side == 1 ? cell.x < 2 : cell.x >= terrain.Width - 2;
            if (safeArea)
                return true;
            if (!terrain.TowerOrigin.HasValue)
                return false;
            Vector2 center = (Vector2)terrain.TowerOrigin.Value + Vector2.one * 0.5f;
            return cell.y < Mathf.FloorToInt(center.y + TowerRange)
                && ((Vector2)cell - center).sqrMagnitude <= TowerRange * TowerRange;
        }
    }
}
