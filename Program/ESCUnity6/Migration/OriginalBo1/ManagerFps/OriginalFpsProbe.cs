using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OriginalFpsProbe
{
    private static readonly string[] MapNames = { "", "dust2", "cache", "mirage", "train", "inferno" };
    private const int TickLimit = 25000;
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static bool started;

    // Entry points shared with the fixed-fixture observer. No RNG or state changes here.
    public static void ObserveSignal(object receiver, int kind, Vector2 origin, float chance) { }
    public static void ObserveHoldComparison(bool matches, object receiver, Vector2 position, Vector2 destination) { }
    public static void ObserveHold(object receiver) { }

    public static void Run()
    {
        if (started)
            return;
        started = true;
        GameManager.Instance.StartCoroutine(RunAndQuit(Play()));
    }

    private static IEnumerator RunAndQuit(IEnumerator match)
    {
        while (true)
        {
            object pending;
            try
            {
                if (!match.MoveNext())
                    break;
                pending = match.Current;
            }
            catch (Exception failure)
            {
                Debug.LogError("FPS_PROBE_FAILED " + failure);
                break;
            }
            yield return pending;
        }
        Application.Quit();
    }

    private static IEnumerator Play()
    {
        if (Application.companyName != "Es2027TestLabX" || Application.productName != "Es2027 FPS X")
            throw new InvalidOperationException("The FPS probe requires the isolated Unity player identity.");
        int seed = int.Parse(Environment.GetEnvironmentVariable("ES2027_ORIGINAL_FPS_SEED"), CultureInfo.InvariantCulture);
        string output = Environment.GetEnvironmentVariable("ES2027_ORIGINAL_FPS_OUTPUT");
        UnityEngine.Random.InitState(seed);
        var host = GameManager.Instance;
        host._gameMode = GameMode.Club;
        host._random = new System.Random(seed);

        var career = new EMGame(new NewGameData { gameType = EMGameType.FPS });
        host._game = career;
        career._club.Add(0, new EMClub());
        career._regenManager = new EMRegenManager();
        career._regenManager.Start();
        string mapOption = Environment.GetEnvironmentVariable("ES2027_ORIGINAL_FPS_MAP_ID");
        int mapId = string.IsNullOrEmpty(mapOption) ? 3 : int.Parse(mapOption, CultureInfo.InvariantCulture);
        if (mapId <= 0 || mapId >= MapNames.Length)
            throw new ArgumentOutOfRangeException("mapId");
        string mapName = MapNames[mapId];
        var map = CSMap.LoadMapData(GameConst.GameFpsMapDataFilePath, mapName + ".data");
        map._id = mapId;
        career._fpsMapDatas = new Dictionary<int, UIFpsMapEditorSelect.CfgFpsMap>
        {
            { mapId, new UIFpsMapEditorSelect.CfgFpsMap { mapID = mapId, mapName = mapName, mapData = map } }
        };

        var clubs = new EMTeam[2];
        var lineups = new EMTeamMember[2][];
        string[] records = File.ReadAllLines(Environment.GetEnvironmentVariable("ES2027_FPS_ROSTER"));
        string[] setup = records[0].Split(',');
        if (int.Parse(setup[0]) != seed || int.Parse(setup[1]) != mapId || !host._playerStatusInfluenceAbility)
            throw new InvalidDataException("Mismatch in the manager fixture or morale setting.");
        for (int side = 0; side < clubs.Length; side++)
        {
            int teamTemplate = 10300 + side;
            clubs[side] = career._regenManager._teamTemplate[teamTemplate].CreateTeamRandom(EMGameType.FPS);
            clubs[side]._data.members.Clear();
            clubs[side]._data.fpsLineupData.teamInstruction[1] = int.Parse(setup[3 + side]);
            lineups[side] = new EMTeamMember[5];
            for (int slot = 0; slot < lineups[side].Length; slot++)
            {
                int template = clubs[side]._data.randomMembers[slot];
                var member = career._regenManager._teamMemberTemplate[template].CreateTeamMemberRandom(EMDivision.NONE, EMGameType.FPS, false);
                member._data.id = side * 5 + slot + 1;
                Assign(member, records[1 + side * 5 + slot].Split(','), mapId);
                clubs[side]._data.members.Add(member._data.id);
                career._teamMember.Add(member._data.id, member);
                lineups[side][slot] = member;
            }
        }

        yield return SceneManager.LoadSceneAsync("SimFPS", LoadSceneMode.Additive);
        yield return null;
        var spectator = CSGameManager.Instance;
        spectator._inTestMode = true;
        spectator._roundTickTime = 0;
        spectator._teamData1 = clubs[0];
        spectator._teamData2 = clubs[1];
        spectator._map = map;
        var game = new CSGame();
        spectator._game = game;
        game.GameInit(map, clubs[0], lineups[0], clubs[1], lineups[1]);
        game._random = new System.Random(seed);
        var powers = typeof(CSTeam).GetField("_fpsMapTacticDataPower", Members);
        for (int i = 11; i < records.Length; i++)
        {
            string[] row = records[i].Split(',');
            var team = game._teams[int.Parse(row[0])];
            var list = (List<FpsTacticDataPower>)powers.GetValue(team);
            var power = list.Find(delegate(FpsTacticDataPower entry) { return entry.tacticID == int.Parse(row[1]); });
            if (power == null)
                throw new InvalidDataException("Unknown tactic.");
            power.currentPower = FromBits(row[2]);
        }
        bool ct = ChooseSide(output, setup[2] == "1");
        using (var writer = new StreamWriter(Path.Combine(output, "applied.csv")))
        for (int side = 0; side < 2; side++)
        {
            game._teams[side]._side = ct == (side == 0) ? CSTeamSide.CT : CSTeamSide.T;
            foreach (var player in game._teams[side]._players)
            {
                player.ResetECO();
                player.GameInitWeapon();
                var ability = player._playerAbilityData;
                writer.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7}", side, player._index, Bits(ability.marksmanship),
                    Bits(ability.agility), Bits(ability.mentality), Bits(ability.response), Bits(ability.tacticability),
                    Bits(lineups[side][player._index].Overall));
            }
        }

        int[] score = new int[2];
        int round = 0, step = 0;
        using (var trace = new StreamWriter(Path.Combine(output, "trace.csv")))
        using (var rounds = new StreamWriter(Path.Combine(output, "rounds.csv")))
        {
            trace.WriteLine("tick,round,step,side,slot,x,y,hp,armor,money,primary,secondary,kills,shots,hits,defense,planted");
            rounds.WriteLine("round,lastTick,winner,firstScore,secondScore,reason,firstTactic,secondTactic");
            for (int tick = 1; tick <= TickLimit; tick++)
            {
                if (!game._roundInit)
                {
                    game.RoundInit();
                    round++;
                    step = 0;
                }
                var result = game.TickRound();
                step++;
                foreach (var team in game._teams)
                    foreach (var player in team._players)
                        trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16}",
                            tick, round, step, team._index, player._index, (int)player._position.x, (int)player._position.y,
                            Mathf.CeilToInt(player._playerRoundStat.CurrentHp), Mathf.CeilToInt(player._playerGameStat.armor),
                            player._playerGameStat.money, WeaponName(player.PrimaryWeapon), WeaponName(player.SecondaryWeapon),
                            player._playerStatistics._kill, player._playerStatistics._fire, player._playerStatistics._hit,
                            team._side == CSTeamSide.CT ? 1 : 0, game._stat._c4Installed ? 1 : 0));
                if (result == CSGameStat.RoundWin.none)
                    continue;

                bool ctWon = result != CSGameStat.RoundWin.win_t_bomb && result != CSGameStat.RoundWin.win_t_kill;
                int winner = (game._teams[0]._side == CSTeamSide.CT) == ctWon ? 0 : 1;
                score[winner]++;
                rounds.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7}",
                    round, tick, winner, score[0], score[1], Reason(result),
                    game._teams[0]._currentTactic._id, game._teams[1]._currentTactic._id));
                if (game.IsEnd())
                {
                    File.WriteAllText(Path.Combine(output, "result.txt"), string.Format(CultureInfo.InvariantCulture,
                        "seed={0}\nmapId={1}\nfirstScore={2}\nsecondScore={3}\nticks={4}\nrounds={5}\n",
                        seed, mapId, score[0], score[1], tick, round));
                    Debug.Log("FPS_PROBE_COMPLETE");
                    yield break;
                }
                if (game.NeedOverTimeGame())
                    game.OverTimeGameInit();
            }
        }
        throw new InvalidOperationException("The original FPS match did not settle within the tick limit.");
    }

    private static float FromBits(string text)
    {
        return BitConverter.ToSingle(BitConverter.GetBytes(int.Parse(text, CultureInfo.InvariantCulture)), 0);
    }

    private static int Bits(float value)
    {
        return BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
    }

    private static void Assign(EMTeamMember member, string[] row, int map)
    {
        typeof(EMTeamMember).GetField("_enduranceCurrent", Members).SetValue(member, int.Parse(row[2]));
        typeof(EMTeamMember).GetField("_moraleBase", Members).SetValue(member, FromBits(row[3]));
        member._data.position = row[4].Split('|');
        for (int i = 0; i < 5; i++)
            member._data.abilityNew[i] = FromBits(row[i + 5]);
        member.fpsSkills.Clear();
        if (row[10].Length > 0)
            foreach (string item in row[10].Split('|'))
            {
                int id = int.Parse(item);
                member.fpsSkills.Add(new EMTeamMember.FpsSkill(id, (id - 1) % 5 + 1, map));
            }
    }

    private static bool ChooseSide(string output, bool requestCt)
    {
        // Run the shipped dagger coroutine with slot labels and skip only its UI waits.
        var panel = Resources.FindObjectsOfTypeAll<CSUIDagger>()[0];
        var type = typeof(CSUIDagger);
        var teams = new List<List<string>>();
        for (int side = 0; side < 2; side++)
            teams.Add(new List<string> { "0", "1", "2", "3", "4" });
        type.GetField("_teams", Members).SetValue(panel, teams);
        type.GetField("_teamNames", Members).SetValue(panel, new List<string> { "Home", "Away" });
        type.GetField("_teamDaggers", Members).SetValue(panel, new List<string> { "dagger-CT", "dagger-T" });
        var coroutine = (IEnumerator)type.GetMethod("Dagger", Members).Invoke(panel, null);
        int waits = 0;
        while (coroutine.MoveNext())
            if (++waits > 20)
                throw new InvalidDataException("Dagger did not finish.");
        if (teams[0].Count != 0)
        {
            if (requestCt) panel.ChooseCT();
            else panel.ChooseT();
        }
        object button = type.GetField("_ct", Members).GetValue(panel);
        bool ct = !(bool)button.GetType().GetProperty("interactable").GetValue(button, null);
        object board = type.GetField("_text", Members).GetValue(panel);
        string report = (string)board.GetType().GetProperty("text").GetValue(board, null);
        using (var writer = new StreamWriter(Path.Combine(output, "knife.csv")))
        {
            foreach (string line in report.Split('\n'))
                if (line.Contains("dagger-"))
                    writer.WriteLine("{0},{1},{2}", line.Contains("dagger-CT") ? 0 : 1,
                        line[0], line.Substring(line.LastIndexOf('>') + 1).Trim().TrimEnd('.'));
            writer.WriteLine(ct ? "CT" : "T");
        }
        return ct;
    }

    private static string WeaponName(EMWeapon weapon) { return weapon == EMWeapon.NONE ? "" : weapon.ToString(); }
    private static string Reason(CSGameStat.RoundWin reason)
    {
        switch (reason)
        {
            case CSGameStat.RoundWin.win_ct_time: return "TimeExpired";
            case CSGameStat.RoundWin.win_ct_defuse: return "BombDefused";
            case CSGameStat.RoundWin.win_t_bomb: return "BombExploded";
            default: return "Elimination";
        }
    }
}
