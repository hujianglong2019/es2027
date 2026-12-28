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
            public ImportedMember[] members;

            internal LegacyPlayerCareerDraftRules.DraftSkill[] SkillsFor(int member)
            {
                if (day == 0 || member <= 0)
                    return null;
                return members.First(item => item.id == member).skills.Select(Describe).ToArray();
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

        private static ImportedMember ImportedPlayer(Checkpoint save, int id) =>
            save.imported.members.First(member => member.id == id);

        private static float ExperienceAtImport(Checkpoint save, int id)
        {
            if (ImportDay(save) == 0)
                return 0;
            var initial = ImportedPlayer(save, id);
            float experience = initial.experience;
            for (int level = OriginalMemberLevel(save, id); level < initial.level; level++)
                experience += ExperienceForLevel(level);
            return experience;
        }

        private static ResearchEntry ReadTeammateSkill(object item)
        {
            if (item is not Row skill || skill.Type != "EMTeamMember+MemberSkill" || skill.Integer("hideTimes") != 0)
                throw new System.IO.InvalidDataException("Unsupported teammate skill in story copy.");
            return new ResearchEntry
            {
                index = skill.Integer("index"), hero = skill.Integer("hero"), character = skill.Integer("character"),
                level = skill.Integer("star"), attack = skill.Integer("attack"), effect = skill.Integer("effect")
            };
        }

        private static ImportedMember ReadMember(int id, Row member) => new()
        {
            abilities = member.ArrayOf("_gamerAbility", 5).OfType<float>().ToArray(),
            skills = id == 0 ? null : member.List("_skills", 64).Select(ReadTeammateSkill).ToArray(),
            id = id, level = member.Integer("_level"), experience = member.Real("EMCareerRole+_gamerExp"),
            stress = member.Real("_stressCurrent"), stressLimit = member.Real("_stressLimit"),
            spirit = member.Real("_spiritCurrent"), spiritLimit = member.Real("_spiritLimit")
        };

        private static bool TryImportEvening(Row game, Row player, LegacyOriginalSavePreview source,
            int[] lineup, int[] talents, ref Checkpoint next)
        {
            int day = (source.Day - Original.Starts).Days - 2;
            if (source.SceneId != 2 || source.ScheduleIndex != 2 || source.EventIndex != 1 ||
                source.StoryDayIndex < 2 || day < AprilPrelimDay - 1 || !IsOfficialDay(day + 1) ||
                source.StaminaLimit != Original.startingStamina || source.LadderScore != Original.ladderScore ||
                source.Salary != Original.salary || source.CharacterPoints != 0 || player.Real("_characterExp") != 0 ||
                player.Integer("_cocahID") != Original.startingCoach ||
                !player.ArrayOf("_characterAbility", 5).Select(Number).SequenceEqual(new int[5]) ||
                player.List("EMCareerRole+_buffs", 128).Length != 0 || game.Pairs("_bagItems", 256).Any() ||
                game.List("_npcAppointmentWait", 256).Length != 0 ||
                game.Pairs("_npcAppointments", 256).Any(entry => entry.Integer("value") != 0) ||
                !game.ArrayOf("_teamInstruction", 10).Select(Number).SequenceEqual(DefaultTactics.Take(9)) ||
                !game.List("_trainPlans", 256).Select(Number).SequenceEqual(new[] { Training.plan.id }))
                return false;

            var role = Original.roles[next.position];
            if (!player.ArrayOf("_gamerAbility", 5).OfType<float>().SequenceEqual(role.baseAbility) ||
                !StartingSkillsMatch(player, role))
                return false;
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
            next.node = "evening3:free";
            next.calendar.dayOffset = day;
            next.practice.lineup = lineup.ToArray();
            next.thirdEvening = UnlockThirdEvening(default);
            next.thirdEvening.mayUnlocked = day >= MayInterviewDay;
            next.thirdEvening.juneUnlocked = day >= JuneLadderDay;
            var opponents = ThirdEveningPracticeTeams(next.thirdEvening);
            int[] practice = game.List("_practiceTeams", 256).Select(Number).ToArray();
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
                if (item is not Row notice || notice.Integer("_type") != 1 || notice.Value("_date") is not long ticks)
                    return false;
                var posted = new DateTime(ticks & 0x3fffffffffffffffL);
                notices.Add(new CareerSocialNotice
                {
                    day = (posted.Date - Original.Starts).Days - 2, second = (int)posted.TimeOfDay.TotalSeconds,
                    level = notice.Integer("_level"), change = 1
                });
            }
            next.calendar.socialNotices = notices.ToArray();
            int[] knowledge = Enumerable.Repeat(-1, Training.heroes.Length + 1).ToArray();
            foreach (var entry in player.Pairs("_heroUnderstands", 512))
            {
                string key = entry.Text("key", 16);
                int id = 0;
                if (key != "NONE" && (!int.TryParse(key, out id) || id <= 0) ||
                    (uint)id >= knowledge.Length || knowledge[id] != -1)
                    return false;
                knowledge[id] = entry.Integer("value");
            }
            next.imported = new ImportedStory
            {
                day = day, money = player.Integer("_money"), stamina = source.Stamina,
                fans = player.Integer("EMCareerRole+<Fans>k__BackingField"), points = source.GamerPoints,
                defeatedTeams = next.thirdEvening.defeatedTeams, lineup = lineup, understanding = knowledge,
                members = lineup.Select(id => ReadMember(id, id == 0 ? player : contacts[id])).ToArray()
            };
            return true;
        }

        private static bool ValidImportedSkills(ImportedMember member)
        {
            if (member.id == 0)
                return (member.skills?.Length ?? 0) == 0;
            return member.skills is { Length: > 0 and <= 64 } &&
                member.skills.Select(item => item.index).Distinct().Count() == member.skills.Length &&
                member.skills.All(skill => skill.index > 0 && !skill.forgotten && skill.level is >= 1 and <= 5 &&
                    skill.character is >= 0 and <= 6 && (skill.hero == 0
                        ? skill.character > 0 : LegacyPlayerCareerDraftRules.IsChampion(skill.hero)) &&
                    ResearchRules.attacks.Any(item => item.id == skill.attack) &&
                    ResearchRules.effects.Any(item => item.id == skill.effect));
        }

        private static bool ValidImportedStory(Checkpoint save)
        {
            var initial = save.imported;
            if (initial == null || initial.day == 0)
                return true;
            if (initial.day < AprilPrelimDay - 1 || initial.day >= FinalDay || !IsOfficialDay(initial.day + 1) ||
                initial.day > save.calendar.dayOffset || save.originalCopyId?.Length != 64 ||
                !save.originalCopyId.All(Uri.IsHexDigit) || initial.money < 0 || initial.stamina < 0 ||
                initial.stamina > Original.startingStamina || initial.points < 0 || initial.fans < 0 ||
                initial.lineup is not { Length: 6 } || initial.members is not { Length: 6 } ||
                !initial.lineup.OrderBy(id => id).SequenceEqual(Original.roster.Append(0).OrderBy(id => id)) ||
                !initial.members.Select(item => item.id).SequenceEqual(initial.lineup) ||
                initial.understanding?.Length != Training.heroes.Length + 1 ||
                initial.understanding[0] != 0 || initial.understanding.Any(value => value is < 0 or > 10000) ||
                (initial.defeatedTeams & save.thirdEvening.defeatedTeams) != initial.defeatedTeams)
                return false;
            foreach (var member in initial.members)
                if (member.level < OriginalMemberLevel(save, member.id) || member.level > 50 ||
                    member.abilities is not { Length: 5 } || member.abilities.Any(value =>
                        !float.IsFinite(value) || value is < 0 or > 100) || !ValidImportedSkills(member) ||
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
