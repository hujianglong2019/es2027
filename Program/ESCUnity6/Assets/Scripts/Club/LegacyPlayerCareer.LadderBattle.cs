using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Configuration;
using ESportsClub.Simulation;
using UnityEngine;
using XLua;
using Random = System.Random;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const uint CommonAttack = 901;
        private static readonly Lazy<Dictionary<int, int[]>> LadderDuties = new(LoadLadderDuties);

        private LegacyCareerChessEventInput CreateLadderInput(LadderAttempt attempt, Random matchmaking, Random random)
        {
            var positions = new[] { Enumerable.Range(0, 5).ToList(), Enumerable.Range(0, 5).ToList() };
            var teams = new[] { new List<LegacyCareerChessParticipant>(), new List<LegacyCareerChessParticipant>() };
            var remaining = LegacyPlayerCareerDraftRules.Original.champions.Select(champion => champion.id).ToHashSet();
            int battleLevel = Roll(random, 5, 17);
            int attacker = Roll(random, 0, 2);
            int playerLevel = SettledMemberLevel(0);

            bool gank = attempt.kind is LadderBattleKind.DefendGank or LadderBattleKind.StartGank;
            AddParticipant(0, player: true);
            switch (attempt.kind)
            {
                case LadderBattleKind.DefendGank:
                    attacker = 1;
                    AddParticipant(1);
                    AddParticipant(1);
                    break;
                case LadderBattleKind.StartGank:
                    attacker = 0;
                    AddParticipant(0);
                    AddParticipant(1);
                    break;
                default:
                    bool small = attempt.kind == LadderBattleKind.Skirmish;
                    int min = small ? 2 : 4;
                    int max = min + 2;
                    // The original for condition draws again on every check, including the final check.
                    for (int side = 0; side < 2; side++)
                        while (teams[side].Count < Roll(random, min, max))
                            AddParticipant(side);
                    break;
            }

            return new LegacyCareerChessEventInput(gank ? LegacyCareerChessEventKind.Gank : LegacyCareerChessEventKind.Teamfight,
                attacker, gank ? LegacyCareerChessEventInput.RandomDefenderAttitude : 0,
                teams[0], teams[1], defenderHasTower: gank, talentTechniques: attempt.relationRules >= TalentTechniqueLadderRules,
                roleAttributes: attempt.relationRules >= RoleAttributeLadderRules,
                predictShields: attempt.relationRules >= FinishingLadderRules,
                guardPriorities: attempt.relationRules >= GuardLadderRules,
                originalAutoTargets: attempt.relationRules >= AutoTargetLadderRules,
                originalWaitJudgement: attempt.relationRules >= WaitJudgementLadderRules,
                originalDamageAttributes: attempt.relationRules >= DamageAttributeLadderRules);

            void AddParticipant(int side, bool player = false)
            {
                int position = player ? PlayerRole.position : positions[side][Roll(random, 0, positions[side].Count)];
                int memberId, hero, roleLevel, configuredLevel;
                float[] ability, growth;
                float spiritLimit, stressLimit;
                Skill[] skills;
                int[] talents;
                if (player)
                {
                    memberId = 0;
                    hero = attempt.hero;
                    roleLevel = playerLevel;
                    configuredLevel = PlayerRole.level;
                    ability = Enumerable.Range(0, 5).Select(CareerBattleAbility).ToArray();
                    growth = PlayerRole.addAbilityPerLevel;
                    skills = PlayerRole.skills;
                    talents = attempt.relationRules == 0 ? PlayerRole.talents : PlayerRole.talents
                        .Concat(NpcEarnedRewards(current).Where(reward => reward.talent is > 0 and < 100000)
                            .Select(reward => reward.talent)).Distinct().ToArray();
                    spiritLimit = attempt.relationRules == 0 ? QualifierSquad.playerSpirit : SpiritLimit;
                    stressLimit = attempt.relationRules == 0 ? PlayerStressLimit : StressLimit;
                }
                else
                {
                    // GetAvaliableOpPlayers takes the first unlocked practice team that has this position.
                    var npc = EveningOpponents.Select(team => team.members).First(members => members.Length > position)[position];
                    Roll(random, 0, 1); // The resulting pool has one role but Utility.Random still consumes an integer.
                    memberId = -npc.id;
                    configuredLevel = npc.level;
                    ability = npc.baseAbility;
                    growth = npc.addAbilityPerLevel;
                    skills = npc.skills;
                    talents = npc.talents;
                    var ranked = LegacyPlayerCareerDraftRules.Original.champions.Where(champion => remaining.Contains(champion.id))
                        .Select(champion => (champion.id, stars: MatchingSkills(skills, champion.id).Select(skill => skill.level).DefaultIfEmpty().Max()))
                        .OrderByDescending(entry => entry.stars).ToArray();
                    var choices = ranked.Where(entry => entry.stars == ranked[0].stars).Take(3).ToArray();
                    hero = choices[Roll(random, 0, choices.Length)].id;
                    int tier = Array.FindLastIndex(LadderThresholds, threshold => LadderScore >= threshold);
                    roleLevel = side == 0
                        ? Roll(matchmaking, Math.Max(1, (int)(playerLevel * .9f)), Math.Max(1, (int)(playerLevel * 1.1f)) + 1)
                        : Roll(matchmaking, LadderEnemyLevels[tier], LadderEnemyMaxLevels[tier] + 1);
                    spiritLimit = npc.spiritBase + npc.spiritPerLevel * (configuredLevel - 1);
                    stressLimit = npc.stressBase + npc.stressPerLevel * configuredLevel;
                }

                int stars;
                uint attack;
                uint researchEffect = 0;
                if (player && HasResearchChanges)
                {
                    var learned = CompatibleResearchSkills(hero).OrderByDescending(skill => skill.level).ToArray();
                    stars = learned.FirstOrDefault()?.level ?? 0;
                    var selected = learned.Length == 0 ? null : learned[Roll(random, 0, learned.Length)];
                    attack = (uint)(selected?.id ?? 0);
                    if (selected != null && IsLearnedTechnique(selected.index))
                        researchEffect = (uint)selected.effect;
                }
                else
                {
                    var known = MatchingSkills(skills, hero).OrderByDescending(skill => skill.level).ToArray();
                    stars = known.Length == 0 ? 0 : known[0].level;
                    attack = known.Length == 0 ? 0 : (uint)known[Roll(random, 0, known.Length)].skill;
                }
                var owned = talents.Where(id => LadderTalentEligible(id, hero)).ToArray();
                int pickedTalent = owned.Length == 0 ? 0 : owned[Roll(matchmaking, 0, owned.Length)];
                uint talent = (uint)(current.starterTalentVersion == 0 ? pickedTalent : LegacyPlayerCareerDraftRules.ReleasedTalentId(pickedTalent));
                remaining.Remove(hero);
                positions[side].Remove(position);
                int level = battleLevel + Roll(random, -1, 2);
                if (attack == 0)
                {
                    Roll(random, 0, 1); // ModTalentSkillManager has a single Generic attack.
                    attack = CommonAttack;
                }
                random.NextDouble(); // MobaCorePlayer.InitChessMode pre-rolls MinCombatHP.

                float Ability(int index)
                {
                    // The original NPC correction is based on the delta from its configured level.
                    int growthLevels = player ? configuredLevel - 1 : roleLevel - configuredLevel - 1;
                    return ability[index] + growthLevels * growth[index];
                }

                var combat = LegacyCareerChessCombatStats.LoadOriginal(hero, level, attack, Ability(0), Ability(1), roleLevel,
                    effectId: researchEffect, releasedBalance: attempt.relationRules >= 6,
                    releasedEffects: attempt.relationRules >= ReleasedEffectLadderRules);
                // GetTeamMember starts a ladder participant with menu index 0 (Strike).
                bool originalOrder = attempt.relationRules >= 5;
                var duties = LegacyCareerChessParticipant.AssignDuty(LadderDuties.Value[hero], 0, originalOrder);
                float judgement = Ability(4);
                bool manual = side == 0 && (attempt.control == LadderControl.Team || attempt.control == LadderControl.Player && player);
                teams[side].Add(new LegacyCareerChessParticipant(memberId, hero, position, duties, stars, 0,
                    Ability(3), judgement, 30 + judgement / 5f, combat.MoveRange, combat.MaximumHealth, manual, combat,
                    talent, spiritLimit, spiritLimit, 0, stressLimit, duty: originalOrder
                        ? LegacyCareerChessDuty.Strike : LegacyCareerChessDuty.None));
            }
        }

        internal int PlayerHeroMastery(int hero) => HasResearchChanges ? ResearchHeroSkillLevel(hero)
            : MatchingSkills(PlayerRole.skills, hero).Select(skill => skill.level).DefaultIfEmpty().Max();

        private static IEnumerable<Skill> MatchingSkills(IEnumerable<Skill> skills, int hero)
        {
            var champion = LegacyPlayerCareerDraftRules.Original.champions.Single(entry => entry.id == hero);
            return skills.Where(skill => (skill.isCommon ? champion.characters.Contains(skill.character) : skill.hero == hero)
                && AttackTag(skill.skill) == champion.tag);
        }

        private static int AttackTag(int skill) => skill == (int)CommonAttack ? 0 : skill % 100;

        private static bool LadderTalentEligible(int id, int hero)
        {
            var talent = LegacyPlayerCareerDraftRules.Original.roles.SelectMany(role => role.talents)
                .FirstOrDefault(entry => entry.id == id) ?? LegacyPlayerCareerDraftRules.AuthoredRelationTalent((uint)id);
            return talent != null && MeetsHeroRequirement(talent, hero);
        }

        private static Dictionary<int, int[]> LoadLadderDuties()
        {
            const string path = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(path));
            using var champions = LegacyOpeningConfig.Table(scope, "CfgChampions", path);
            var result = new Dictionary<int, int[]>();
            champions.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    using var roles = LegacyOpeningConfig.Table(row, "role", path);
                    var weights = LegacyOpeningConfig.Integers(row, "roleAbility", path);
                    var duties = new int[6];
                    for (int index = 1; index <= roles.Length; index++)
                    {
                        int slot = roles.Get<int, string>(index) switch
                        {
                            "Assassin" => 1, "Fighters" => 2, "Tank" => 3, "Master" or "Shooter" => 4, "Support" => 5, _ => 0
                        };
                        if (slot > 0)
                            duties[slot] += weights[index - 1];
                    }
                    result.Add(id, duties);
                }
            });
            return result;
        }
    }
}
