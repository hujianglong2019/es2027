using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // The original stores live balances, not the decisions that produced them. Keep an immutable
        // starting point for the new journal. No invented match scores, dialogue or training receipts.
        [Serializable]
        internal sealed class ImportedStory
        {
            public int day, money, stamina, fans, points, defeatedTeams;
            public int[] lineup, understanding;
            public ImportedFood[] foods;
            public int[] trainingGoods, commonKnowledge, mentorPlans, traits;
            public bool hasLadderScore;
            public MealKind eveningMeal;
            public int ladderScore, claimedGoals, coachInviteThrough, ballotMask;
            public ImportedMember[] members;
            // Older imported slots left the player list empty to use the original role.
            // A custom list can legitimately be empty after the last skill was forgotten.
            public bool customPlayerSkills, startAtNoon;
            // April 10 is calendar offset zero. Older Unity saves can also contain
            // an empty inline ImportedStory, so its mere presence is not a baseline.
            public bool fromThirdEvening;
            internal bool HasBaseline => day > 0 || fromThirdEvening;

            internal LegacyPlayerCareerDraftRules.DraftSkill[] SkillsFor(int member)
            {
                if (!HasBaseline || member < 0 || member == 0 && !customPlayerSkills)
                    return null;
                var skills = members.First(item => item.id == member).skills;
                return (skills ?? Array.Empty<ResearchEntry>()).Select(Describe).ToArray();
            }
        }

        [Serializable]
        internal struct ImportedMember
        {
            public int id, level;
            public float[] abilities;
            public ResearchEntry[] skills;
            public float experience, stress, stressLimit, spirit, spiritLimit;
        }

        private static int ImportDay(Checkpoint save) => save.imported?.day ?? 0;
        private static bool HasImportedBaseline(Checkpoint save) => save.imported?.HasBaseline == true;
        private static int FirstPlayableEvening(Checkpoint save) => save.imported?.fromThirdEvening == true ? 0 : 1;

        private static ImportedMember ImportedPlayer(Checkpoint save, int id) =>
            save.imported.members.First(member => member.id == id);

        private static float ExperienceAtImport(Checkpoint save, int id)
        {
            if (!HasImportedBaseline(save))
                return 0;
            var initial = ImportedPlayer(save, id);
            float experience = initial.experience;
            for (int level = OriginalMemberLevel(save, id); level < initial.level; level++)
                experience += ExperienceForLevel(level);
            return experience;
        }

        private static ResearchEntry ReadMemberSkill(object item)
        {
            if (item is not Row skill || skill.Type != "EMTeamMember+MemberSkill" || skill.Integer("hideTimes") != 0)
                throw new System.IO.InvalidDataException("Unsupported member skill in story copy.");
            return new ResearchEntry
            {
                index = skill.Integer("index"), hero = skill.Integer("hero"), character = skill.Integer("character"),
                level = skill.Integer("star"), attack = skill.Integer("attack"), effect = skill.Integer("effect")
            };
        }

        private static ImportedMember ReadMember(int id, Row member, bool customPlayerSkills) => new()
        {
            abilities = member.ArrayOf("_gamerAbility", 5).OfType<float>().ToArray(),
            skills = id != 0 || customPlayerSkills
                ? member.List("_skills", 64).Select(ReadMemberSkill).ToArray() : null,
            id = id, level = member.Integer("_level"), experience = member.Real("EMCareerRole+_gamerExp"),
            stress = member.Real("_stressCurrent"), stressLimit = member.Real("_stressLimit"),
            spirit = member.Real("_spiritCurrent"), spiritLimit = member.Real("_spiritLimit")
        };

        private static bool TryImportFreeTime(Row game, Row player, LegacyOriginalSavePreview source,
            int[] lineup, int[] talents, ref Checkpoint next)
        {
            int day = (source.Day - Original.Starts).Days - 2;
            bool noon = source.ScheduleIndex == 1;
            // ScheduleDay_StoryStart_002 runs all ten evening actions before releasing
            // the map. DT_PlayerComputer's node 95 is available only at night.
            bool thirdEvening = day == 0;
            bool supportedPeriod = thirdEvening
                ? source.StoryDayIndex == 3 && source.ScheduleIndex == 2 && source.EventIndex == 10 && source.SceneId == 5
                : source.ScheduleIndex is 1 or 2 && source.EventIndex == 1 && source.StoryDayIndex >= 2 &&
                    CanImportFreeTime(day, noon);
            if (!supportedPeriod || source.SceneId > int.MaxValue ||
                FreeTimeSite((int)source.SceneId, source.ScheduleIndex) == null ||
                source.StaminaLimit != Original.startingStamina || source.LadderScore < 0 || player.Integer("_ladderBattleIndex") != 0 ||
                source.Salary != Original.salary || source.CharacterPoints != 0 || player.Real("_characterExp") != 0 ||
                player.Integer("_cocahID") != Original.startingCoach ||
                !ReadEveningMeal(player, noon, out var eveningMeal) ||
                game.List("_npcAppointmentWait", 256).Length != 0 ||
                !ReadTeamInstructions(game, ref next))
                return false;

            var role = Original.roles[next.position];
            bool customSkills = !StartingSkillsMatch(player, role);
            var contacts = new Dictionary<int, Row>();
            foreach (var entry in game.Pairs("_npcs", 256))
            {
                var npc = entry.Child("value", "EMCareerNPC");
                int id = entry.Integer("key");
                if (npc.Integer("ID") != id || !contacts.TryAdd(id, npc))
                    return false;
            }
            if (!Original.roster.All(contacts.ContainsKey))
                return false;
            next.team = game.Text("_playerTeamName");
            next.logo = player.Text("_teamIconName");
            next.node = noon ? "calendar:noon:free" : "evening3:free";
            next.freeTimeScene = (int)source.SceneId;
            next.calendar.dayOffset = day;
            next.practice.lineup = lineup.ToArray();
            next.thirdEvening = UnlockThirdEvening(default);
            next.thirdEvening.mayUnlocked = day >= MayInterviewDay;
            next.thirdEvening.juneUnlocked = day >= JuneLadderDay;
            var opponents = ThirdEveningPracticeTeams(next.thirdEvening);
            int[] practice = game.List("_practiceTeams", 256).Select(Number).ToArray();
            if (thirdEvening && !practice.OrderBy(id => id).SequenceEqual(
                    opponents.Select(team => team.id).Append(Practice.id).OrderBy(id => id)))
                return false;
            if (!practice.Contains(Practice.id) || practice.Any(id => id != Practice.id && !opponents.Any(team => team.id == id)))
                return false;
            foreach (int opponent in game.List("_rewardedTeams", 256).Select(Number))
                if (!practice.Contains(opponent) || opponent != Practice.id &&
                    SettleThirdEveningFirstWin(ref next.thirdEvening, opponent, true) == null)
                    return false;

            var relations = new Dictionary<int, NpcRelation>();
            foreach (var entry in player.Pairs("_relations", 256))
            {
                int id = entry.Integer("key");
                float points = entry.Real("value");
                if (points is < 0 or > 100 || points != (int)points ||
                    !relations.TryAdd(id, new NpcRelation { npc = id, points = (int)points }))
                    return false;
            }
            var ranked = new HashSet<int>();
            foreach (var entry in player.Pairs("_relationLevels", 256))
            {
                int id = entry.Integer("key");
                if (!ranked.Add(id))
                    return false;
                var relation = relations.GetValueOrDefault(id);
                relation.npc = id;
                relation.level = entry.Integer("value");
                relations[id] = relation;
            }
            // The coach is stored separately by the Unity 6 calendar, including rewards.
            if (relations.Remove(16, out var coach))
            {
                next.calendar.coach.relationLevel = coach.level;
                next.calendar.coach.relationValue = coach.points;
            }
            int coachInviteThrough = 0;
            var appointments = new HashSet<int>();
            foreach (var entry in game.Pairs("_npcAppointments", 256))
            {
                int id = entry.Integer("key");
                int threshold = entry.Integer("value");
                if (!appointments.Add(id) || threshold < 0)
                    return false;
                // Reading the schedule creates zeros even for contacts without a rank.
                if (threshold == 0)
                    continue;
                if (!NpcActors.Value.TryGetValue(id, out var actor) || string.IsNullOrEmpty(actor.appointment))
                    return false;
                // FinishNPCAppointment stores the next eligible level, not the player's answer.
                if (id == 16)
                {
                    if (threshold > next.calendar.coach.relationLevel + 1)
                        return false;
                    coachInviteThrough = threshold - 1;
                    continue;
                }
                var relation = relations.GetValueOrDefault(id);
                if (threshold > relation.level + 1)
                    return false;
                if (threshold > 1)
                {
                    relation.invitedThrough = threshold - 1;
                    relations[id] = relation;
                }
            }
            next.calendar.npcRelations = relations.Values.ToArray();
            if (!ValidNpcStories(next))
                return false;
            int version = next.starterTalentVersion;
            var unlocked = role.talents.Select(id => version == 0 ? id : LegacyPlayerCareerDraftRules.ReleasedTalentId(id))
                .Concat(NpcEarnedRewards(next).Select(reward => reward.talent).Where(id => id > 0));
            if (!unlocked.OrderBy(id => id).SequenceEqual(talents.OrderBy(id => id)))
                return false;
            var notices = new List<CareerSocialNotice>();
            foreach (object item in game.List("_SNSNotices", CareerSocialHistoryLimit))
            {
                if (item is not Row notice || notice.Type != "EMCareerSNSNotice" || notice.Value("_date") is not long ticks)
                    return false;
                var posted = new DateTime(ticks & 0x3fffffffffffffffL);
                var entry = new CareerSocialNotice
                {
                    day = (posted.Date - Original.Starts).Days - 2, second = (int)posted.TimeOfDay.TotalSeconds,
                    level = notice.Integer("_level")
                };
                // EMCareerActionManager records the authored post before FansChange can append a rank change.
                // The balance already includes the reward. Keep the two events in their original order.
                int kind = notice.Integer("_type");
                if (kind == 0)
                {
                    entry.post = notice.Text("_content");
                    entry.change = notice.Integer("_fansChange");
                    if (entry.level != 0 || !OriginalPostMatches(entry.post, entry.change))
                        return false;
                }
                else if (kind is 1 or 2 && entry.level > 0)
                    entry.change = kind == 1 ? 1 : -1;
                else
                    return false;
                notices.Add(entry);
            }
            next.calendar.socialNotices = notices.ToArray();
            var goals = LadderGoals(next.thirdEvening);
            var claimed = player.List("_ladderRewardedGoalScores", 128).Select(Number).OrderBy(score => score).ToArray();
            if (!goals.Take(claimed.Length).Select(goal => goal.score).SequenceEqual(claimed))
                return false;
            if (thirdEvening && !player.List("_ladderAvaliableGoalScores", 128).Select(Number).OrderBy(score => score)
                    .SequenceEqual(goals.Skip(claimed.Length).Select(goal => goal.score)))
                return false;
            next.thirdEvening.claimedGoals = (1 << claimed.Length) - 1;

            int[] common = new int[7];
            int[] knowledge = new int[Training.heroes.Length + 1];
            var seen = new HashSet<int>();
            var classes = new[] { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            foreach (var entry in player.Pairs("_heroUnderstands", 512))
            {
                string key = entry.Text("key", 16);
                int roleKey = Array.IndexOf(classes, key);
                if (roleKey >= 0)
                    common[roleKey] = entry.Integer("value");
                else if (int.TryParse(key, out int id) && id > 0 && id < knowledge.Length && seen.Add(id))
                    knowledge[id] = entry.Integer("value");
                else
                    return false;
            }
            next.imported = new ImportedStory
            {
                fromThirdEvening = thirdEvening, startAtNoon = noon, day = day,
                money = player.Integer("_money"), stamina = source.Stamina,
                coachInviteThrough = coachInviteThrough, eveningMeal = eveningMeal,
                fans = player.Integer("EMCareerRole+<Fans>k__BackingField"), points = source.GamerPoints,
                defeatedTeams = next.thirdEvening.defeatedTeams, lineup = lineup, understanding = knowledge,
                commonKnowledge = common, hasLadderScore = true, ladderScore = source.LadderScore,
                traits = player.ArrayOf("_characterAbility", 5).Select(Number).ToArray(),
                claimedGoals = next.thirdEvening.claimedGoals, customPlayerSkills = customSkills,
                members = lineup.Select(id => ReadMember(id, id == 0 ? player : contacts[id], customSkills)).ToArray()
            };
            return ReadImportedGoods(game, next.imported);
        }

        private static bool OriginalPostMatches(string post, int change)
        {
            if (string.IsNullOrEmpty(post))
                return false;
            foreach (var node in OutingNodesById.Value.Values)
            {
                if (node.operation != OutingEffect.Fans || node.notice != post)
                    continue;
                var range = OutingAmountRange(node);
                if (change >= range.Min && change <= range.Max)
                    return true;
            }
            return false;
        }

        // DT_NoodleStore and DT_FastfoodStore each leave one daily multiplier on the player.
        // The original paid for lunch and applied its stamina before writing the evening slot.
        private static bool ReadEveningMeal(Row player, bool noon, out MealKind meal)
        {
            meal = MealKind.None;
            var buffs = player.List("EMCareerRole+_buffs", 128);
            if (buffs.Length == 0)
                return true;
            if (noon || buffs.Length != 1 || buffs[0] is not Row buff || buff.Type != "EMCareerRole+Buff" ||
                buff.Integer("_timeType") != 0 || buff.Integer("_time") != 1 || buff.Real("_param") != 1f)
                return false;
            meal = buff.Integer("_type") switch
            {
                3 => MealKind.Noodles,  // CfgCareerItemBuff.Type.ExpPercent
                5 => MealKind.FastFood, // CfgCareerItemBuff.Type.UnderstandPercent
                _ => MealKind.None
            };
            return meal != MealKind.None;
        }

        private static bool ReadTeamInstructions(Row game, ref Checkpoint save)
        {
            // TeamData grows older arrays when the defence, period or control settings
            // are first opened. Mid roam 0 is the shipped sentinel for option 3.
            var stored = game.ArrayOf("_teamInstruction", DefaultTactics.Length).Select(Number).ToArray();
            if (stored.Length < 7 || stored.Length > DefaultTactics.Length)
                return false;
            var orders = (int[])DefaultTactics.Clone();
            Array.Copy(stored, orders, stored.Length);
            if (orders[(int)PracticeTactic.MidRoam] == 0)
                orders[(int)PracticeTactic.MidRoam] = 3;
            int mask = orders[(int)PracticeTactic.LaneMask];
            if (mask != 0)
            {
                if (!ValidTactic(PracticeTactic.LaneMask, mask))
                    return false;
                var lanes = (int[])DefaultLanes.Clone();
                for (int slot = 0; slot < lanes.Length; slot++)
                    for (int lane = 0; lane < 3; lane++)
                        if ((mask & (1 << (lane * 5 + slot))) != 0)
                        {
                            lanes[slot] = lane;
                            break;
                        }
                // TeamData.CustomLane falls back to each slot's default when its bit is absent.
                save.teamLanes = lanes;
                orders[(int)PracticeTactic.LaneMask] = LaneMask(lanes);
            }
            save.teamInstructions = orders;
            return ValidTeamInstructions(orders, save.teamLanes);
        }

        // The first regular weekend starts after the qualifier. Its noon and evening saves predate payday.
        // April 11–14 already have the regular noon and evening periods. On the 15th
        // both slots belong to the qualifier, even if a copy still points at the dorm.
        private static bool CanImportFreeTime(int day, bool noon) => day >= 1 &&
            day < FinalDay && !IsOfficialDay(day) && (!noon || day != MayInterviewDay && day != JuneLadderDay);

        private static bool ValidImportedSkills(Checkpoint save, ImportedMember member)
        {
            var skills = member.skills ?? Array.Empty<ResearchEntry>();
            if (member.id == 0)
            {
                if (!save.imported.customPlayerSkills)
                    return skills.Length == 0;
                if (skills.Length > ResearchCapacityFor(save))
                    return false;
            }
            else if (skills.Length == 0)
                return false;
            // EMCareerPlayer.AddSkill appends after the last index. Gaps are left by RemoveSkill.
            int last = 0;
            foreach (var skill in skills)
            {
                if (skill.index <= last || skill.index == int.MaxValue)
                    return false;
                last = skill.index;
            }
            return skills.Length <= 64 &&
                skills.All(skill => !skill.forgotten && skill.level is >= 1 and <= 5 &&
                    skill.character is >= 0 and <= 6 && (skill.hero == 0
                        ? skill.character > 0 : LegacyPlayerCareerDraftRules.IsChampion(skill.hero)) &&
                    ResearchRules.attacks.Any(item => item.id == skill.attack) &&
                    ResearchRules.effects.Any(item => item.id == skill.effect));
        }

        private static bool ValidImportedStory(Checkpoint save)
        {
            var initial = save.imported;
            if (initial == null)
                return true;
            if (initial.eveningMeal != MealKind.None &&
                (!initial.HasBaseline || initial.startAtNoon || initial.eveningMeal is not (MealKind.FastFood or MealKind.Noodles) ||
                 (save.calendar.noonRests ?? Array.Empty<NoonRest>()).Any(rest => rest.day == initial.day)))
                return false;
            if (initial.day == 0 && !initial.fromThirdEvening)
                return !initial.startAtNoon && !initial.customPlayerSkills && !initial.hasLadderScore && initial.coachInviteThrough == 0;
            if ((initial.fromThirdEvening
                    ? initial.day != 0 || initial.startAtNoon || !initial.hasLadderScore
                    : !CanImportFreeTime(initial.day, initial.startAtNoon)) ||
                initial.day > save.calendar.dayOffset || save.originalCopyId?.Length != 64 ||
                !save.originalCopyId.All(Uri.IsHexDigit) || initial.money < 0 || initial.stamina < 0 ||
                initial.stamina > Original.startingStamina || initial.points < 0 || initial.fans < 0 ||
                initial.lineup is not { Length: 6 } || initial.members is not { Length: 6 } ||
                !initial.lineup.OrderBy(id => id).SequenceEqual(Original.roster.Append(0).OrderBy(id => id)) ||
                !initial.members.Select(item => item.id).SequenceEqual(initial.lineup) ||
                initial.understanding?.Length != Training.heroes.Length + 1 ||
                initial.understanding[0] != 0 || initial.understanding.Any(value => value is < 0 or > 10000) ||
                initial.commonKnowledge is { Length: > 0 } common &&
                    (common.Length != 7 || common[0] != 0 || common.Any(value => value is < 0 or > 10000)) ||
                initial.coachInviteThrough < 0 || initial.coachInviteThrough > save.calendar.coach.relationLevel ||
                !ValidImportedGoods(save) || initial.ladderScore is < 0 or > 1000000 ||
                // JsonUtility writes an absent pre-traits array as [] on the first re-save.
                initial.traits is { Length: > 0 } traits &&
                    (traits.Length != 5 || traits.Any(value => value < 0 || value > TraitLimit)) ||
                (initial.claimedGoals & save.thirdEvening.claimedGoals) != initial.claimedGoals ||
                (initial.claimedGoals & (initial.claimedGoals + 1)) != 0 ||
                (initial.defeatedTeams & save.thirdEvening.defeatedTeams) != initial.defeatedTeams)
                return false;
            foreach (var member in initial.members)
                if (member.level < OriginalMemberLevel(save, member.id) || member.level > 50 ||
                    member.abilities is not { Length: 5 } || member.abilities.Any(value =>
                        !float.IsFinite(value) || value is < 0 or > 100) || !ValidImportedSkills(save, member) ||
                    !float.IsFinite(member.experience) || member.experience < 0 ||
                    member.experience >= ExperienceForLevel(member.level) ||
                    !float.IsFinite(member.stress) || !float.IsFinite(member.stressLimit) ||
                    !float.IsFinite(member.spirit) || !float.IsFinite(member.spiritLimit) ||
                    member.stress < 0 || member.stress > member.stressLimit || member.stressLimit <= 0 ||
                    member.spirit < 0 || member.spirit > member.spiritLimit || member.spiritLimit <= 0)
                    return false;
            return true;
        }
    }
}
