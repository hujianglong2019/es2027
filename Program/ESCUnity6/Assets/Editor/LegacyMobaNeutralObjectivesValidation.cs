using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using ESportsClub.Simulation;
using UnityEngine;
using Camp = ESportsClub.Simulation.LegacyMobaMonsterType;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

public static class LegacyMobaNeutralObjectivesValidation
{
    public static void Run()
    {
        var catalog = LegacyMobaHeroCatalog.LoadOriginal();
        CheckCamp(catalog);
        CheckDragon(catalog);
        CheckBaron(catalog);
        Debug.Log("Original MOBA neutral objectives validated.");
    }

    private static void CheckCamp(LegacyMobaHeroCatalog catalog)
    {
        var (world, blue, red) = CreateWorld(catalog);
        var blueGromp = world.GetMonster(0, Camp.Gromp);
        var redGromp = world.GetMonster(1, Camp.Gromp);
        Check(blueGromp.Position == (3, 10) && redGromp.Position == (14, 7), "mirrored jungle locations");
        for (int tick = world.TickCount + 1; tick <= 36; tick++)
            world.Tick(tick);
        Check(blueGromp.IsDead && redGromp.IsDead, "108 seconds is before Gromp appears");
        world.Tick(37);
        Check(blueGromp.HasSpawned && redGromp.HasSpawned, "111 seconds is the first tick past Gromp's threshold");

        var killer = blue[(int)Role.Top];
        killer.AddExperience(130);
        Near(blueGromp.ReceiveDamage(killer, 2000), 2000, "hit uses the monster health path");
        Near(killer.Gold, 100 * (1 + -(100 - 70) / 135f), "ordinary camp pays farm-adjusted gold");
        Check(killer.ChampionLevel == 1, "Gromp awards 150 experience, reaching but not exceeding 280");
        killer.AddExperience(0.125f);
        Check(killer.ChampionLevel == 2, "experience crosses the original threshold");
        Check(blue[1].Gold == 0 && red[0].Gold == 0 && world.DragonKills(0) == 0,
            "ordinary camp pays the killer alone and does not score a dragon");
    }

    private static void CheckDragon(LegacyMobaHeroCatalog catalog)
    {
        var (world, blue, red) = CreateWorld(catalog);
        var first = world.GetMonster(0, Camp.Dragon);
        var second = world.GetMonster(1, Camp.Dragon);
        Check(first != second && first.Position == (11, 5) && second.Position == first.Position,
            "the original map creates two separate dragon actors on one tile");

        Tick(first, 3600);
        Tick(first, 7200);
        Check(!first.HasSpawned && first.IsDead, "no dragon by either original match time limit");

        const int firstDragonTime = 9_999_150;
        Tick(first, firstDragonTime - 3);
        Check(!first.HasSpawned && first.IsDead, "still dead on the preceding 3-second tick");
        Tick(first, firstDragonTime);
        Tick(second, firstDragonTime);
        Near(first.CurrentHealth, 3500, "dragon first spawn HP");
        Near(first.GetAttack(), 0, "original respawn overwrites dragon attack with zero");

        var killer = red[(int)Role.Top];
        killer.AddExperience(80);
        red[(int)Role.Jungle].AddExperience(279);
        first.ReceiveDamage(killer, 3500);
        Check(first.IsDead && second.CurrentHealth == 3500, "killing one dragon leaves the other alive");
        Check(world.DragonKills(0) == 0 && world.DragonKills(1) == 1, "dragon count follows the killer's side");
        Near(killer.Gold, 25, "dragon personal gold ignores farm penalty");
        Check(killer.ChampionLevel == 1 && red[1].ChampionLevel == 1 && red[1].Gold == 0,
            "dragon awards 200 XP to the killer and zero team gold or XP");
        killer.AddExperience(0.125f);
        Check(killer.ChampionLevel == 2, "dragon XP reached exactly 280 before the additional award");
        Near(first.ReceiveDamage(killer, 100), 0, "an already dead dragon cannot pay again");
        Check(world.DragonKills(1) == 1 && killer.Gold == 25, "no duplicate dragon settlement");

        foreach (var hero in red)
        {
            float healthWithoutBuff = hero == killer ? 532 : 450;
            hero.ReturnToFountain();
            Near(hero.MaximumHealth, healthWithoutBuff * 0.15f + healthWithoutBuff, "dragon grants 15% HP to all allies");
        }
        foreach (var hero in blue)
        {
            hero.ReturnToFountain();
            Near(hero.MaximumHealth, 450, "enemy side receives no dragon buff");
        }

        var beneficiary = red[1];
        for (int tick = 0; tick < 179; tick++)
            beneficiary.Tick(LegacyMobaMatchClock.StartingTick + tick + 1);
        beneficiary.ReturnToFountain();
        float health = 450 + beneficiary.GoldHealthForFixture();
        Near(beneficiary.MaximumHealth, health + health * 0.15f, "dragon buff retained for 179 player ticks");
        beneficiary.Tick(LegacyMobaMatchClock.StartingTick + 180);
        beneficiary.ReturnToFountain();
        Near(beneficiary.MaximumHealth, 450 + beneficiary.GoldHealthForFixture(), "dragon buff expires on tick 180");

        for (int tick = 1; tick < 120; tick++)
            Tick(first, firstDragonTime + tick * 3);
        Check(first.IsDead && first.RespawnCountdown == 3, "dragon still dead at 357 seconds after the kill");
        Tick(first, firstDragonTime + 360);
        Check(first.CurrentHealth == 3500 && first.RespawnCountdown == 0 && first.DamageByPlayer.Count == 0,
            "dragon respawns at 360 seconds with a fresh assist record");
    }

    private static void CheckBaron(LegacyMobaHeroCatalog catalog)
    {
        var (world, blue, red) = CreateWorld(catalog);
        var baron = world.GetMonster(0, Camp.BaronNashor);
        Tick(baron, 9_991_200);
        var killer = blue[(int)Role.Top];
        baron.ReceiveDamage(killer, 6400);
        float expectedGold = 25;
        for (int i = 0; i < 5; i++)
            expectedGold += 300 * (1 + -(100 - 70) / 135f);
        Near(killer.Gold, expectedGold, "Baron's five gold shares pay the original killer");
        Check(killer.ChampionLevel == 7 && blue[1].ChampionLevel == 1 && blue[1].Gold == 0 && red[0].Gold == 0,
            "Baron's five XP shares pay the original killer");
        Near(blue[1].GetAttack(), 55 + 55 * 0.15f, "Baron buff goes to each teammate");
        Check(world.DragonKills(0) == 0, "Baron does not increment Dragon statistics");
    }

    private static int GoldHealthForFixture(this LegacyMobaHeroActor hero) => (int)(hero.Gold / 100 * 1.5f * 6);

    private static void Tick(LegacyMobaMonsterCombat monster, int seconds) =>
        monster.Tick(seconds, LegacyMobaMatchClock.SecondsPerTick, Array.Empty<LegacyMobaCombatActor>);

    private static (LegacyMobaBattlefield World, LegacyMobaHeroActor[] Blue, LegacyMobaHeroActor[] Red)
        CreateWorld(LegacyMobaHeroCatalog catalog)
    {
        var blue = CreateSide(catalog, 0);
        var red = CreateSide(catalog, 1);
        return (new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), blue, red), blue, red);
    }

    private static LegacyMobaHeroActor[] CreateSide(LegacyMobaHeroCatalog catalog, int side)
    {
        var heroes = new LegacyMobaHeroActor[5];
        for (int i = 0; i < heroes.Length; i++)
        {
            var starter = (Starter)FormatterServices.GetUninitializedObject(typeof(Starter));
            SetStarter(starter, "Lane", (Role)i);
            SetStarter(starter, "HeroId", 1);
            SetStarter(starter, "Abilities", new[] { 50f, 65f, 70f, 75f, 80f });
            heroes[i] = new LegacyMobaHeroActor(side, starter, catalog, new LegacyMobaRandom(40201), new IdleActions());
        }
        return heroes;
    }

    private static void SetStarter(Starter starter, string name, object value) =>
        typeof(Starter).GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(starter, value);

    private static void Near(float actual, float expected, string label) =>
        Check(Math.Abs(actual - expected) < 0.0002f, $"{label}: expected {expected}, got {actual}");

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
    }

    private sealed class IdleActions : ILegacyMobaHeroActions
    {
        public void TickDecision(LegacyMobaHeroActor hero, int tick) { }
        public void TickSkills(LegacyMobaHeroActor hero) { }
        public bool HasLaneTask(LegacyMobaHeroActor hero, LegacyMobaLane lane) => false;
        public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold) => 0;
    }
}
