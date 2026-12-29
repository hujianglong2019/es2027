using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using ESportsClub.Simulation;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;
using Lane = ESportsClub.Simulation.LegacyMobaLane;
using Tower = ESportsClub.Simulation.LegacyMobaTowerType;

public static class LegacyMobaLaneActionValidation
{
    public static void Run()
    {
        VerifyOriginalOpening();
        VerifyLaneDuringSuspendedEvent();
        VerifyLaneCanReachNexus();
        VerifyJungleAndRecall();
        VerifyJungleCampReselection();
        VerifyContestedRecall();
        VerifyOriginalSkillTable();
        VerifyLaneRewardsAndAuras();
        Debug.Log("Legacy MOBA lane action validation passed.");
    }

    private static void VerifyOriginalOpening()
    {
        var arena = new Arena();
        IReadOnlyList<LegacyMobaHeroActor>[] teams = { arena.Blue, arena.Red };
        // Original Steam replay input for 2017-02-03, immediately after MobaCoreGame.Init.
        float[] expectedFloors =
        {
            0.739746451f, 0.784631133f, 0.732221067f, 0.7291909f, 0.716568768f,
            0.7529599f, 0.7651859f, 0.764095843f, 0.7073121f, 0.7188956f
        };
        for (int side = 0; side < teams.Length; side++)
            for (int role = 0; role < teams[side].Count; role++)
                Check(teams[side][role].MinimumCombatHealthFraction == expectedFloors[side * 5 + role],
                    $"Original seeded combat health floor for side {side}, role {role}.");

        // The first moving tick chooses the closest live camp on each side, then follows the native route.
        arena.Field.Tick(21);
        foreach (var side in teams)
            foreach (var hero in side)
                hero.Tick(21);
        Check(arena.Blue[(int)Role.Jungle].Travel.Target == new Vector2Int(4, 7) &&
            arena.Red[(int)Role.Jungle].Travel.Target == new Vector2Int(13, 10),
            "Original opening jungle targets.");
        Check(arena.Blue[(int)Role.Mid].Travel.Target == new Vector2Int(7, 7) &&
            arena.Red[(int)Role.Mid].Travel.Target == new Vector2Int(10, 10),
            "Original opening middle-lane targets.");
    }

    private static void VerifyLaneDuringSuspendedEvent()
    {
        var arena = new Arena();
        var hero = arena.Blue[(int)Role.Top];
        var encounter = (LegacyMobaScheduledEvent)Activator.CreateInstance(typeof(LegacyMobaScheduledEvent),
            BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { LegacyMobaEventType.Combat, 0 }, null);
        hero.SetScheduledEvent(encounter);
        arena.Actions.AssignTemporaryLane(hero, Lane.MidLane, 2);

        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Type actions = typeof(LegacyMobaLaneActions);
        var advance = actions.GetMethod("AdvanceTemporaryLane", flags);
        var decide = actions.GetMethod("TickDecision", flags);
        advance.Invoke(arena.Actions, new object[] { hero });
        decide.Invoke(arena.Actions, new object[] { hero, 21, true });
        Check(hero.ScheduledEvent == encounter && hero.Travel.Target == arena.Field.GetLaneFront(0, Lane.MidLane),
            "Suspended encounters let heroes use a temporary route without clearing their event.");

        advance.Invoke(arena.Actions, new object[] { hero });
        decide.Invoke(arena.Actions, new object[] { hero, 22, true });
        Check(hero.ScheduledEvent == encounter && hero.Travel.Target == arena.Field.GetLaneFront(0, Lane.TopLane),
            "The temporary route expires after its original number of ticks while an event is suspended.");
    }

    private static void VerifyLaneCanReachNexus()
    {
        var arena = new Arena();
        var top = arena.Blue[0];
        var nexus = arena.Field.GetTower(1, Tower.Nexus);
        for (int tick = 21; tick <= 1200 && !nexus.IsDead; tick++)
        {
            arena.Field.Tick(tick);
            top.Tick(tick);
        }

        Check(nexus.IsDead && nexus.LastAttackingPlayer == top,
            "An advancing hero must reach and attack the actual enemy Nexus.");
        Check(arena.Field.GetTower(1, Tower.OuterTowerTop).IsDead &&
            arena.Field.GetTower(1, Tower.InnerTowerTop).IsDead &&
            arena.Field.GetTower(1, Tower.InhibTowerTop).IsDead,
            "The lane is opened by destroying its outer, inner, and inhibitor towers.");
        Check(arena.Field.TowerKills(0) >= 4, "Actual world tower totals include the destroyed Nexus.");
        Debug.Log($"One-lane push ended at tick {arena.Field.TickCount} with {arena.Field.TowerKills(0)} destroyed towers.");
    }

    private static void VerifyJungleAndRecall()
    {
        var arena = new Arena();
        var jungle = arena.Blue[(int)Role.Jungle];
        Check(arena.Actions.GetAssignedLane(jungle) == Lane.None, "The opening jungler starts without a lane task.");
        int killedCamps = 0;
        foreach (LegacyMobaMonsterType camp in Enum.GetValues(typeof(LegacyMobaMonsterType)))
            arena.Field.GetMonster(0, camp).Killed += attacker =>
            {
                if (attacker == jungle)
                    killedCamps++;
            };

        for (int tick = 21; tick <= 300 && killedCamps == 0; tick++)
        {
            arena.Field.Tick(tick);
            jungle.Tick(tick);
        }
        Check(killedCamps > 0, "The jungler must reach and kill a real spawned camp.");

        int lastTick = arena.Field.TickCount;
        var fountain = new Vector2Int(0, 0);
        Check(jungle.Position != fountain, "The jungler must move away from its fountain.");
        jungle.CurrentHealth = 1;
        var startingTile = jungle.Position;
        for (int tick = lastTick + 1; tick <= lastTick + 2; tick++)
        {
            arena.Field.Tick(tick);
            jungle.Tick(tick);
            Check(jungle.Position == startingTile && jungle.CurrentHealth == 1, "Recall stops movement while channeling.");
        }
        arena.Field.Tick(lastTick + 3);
        jungle.Tick(lastTick + 3);
        Check(jungle.Position == fountain && jungle.CurrentHealth == jungle.MaximumHealth,
            "The third recall update returns the hero to its own fountain and restores health.");
    }

    private static void VerifyJungleCampReselection()
    {
        var arena = new Arena();
        var jungle = arena.Blue[(int)Role.Jungle];
        for (int tick = 21; tick <= 40; tick++)
            arena.Field.Tick(tick);

        arena.Actions.TickDecision(jungle, 40);
        Check(jungle.Travel.Target == new Vector2Int(4, 7), "The first jungle decision targets the nearest camp.");
        typeof(LegacyMobaBattlefieldPlayer).GetProperty(nameof(jungle.Position)).SetValue(jungle, new Vector2Int(10, 3));

        arena.Actions.TickDecision(jungle, 41);
        Check(jungle.Travel.Target == new Vector2Int(4, 7), "An uninterrupted jungler keeps its current live camp.");

        arena.Actions.TickDecision(jungle, 43);
        Check(jungle.Travel.Target == new Vector2Int(10, 3),
            "Returning from an event reselects the closest live camp from the new position.");
    }

    private static void VerifyContestedRecall()
    {
        var arena = new Arena();
        var blue = arena.Blue[(int)Role.Mid];
        var red = arena.Red[(int)Role.Mid];
        for (int tick = 21; tick <= 80; tick++)
        {
            arena.Field.Tick(tick);
            blue.Tick(tick);
            red.Tick(tick);
            if (LegacyMobaBattlefield.GridDistance(blue.Position, red.Position) > 2)
                continue;

            red.CurrentHealth = 1;
            Check(arena.Actions.TickRecall(red) && red.Travel.MovementEnabled &&
                red.Travel.Target == new Vector2Int(17, 17),
                "A threatened hero heads toward its fountain instead of channeling in enemy range.");
            red.Travel.AdvanceMovement(false, () => { }, _ => true);
            red.Travel.AdvanceMovement(false, () => { }, _ => true);
            Check(red.Travel.Position != new Vector2Int(17, 17),
                "Choosing a safe recall does not teleport the hero.");
            return;
        }

        throw new InvalidOperationException("The two middle-lane heroes must meet to exercise threatened recall.");
    }

    private static void VerifyOriginalSkillTable()
    {
        var arena = new Arena();
        var blue = arena.Blue[(int)Role.Top];
        var red = arena.Red[(int)Role.Top];
        int lost = 0;
        for (int attempt = 0; attempt < 20; attempt++)
            lost += (int)arena.Actions.LostCreeps(blue, new LegacyMobaBattlefieldPlayer[] { red }, true);
        Check(lost > 0, "Original skill 104 must deny last hits against its countered opponent.");
        Check(arena.Actions.LostCreeps(red, new LegacyMobaBattlefieldPlayer[] { blue }, true) == 0,
            "The lower mastery hero cannot deny minions from the higher mastery hero.");
    }

    // In the shipped player both creep rewards use the attacker's counter row, even at higher mastery.
    // Use a separate actor RNG so that hero creation cannot advance the lane effect stream.
    private static void VerifyLaneRewardsAndAuras()
    {
        var actions = new LegacyMobaLaneActions(new LegacyMobaRandom(17729));
        var actors = new LegacyMobaRandom(1);
        var catalog = LegacyMobaHeroCatalog.LoadOriginal();
        LegacyMobaHeroActor Hero(int side, int skill, int stars, Role role = Role.Top)
        {
            var starter = Arena.CreateStarter(side, role);
            Arena.Set(starter, "ActiveSkillEffectId", skill);
            Arena.Set(starter, "HeroSkillLevel", stars);
            return new LegacyMobaHeroActor(side, starter, catalog, actors, actions);
        }

        foreach (var row in new[] { (0, 0, 0), (1, 0, 0), (2, 0, 0), (3, 0, 0), (4, 0, 0), (5, 0, 0),
            (104, 2772, 2781), (204, 1698, 1774), (304, 2757, 2816) })
        {
            var (skill, expectedGold, expectedXp) = row;
            int gold = 0, xp = 0, denied = 0;
            for (int stars = 1; stars <= 5; stars++)
            {
                var enemies = new LegacyMobaBattlefieldPlayer[] { Hero(0, skill, stars) };
                foreach (int rival in new[] { 1, 101, 201, 301, 401 })
                foreach (int mastery in new[] { 1, 3, 5 })
                {
                    var victim = Hero(1, rival, mastery);
                    int before = gold;
                    for (int wave = 0; wave < 96; wave++)
                    {
                        gold += (int)actions.LostCreeps(victim, enemies, true);
                        xp += (int)actions.LostCreeps(victim, enemies, false);
                    }
                    if (gold != before)
                        denied++;
                }
            }
            Check(gold == expectedGold && xp == expectedXp && denied == (skill < 100 ? 0 : 36),
                $"Lane skill {skill}: denied gold on {gold} minions and XP on {xp}, across {denied} matchups.");
        }

        var skills = typeof(LegacyMobaLaneActions).GetField("skills", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(actions);
        var bonus = (Func<LegacyMobaHeroActor, LegacyMobaBattlefieldPlayer, LegacyMobaBattlefield, float>)
            skills.GetType().GetMethod("ConsumeBonusHits").CreateDelegate(
                typeof(Func<LegacyMobaHeroActor, LegacyMobaBattlefieldPlayer, LegacyMobaBattlefield, float>), skills);
        var map = LegacyMobaMap.LoadOriginal();
        foreach (int skill in new[] { 401, 402, 403, 404 })
        for (int stars = 1; stars <= 5; stars++)
        {
            var support = Hero(0, skill, stars);
            var buddy = Hero(0, 0, stars, Role.Jungle);
            var rival = Hero(1, 0, stars);
            var field = new LegacyMobaBattlefield(map, new[] { support, buddy }, new[] { rival });
            foreach (var hero in new[] { support, buddy, rival })
                typeof(LegacyMobaBattlefieldPlayer).GetProperty(nameof(hero.Position)).SetValue(hero, new Vector2Int(10, 3));
            float own = 0, enemy = 0, ally = 0;
            for (int hit = 0; hit < 120; hit++)
            {
                enemy += bonus(rival, support, field);
                own += bonus(support, rival, field);
                ally += bonus(buddy, rival, field);
            }
            // The release checks both aura types on the attacking side. Only I and III buff allies.
            int expected = skill == 401 ? 120 / (8 - stars) : skill == 403 ? 120 / (9 - stars) : 0;
            Check(enemy == 0 && own == 0 && ally == expected,
                $"Support {skill} at mastery {stars}: enemy {enemy}, self {own}, ally {ally}.");
        }
        Debug.Log("Release lane rewards matched 675 matchups and 20 support auras.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class Arena
    {
        public readonly LegacyMobaLaneActions Actions;
        public readonly LegacyMobaHeroActor[] Blue = new LegacyMobaHeroActor[5];
        public readonly LegacyMobaHeroActor[] Red = new LegacyMobaHeroActor[5];
        public readonly LegacyMobaBattlefield Field;

        public Arena()
        {
            var random = new LegacyMobaRandom(1729);
            var heroes = LegacyMobaHeroCatalog.LoadOriginal();
            Actions = new LegacyMobaLaneActions(random);
            for (int role = 0; role < Blue.Length; role++)
                Blue[role] = new LegacyMobaHeroActor(0, CreateStarter(0, (Role)role), heroes, random, Actions);
            for (int role = 0; role < Red.Length; role++)
                Red[role] = new LegacyMobaHeroActor(1, CreateStarter(1, (Role)role), heroes, random, Actions);

            Field = new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), Blue, Red);
            Actions.BindBattlefield(Field);
        }

        public static Starter CreateStarter(int side, Role role)
        {
            var starter = (Starter)FormatterServices.GetUninitializedObject(typeof(Starter));
            int slot = side * 5 + (int)role + 1;
            Set(starter, "MemberId", slot);
            Set(starter, "HeroId", slot);
            Set(starter, "Lane", role);
            Set(starter, "RecallHealthFraction", 0.5f);
            Set(starter, "Abilities", Array.AsReadOnly(new[] { 60f, 60f, 60f, 60f, 60f }));
            if (role == Role.Top)
            {
                Set(starter, "ActiveSkillEffectId", side == 0 ? 201 : 104);
                Set(starter, "HeroSkillLevel", side == 0 ? 1 : 2);
            }
            return starter;
        }

        public static void Set(Starter starter, string property, object value)
        {
            typeof(Starter).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(starter, value);
        }
    }
}
