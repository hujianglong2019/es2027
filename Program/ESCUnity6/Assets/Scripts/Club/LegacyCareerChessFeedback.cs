using System;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // Presentation follows completed commands. Never run the simulation or draw
    // from its random stream to replay a step, lunge or particle burst.
    internal sealed class LegacyCareerChessFeedback
    {
        private const string Path = "PlayerCareer/Chess/Feedback/";
        internal const float Height = 1.12f;
        private readonly Transform root;
        private readonly AudioSource sound;
        private readonly Func<Vector2, float, Vector3> point;
        private readonly List<Motion> motions = new();
        private readonly List<Flight> shots = new();
        private readonly List<ParticleSystem> bursts = new();
        private LegacyCareerChessFrame previous;
        private const float ChargeSeconds = .8f;
        private float chargeRemaining;
        private Vector2Int chargeCell;
        internal bool Charging => chargeRemaining > 0;
        internal bool Striking => motions.Exists(motion => motion.StrikeTime > 0);
        private LegacyCareerChessAttack attack;
        private LegacyCareerChessTalentUse talent;
        private IReadOnlyList<Vector2Int> path;

        private sealed class Motion
        {
            internal SpriteRenderer Hero, Ring;
            internal Vector3 Home, Direction;
            internal IReadOnlyList<Vector2Int> Steps;
            internal float Elapsed, MoveTime, StrikeTime;
        }

        private sealed class Flight
        {
            internal ParticleSystem Trail;
            internal Vector3 Start, End;
            internal float Elapsed;
        }

        internal LegacyCareerChessFeedback(Transform parent, Func<Vector2, float, Vector3> point)
        {
            this.point = point;
            var holder = new GameObject("Original Chess Effects") { layer = parent.gameObject.layer };
            root = holder.transform;
            root.SetParent(parent, false);
            sound = holder.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
        }

        internal void Clear()
        {
            previous = null;
            chargeRemaining = 0;
            attack = null;
            talent = null;
            path = null;
            motions.Clear();
            shots.Clear();
            sound.Stop();
            foreach (var system in bursts)
                Remove(system);
            bursts.Clear();
        }

        private static void Remove(ParticleSystem system)
        {
            system.gameObject.SetActive(false);
            Object.Destroy(system.gameObject);
        }

        private ParticleSystem Burst(string effect, Vector3 position)
        {
            var prefab = Resources.Load<GameObject>(Path + effect);
            var instance = Object.Instantiate(prefab, root, false);
            instance.transform.position = position;
            var system = instance.GetComponent<ParticleSystem>();
            foreach (var child in instance.GetComponentsInChildren<ParticleSystem>())
            {
                var main = child.main;
                main.useUnscaledTime = true;
            }
            foreach (var renderer in instance.GetComponentsInChildren<ParticleSystemRenderer>())
                renderer.sortingOrder = 2;
            system.Play(true);
            bursts.Add(system);
            return system;
        }

        internal void Retreat() => Play("撤退", "UI_");

        // AI movement and the cast can arrive in one committed action. Walk once,
        // then start the original charge at the casting cell before showing impact.
        internal void BeginCharge(LegacyCareerChessBoard board, LegacyCareerChessFrame frame, int index,
            SpriteRenderer hero, SpriteRenderer ring)
        {
            chargeCell = frame.Pieces[index].Location;
            chargeRemaining = ChargeSeconds;
            var steps = board.LastMovePath;
            if (previous != null && previous.ActiveIndex == index && steps != null && steps != path &&
                steps.Count > 1 && steps[0] == previous.Pieces[index].Location && steps[steps.Count - 1] == chargeCell)
            {
                path = steps;
                Play("移动");
                float duration = MoveDuration(steps);
                motions.RemoveAll(motion => motion.Hero == hero);
                motions.Add(new Motion { Hero = hero, Ring = ring, Home = point(chargeCell, Height),
                    Steps = steps, MoveTime = duration });
                chargeRemaining += duration;
            }
            else
                Charge();
        }

        private void Charge()
        {
            Burst("MagicChargeBlue", point(chargeCell, .734f));
            Play("使用技能");
        }

        private static float MoveDuration(IReadOnlyList<Vector2Int> steps) =>
            steps == null ? 0 : Mathf.Min(.24f, .08f * (steps.Count - 1));

        private void Play(string cue, string prefix = "SFX_")
        {
            float volume = LegacyTitleSettingsView.EffectVolume;
            if (volume > 0)
                sound.PlayOneShot(Resources.Load<AudioClip>(Path + "Audio/" + prefix + cue), volume);
        }

        internal void Observe(LegacyCareerChessBoard board, LegacyCareerChessFrame frame,
            SpriteRenderer[] heroes, SpriteRenderer[] rings, bool skip)
        {
            if (previous != null && !skip)
            {
                bool moved = board.LastMovePath != null && board.LastMovePath != path;
                var hit = board.LastAttack != attack ? board.LastAttack : null;
                var cast = board.LastTalent != talent ? board.LastTalent : null;
                if (moved)
                    Play("移动");
                if (hit != null && hit.IsTower)
                    Launch(hit);
                if (cast != null)
                {
                    if (cast.Impacts != null)
                        foreach (var impact in cast.Impacts)
                            Impact(point(impact.TargetPosition, Height), impact.IsMagic);
                }
                else if (hit is { IsTower: false, Hit: true, DealsDamage: true })
                    Impact(point(hit.TargetPosition, Height), hit.IsMagic);

                for (int index = 0; index < frame.Pieces.Count; index++)
                {
                    var from = previous.Pieces[index];
                    var piece = frame.Pieces[index];
                    int slot = piece.Participant.Position;
                    bool walking = moved && previous.ActiveIndex == index;
                    bool striking = cast == null && hit != null && !hit.IsTower && hit.AttackerSide == piece.Side && hit.AttackerSlot == slot;
                    bool casting = cast != null && cast.Side == piece.Side && cast.Position == slot;
                    if (!piece.IsAlive || from.Location != piece.Location || walking || striking || casting)
                        motions.RemoveAll(motion => motion.Hero == heroes[index]);
                    if (piece.IsAlive && (walking || striking || casting))
                    {
                        var target = striking ? hit.TargetPosition :
                            casting && cast.Targets.Count != 0 ? cast.Targets[0] : piece.Location;
                        var home = point(piece.Location, Height);
                        var steps = walking ? board.LastMovePath : null;
                        // Displacements after moving are part of the resolved skill, not a walk.
                        if (steps != null && (steps[0] != from.Location || steps[steps.Count - 1] != piece.Location))
                            steps = null;
                        motions.Add(new Motion
                        {
                            Hero = heroes[index], Ring = rings[index], Home = home, Steps = steps,
                            MoveTime = MoveDuration(steps),
                            Direction = (point(target, Height) - home).normalized * .5f,
                            StrikeTime = striking || casting ? .5f : 0
                        });
                    }

                    if (from.IsAlive && !piece.IsAlive)
                    {
                        Burst(piece.Side == 0 ? "Die_Blue" : "Die_Red", point(piece.Location, .5f));
                        Play("死亡");
                    }
                }
                Animate(0);
            }
            previous = frame;
            attack = board.LastAttack;
            talent = board.LastTalent;
            path = board.LastMovePath;
        }

        private void Impact(Vector3 position, bool magic)
        {
            Burst("Hit", position);
            Play(magic ? "冰系魔法受击" : "光魔法受击");
        }

        private void Launch(LegacyCareerChessAttack shot)
        {
            var start = point((Vector2)shot.AttackerPosition + Vector2.one * .5f, 2.37f);
            shots.Add(new Flight
            {
                Trail = Burst(shot.AttackerSide == 0 ? "BulletBlue" : "BulletRed", start),
                Start = start, End = point(shot.TargetPosition, Height)
            });
            Play("防御塔攻击");
        }

        internal bool Animate(float seconds)
        {
            if (Charging)
            {
                bool moving = chargeRemaining > ChargeSeconds;
                chargeRemaining = Mathf.Max(0, chargeRemaining - seconds);
                if (moving && chargeRemaining <= ChargeSeconds)
                    Charge();
            }
            for (int i = shots.Count - 1; i >= 0; --i)
            {
                var shot = shots[i];
                shot.Elapsed += seconds;
                float progress = Mathf.Clamp01((shot.Elapsed - .15f) / .15f);
                shot.Trail.transform.position = Vector3.Lerp(shot.Start, shot.End, progress);
                if (progress < 1)
                    continue;
                shot.Trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                shots.RemoveAt(i);
                Burst("Hit", shot.End);
                Play("防御塔受击");
            }
            for (int i = bursts.Count - 1; i >= 0; --i)
            {
                if (bursts[i].IsAlive(true))
                    continue;
                Remove(bursts[i]);
                bursts.RemoveAt(i);
            }

            bool refresh = motions.Count != 0;
            for (int i = motions.Count - 1; i >= 0; --i)
            {
                var motion = motions[i];
                motion.Elapsed += seconds;
                float elapsed = motion.Elapsed - motion.MoveTime;
                Vector3 center = motion.Home;
                if (elapsed < 0)
                {
                    var steps = motion.Steps;
                    float cursor = motion.Elapsed / motion.MoveTime * (steps.Count - 1);
                    int start = Mathf.Min(steps.Count - 2, (int)cursor);
                    center = point(Vector2.Lerp(steps[start], steps[start + 1], cursor - start), Height);
                }
                float progress = motion.StrikeTime == 0 ? 0 :
                    Mathf.Clamp01(elapsed / motion.StrikeTime);
                motion.Hero.transform.position = center + motion.Direction * (1f - Mathf.Abs(2f * progress - 1f));
                motion.Ring.transform.position = center - Vector3.up * (Height - .029f);
                if (elapsed >= motion.StrikeTime)
                    motions.RemoveAt(i);
            }
            return refresh;
        }
    }
}
