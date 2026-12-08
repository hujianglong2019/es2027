using System;
using System.Collections;
using System.IO;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;


[InitializeOnLoad]
public static class Unity6OriginalMatchProbe
{
    private const string Running = "Unity6OriginalMatchProbe.Running";
    private const string Tree = "Assets/Resources/BehaviorTree/Behavior_PlayerAI.asset";
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    static Unity6OriginalMatchProbe() => EditorApplication.update += StartWhenPlaying;

    public static void Run()
    {
        if (AssetDatabase.LoadMainAssetAtPath(Tree) == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources/BehaviorTree"))
                AssetDatabase.CreateFolder("Assets/Resources", "BehaviorTree");
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath("Assets/LegacyBehaviorProbe/Behavior_PlayerAI.asset");
            var converter = typeof(Unity6OriginalMatchProbe).Assembly.GetType("ESportsClub.Editor.LegacyMobaBehaviorMigration", true);
            converter.GetMethod("ConvertSelection", Static).Invoke(null, null);
            string generated = AssetDatabase.GetAssetPath(Selection.activeObject);
            string error = AssetDatabase.MoveAsset(generated, Tree);
            if (!string.IsNullOrEmpty(error))
                throw new InvalidOperationException(error);
        }
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void StartWhenPlaying()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(Running, false))
            return;
        SessionState.EraseBool(Running);
        Replay();
    }

    private static void Replay()
    {
        try
        {
            var game = LoadLegacyGame();
            var matchDriver = Assembly.Load(File.ReadAllBytes("LegacyManagedProbe/Unity6LegacyMatchDriver.dll"));
            var root = new GameObject("Unity6 legacy match hosts");
            root.SetActive(false);
            var manager = AddLegacySingleton(game, "GameManager", root);
            var moba = AddLegacySingleton(game, "MobaGame", root);
            AddLegacySingleton(game, "XL.Game.Language.Language", root);
            var lua = AddLegacySingleton(game, "LuaManager", root);
            lua.GetType().GetMethod("Awake", Fields).Invoke(lua, null);
            Debug.Log("MATCH6 LUA READY");
            var behavior = new GameObject("Unity6 original behavior manager").AddComponent<BehaviorDesigner.Runtime.BehaviorManager>();
            if (BehaviorDesigner.Runtime.BehaviorManager.instance == null)
                behavior.GetType().GetMethod("Awake", Fields)?.Invoke(behavior, null);

            var details = AddLegacySingleton(game, "UITeamDetailsDynamicManager", root);
            var ui = new GameObject("Dedicated inactive original display host");
            ui.SetActive(false);
            AddLegacySingleton(game, "MobaUIController", ui);
            matchDriver.GetType("Unity6LegacyMatchDriver", true).GetMethod("ConfigureBattle", Static).Invoke(null, new object[] { details });

            SetLegacyMap(game);
            var task = (System.Collections.IEnumerator)matchDriver.GetType("Unity6LegacyMatchDriver", true).GetMethod("Replay", Static).Invoke(null,
                new object[] { manager, moba, new LegacyMobaRandom(1729), Environment.GetEnvironmentVariable("ES2027_UNITY6_BO1_INPUT"),
                    Environment.GetEnvironmentVariable("ES2027_UNITY6_BO1_OUTPUT") });
            behavior.StartCoroutine(Observe(task));
        }
        catch (Exception error)
        {
            while (error is TargetInvocationException && error.InnerException != null)
                error = error.InnerException;
            Debug.LogError(error);
            EditorApplication.Exit(1);
        }
    }


    private static System.Collections.IEnumerator Observe(System.Collections.IEnumerator work)
    {
        while (true)
        {
            bool canContinue;
            object step;
            try
            {
                canContinue = work.MoveNext();
                step = work.Current;
            }
            catch (Exception error)
            {
                Debug.LogError(error);
                EditorApplication.Exit(1);
                yield break;
            }
            if (!canContinue)
                break;
            yield return step;
        }
        EditorApplication.Exit(0);
    }

    private static Assembly LoadLegacyGame()
    {
        const string folder = "LegacyManagedProbe";
        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            string simpleName = new AssemblyName(args.Name).Name;
            string file = Path.Combine(folder, simpleName + ".dll");
            return File.Exists(file) ? Assembly.Load(File.ReadAllBytes(file)) : null;
        };
        Assembly.Load(File.ReadAllBytes(folder + "/ESportsClub.Legacy.FirstPass.dll"));
        return Assembly.Load(File.ReadAllBytes(folder + "/ESportsClub.Legacy.Game.dll"));
    }

    private static Component AddLegacySingleton(Assembly assembly, string name, GameObject host)
    {
        Type type = assembly.GetType(name, true);
        Component instance = host.AddComponent(type);
        type.BaseType.GetField("uniqueInstance", Static).SetValue(null, instance);
        type.BaseType.GetProperty("Exists", Static).SetValue(null, true);
        return instance;
    }

    private static void SetLegacyMap(Assembly assembly)
    {
        var portable = LegacyMobaMap.LoadOriginal();
        var mapType = assembly.GetType("MobaCoreMap", true);
        var tileType = assembly.GetType("MobaCoreMapTile", true);
        var map = Activator.CreateInstance(mapType);
        mapType.GetField("_mapName", Fields).SetValue(map, LegacyMobaMap.Name);
        var mapTiles = mapType.GetField("_mapTilesSave", Fields);
        var oldTiles = (IList)Activator.CreateInstance(mapTiles.FieldType);
        foreach (var tile in portable.WalkableTiles)
        {
            object target = Activator.CreateInstance(tileType);
            tileType.GetField("_posX", Fields).SetValue(target, tile.Position.x);
            tileType.GetField("_posY", Fields).SetValue(target, tile.Position.y);
            tileType.GetField("_side", Fields).SetValue(target, tile.Side);
            FieldInfo region = tileType.GetField("_positionType", Fields);
            region.SetValue(target, Enum.ToObject(region.FieldType, (int)tile.Region));
            FieldInfo kind = tileType.GetField("_tileType", Fields);
            kind.SetValue(target, Enum.Parse(kind.FieldType, "Path"));
            oldTiles.Add(target);
        }
        mapTiles.SetValue(map, oldTiles);
        mapType.GetField("Unity6ProbeMap", Static).SetValue(null, map);
    }
}
