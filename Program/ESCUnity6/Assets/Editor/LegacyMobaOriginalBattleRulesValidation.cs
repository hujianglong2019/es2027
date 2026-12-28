using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using ESportsClub.Simulation;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

public static class LegacyMobaOriginalBattleRulesValidation
{
    public static void Run()
    {
        var catalog = LegacyMobaHeroCatalog.LoadOriginal();
        int minute = 15;
        var rules = LegacyMobaOriginalBattleRules.LoadOriginal(() => minute);
        var master = MakeHero(catalog, 0, Role.Adc, 1, 101, 3);
        var partner = MakeHero(catalog, 0, Role.Top, 25, 101, 4);
        var support = MakeHero(catalog, 0, Role.Support, 9, 0, 0);
        var tank = MakeHero(catalog, 1, Role.Mid, 5, 201, 3);
        var allies = new LegacyMobaFighter[] { master, partner, support };
        var enemies = new LegacyMobaFighter[] { tank };

        Near(rules.AttractionChance(master), 0.075f * 4, "fighter attraction");
        Near(rules.IgnoreAttractionChance(master, Role.Mid), 0.02f * 4, "fighter target bypass");
        Near(rules.IgnoreAttractionChance(master, Role.Top), 0, "other enemy lane stays unaffected");

        var attack = rules.AttackModifiers(master, tank, allies, enemies, LegacyMobaEventType.Combat);
        Near(attack.PlayerAttributes, (65 + 65 * 80f / 100 / 4) / 0.4f / 100, "carry receives support attribute");
        Near(attack.ChampionRole, 0.05f * 6, "first master attack uses odd bonus");
        Near(attack.Gold, -0.2f, "opening gold penalty");
        Near(attack.StrongPeriod, 0.3f, "starting strong period");
        Near(attack.Coordination, 0.1f, "original partner");
        Near(attack.SkillCounter, 0, "Dart is favored against Remote Poke");
        ValidateEntryEffects(rules, master, partner, support, tank, attack);

        RaiseAttackChain(master);
        Near(rules.AttackModifiers(master, tank, allies, enemies, null).ChampionRole,
            -0.015f * 6, "second master attack uses even modifier");
        minute = 25;
        Near(rules.AttackModifiers(master, tank, allies, enemies, null).StrongPeriod, 0, "strong period end excluded");

        var sameMastery = rules.AttackModifiers(tank, master, enemies, allies, null);
        Near(sameMastery.SkillCounter, -0.35f, "equal mastery skill counter");
        Near(sameMastery.Mastery, 0, "equal mastery has no mastery penalty");
        var lowerMastery = rules.AttackModifiers(tank, partner, enemies, allies, null);
        Near(lowerMastery.Mastery, -0.35f, "lower mastery is the NONE skill type for lookup");
        Near(lowerMastery.SkillCounter, 0, "lower mastery does not add the equal-mastery modifier");

        var defended = rules.DefenseModifiers(tank, master, allies);
        Near(defended.Protection, 0.05f * 3 + 0.02f * 8, "tank armor and original attacking-side support quirk");
        Check(defended.IsRestrained, "counter bypasses defense");
        Check(!rules.DefenseModifiers(master, tank, enemies).IsRestrained, "reverse counter does not bypass defense");
        Check(!LegacyMobaOriginalBattleRules.LoadOriginal(() => minute, false).DefenseModifiers(tank, master, allies)
            .IsRestrained, "disabled skills preserve protection");

        var options = rules.GetOptions(1, LegacyMobaEventType.Combat, true);
        Check(options.Count == 4 && options[0].Kind == LegacyMobaBattleOptionKind.FullOutput &&
            options[2].Kind == LegacyMobaBattleOptionKind.CounterAttack, "Lua option order");
        rules.ApplyOption(options[0], allies);
        Near(rules.IgnoreAttractionChance(master, Role.Adc), 0.02f * 4 + 0.25f, "full output carry bypass");
        Near(rules.DefenseModifiers(master, tank, enemies).Protection, -0.3f, "full output defense drawback");
        rules.AdvanceOptionRound(master);
        Near(rules.IgnoreAttractionChance(master, Role.Adc), 0.02f * 4 + 0.25f, "full output second round");
        rules.AdvanceOptionRound(master);
        Near(rules.IgnoreAttractionChance(master, Role.Adc), 0.02f * 4, "full output targeting expiration");
        Near(rules.DefenseModifiers(master, tank, enemies).Protection, -0.3f, "full output persistent defense drawback");
        rules.ResetOptions(new[] { master });
        Near(rules.DefenseModifiers(master, tank, enemies).Protection, 0, "entering the next encounter clears a fighter's options");
        Near(rules.DefenseModifiers(support, tank, enemies).Protection, -0.3f, "an absent fighter keeps the prior option");

        rules.ResetOptions();
        rules.ApplyOption(options[2], enemies);
        Near(rules.AttractionChance(tank), 0.075f * 7 + 0.045f * 3 + 0.25f, "counterattack attracts Mid");
        Near(rules.AttackModifiers(tank, master, enemies, allies, null).ChampionRole,
            -0.045f * 3 - 0.3f, "counterattack damage drawback");
        rules.AdvanceOptionRound(tank);
        rules.AdvanceOptionRound(tank);
        Near(rules.AttractionChance(tank), 0.075f * 7 + 0.045f * 3, "counterattack attraction expires first");
        Near(rules.AttackModifiers(tank, master, enemies, allies, null).ChampionRole,
            -0.045f * 3 - 0.3f, "counterattack damage drawback after second round");
        rules.AdvanceOptionRound(tank);
        Near(rules.AttackModifiers(tank, master, enemies, allies, null).ChampionRole,
            -0.045f * 3, "counterattack damage drawback expires after third round");

        rules.ResetOptions();
        var retreat = rules.GetOptions(0, LegacyMobaEventType.Gank, false)[1];
        Check(retreat.Kind == LegacyMobaBattleOptionKind.FightAndEscape, "defender retreat option");
        rules.ApplyOption(retreat, enemies);
        Near(rules.AttackModifiers(tank, master, enemies, allies, null).ChampionRole,
            -0.045f * 3 - 0.5f, "defender fight-and-retreat damage");
        Check(rules.GetOptions(2, LegacyMobaEventType.Combat, true).Count == 3, "late attacking options omit escape");
        Debug.Log("Original MOBA battle rules validated.");
    }

    private static void ValidateEntryEffects(LegacyMobaOriginalBattleRules rules, LegacyMobaHeroActor master,
        LegacyMobaHeroActor partner, LegacyMobaHeroActor support, LegacyMobaHeroActor tank, LegacyMobaAttackModifiers attack)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        object Read(object owner, string field) => owner.GetType().GetField(field, fields).GetValue(owner);
        var type = typeof(LegacyMobaOriginalBattleRules).GetNestedType("EntryEffects", BindingFlags.NonPublic);
        var blue = new[] { master, partner, support };
        var red = new[] { tank };
        object Entry(LegacyMobaHeroActor player, LegacyMobaHeroActor[] allies, LegacyMobaHeroActor[] enemies) =>
            Activator.CreateInstance(type, fields, null, new object[] { rules, player, allies, enemies }, null);
        var entry = Entry(master, blue, red);
        Near((float)Read(entry, "Equipment"), attack.Gold, "equipment penalty before any kills");
        Near((float)Read(entry, "StrongPeriod"), attack.StrongPeriod, "opening power spike");
        Near((float)Read(entry, "Partners") - (float)Read(entry, "Counters"), attack.Coordination, "opening lineup");
        Check(((int)Read(entry, "PartnerSlots") & (1 << (int)Role.Top)) != 0, "partner follows the actual top slot");
        Near((float)Read(attack, "TeammateContribution"), 65 * 80f / 100 / 4 / 0.4f / 100, "support share of carry bonus");
        var traits = (Array)Read(entry, "Traits");
        Check(traits.Length == 2 && (string)Read(traits.GetValue(0), "Name") == "Fighters" &&
            (string)Read(traits.GetValue(1), "Name") == "Master", "keep both original role icons in order");
        var outgoing = ((int Slot, float Mastery, float Skill, bool Bypass)[])Read(entry, "Matchups");
        Check(outgoing.Length == 1 && outgoing[0].Slot == 5 + (int)Role.Mid && outgoing[0].Bypass,
            "use the opposing mid's full lineup index and ignore protection in the correct direction");
        var incoming = ((int Slot, float Mastery, float Skill, bool Bypass)[])Read(Entry(tank, red, blue), "Matchups");
        Near(incoming[0].Skill, -0.35f, "equal mastery skill disadvantage");
        Near(incoming[1].Mastery, -0.35f, "lower mastery disadvantage");
        Check(!incoming[0].Bypass, "the defender cannot bypass in reverse");
    }

    private static LegacyMobaHeroActor MakeHero(LegacyMobaHeroCatalog catalog, int side, Role role, int id,
        int effect, int mastery)
    {
        var starter = (Starter)FormatterServices.GetUninitializedObject(typeof(Starter));
        SetStarter(starter, "Lane", role);
        SetStarter(starter, "HeroId", id);
        SetStarter(starter, "HeroSkillLevel", mastery);
        SetStarter(starter, "ActiveSkillEffectId", effect);
        SetStarter(starter, "Abilities", new[] { 50f, 65f, 70f, 75f, 80f });
        return new LegacyMobaHeroActor(side, starter, catalog, new LegacyMobaRandom(40102), new UnusedActions());
    }

    private static void SetStarter(Starter starter, string name, object value) =>
        typeof(Starter).GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(starter, value);

    private static void RaiseAttackChain(LegacyMobaFighter fighter) =>
        typeof(LegacyMobaFighter).GetMethod("RecordAttack", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(fighter, null);

    private static void Near(float actual, float expected, string name) =>
        Check(Math.Abs(actual - expected) < 0.0001f, $"{name}: expected {expected}, got {actual}");

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
    }

    private sealed class UnusedActions : ILegacyMobaHeroActions
    {
        public void TickDecision(LegacyMobaHeroActor hero, int tick) => throw new NotSupportedException();
        public void TickSkills(LegacyMobaHeroActor hero) => throw new NotSupportedException();
        public bool HasLaneTask(LegacyMobaHeroActor hero, LegacyMobaLane lane) => throw new NotSupportedException();
        public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold) =>
            throw new NotSupportedException();
    }
}
