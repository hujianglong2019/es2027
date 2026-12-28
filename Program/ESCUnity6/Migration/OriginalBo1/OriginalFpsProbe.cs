using System;
using System.Collections;
using System.Collections.Generic;
using StackTrace = System.Diagnostics.StackTrace;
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
        var input = new Fixture { seed = seed, mapId = mapId, sides = new FixtureSide[2] };
        for (int side = 0; side < clubs.Length; side++)
        {
            int teamTemplate = 10300 + side;
            clubs[side] = career._regenManager._teamTemplate[teamTemplate].CreateTeamRandom(EMGameType.FPS);
            clubs[side]._data.members.Clear();
            clubs[side]._data.fpsLineupData.teamInstruction[1] = side == 0 ? 1 : 3;
            lineups[side] = new EMTeamMember[5];
            input.sides[side] = new FixtureSide { template = teamTemplate, tendency = side == 0 ? 1 : 3, starters = new FixtureStarter[5] };
            for (int slot = 0; slot < lineups[side].Length; slot++)
            {
                int template = clubs[side]._data.randomMembers[slot];
                var member = career._regenManager._teamMemberTemplate[template].CreateTeamMemberRandom(EMDivision.NONE, EMGameType.FPS, false);
                member._data.id = side * 5 + slot + 1;
                member.fpsSkills.Clear();
                clubs[side]._data.members.Add(member._data.id);
                career._teamMember.Add(member._data.id, member);
                lineups[side][slot] = member;
                input.sides[side].starters[slot] = new FixtureStarter { id = member._data.id, template = template };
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
        var random = new OpeningRandom(seed);
        game._random = random;

        var powers = typeof(CSTeam).GetField("_fpsMapTacticDataPower", Members);
        for (int side = 0; side < clubs.Length; side++)
        {
            foreach (var player in game._teams[side]._players)
            {
                player.ResetECO();
                player.GameInitWeapon();
                var abilities = player._playerAbilityData;
                var starter = input.sides[side].starters[player._index];
                starter.abilities = new[] { abilities.marksmanship, abilities.agility, abilities.mentality, abilities.response, abilities.tacticability };
                starter.overall = lineups[side][player._index].Overall;
            }

            var tactics = new List<FixtureTactic>();
            foreach (var power in (List<FpsTacticDataPower>)powers.GetValue(game._teams[side]))
                tactics.Add(new FixtureTactic { id = power.tacticID, power = power.currentPower });
            input.sides[side].tactics = tactics.ToArray();
        }
        WriteInput(output, input);

        int[] score = new int[2];
        int round = 0, step = 0;
        using (var trace = new StreamWriter(Path.Combine(output, "trace.csv")))
        using (var state = new StreamWriter(Path.Combine(output, "opening-state.csv")))
        using (var queue = new StreamWriter(Path.Combine(output, "opening-queue.csv")))
        using (var rounds = new StreamWriter(Path.Combine(output, "rounds.csv")))
        {
            state.WriteLine("tick,side,slot,x,y,done,signalX,signalY,facingX,facingY,hotPoints");
            queue.WriteLine("tick,side,slot,x,y,moving,nextX,nextY");
            trace.WriteLine("tick,round,step,side,slot,x,y,hp,armor,money,primary,secondary,kills,shots,hits,defense,planted");
            rounds.WriteLine("round,lastTick,winner,firstScore,secondScore,reason,firstTactic,secondTactic");
            for (int tick = 1; tick <= TickLimit; tick++)
            {
                if (!game._roundInit)
                {
                    random.phase = "round-init";
                    game.RoundInit();
                    round++;
                    step = 0;
                }
                random.phase = "tick-" + (step + 1);
                var result = game.TickRound();
                step++;
                if (round == 1 && step == 1)
                {
                    WriteOpeningOrders(game, output);
                    WriteOpeningVisibility(game._map, output);
                }
                if (round == 1)
                    foreach (var team in game._teams)
                        foreach (var player in team._players)
                        {
                            if (player._playerRoundStat.CurrentHp <= 0)
                                continue;
                            var points = new List<string>();
                            var tile = player.GetPlayerMapTile();
                            if (tile != null && tile._hotPoints != null)
                                foreach (var point in tile._hotPoints)
                                    points.Add((int)point.x + "/" + (int)point.y);
                            bool signal = player._isStimulated != CSStimulationType.None;
                            queue.WriteLine(string.Format(CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3},{4},{5},{6},{7}", step, team._index, player._index,
                                (int)player._position.x, (int)player._position.y, player._isMoving ? 1 : 0,
                                (int)player._nextPosition.x, (int)player._nextPosition.y));
                            state.WriteLine(string.Format(CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",
                                step, team._index, player._index, (int)player._position.x, (int)player._position.y,
                                player._tacticDone == CSPlayerTacticState.Done ? 1 : 0,
                                signal ? ((int)player._simulateTarget.x).ToString() : "",
                                signal ? ((int)player._simulateTarget.y).ToString() : "",
                                (int)player._direction.x, (int)player._direction.y, string.Join("|", points.ToArray())));
                        }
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
                    File.WriteAllLines(Path.Combine(output, "opening-random.csv"), random.rows.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-callers.csv"), random.callers.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-hold-actors.csv"), random.holds.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-hold-comparisons.csv"), random.comparisons.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-hold-attempts.csv"), random.attempts.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-signal-actors.csv"), random.signals.ToArray());
                    File.WriteAllLines(Path.Combine(output, "opening-signal-attempts.csv"), random.signalAttempts.ToArray());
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

    // Preserve the actual enumeration order used by ChooseHotPoint. No simulation calls.
    private static void WriteOpeningVisibility(CSMap map, string output)
    {
        using (var writer = new StreamWriter(Path.Combine(output, "opening-visibility.csv")))
        {
            writer.WriteLine("x,y,hotPoints");
            for (int x = 0; x < map._xUnit; x++)
                for (int y = 0; y < map._yUnit; y++)
                {
                    var tile = map._mapTiles[x, y];
                    if (tile == null || tile._path == CSMapTilePath.Block)
                        continue;
                    var ordered = new List<string>();
                    if (tile._hotPoints != null)
                        foreach (var point in tile._hotPoints)
                            ordered.Add((int)point.x + "/" + (int)point.y);
                    writer.WriteLine(x + "," + y + "," + string.Join("|", ordered.ToArray()));
                }
        }
    }

    private static void WriteOpeningOrders(CSGame game, string output)
    {
        // GetPlayerActionGroup rewrites the source list. Mirror its waypoint lookup without invoking it.
        using (var writer = new StreamWriter(Path.Combine(output, "opening-orders.csv")))
        {
            writer.WriteLine("side,slot,tactic,order,kind,x,y,wait,aimX,aimY");
            foreach (var team in game._teams)
            {
                var tactic = team._currentTactic;
                for (int slot = 0; slot < tactic._playerActionGroupList.Count; slot++)
                {
                    var actions = tactic._playerActionGroupList[slot]._actions;
                    int x = 0, y = 0;
                    for (int index = 0; index < actions.Count; index++)
                    {
                        var action = actions[index];
                        if (action._action == TacticsAction.ActionType.none)
                        {
                            x = action._targetPositionX;
                            y = action._targetPositionY;
                        }
                        bool aim = action._action == TacticsAction.ActionType.aim;
                        writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}", team._index, slot, tactic._id, index,
                            (int)action._action, x, y, action._waitTickTime,
                            aim ? action._params[0].ToString("R", CultureInfo.InvariantCulture) : "",
                            aim ? action._params[1].ToString("R", CultureInfo.InvariantCulture) : ""));
                    }
                }
            }
        }
    }

    private static string WeaponName(EMWeapon weapon) { return weapon == EMWeapon.NONE ? "" : weapon.ToString(); }

    // Keep entry order even for early returns. Only real draws enter the actor file.
    // Two consecutive attempts may have the same player, origin and previous call.
    public static void ObserveSignal(object receiver, int kind, Vector2 origin, float chance)
    {
        var player = (CSPlayer)receiver;
        var random = player._game == null ? null : player._game._random as OpeningRandom;
        if (random == null || random.rows.Count > 80)
            return;
        random.signalAttempts.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9:R},0",
            random.rows.Count - 1, random.phase, player._team._index, player._index, (int)player._position.x, (int)player._position.y,
            (int)origin.x, (int)origin.y, kind, chance));
        random.receiver = player;
        random.signalKind = kind;
        random.origin = origin;
        random.chance = chance;
    }

    public static void ObserveHoldComparison(bool matches, object receiver, Vector2 position, Vector2 destination)
    {
        var actor = (CSPlayer)receiver;
        var random = actor == null || actor._game == null ? null : actor._game._random as OpeningRandom;
        if (random == null || random.rows.Count > 80 || random.phase == null ||
            !random.phase.StartsWith("tick-", StringComparison.Ordinal))
            return;
        random.comparisons.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:R},{4:R},{5:R},{6:R},{7},{8}",
            random.phase.Substring(5), actor._team._index, actor._index, position.x, position.y,
            destination.x, destination.y, matches ? 1 : 0, random.rows.Count - 1));
    }

    public static void ObserveHold(object receiver)
    {
        var player = (CSPlayer)receiver;
        var random = player._game == null ? null : player._game._random as OpeningRandom;
        if (random != null && random.rows.Count <= 80)
            random.ObserveAttempt(player);
    }

    private sealed class OpeningRandom : System.Random
    {
        public string phase;
        public readonly List<string> rows = new List<string> { "call,phase,kind,value,caller" };
        public readonly List<string> callers = new List<string> { "call,phase,chain" };

        public readonly List<string> holds = new List<string> { "call,phase,side,slot,x,y,visible" };
        public readonly List<string> comparisons = new List<string> { "tick,side,slot,x,y,targetX,targetY,matched,previousCall" };
        public readonly List<string> attempts = new List<string> { "tick,side,slot,visible,previousCall" };
        public readonly List<string> signals = new List<string> { "call,phase,side,slot,x,y,originX,originY,kind,chance" };
        public readonly List<string> signalAttempts = new List<string> { "previousCall,phase,side,slot,x,y,originX,originY,kind,chance,drawCall" };
        public CSPlayer receiver, holder;
        public int signalKind;
        public Vector2 origin;
        public float chance;

        public OpeningRandom(int seed) : base(seed) { }

        // Empty tiles never enter Random.Next. Capture them before the early return
        // so a missing action can be distinguished from a different visibility table.
        public void ObserveAttempt(CSPlayer actor)
        {
            holder = actor;
            if (phase == null || !phase.StartsWith("tick-", StringComparison.Ordinal))
                return;
            var tile = actor.GetPlayerMapTile();
            attempts.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}",
                phase.Substring(5), actor._team._index, actor._index,
                tile == null || tile._hotPoints == null ? 0 : tile._hotPoints.Count, rows.Count - 1));
        }

        private void RecordHold()
        {
            var actor = holder;
            if (actor == null)
                throw new InvalidOperationException("Missing hotspot receiver.");
            holder = null;
            var tile = actor.GetPlayerMapTile();
            holds.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6}",
                rows.Count, phase, actor._team._index, actor._index, (int)actor._position.x, (int)actor._position.y,
                tile == null || tile._hotPoints == null ? 0 : tile._hotPoints.Count));
        }

        public override int Next()
        {
            int value = base.Next();
            Record("Next", value.ToString(CultureInfo.InvariantCulture));
            return value;
        }

        public override double NextDouble()
        {
            double value = base.NextDouble();
            Record("NextDouble", value.ToString("R", CultureInfo.InvariantCulture));
            return value;
        }

        private void Record(string kind, string value)
        {
            if (rows.Count > 80)
                return;
            var frames = new StackTrace().GetFrames();
            // ChooseHotPoint is shared by several actions. Keep their names in a separate
            // file so existing random traces still compare the immediate caller only.
            var chain = new List<string>();
            foreach (var frame in frames)
            {
                var method = frame.GetMethod();
                if (method == null || method.DeclaringType == null ||
                    method.DeclaringType == typeof(OpeningRandom) || method.DeclaringType == typeof(Utility))
                    continue;
                if (chain.Count < 4)
                    chain.Add(method.DeclaringType.Name + "." + method.Name);
            }
            string caller = chain.Count == 0 ? "" : chain[0];
            if (caller == "CSPlayer.ChooseHotPoint")
                RecordHold();
            if (caller == "CSPlayer.StimulatePlayer")
            {
                if (receiver == null)
                    throw new InvalidOperationException("Missing signal receiver.");
                signals.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9:R}",
                    rows.Count, phase, receiver._team._index, receiver._index, (int)receiver._position.x, (int)receiver._position.y,
                    (int)origin.x, (int)origin.y, signalKind, chance));
                int attempt = signalAttempts.Count - 1;
                string entry = signalAttempts[attempt];
                signalAttempts[attempt] = entry.Substring(0, entry.LastIndexOf(',') + 1) + rows.Count.ToString(CultureInfo.InvariantCulture);
                receiver = null;
            }
            callers.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", rows.Count, phase,
                string.Join(" > ", chain.ToArray()).Replace(',', '_')));
            rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}", rows.Count, phase, kind, value, caller));
        }
    }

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

    private static void WriteInput(string output, Fixture fixture)
    {
        using (var writer = new StreamWriter(Path.Combine(output, "match-input.csv")))
        {
            writer.WriteLine("seed,mapId,side,teamTemplate,tendency,slot,id,memberTemplate,aim,agility,mentality,response,tactics,overall");
            for (int side = 0; side < fixture.sides.Length; side++)
            {
                var team = fixture.sides[side];
                for (int slot = 0; slot < team.starters.Length; slot++)
                {
                    var starter = team.starters[slot];
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6},{7},{8:R},{9:R},{10:R},{11:R},{12:R},{13:R}",
                        fixture.seed, fixture.mapId, side, team.template, team.tendency, slot, starter.id, starter.template,
                        starter.abilities[0], starter.abilities[1], starter.abilities[2], starter.abilities[3], starter.abilities[4], starter.overall));
                }
            }
        }
        using (var writer = new StreamWriter(Path.Combine(output, "tactics.csv")))
        {
            writer.WriteLine("side,id,power");
            for (int side = 0; side < fixture.sides.Length; side++)
                foreach (var tactic in fixture.sides[side].tactics)
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:R}", side, tactic.id, tactic.power));
        }
    }

    private sealed class Fixture { public int seed, mapId; public FixtureSide[] sides; }
    private sealed class FixtureSide { public int template, tendency; public FixtureStarter[] starters; public FixtureTactic[] tactics; }
    private sealed class FixtureStarter { public int id, template; public float[] abilities; public float overall; }
    private sealed class FixtureTactic { public int id; public float power; }
}
