using System;
using System.Collections.Generic;
using System.Reflection;
using ESportsClub.Simulation;

internal static class LegacyMobaCreepParity
{
    private static readonly FieldInfo CreepMembers =
        typeof(MobaCoreCreepWave).GetField("_creeps", BindingFlags.NonPublic | BindingFlags.Instance);

    private static int checks;

    private static void Main()
    {
        foreach (MobaCoreCreepType originalType in Enum.GetValues(typeof(MobaCoreCreepType)))
        {
            var type = (LegacyMobaCreepType)(int)originalType;
            Equal(type.ToString(), originalType.ToString(), "minion type");

            foreach (int time in new[] { -1, 0, 1, 74, 75, 89, 90, 91, 104, 105, 106, 179, 180, 181, 3600, 7200 })
            {
                foreach (int wave in new[] { 0, 1, 3, 500 })
                {
                    var original = new MobaCoreCreep(originalType);
                    original.Init(time, wave);
                    var port = LegacyMobaCreepRules.GetMinionStats(type, time);
                    Compare(port.Health, original.MaxHp(), "minion health");
                    Compare(port.Attack, original.GetATK(), "minion attack");
                    Compare(port.Gold, original._glod, "minion gold");
                    Compare(port.Experience, original._exp, "minion experience");
                }
            }
        }

        var game = new MobaCoreGame();
        var originalManager = new MobaCoreCreepManager();
        var portSchedule = new LegacyMobaCreepSchedule();
        var spawned = new List<MobaCoreCreepWave>();
        originalManager.OnCreepWavePoolAddNew = wave => wave.OnInit = () => spawned.Add(wave);

        originalManager.Init(game);
        for (int time = 0; time <= 7200; time += game._perTickTime)
            Tick(game, originalManager, portSchedule, spawned, time);

        originalManager.Init(game);
        portSchedule.Reset();
        foreach (int time in new[] { 74, 75, 75, 76, 134, 135, 165, 166 })
            Tick(game, originalManager, portSchedule, spawned, time);

        Console.WriteLine($"Validated {checks} assertions against original MobaCoreCreep.Init, " +
            "MobaCoreCreepWave.Init and MobaCoreCreepManager.Tick.");
    }

    private static void Tick(MobaCoreGame game, MobaCoreCreepManager original, LegacyMobaCreepSchedule port,
        List<MobaCoreCreepWave> spawned, int time)
    {
        spawned.Clear();
        game.RealTime = time;
        original.Tick(time / game._perTickTime);
        bool spawn = port.Tick(time);
        Equal(spawn, spawned.Count > 0, "spawn tick");
        if (!spawn)
            return;

        Equal(LegacyMobaCreepRules.SpawnOrder.Count, spawned.Count, "waves per spawn");
        var stats = LegacyMobaCreepRules.GetInitialWaveStats(time, game._perTickTime);
        for (int i = 0; i < spawned.Count; i++)
        {
            var wave = spawned[i];
            var placement = LegacyMobaCreepRules.SpawnOrder[i];
            Equal(placement.Side, wave._side, "side");
            Equal(placement.Lane.ToString(), wave._lane.ToString(), "lane");
            Equal(spawned[placement.OpposingWaveIndex], wave._targetWave, "opposing wave");
            Equal(LegacyMobaCreepRules.SpawnPosition(placement.Side), (wave._posX, wave._posY), "Nexus spawn");
            Compare(stats.Health, wave.CurrentHp, "initial wave health");
            Compare(stats.Attack, wave._atk, "initial wave attack");
            Compare(stats.Experience, wave._exp, "initial wave experience");

            var members = (List<MobaCoreCreep>)CreepMembers.GetValue(wave);
            Equal(LegacyMobaCreepRules.WaveMembers.Count, members.Count, "minions per wave");
            for (int j = 0; j < members.Count; j++)
            {
                Equal(LegacyMobaCreepRules.WaveMembers[j].ToString(), members[j]._creepType.ToString(), "member order");
                Equal(port.WaveNumber, members[j]._waveCount, "wave counter");
            }
        }
    }

    private static void Compare(float port, float original, string field) =>
        Equal(BitConverter.SingleToInt32Bits(port), BitConverter.SingleToInt32Bits(original), field);

    private static void Equal<T>(T port, T original, string field)
    {
        if (!EqualityComparer<T>.Default.Equals(port, original))
            throw new InvalidOperationException($"{field}: original {original}, port {port}.");

        checks++;
    }
}

namespace UnityEngine
{
    public readonly struct Vector2
    {
        public Vector2(float x, float y) { }
    }
}

public sealed class MobaCorePlayer : MobaCoreActor { }

public sealed class MobaCoreGame
{
    internal readonly int _perTickTime = 3;
    internal readonly MobaCoreMap _map = new MobaCoreMap();
    internal int RealTime;
}

internal sealed class MobaCoreMap
{
    internal readonly Dictionary<MobaCoreTowerType, MobaCoreActor>[] _towers;

    internal MobaCoreMap()
    {
        var nexus = new CfgMobaCoreTower(MobaCoreTowerType.Nexus);
        _towers = new[]
        {
            new Dictionary<MobaCoreTowerType, MobaCoreActor>
            {
                [nexus.id] = new MobaCoreActor { _posX = nexus.posX1, _posY = nexus.posY1 }
            },
            new Dictionary<MobaCoreTowerType, MobaCoreActor>
            {
                [nexus.id] = new MobaCoreActor { _posX = nexus.posX2, _posY = nexus.posY2 }
            }
        };
    }
}
