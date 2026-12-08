using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OriginalBo1Probe
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int QuickMatchLimitSeconds = 3600;
    private const int FirstTeamTemplate = 21300;
    private const int RosterSize = 5;
    private const int OpeningHeroLastTick = 80;
    private static bool started;

    public static void Run()
    {
        if (started)
            return;

        started = true;
        GameManager.Instance.StartCoroutine(Observe(Play()));
    }

    private static IEnumerator Observe(IEnumerator play)
    {
        while (true)
        {
            object current;
            try
            {
                if (!play.MoveNext())
                    break;

                current = play.Current;
            }
            catch (Exception error)
            {
                Debug.LogError("BO1_PROBE_FAILED " + error);
                break;
            }

            yield return current;
        }

        Application.Quit();
    }

    private static IEnumerator Play()
    {
        if (Application.companyName != "Es2027TestLabX" || Application.productName != "Es2027 BO1 X")
            throw new InvalidOperationException("The Unity player must use the isolated BO1 test identity.");

        Debug.Log("BO1_PROBE_ISOLATED " + Application.persistentDataPath);
        int seed = int.Parse(Environment.GetEnvironmentVariable("ES2027_ORIGINAL_BO1_SEED"), CultureInfo.InvariantCulture);
        string output = Environment.GetEnvironmentVariable("ES2027_ORIGINAL_BO1_OUTPUT");
        UnityEngine.Random.InitState(seed);

        yield return SceneManager.LoadSceneAsync("SimMOBA", LoadSceneMode.Additive);
        yield return null;

        var moba = MobaGame.Instance;
        var battle = UITeamDetailsDynamicManager.Instance._battle;
        typeof(UIMobaSimBattle).GetField("_random", InstanceMembers).SetValue(battle, new System.Random(seed));
        moba._recordData = new MobaGameRecord();
        moba._mobaLogger = new MobaLogger();
        moba._tickNoWaitTime = true;
        moba._bPlay = true;

        var manager = GameManager.Instance;
        manager._gameMode = GameMode.Club;
        manager._random = new System.Random(seed);
        var game = new EMGame(new NewGameData { gameType = EMGameType.MOBA });
        manager._game = game;
        game._regenManager = new EMRegenManager();
        game._club.Add(0, new EMClub());
        game._regenManager.Start();
        var league = LeagueMatchInput.Load(Environment.GetEnvironmentVariable("ES2027_ORIGINAL_BO1_INPUT"), seed, game);
        if (league != null)
            manager._playerStatusInfluenceAbility = true;

        var teams = new EMTeam[2];
        var rosters = new EMTeamMember[2][];
        for (int side = 0; side < teams.Length; side++)
        {
            var leagueTeam = league == null ? null : league.sides[side];
            int teamTemplate = leagueTeam == null ? FirstTeamTemplate + side : leagueTeam.teamTemplateId;
            teams[side] = game._regenManager._teamTemplate[teamTemplate].CreateTeamRandom(EMGameType.MOBA);
            if (leagueTeam != null)
                teams[side]._data.mobaLineupData.teamInstruction = leagueTeam.teamInstructions;
            rosters[side] = new EMTeamMember[RosterSize];
            for (int position = 0; position < RosterSize; position++)
            {
                int slot = side * RosterSize + position + 1;
                var leagueStarter = leagueTeam == null ? null : leagueTeam.starters[position];
                int memberTemplate = leagueStarter == null ? teams[side]._data.randomMembers[position] : leagueStarter.memberTemplateId;
                var member = game._regenManager._teamMemberTemplate[memberTemplate].CreateTeamMemberRandom(EMDivision.NONE, EMGameType.MOBA, false);
                if (leagueStarter == null)
                {
                    member._data.id = slot;
                    member.mobaGameUseHero = slot;
                }
                else
                {
                    leagueStarter.Apply(member);
                }

                teams[side]._data.members[position] = member._data.id;
                game._teamMember.Add(member._data.id, member);
                rosters[side][position] = member;
            }
        }

        var core = new MobaCoreGame();
        typeof(MobaGame).GetField("_coreGame", InstanceMembers).SetValue(moba, core);
        core.Init(seed, null, 0, 0, teams[0], rosters[0], teams[1], rosters[1], null, true, true, true, false, "");
        if (league != null)
            league.ValidateApplied(core, output);
        var events = new MobaEventController(core);
        typeof(MobaGame).GetProperty("EventController", InstanceMembers).GetSetMethod(true).Invoke(moba, new object[] { events });

        var trace = new StringBuilder("tick,side,kills,towers,dragons,score,nexusHp\n");
        var activeEvents = new StringBuilder("tick,type,side,lane,scheduledSeconds,attackers,defenders\n");
        var openingHeroes = new StringBuilder("tick,side,position,x,y,targetX,targetY\n");
        var fullHeroes = new StringBuilder("tick,side,role,x,y,targetX,targetY,nextX,nextY,hp\n");
        if (league != null)
        {
            var pending = (IList)typeof(MobaEventController).GetField("_allEvents", InstanceMembers).GetValue(events);
            var openingPlan = new StringBuilder("index,type,side,lane,scheduledSeconds,attackers,defenders\n");
            for (int index = 0; index < pending.Count; index++)
                AppendEvent(openingPlan, index, (MobaEvent)pending[index]);
            File.WriteAllText(Path.Combine(output, "opening-plan.csv"), openingPlan.ToString());
            AppendHeroes(fullHeroes, openingHeroes, core);
        }
        while (core.RealTime < QuickMatchLimitSeconds)
        {
            bool ended = core.Tick();
            events.Tick(core._tickCount);

            // The unmodified quick-battle UI finishes its coroutine while match ticks are paused.
            int eventFrames = 0;
            while (!moba._bPlay && !ended && eventFrames++ < 200)
                yield return null;

            if (!moba._bPlay && !ended)
                throw new InvalidOperationException("Original battle has not resumed at tick " + core._tickCount);

            for (int side = 0; side < teams.Length; side++)
            {
                var stats = core._teams[side]._statistics;
                trace.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6:R}\n",
                    core._tickCount, side, stats._kills, stats._towers, stats._dragons, stats._score, NexusHp(core, side));
            }

            if (league != null)
            {
                AppendEvent(activeEvents, core._tickCount, events._currentEvent);
                AppendHeroes(fullHeroes, openingHeroes, core);
            }
            if (!ended)
                continue;

            File.WriteAllText(Path.Combine(output, "trace.csv"), trace.ToString());
            if (league != null)
            {
                File.WriteAllText(Path.Combine(output, "active-events.csv"), activeEvents.ToString());
                File.WriteAllText(Path.Combine(output, "opening-heroes.csv"), openingHeroes.ToString());
                File.WriteAllText(Path.Combine(output, "heroes-full.csv"), fullHeroes.ToString());
            }
            WriteResult(core, rosters, output, seed);
            Debug.Log("BO1_PROBE_COMPLETE seed=" + seed + " tick=" + core._tickCount);
            yield break;
        }

        throw new InvalidOperationException("The original match loop exceeded its quick-match limit.");
    }

    private static void AppendEvent(StringBuilder rows, int index, MobaEvent action)
    {
        if (action == null)
        {
            rows.AppendFormat(CultureInfo.InvariantCulture, "{0},,,,,,\n", index);
            return;
        }

        rows.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6}\n", index, action._type,
            action._team, action._lane, action._time, EncodePositions(action._membersAttack),
            EncodePositions(action._membersDefence));
    }

    private static string EncodePositions(System.Collections.Generic.IList<MobaPlayerPosition> positions)
    {
        var order = new string[positions.Count];
        for (int i = 0; i < positions.Count; i++)
            order[i] = ((int)positions[i]).ToString(CultureInfo.InvariantCulture);
        return string.Join("|", order);
    }

    private static void AppendHeroes(StringBuilder heroes, StringBuilder opening, MobaCoreGame core)
    {
        for (int side = 0; side < core._teams.Length; side++)
            for (int position = 0; position < RosterSize; position++)
            {
                var player = core._teams[side]._players[position];
                var tile = player.Position;
                var target = player._move.TargetPosition;
                var next = player._move._nextPosition;
                if (core._tickCount <= OpeningHeroLastTick)
                    opening.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3:R},{4:R},{5:R},{6:R}\n",
                        core._tickCount, side, position, tile.x, tile.y, target.x, target.y);
                heroes.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R}\n",
                    core._tickCount, side, position, tile.x, tile.y, target.x, target.y, next.x, next.y, player.CurrentHp);
            }
    }

    private static float NexusHp(MobaCoreGame core, int side)
    {
        return core._map._towers[side][MobaCoreTowerType.Nexus].CurrentHp;
    }

    private static void WriteResult(MobaCoreGame core, EMTeamMember[][] rosters, string output, int seed)
    {
        var players = new StringBuilder("side,position,playerTemplate,hero,skill,kills,deaths,assists,lastHits,gold\n");
        for (int side = 0; side < rosters.Length; side++)
        {
            for (int position = 0; position < RosterSize; position++)
            {
                var member = rosters[side][position];
                var player = core._teams[side]._players[position];
                var stats = player._playerStatistics;
                players.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9:R}\n",
                    side, (MobaPlayerPosition)position, member._data.dataRandomId, member.mobaGameUseHero, member.mobaGameUseHeroSkill,
                    stats.kill, stats.dead, stats.assist, stats.killCreep, player.GoldHave);
            }
        }

        File.WriteAllText(Path.Combine(output, "players.csv"), players.ToString());

        string result = string.Format(CultureInfo.InvariantCulture,
            "seed={0}\ntick={1}\nseconds={2}\ntickLimit={3}\nend={4}\nscore={5},{6}\n",
            seed, core._tickCount, core.RealTime, QuickMatchLimitSeconds / core._perTickTime,
            core.RealTime >= QuickMatchLimitSeconds ? "timeLimit" : "nexusDestroyed",
            core._teams[0]._statistics._score, core._teams[1]._statistics._score);
        File.WriteAllText(Path.Combine(output, "result.txt"), result);

        var referenceRandom = new System.Random(40102);
        var draws = new StringBuilder("seed=40102\nNext()\n");
        for (int i = 0; i < 8; i++)
            draws.Append(referenceRandom.Next().ToString(CultureInfo.InvariantCulture)).Append('\n');

        referenceRandom = new System.Random(40102);
        draws.Append("NextDouble()\n");
        for (int i = 0; i < 8; i++)
            draws.Append(referenceRandom.NextDouble().ToString("R", CultureInfo.InvariantCulture)).Append('\n');

        File.WriteAllText(Path.Combine(output, "random-40102.txt"), draws.ToString());
    }
}
