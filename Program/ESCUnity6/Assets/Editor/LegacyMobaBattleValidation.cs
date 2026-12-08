using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ESportsClub.Simulation;
using UnityEngine;
using Lane = ESportsClub.Simulation.LegacyMobaLane;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

public static class LegacyMobaBattleValidation
{
    public static void Run()
    {
        VerifyOriginalDamage();
        VerifyAmbientFight();
        VerifyScheduledCombatTowerProtection();
        VerifyGankRewards();
        VerifyOrdinaryRewards();
        VerifyAttractionAndRetreat();
        Debug.Log("Legacy MOBA battle validation passed.");
    }

    private static void VerifyOriginalDamage()
    {
        // From the original Steam MobaCorePlayer.Attack with its random reset to 40102.
        var modifiers = new LegacyMobaAttackModifiers(1.0862211f, 0.3f, -0.2f, 0, 0, 0, 0);
        float rolled = LegacyMobaQuickBattle.ComputeRolledDamage(55, true, modifiers, new LegacyMobaRandom(40102));
        Check(Near(rolled, 170.570313f), "Original gank hit");
        float received = LegacyMobaQuickBattle.ComputeDefendedDamage(rolled, 1, new LegacyMobaDefenseModifiers(0.15f, true));
        Check(Near(received, 170.570313f), "Original counter bypasses protection");
        Check(Near(LegacyMobaQuickBattle.ComputeDefendedDamage(200, 11, new LegacyMobaDefenseModifiers(0.9f, false)),
            55.1724138f), "Protection cap and champion level mitigation");
        Check(Near(LegacyMobaQuickBattle.ComputeDefendedDamage(11, 18, new LegacyMobaDefenseModifiers(0.2f, false)), 10f),
            "Received damage has a floor");

        var attacker = new Fighter(0, Role.Top);
        Check(attacker.GetRespawnDelayTicks(1) == 0 && attacker.GetRespawnDelayTicks(60) == 3,
            "The original truncates respawn seconds to game ticks");
        var target = new Fighter(1, Role.Top) { CurrentHealth = 12 };
        Check(target.ReceiveDamage(attacker, 200) == 11 && target.CurrentHealth == 1 && target.Deaths == 0,
            "Original damage outside a ready event leaves a 12 HP target at 1 HP");
        target.Late = true;
        Check(target.ReceiveDamage(attacker, 1) == 0 && target.CurrentHealth == 700,
            "Late damage outside a ready event enforces the original health floor");
    }

    private static void VerifyAmbientFight()
    {
        var blue = new Fighter(0, Role.Top);
        var red = new Fighter(1, Role.Top);
        var fight = new LegacyMobaTeamFight(new[] { blue }, new[] { red }, Vector2Int.zero, 90);
        Check(!fight.Tick() && !fight.IsTeamFight && blue.IsInTeamFight && red.IsInTeamFight, "Both sides hold the fight tile");

        var blueJoin = new Fighter(0, Role.Mid);
        var redJoin = new Fighter(1, Role.Mid);
        redJoin.MoveTo(Vector2Int.one);
        fight.Join(blueJoin);
        fight.Join(redJoin);
        fight.Join(redJoin);
        Check(fight.IsTeamFight && fight.GetPlayers(1).Count == 2, "Join once by side");

        red.CurrentHealth = 0;
        Check(!fight.Tick(), "The original independently tests occupancy and living engagement");
        red.MoveTo(Vector2Int.one);
        Check(fight.Tick() && fight.HasEnded && !blue.IsInTeamFight && !redJoin.IsInTeamFight && !fight.Tick(),
            "Leaving the tile ends the map fight exactly once");
    }

    private static void VerifyScheduledCombatTowerProtection()
    {
        var blue = Enum.GetValues(typeof(Role)).Cast<Role>().Select(role => new Fighter(0, role)).ToArray();
        var red = Enum.GetValues(typeof(Role)).Cast<Role>().Select(role => new Fighter(1, role)).ToArray();
        var battlefield = new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), blue, red);
        var tower = battlefield.GetTower(1, LegacyMobaTowerType.OuterTowerMid);
        var scheduler = new LegacyMobaEventScheduler(new LegacyMobaRandom(40102), new TestWorld());
        scheduler.Tick(300);
        var encounter = scheduler.ActiveEvent;
        Check(encounter?.Type == LegacyMobaEventType.Combat, "The scheduled middle encounter is a team fight");

        var redRoles = encounter.AttackingSide == 1 ? encounter.Attackers : encounter.Defenders;
        var redParticipant = red[(int)redRoles[0]];
        redParticipant.SetScheduledEvent(encounter);
        tower.ReceiveDamage(blue[0], tower.MaximumHealth);
        Check(tower.CurrentHealth == 1 && battlefield.TowerKills(0) == 0,
            "A defender gathering for scheduled combat protects the tower from lethal damage");

        redParticipant.SetScheduledEvent(null);
        _ = new LegacyMobaTeamFight(new[] { blue[0] }, new[] { redParticipant }, Vector2Int.zero, 900);
        tower.ReceiveDamage(blue[0], 1);
        Check(tower.IsDead && battlefield.TowerKills(0) == 1,
            "The tower can fall after the scheduled event clears, even during an ambient skirmish");
    }

    private static void VerifyGankRewards()
    {
        var encounter = StartGank();
        var target = new Fighter(0, Role.Mid) { CurrentHealth = 12 };
        var jungler = new Fighter(1, Role.Jungle);
        var mid = new Fighter(1, Role.Mid) { AssignedLane = Lane.MidLane };
        Check(target.ReceiveDamage(mid, 4) == 4, "A pre-gank contributor can earn the assist");
        var rules = new BattleRules();
        var hits = new List<LegacyMobaBattleHit>();
        var battle = new LegacyMobaQuickBattle(encounter, new[] { target }, new[] { jungler, mid },
            new LegacyMobaRandom(40102), rules);
        battle.Hit += hits.Add;
        Check(battle.AdvanceRound() && !battle.AdvanceRound() && battle.Outcome?.WinningSide == 1,
            "Gank can end in its initiative round");
        Check(hits.Count == 1 && hits[0].GankInitiative && hits[0].Attacker == jungler && rules.RoundAges.Count == 0,
            "Only roamers get initiative and it does not age round effects");
        Check(target.IsDead && target.Deaths == 1 && jungler.Kills == 1 && mid.Assists == 1 &&
            jungler.Gold == 250 && mid.Gold == 100 && jungler.Experience == 400 && mid.Experience == 400,
            "The real lethal hit records KDA, kill and assist gold, and shared gank experience");
        Check(target.ReceiveDamage(jungler, 500) == 0 && jungler.Kills == 1 && target.Deaths == 1, "Dead units cannot be killed twice");
    }

    private static void VerifyOrdinaryRewards()
    {
        var encounter = StartGank();
        var target = new Fighter(0, Role.Mid) { CurrentHealth = 12 };
        var jungler = new Fighter(1, Role.Jungle) { AssignedLane = Lane.MidLane };
        var mid = new Fighter(1, Role.Mid) { AssignedLane = Lane.MidLane };
        var rules = new BattleRules();
        var battle = new LegacyMobaQuickBattle(encounter, new[] { target }, new[] { jungler, mid },
            new LegacyMobaRandom(40102), rules);

        Check(battle.AdvanceRound() && !target.IsDead && battle.CompletedRounds == 0, "Gank skips lane incumbents");
        Check(battle.AdvanceRound() && battle.CompletedRounds == 1 && battle.Outcome?.WinningSide == 1,
            "Ordinary round runs lower agility first");
        Check(jungler.Experience == 105 && mid.Experience == 105 && rules.AttackTypes.SequenceEqual(new LegacyMobaEventType?[] { null }),
            "The normal round uses the next-level difference and clears gank-only effects");
        Check(rules.RoundAges.SequenceEqual(new[] { jungler, mid, target }), "Round effects age red first, including dead players");
    }

    private static void VerifyAttractionAndRetreat()
    {
        var scheduler = new LegacyMobaEventScheduler(new LegacyMobaRandom(40102), new TestWorld());
        scheduler.Tick(300);
        var encounter = scheduler.ActiveEvent;
        var blue = (encounter.AttackingSide == 0 ? encounter.Attackers : encounter.Defenders)
            .Select(role => new Fighter(0, role, attack: 1) { TurnSpeed = 0 }).ToArray();
        var red = (encounter.AttackingSide == 1 ? encounter.Attackers : encounter.Defenders)
            .Select(role => new Fighter(1, role, attack: 1) { TurnSpeed = 20 }).ToArray();

        var rules = new BattleRules { IgnoreTarget = Role.Support };
        var battle = new LegacyMobaQuickBattle(encounter, blue, red, new LegacyMobaRandom(40102), rules, 1);
        var hits = new List<LegacyMobaBattleHit>();
        battle.Hit += hits.Add;
        Check(battle.AdvanceRound() && battle.Outcome?.DefenderRetreated == true &&
            battle.Outcome.Value.WinningSide == encounter.AttackingSide && hits.Count == 10,
            "Original fight-and-retreat timer ends after the chosen full round");
        Check(hits[0].Target.Side == 1 && hits[0].Target.Role == Role.Support && red.Concat(blue).All(fighter => !fighter.IsDead),
            "Target override is rolled before attraction, and retreat does not create kills");
    }

    private static LegacyMobaScheduledEvent StartGank()
    {
        var scheduler = new LegacyMobaEventScheduler(new LegacyMobaRandom(40102), new TestWorld());
        scheduler.Tick(60);
        return scheduler.ActiveEvent;
    }

    private static bool Near(float first, float second) => Mathf.Abs(first - second) < 0.0001f;

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("MOBA battle validation failed. " + message);
    }

    private sealed class Fighter : LegacyMobaFighter
    {
        internal Fighter(int side, Role role, float attack = 100) : base(side, CreateStarter(role), 1000, attack) { }

        private static Starter CreateStarter(Role role)
        {
            var starter = (Starter)FormatterServices.GetUninitializedObject(typeof(Starter));
            typeof(Starter).GetField("<Lane>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(starter, role);
            return starter;
        }

        internal float Gold, Experience, TurnSpeed;
        internal bool Late;
        internal Lane? AssignedLane;
        internal void MoveTo(Vector2Int tile) => Position = tile;
        public override bool HasLaneTask(Lane lane) => AssignedLane == lane;
        public override int ChampionLevel => 1;
        public override float ExperienceToNextLevel => 280;
        public override bool InLatePhase => Late;
        public override float MinimumCombatHealthFraction => 0.7f;
        public override float BattlePower => CurrentHealth * GetAttack();
        public override float Agility => TurnSpeed + (1 - Side) * 10 + (int)Role;
        public override float Spirit => 0f;
        public override void Tick(int tick) { }
        public override void ChangeSpirit(float delta) { }
        public override void AwardCreepExperience(float sharedExperience, float experiencePerMinion) { }
        public override void AwardCreepLastHits(IReadOnlyList<LegacyMobaCreepType> minions, int spawnGameSeconds) { }
        public override void AddGold(float value) => Gold += value;
        public override void AddExperience(float value) => Experience += value;
        public override float GetFarmBonus(IReadOnlyList<LegacyMobaBattlefieldPlayer> nearbyAllies) => 0;
        public override void AddMonsterBuff(LegacyMobaMonsterType type, LegacyMobaMonsterBuff? buff) { }
    }

    private sealed class BattleRules : ILegacyMobaQuickBattleRules
    {
        internal readonly List<LegacyMobaEventType?> AttackTypes = new();
        internal readonly List<LegacyMobaFighter> RoundAges = new();
        internal Role? IgnoreTarget;
        public float IgnoreAttractionChance(LegacyMobaFighter attacker, Role target) => IgnoreTarget == target ? 1f : 0f;
        public float AttractionChance(LegacyMobaFighter target) => 0;
        public LegacyMobaAttackModifiers AttackModifiers(LegacyMobaFighter attacker, LegacyMobaFighter target,
            IReadOnlyList<LegacyMobaFighter> allies, IReadOnlyList<LegacyMobaFighter> enemies, LegacyMobaEventType? type)
        {
            AttackTypes.Add(type);
            return default;
        }
        public LegacyMobaDefenseModifiers DefenseModifiers(LegacyMobaFighter target, LegacyMobaFighter attacker,
            IReadOnlyList<LegacyMobaFighter> attackingAllies) => default;
        public void AdvanceOptionRound(LegacyMobaFighter fighter) => RoundAges.Add(fighter);
    }

    private sealed class TestWorld : ILegacyMobaEventWorld
    {
        public LegacyMobaEventSide GetSide(int side) => new(0, 0, 0, 0, 4, 0);
        public LegacyMobaEventWave GetLaneWave(int side, Lane lane) => new(true, 0, false, false, false, false);
        public IReadOnlyList<Role> GetLanePlayers(int side, Lane lane) => Array.Empty<Role>();
        public bool IsDead(int side, Role position) => false;
        public bool HasTask(int side, Role position) => false;
        public void AssignLane(int side, Role position, Lane lane) { }
        public void ApplyPhase(LegacyMobaEventPhase phase, int spiritRetention) { }
        public void ApplyStrategy(int inferiorSide, bool refreshDefence, bool inLate, bool deepLate,
            Lane dominantLane, float advantagePushMultiplier) { }
    }
}
