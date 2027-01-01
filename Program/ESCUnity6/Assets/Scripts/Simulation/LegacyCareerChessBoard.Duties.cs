using System;
using System.Linq;
using UnityEngine;
using Duty = ESportsClub.Simulation.LegacyCareerChessDuty;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        // EMMobaWarChessRoleAI.AutoAction. A decision consumes exactly one turn. Moving and then
        // attacking remains a single recorded Automatic command and does not spend an extra clock tick.
        private bool TakeDutyTurn(Actor actor)
        {
            int side = actor.Side;
            if (!HasSurvivors(1 - side))
            {
                MoveAutoAway(actor);
                return IsComplete || EndTurn();
            }

            bool canMove = actor.MoveRemaining > 0 && !actor.TalentMoveLocked;
            bool defending = false;
            int direction = side == 0 ? 1 : -1;
            Vector2Int behind = actor.Location - new Vector2Int(direction, 0);
            if (canMove && input.Kind != LegacyCareerChessEventKind.Teamfight)
            {
                if (side == input.AttackingSide)
                {
                    if (actors.TrueForAll(other => !other.IsAlive || other.Side == side || InDanger(other.Location)))
                    {
                        if (TryFinishingBlow(actor))
                            return true;
                        actor.WantsRetreat = true;
                        // Automatic ladder still fields member 0, but has no controller who can
                        // answer the retreat prompt. Only a living manually controlled ally can veto.
                        bool userPresent = actors.Exists(other =>
                            other.IsAlive && other.Side == side && other.Participant.IsManual);
                        if (!userPresent && actors.TrueForAll(other =>
                                !other.IsAlive || other.Side != side || other.WantsRetreat) && TryRetreat(side))
                            return true;
                        return Withdraw(actor);
                    }
                }
                else
                {
                    int balance = 0;
                    foreach (var other in actors)
                        if (other.IsAlive)
                            balance += other.Side == side ? 1 : -1;
                    defending = balance <= 0;
                    if (defending && Occupant(behind) == null)
                        return Withdraw(actor);
                }
            }

            var duty = actor.Participant.Duty;
            if (canMove && !defending && duty is Duty.Front or Duty.Support && TryProtect(actor))
                return true;
            if (canMove && !defending && duty == Duty.Back)
            {
                var adjacent = LowestHealth(actor, target => (target.Location - actor.Location).sqrMagnitude == 1);
                if (adjacent != null)
                {
                    if (TryFinishingBlow(actor))
                        return true;
                    if (TryMove(behind))
                        return IsComplete || UseAvailableAttack(actor, false) || EndTurn();
                    if (TryAttack(adjacent.Location))
                        return true;
                }
            }

            if (duty == Duty.Strike)
            {
                var withinReach = LowestHealth(actor, target => target.Participant.Duty == Duty.Back &&
                    CanTarget(actor, target, actor.Location));
                if (withinReach != null)
                    return TryAttack(withinReach.Location);
                if (canMove && !defending)
                {
                    var prey = LowestHealth(actor, target => target.Participant.Duty == Duty.Back &&
                        (target.Location - actor.Location).sqrMagnitude <= 25);
                    if (prey != null && Pursue(actor, prey))
                        return true;
                }
            }
            if (UseAvailableAttack(actor, true))
                return true;
            if (!canMove || defending)
                return EndTurn();

            if (duty == Duty.Disturb)
            {
                // Only combatants in range from an actual same-row tile count. Original empty tiles
                // sometimes returned null entries which could be sorted as if they were opponents.
                var cells = GetLegalMoves().Where(cell => cell.y == actor.Location.y).ToArray();
                var reachable = LowestHealth(actor, enemy => cells.Any(cell => CanTarget(actor, enemy, cell)));
                if (reachable != null && Pursue(actor, reachable))
                    return true;
            }

            var priority = ChooseOpponent(actor, _ => true, true);
            if (priority != null && Pursue(actor, priority))
                return true;
            // An occupied chokepoint can block the first target. A legal firing square may still exist.
            MoveAutoToward(actor);
            return IsComplete || UseAvailableAttack(actor, false) || EndTurn();
        }

        private bool Withdraw(Actor actor)
        {
            var edge = new Vector2Int(actor.Side == 0 ? 0 : terrain.Width - 1, actor.Location.y);
            if (terrain.CanEnter(edge) && actor.Location != edge)
                FollowAutoRoute(actor, FindOriginalPath(actor, edge, true));
            return IsComplete || UseAvailableAttack(actor, false) || EndTurn();
        }

        private bool Pursue(Actor actor, Actor goal)
        {
            if (CanTarget(actor, goal, actor.Location))
                return TryAttack(goal.Location);
            var path = FindOriginalPath(actor, goal.Location, true);
            if (path.Length < 2)
                return false;
            var start = actor.Location;
            FollowAutoRoute(actor, path);
            return IsComplete || (actor.Location != start && (UseAvailableAttack(actor, false) || EndTurn()));
        }

        private bool TryProtect(Actor actor)
        {
            int side = actor.Side;
            bool support = actor.Participant.Duty == Duty.Support;
            bool backRow = actors.Exists(other => other.IsAlive && other.Side == side && other.Participant.Duty == Duty.Back);
            if (!support && !backRow)
                return false;
            // The original front sorts intruders by distance. Support keeps GetMenace's
            // home-edge order, intercepting the enemy who has pushed in the farthest.
            var threat = Penetration(actor, _ => true, nearest: !support || !input.GuardPriorities);
            if (threat != null)
                return Pursue(actor, threat);
            if (!backRow)
                return false;
            var allies = actors.Where(other => other.Side == side && other.IsAlive && other.Participant.Duty == Duty.Back);
            if (support && allies.Any(other => other.Location.y == actor.Location.y &&
                    Math.Abs(other.Location.x - actor.Location.x) == 1))
                return false;
            foreach (var ally in allies.OrderBy(other => (other.Location - actor.Location).sqrMagnitude))
            {
                int direction = support ? (ally.Location.x <= actor.Location.x ? 1 : -1) : side == 0 ? 1 : -1;
                Vector2Int next = ally.Location + new Vector2Int(direction, 0);
                if (!support)
                {
                    var enemy = Occupant(next + new Vector2Int(direction, 0));
                    if (enemy == null || enemy.Side == side)
                        continue;
                    // With the guard square already occupied, engage the attacker two tiles
                    // in front of our backliner instead of switching to a low-health target.
                    if (input.GuardPriorities && Occupant(next) != null)
                        return Pursue(actor, enemy);
                }
                if (!terrain.CanEnter(next) || Occupant(next) != null)
                    continue;
                var path = FindOriginalPath(actor, next);
                if (path.Length < 2)
                    continue;
                var from = actor.Location;
                FollowAutoRoute(actor, path);
                if (IsComplete || (actor.Location != from && (UseAvailableAttack(actor, support) || EndTurn())))
                    return true;
            }
            return false;
        }

        private Actor LowestHealth(Actor actor, Func<Actor, bool> allowed)
        {
            Actor best = null;
            foreach (var other in actors)
            {
                if (!other.IsAlive || other.Side == actor.Side || !allowed(other))
                    continue;
                if (best == null || other.Health < best.Health || (other.Health == best.Health &&
                    best.Participant.Duty == Duty.Back && other.Participant.Duty != Duty.Back))
                    best = other;
            }
            return best;
        }

        // GetMenace uses the foremost living frontliner. Both sides measure depth from their own edge.
        private Actor Penetration(Actor actor, Func<Actor, bool> allowed, bool nearest)
        {
            int depth = -1;
            int X(Actor other) => actor.Side == 0 ? other.Location.x : terrain.Width - 1 - other.Location.x;
            foreach (var ally in actors)
                if (ally.Side == actor.Side && ally.IsAlive && ally.Participant.Duty == Duty.Front)
                    depth = Math.Max(depth, X(ally));
            Actor best = null;
            int priority = int.MaxValue;
            foreach (var enemy in actors)
            {
                if (!enemy.IsAlive || enemy.Side == actor.Side || X(enemy) >= depth || !allowed(enemy))
                    continue;
                int score = nearest ? (enemy.Location - actor.Location).sqrMagnitude : X(enemy);
                if (score < priority)
                {
                    priority = score;
                    best = enemy;
                }
            }
            return best;
        }

        private Actor ChooseOpponent(Actor actor, Func<Actor, bool> allowed, bool tactical)
        {
            if (tactical)
            {
                var menace = Penetration(actor, allowed, false);
                if (menace != null)
                    return menace;
                int front = actor.Location.x;
                foreach (var ally in actors)
                    if (ally.Side == actor.Side && ally.IsAlive)
                        front = actor.Side == 0 ? Math.Max(front, ally.Location.x) : Math.Min(front, ally.Location.x);
                foreach (var enemy in actors)
                    if (enemy.Side != actor.Side && enemy.IsAlive && enemy.Location.x == front && allowed(enemy))
                        return enemy;
            }
            return LowestHealth(actor, allowed);
        }

        private bool UseAvailableAttack(Actor actor, bool tactical)
        {
            if (TryTalent(actor.Participant.TalentId, out var talent) && HasTalentBudget(actor, talent))
            {
                Actor target = talent.Target is TalentTarget.Enemy or TalentTarget.EnemyArea or TalentTarget.AllEnemies ||
                    input.OriginalAutoTargets && talent.Target == TalentTarget.Any
                    ? ChooseOpponent(actor, enemy => CanTalentTarget(actor, enemy, actor.Location, talent), tactical)
                    : FindAutoTalentTarget(actor, actor.Location);
                if (target != null && TryUseTalent(target.Location))
                    return true;
            }
            var ordinary = ChooseOpponent(actor, enemy => CanTarget(actor, enemy, actor.Location), tactical);
            return ordinary != null && TryAttack(ordinary.Location);
        }

        private bool TryFinishingBlow(Actor actor)
        {
            // AutoAction checks the same victim for both attacks before withdrawing. Neither
            // forecast may spend spirit, trigger passives, consume a shield or roll hit chance.
            if (!input.PredictShields)
                return TryLegacyFinishingBlow(actor);

            Actor target = FindAutoTalentTarget(actor, actor.Location);
            if (target != null && target.Side != actor.Side &&
                TryTalent(actor.Participant.TalentId, out var talent))
            {
                if (ExpectedTalentDamage(actor, target, talent) >= target.Health)
                    return TryUseTalent(target.Location);
            }
            else
                target = LowestHealth(actor, enemy => CanTarget(actor, enemy, actor.Location));

            return target != null && CanTarget(actor, target, actor.Location) &&
                CalculateDamage(actor, target, forecast: true) >= target.Health &&
                TryAttack(target.Location);
        }

        private float ExpectedTalentDamage(Actor actor, Actor target, Talent talent)
        {
            if (talent.Relation == null)
            {
                if (talent.DamageFactor == 0)
                    return 0;
                int score = HeroRoleScore(actor.Participant.HeroId, (int)talent.Role);
                bool magic = actor.Participant.Combat.IsMagic;
                float power = TalentPower(TalentAttack(actor), talent, score);
                return ExpectedAfterShields(target, ScaleChessDamage(actor, target, power, magic, 1), magic);
            }

            // ExpectDamageOnTarget counts direct damage only. Death riders require a real kill.
            float physical = 0, magical = 0;
            foreach (var effect in talent.Relation.effects)
            {
                if (effect.kind != 0)
                    continue;
                bool magic = IsMagicDamage(actor, effect);
                float damage = ScaleChessDamage(actor, target, RelationValue(actor, effect.value), magic, 1);
                if (magic)
                    magical += damage;
                else
                    physical += damage;
            }
            return ExpectedAfterShields(target, physical, false) + ExpectedAfterShields(target, magical, true);
        }

        private bool TryLegacyFinishingBlow(Actor actor)
        {
            var target = FindAutoTalentTarget(actor, actor.Location);
            if (target != null && target.Side != actor.Side && TryTalent(actor.Participant.TalentId, out var talent)
                && talent.Relation == null && talent.DamageFactor != 0)
            {
                int score = HeroRoleScore(actor.Participant.HeroId, (int)talent.Role);
                float estimate = ScaleChessDamage(actor, target, TalentPower(TalentAttack(actor), talent, score),
                    actor.Participant.Combat.IsMagic, 1);
                if (estimate >= target.Health)
                    return TryUseTalent(target.Location);
            }
            target = LowestHealth(actor, enemy => CanTarget(actor, enemy, actor.Location));
            return target != null && CalculateDamage(actor, target) >= target.Health && TryAttack(target.Location);
        }
    }
}
