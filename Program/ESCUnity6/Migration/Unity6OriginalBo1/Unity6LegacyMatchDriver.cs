using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public static class Unity6LegacyMatchDriver
{
    private const BindingFlags Fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    public static IEnumerator Replay(GameManager manager, MobaGame moba, System.Random clubRandom, string input, string output)
    {
        const int seed = 1729;
        UnityEngine.Random.InitState(seed);
        moba._recordData = new MobaGameRecord();
        moba._mobaLogger = new MobaLogger();
        moba._tickNoWaitTime = true;
        moba._bPlay = true;
        manager._gameMode = GameMode.Club;
        manager._random = clubRandom;
        manager._playerStatusInfluenceAbility = true;
        var game = new EMGame(new NewGameData { gameType = EMGameType.MOBA });
        manager._game = game;
        game._regenManager = new EMRegenManager();
        game._club.Add(0, new EMClub());
        game._regenManager.Start();
        Debug.Log("MATCH6 REGEN READY");
        var league = LeagueMatchInput.Load(input, seed, game);
        var teams = new EMTeam[2];
        var rosters = new EMTeamMember[2][];
        for (int side = 0; side < 2; side++)
        {
            var leagueTeam = league.sides[side];
            teams[side] = game._regenManager._teamTemplate[leagueTeam.teamTemplateId].CreateTeamRandom(EMGameType.MOBA);
            teams[side]._data.mobaLineupData.teamInstruction = leagueTeam.teamInstructions;
            rosters[side] = new EMTeamMember[5];
            for (int pos = 0; pos < 5; pos++)
            {
                var selected = leagueTeam.starters[pos];
                var member = game._regenManager._teamMemberTemplate[selected.memberTemplateId].CreateTeamMemberRandom(EMDivision.NONE, EMGameType.MOBA, false);
                selected.Apply(member);
                teams[side]._data.members[pos] = member._data.id;
                game._teamMember.Add(member._data.id, member);
                rosters[side][pos] = member;
            }
        }
        Debug.Log("MATCH6 ROSTERS READY");
        var core = new MobaCoreGame();
        typeof(MobaGame).GetField("_coreGame", Fields).SetValue(moba, core);
        core.Init(seed, null, 0, 0, teams[0], rosters[0], teams[1], rosters[1], null, true, true, true, false, "");
        league.ValidateApplied(core, output);
        Debug.Log("MATCH6 TEN STARTERS AND BEHAVIOR TREES READY");
        var events = new MobaEventController(core);
        typeof(MobaGame).GetProperty("EventController", Fields).GetSetMethod(true).Invoke(moba, new object[] { events });
        bool completed = false;
        var csv = new System.Text.StringBuilder("tick,side,kills,towers,dragons,score,nexusHp\n");

        for (int i = 0; i < 1200; i++)
        {
            bool ended = core.Tick();

            events.Tick(core._tickCount);
            int frames = 0; while (!moba._bPlay && !ended && frames++ < 200) yield return null;
            if (!moba._bPlay && !ended) throw new InvalidOperationException("Battle still paused at " + core._tickCount);

            for (int side = 0; side < 2; side++)
            {
                var stats = core._teams[side]._statistics;
                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6:R}\n", core._tickCount,
                    side, stats._kills, stats._towers, stats._dragons, stats._score,
                    core._map._towers[side][MobaCoreTowerType.Nexus].CurrentHp);
            }
            if (ended) { completed = true; break; }
        }
        if (!completed) throw new InvalidOperationException("Unity 6 replay exceeded the original quick-match limit.");
        File.WriteAllText(Path.Combine(output, "trace.csv"), csv.ToString());
        Debug.Log("MATCH6 COMPLETE " + core._tickCount);
    }

    public static void ConfigureBattle(UITeamDetailsDynamicManager details)
    {
        typeof(UITeamDetailsDynamicManager).GetField("_allUI", Fields).SetValue(details, new List<GameObject>());
        var root = new GameObject("Legacy battle state and view shell");
        root.SetActive(false);
        var battle = root.AddComponent<UIMobaSimBattle>();
        details._battle = battle;
        typeof(UIMobaSimBattle).GetField("_random", Fields).SetValue(battle, NewRandom(1729));
        battle._showDialog = Part<Text>(root, "Show");
        battle._choiceDialog = Part<Text>(root, "Choice");
        battle._choicePanel = Panel(root, "Choice panel");
        battle._beginPanel = Panel(root, "Begin panel");
        battle._battlePanel = Panel(root, "Battle panel");
        battle._escapeFailPanel = Panel(root, "Escape failed");
        battle._escapeSuccessPanel = Panel(root, "Escape succeeded");
        battle._AIGiveupPanel = Panel(root, "Opponent gave up");
        battle._btnBack = Part<Button>(root, "Back");
        battle._btnQuickFinish = Part<Button>(root, "Finish");
        battle._btnStep = Part<Button>(root, "Step");
        battle._optionViewer = Part<UIMobaSimBattleOptionViewer>(root, "Option viewer");
        battle._selfChampions = Heroes(root, "Blue");
        battle._opChampions = Heroes(root, "Red");
        battle._joinedChampions = Heroes(root, "Joined");
        battle._selfBattleItems = Items(root, "Blue");
        battle._opBattleItems = Items(root, "Red");
        typeof(UIMobaSimBattle).GetField("Unity6ProbeItem", Fields).SetValue(battle, battle._selfBattleItems[0]);
        battle._optionItems = new List<UIMobaSimBattleOptionItem>();
        string[] options = { "Fight", "Escape", "GiveUp", "GrabLane", "FightAndEscape", "FullOutput", "CounterAttack" };
        for (int index = 0; index < options.Length; index++)
        {
            var option = Part<UIMobaSimBattleOptionItem>(root, "Option " + index);
            foreach (string name in options)
            {
                var choice = Part<UIMobaSimBattleOptionDetail>(option.gameObject, name);
                Part<Text>(choice.gameObject, "Text");
            }
            battle._optionItems.Add(option);
        }
    }

    private static System.Random NewRandom(int seed)
    {
        Type type = Type.GetType("ESportsClub.Simulation.LegacyMobaRandom, Assembly-CSharp", true);
        return (System.Random)Activator.CreateInstance(type, seed);
    }

    private static List<UIMobaSimBattleHero> Heroes(GameObject root, string name)
    {
        var result = new List<UIMobaSimBattleHero>();
        for (int index = 0; index < 5; index++)
            result.Add(Part<UIMobaSimBattleHero>(root, name + " hero " + index));
        return result;
    }

    private static List<UIMobaSimBattleItem> Items(GameObject root, string name)
    {
        var result = new List<UIMobaSimBattleItem>();
        for (int index = 0; index < 5; index++)
            result.Add(Part<UIMobaSimBattleItem>(root, name + " item " + index));
        return result;
    }

    private static T Part<T>(GameObject parent, string name) where T : Component
    {
        return Panel(parent, name).AddComponent<T>();
    }

    private static GameObject Panel(GameObject parent, string name)
    {
        var panel = new GameObject(name, typeof(RectTransform));
        panel.transform.SetParent(parent.transform, false);
        return panel;
    }
}
