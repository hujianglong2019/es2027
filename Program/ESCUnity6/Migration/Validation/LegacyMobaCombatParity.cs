using System;
using System.Collections.Generic;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;

internal static class LegacyMobaCombatParity
{
    private static readonly FieldInfo MonsterInitialized =
        typeof(MobaCoreMonster).GetField("_isInit", BindingFlags.Instance | BindingFlags.NonPublic);

    private static int assertions;

    private static void Main()
    {
        CheckActor();
        CheckTowers();
        CheckMonsters();
        Console.WriteLine($"Validated {assertions} assertions against the original actor, tower and monster functions.");
    }

    private static void CheckActor()
    {
        foreach (bool targetIsPlayer in new[] { false, true })
        {
            MobaCoreActor target = targetIsPlayer ? new MobaCorePlayer() : new MobaCoreActor();
            target._hp = 100;
            target._atk = 2;
            target.ResetHp();
            var port = new LegacyMobaCombatActor(100, 2, targetIsPlayer);
            var originalAttackers = new MobaCoreActor[] { new MobaCorePlayer(), new MobaCoreActor(), new MobaCorePlayer(), null };
            var portAttackers = new[] { new LegacyMobaCombatActor(1, 1, true), new LegacyMobaCombatActor(1, 1),
                new LegacyMobaCombatActor(1, 1, true), null };
            int originalEvents = 0;
            int portEvents = 0;
            target.OnDamage += actor => originalEvents = originalEvents * 2 + 1;
            target.OnDestoryed += actor => originalEvents *= 2;
            port.Damaged += actor => { Equal(actor, port, "damage callback actor"); portEvents = portEvents * 2 + 1; };
            port.Destroyed += actor => { Equal(actor, port, "destroy callback actor"); portEvents *= 2; };

            foreach (var hit in new[] { (0, -0f), (1, 7f), (2, 5f), (0, 10f), (3, -10f), (2, 150f), (0, 3f), (1, -5f) })
            {
                Float(port.ReceiveDamage(portAttackers[hit.Item1], hit.Item2),
                    target.Damage(originalAttackers[hit.Item1], hit.Item2), "damage return");
                Float(port.CurrentHealth, target.CurrentHp, "actor health");
                Float(port.DamageTaken, target.SufferDamage, "actor damage received");
                Float(port.GetDps(), target.GetDPS(), "actor DPS");
                Equal(port.IsDead, target.IsDead(), "actor dead");
                Equal(portEvents, originalEvents, "actor event order");
                Equal(port.DamageByPlayer.Count, target._attacksDamage.Count, "assist count");
                for (int i = 0; i < originalAttackers.Length - 1; i++)
                {
                    Float(portAttackers[i].DamageDealt, originalAttackers[i].OutPut, "actor damage output");
                    bool originalHasDamage = target._attacksDamage.TryGetValue(originalAttackers[i], out float originalDamage);
                    bool hasDamage = port.DamageByPlayer.TryGetValue(portAttackers[i], out float damage);
                    Equal(hasDamage, originalHasDamage, "assist list");
                    if (hasDamage)
                        Float(damage, originalDamage, "assist damage");
                }
            }

            port.ResetHealth();
            target.ResetHp();
            Float(port.CurrentHealth, target.CurrentHp, "reset health");
            Float(port.DamageTaken, target.SufferDamage, "reset keeps lifetime damage received");
            Equal(port.DamageByPlayer.Count, target._attacksDamage.Count, "reset assist list");
        }
    }

    private static void CheckTowers()
    {
        foreach (MobaCoreTowerType type in Enum.GetValues(typeof(MobaCoreTowerType)))
        {
            foreach (int side in new[] { 0, 1 })
            {
                var game = new MobaCoreGame();
                var original = new MobaCoreTower();
                original.Init(game, side, type);
                var port = new LegacyMobaTowerCombat((LegacyMobaTowerType)type, side,
                    tower => game._teams[tower.Side].InCombat,
                    tower => game._teams[tower.Side]._players.Count > 0);
                Equal(port.Lane.ToString(), original._lane.ToString(), "tower combat lane");
                Equal(port.Position, (original._posX, original._posY), "tower position");
                Float(port.CurrentHealth, original.CurrentHp, "tower initial health");
                Float(port.GetAttack(), original.GetATK(), "tower initial attack");
            }
        }

        CheckTowerDamage(MobaCoreTowerType.OuterTowerTop);
        CheckTowerDamage(MobaCoreTowerType.Nexus);
        CheckTowerTick();
    }

    private static void CheckTowerDamage(MobaCoreTowerType type)
    {
        var game = new MobaCoreGame();
        var original = new MobaCoreTower();
        original.Init(game, 0, type);
        var port = new LegacyMobaTowerCombat((LegacyMobaTowerType)type, 0, tower => game._teams[0].InCombat,
            tower => game._teams[0]._players.Count > 0);
        var hero = new MobaCorePlayer { _side = 1 };
        var minion = new MobaCoreActor { _side = 1 };
        var portHero = new LegacyMobaCombatActor(100, 0, true);
        var portMinion = new LegacyMobaCombatActor(100, 0);
        string originalEvents = "";
        string portEvents = "";
        original.OnDamage += actor => originalEvents += "D";
        original.OnDestoryed += actor => originalEvents += "X";
        MobaGame.Instance.EventController.TowerDestroyed = tower => originalEvents += "K";
        port.Damaged += actor => portEvents += "D";
        port.Destroyed += actor => portEvents += "X";
        port.Killed += attacker =>
        {
            Equal(attacker, portMinion, "last blow");
            portEvents += "K";
        };

        foreach (var hit in new[] { (false, true, true, 100f), (true, true, true, 9000f),
            (true, false, true, 9000f), (true, false, false, 100f), (false, false, false, 9000f),
            (false, false, false, 1f) })
        {
            game._teams[0].InCombat = hit.Item1;
            game._teams[0]._players.Clear();
            if (hit.Item2)
                game._teams[0]._players.Add(new MobaCorePlayer { _posX = original._posX, _posY = original._posY });

            Float(port.ReceiveDamage(hit.Item3 ? portHero : portMinion, hit.Item4),
                original.Damage(hit.Item3 ? hero : minion, hit.Item4), "tower applied damage");
            Float(port.CurrentHealth, original.CurrentHp, "tower damage / protection");
            Equal(portEvents, originalEvents, "tower damage and kill events");
            Equal(port.LastAttackingPlayer == portHero, original._lastAttacker == hero, "tower last attacker");
        }
    }

    private static void CheckTowerTick()
    {
        var game = new MobaCoreGame();
        var original = new MobaCoreTower();
        original.Init(game, 0, MobaCoreTowerType.OuterTowerTop);
        var port = new LegacyMobaTowerCombat(LegacyMobaTowerType.OuterTowerTop, 0, tower => false, tower => false);
        var first = new MobaCorePlayer { _posX = original._posX, _posY = original._posY, CurrentHp = 100 };
        var busy = new MobaCorePlayer { _posX = original._posX, _posY = original._posY, CurrentHp = 100, mobaEvent = new object() };
        var originalWave = new MobaCoreCreepWave { CurrentHp = 1000 };
        game._teams[1]._players.Add(first);
        game._teams[1]._players.Add(busy);
        game._map._creepManager.Wave = originalWave;
        var portFirst = new LegacyMobaCombatActor(100, 0, true);
        var portBusy = new BusyActor();
        var portWave = new LegacyMobaCombatActor(1000, 0);
        var actors = new[] { portFirst, portBusy };

        original.Tick(0);
        port.Tick(actors, () =>
        {
            Float(portFirst.CurrentHealth, first.CurrentHp, "creep lookup follows hero damage");
            return portWave;
        });
        Float(portFirst.CurrentHealth, first.CurrentHp, "tower damages attacker");
        Float(portBusy.CurrentHealth, busy.CurrentHp, "tower skips hero in event");
        Float(portWave.CurrentHealth, originalWave.CurrentHp, "tower deals full damage to wave");

        original.CurrentHp = 0;
        port.CurrentHealth = 0;
        original.Tick(1);
        port.Tick(actors, () => throw new InvalidOperationException("Dead towers may not look up waves."));
        Float(portFirst.CurrentHealth, first.CurrentHp, "dead tower skips attack");
        Float(portWave.CurrentHealth, originalWave.CurrentHp, "dead tower skips enemy wave");
    }

    private static void CheckMonsters()
    {
        foreach (MobaCoreMonsterType type in Enum.GetValues(typeof(MobaCoreMonsterType)))
        {
            foreach (int level in new[] { 0, 3, 50 })
            {
                var game = new MobaCoreGame();
                var original = new MobaCoreMonster();
                original.Init(game, type, 1, level);
                var port = new LegacyMobaMonsterCombat((LegacyMobaMonsterType)type, 1, level);
                var hero = new MobaCorePlayer { _hp = 100, _posX = original._posX, _posY = original._posY };
                hero.ResetHp();
                var portHero = new LegacyMobaCombatActor(100, 0, true);
                game._teams[0]._players.Add(hero);
                var targets = new List<LegacyMobaCombatActor> { portHero };
                int originalDeaths = 0;
                int portKills = 0;
                original.OnDestoryed += actor => originalDeaths++;
                port.Killed += attacker =>
                {
                    Equal(attacker, portHero, "monster kill attacker");
                    Equal(port.RespawnCountdown, MobaCoreMonster.sCfgMobaCoreMonster[type].respawnTime,
                        "monster kill event follows its respawn timer");
                    portKills++;
                };

                Equal(port.Position, (original._posX, original._posY), "monster initial position");
                Equal(port.DamageByPlayer.Count, original._attacksDamage.Count, "monster initial assist list");
                Float(port.ReceiveDamage(portHero, 100), original.Damage(hero, 100), "monster pre-spawn immunity");

                void CompareState()
                {
                    Float(port.CurrentHealth, original.CurrentHp, "monster health");
                    Float(port.MaximumHealth, original.MaxHp(), "monster max health");
                    Float(port.GetAttack(), original.GetATK(), "monster attack");
                    Float(portHero.CurrentHealth, hero.CurrentHp, "monster attack target health");
                    Equal(port.HasSpawned, (bool)MonsterInitialized.GetValue(original), "monster initialized");
                    Equal(port.InCombat, original.bCombat, "monster combat state");
                    Equal(port.RespawnCountdown, original._respawnTimeCountdown, "monster respawn countdown");
                    Equal(portKills, originalDeaths, "monster kill count");
                }

                void Tick(int time)
                {
                    game.RealTime = time;
                    original.Tick(time / game._perTickTime);
                    port.Tick(time, game._perTickTime, () => targets);
                    CompareState();
                }

                void Damage(float amount)
                {
                    Float(port.ReceiveDamage(portHero, amount), original.Damage(hero, amount), "monster applied damage");
                    CompareState();
                }

                int initial = MobaCoreMonster.sCfgMobaCoreMonster[type].initialTime;
                Tick(initial - 1);
                Tick(initial);
                Damage(175.25f);
                Tick(initial + 3);
                game._teams[0]._players.Clear();
                targets.Clear();
                Tick(initial + 6);
                Tick(initial + 9);
                Damage(100000);
                Damage(3);
                int respawnTicks = MobaCoreMonster.sCfgMobaCoreMonster[type].respawnTime / game._perTickTime + 1;
                for (int tick = 0; tick < respawnTicks; tick++)
                    Tick(initial + 12 + tick * game._perTickTime);
            }
        }

        foreach (bool fight in new[] { false, true })
        {
            var game = new MobaCoreGame();
            var original = new MobaCoreMonster();
            original.Init(game, MobaCoreMonsterType.RiftHerald, 0, 0);
            var port = new LegacyMobaMonsterCombat(LegacyMobaMonsterType.RiftHerald, 0, 0);
            original.CurrentHp = port.CurrentHealth = 100;
            var target = new MobaCorePlayer { _posX = original._posX, _posY = original._posY, CurrentHp = 10 };
            var portTarget = new LegacyMobaCombatActor(10, 0, true);
            game._teams[0]._players.Add(target);
            if (fight)
            {
                original.Damage(target, 1);
                port.ReceiveDamage(portTarget, 1);
            }

            foreach (int time in new[] { 1184, 1185, 1194, 1195 })
            {
                game.RealTime = time;
                original.Tick(time / game._perTickTime);
                port.Tick(time, game._perTickTime, () => new[] { portTarget });
                Float(port.CurrentHealth, original.CurrentHp, "Herald disappears at original boundary");
            }
        }
    }

    private static void Float(float port, float original, string field) =>
        Equal(BitConverter.SingleToInt32Bits(port), BitConverter.SingleToInt32Bits(original), field);

    private static void Equal<T>(T port, T original, string field)
    {
        if (!EqualityComparer<T>.Default.Equals(port, original))
            throw new InvalidOperationException($"{field}: original {original}, port {port}.");

        assertions++;
    }

    private sealed class BusyActor : LegacyMobaCombatActor
    {
        public BusyActor() : base(100, 0, true) { }

        public override bool IsInMobaEvent => true;
    }
}

namespace UnityEngine
{
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x;
        public float y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public bool Equals(Vector2 other) => x == other.x && y == other.y;
        public override bool Equals(object value) => value is Vector2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static bool operator ==(Vector2 left, Vector2 right) => left.Equals(right);
        public static bool operator !=(Vector2 left, Vector2 right) => !left.Equals(right);
    }
}

public sealed class MobaCorePlayer : MobaCoreActor
{
    public object mobaEvent;

    public void AddGoldHave(float value) { }
    public void AddExprience(float value) { }
    public void AddBuffer(MobaCoreMonsterType type, MobaCoreMonsterBuffer buffer) { }
    public float GetFarmAdd(List<MobaCorePlayer> players) => 0;
}

public sealed class MobaCoreCreepWave : MobaCoreActor { }

public sealed class MobaCoreGame
{
    internal int _perTickTime = 3;
    internal MobaCoreTeam[] _teams = { new MobaCoreTeam(), new MobaCoreTeam() };
    internal MobaCoreMap _map;
    internal int RealTime;

    public MobaCoreGame() => _map = new MobaCoreMap(_teams);
}

internal sealed class MobaCoreTeam
{
    internal readonly TeamStats _statistics = new TeamStats();
    internal readonly List<MobaCorePlayer> _players = new List<MobaCorePlayer>();
    internal bool InCombat;

    internal MobaEventController.EventType InEvent() =>
        InCombat ? MobaEventController.EventType.Combat : MobaEventController.EventType.None;

    internal sealed class TeamStats
    {
        internal int _towers;
        internal int _dragons;
    }
}

internal sealed class MobaCoreMap
{
    private readonly MobaCoreTeam[] teams;
    internal readonly CreepManager _creepManager = new CreepManager();

    internal MobaCoreMap(MobaCoreTeam[] teams) => this.teams = teams;

    internal List<MobaCorePlayer> GetAroundPlayers(Vector2 point, int range, int side) =>
        teams[side]._players.FindAll(player => player.Position == point);

    internal void UpdateAStarMap() { }

    internal sealed class CreepManager
    {
        internal MobaCoreCreepWave Wave;

        internal MobaCoreCreepWave FindCreepWaveToAttack(int side, MobaCoreLane lane, Vector2 point, int distance) => Wave;
    }
}

internal sealed class MobaGame
{
    internal static readonly MobaGame Instance = new MobaGame();

    internal readonly MobaEventController EventController = new MobaEventController();
}

internal sealed class MobaEventController
{
    internal enum EventType { None, Combat }

    internal Action<MobaCoreTower> TowerDestroyed;

    internal void OnTowerDestory(MobaCoreTower tower) => TowerDestroyed?.Invoke(tower);
}
