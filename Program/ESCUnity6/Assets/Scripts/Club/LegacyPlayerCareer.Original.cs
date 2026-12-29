using System;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal static bool TryConvertOriginal(string path, out Checkpoint converted, out string reason)
        {
            converted = default;
            reason = Localize("无法读取该故事副本，未创建新档。", "Could not read this story copy. No slot created.");
            try
            {
                // Keep summary, data and identity on one immutable version of the input.
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    return false;
                using var guard = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var source = LegacyOriginalSavePreview.Read(path);
                if (!source.Story)
                    return false;
                var game = LegacyOriginalRecords.Read(path, true, out string identity);
                if (game.Value("_bUseMod") is not false)
                {
                    reason = Localize("该故事使用了模组，不能导入。", "This story uses a mod and cannot be imported.");
                    return false;
                }
                var player = game.Child("_player", "EMCareerPlayer");
                int position = player.Integer("_position");
                if ((uint)position >= Original.roles.Length || game.Value("_currentDate") is not long ticks ||
                    new DateTime(ticks & 0x3fffffffffffffffL) != source.Day || source.Funds != player.Integer("_money") ||
                    source.Stamina != player.Integer("_staminaCurrent") || source.Level != player.Integer("_level") ||
                    !ValidName(player.Text("_name")) || !ValidName(player.Text("_nickName")))
                    return false;

                int[] lineup = game.List("_playerTeamMembers", 6).Select(Number).ToArray();
                if (lineup.Length != 6 || !lineup.OrderBy(x => x).SequenceEqual(Original.roster.Append(0).OrderBy(x => x)))
                {
                    reason = Localize("该故事的队员与第一章阵容不一致，无法恢复。", "This roster does not match Chapter 1.");
                    return false;
                }
                var role = Original.roles[position];
                int[] talents = player.List("_talents", 128).Select(Number).ToArray();
                int version = role.talents.All(talents.Contains) ? 0 :
                    role.talents.Select(LegacyPlayerCareerDraftRules.ReleasedTalentId).All(talents.Contains) ? 1 : -1;
                if (version < 0)
                {
                    reason = Localize("该角色的初始天赋无法对应。", "This player's starting talents could not be matched.");
                    return false;
                }
                var next = new Checkpoint
                {
                    version = 1, chapter = Original.id, rosterVersion = ReleaseRoster, teamPressureVersion = 2,
                    starterTalentVersion = version, position = position, originalCopyId = identity,
                    name = player.Text("_name"), nickname = player.Text("_nickName")
                };
                if (source.Day == Original.Starts && source.StoryDayIndex == 1 && source.ScheduleIndex == 2 &&
                    source.EventIndex == 2 && source.SceneId == 5)
                {
                    // ScheduleDay_StoryStart_000 has two evening events. The player and the
                    // bench swap already exist here. Creating a team happens the next day.
                    if (!OpeningStateMatches(game, player, source, role, lineup, talents))
                    {
                        reason = Localize("开场存档包含尚不能恢复的人员或物品变化。", "This opening has unsupported roster or inventory changes.");
                        return false;
                    }
                    next.openingSchedule = 1;
                    next.node = "rest";
                }
                else if (!TryImportFreeTime(game, player, source, lineup, talents, ref next))
                {
                    reason = Localize($"尚未支持 {source.Day:yyyy-MM-dd} 的剧情进度（时段 {source.ScheduleIndex}，事件 {source.EventIndex}）。",
                        $"Story progress on {source.Day:yyyy-MM-dd} is unsupported (period {source.ScheduleIndex}, event {source.EventIndex}).");
                    return false;
                }
                if (!CanResume(next) || CareerDateFor(next) != source.Day)
                    return false;
                converted = next;
                reason = "";
                return true;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or
                UnauthorizedAccessException or OverflowException)
            {
                return false;
            }
        }

        private static bool OpeningStateMatches(Row game, Row player, LegacyOriginalSavePreview preview, Role role,
            int[] lineup, int[] talents)
        {
            int[] expected = Original.roster.Append(0).ToArray();
            (expected[role.position], expected[5]) = (expected[5], expected[role.position]);
            var contacts = game.Pairs("_npcs", 256).Where(entry =>
                entry.Child("value", "EMCareerNPC").Integer("ID") == entry.Integer("key"))
                .Select(entry => entry.Integer("key")).ToHashSet();
            if (!lineup.SequenceEqual(expected) || !Original.roster.All(contacts.Contains) ||
                preview.Funds != Original.startingMoney || preview.Stamina != Original.startingStamina ||
                preview.StaminaLimit != Original.startingStamina || preview.Salary != Original.salary ||
                preview.LadderScore != Original.ladderScore || preview.GamerPoints != 0 || preview.CharacterPoints != 0 ||
                player.Real("EMCareerRole+_gamerExp") != 0 || player.Real("_characterExp") != 0 ||
                player.Integer("_cocahID") != Original.startingCoach || player.Integer("_level") != role.level ||
                player.Value("_teamIconName") != null || talents.Length != role.talents.Length ||
                !player.ArrayOf("_gamerAbility", 5).OfType<float>().SequenceEqual(role.baseAbility) ||
                !player.ArrayOf("_characterAbility", 5).Select(Number).SequenceEqual(new int[5]) ||
                game.Pairs("_bagItems", 256).Any() ||
                // EMCareerGame.GetNPCAppointment inserts 0 just by querying a contact.
                // Never discard a completed appointment or a reference to a missing NPC.
                game.Pairs("_npcAppointments", 256).Any(entry => entry.Integer("value") != 0 ||
                    !contacts.Contains(entry.Integer("key"))) ||
                game.List("_npcAppointmentWait", 256).Length != 0 || game.List("_rewardedTeams", 256).Length != 0 ||
                game.List("_trainPlans", 256).Length != 0 || player.Pairs("_heroUnderstands", 512).Any() ||
                player.Pairs("_relations", 256).Any() || player.Pairs("_relationLevels", 256).Any() ||
                game.ArrayOf("_teamInstruction", 10).Select(Number).Any(value => value != 0))
                return false;
            return StartingSkillsMatch(player, role);
        }

        private static bool StartingSkillsMatch(Row player, Role role)
        {
            var skills = player.List("_skills", 64);
            if (skills.Length != role.skills.Length)
                return false;
            for (int i = 0; i < role.skills.Length; i++)
            {
                var spec = role.skills[i];
                if (skills[i] is not Row skill || skill.Type != "EMTeamMember+MemberSkill" ||
                    skill.Integer("index") != i + 1 || skill.Integer("hero") != spec.hero || skill.Integer("attack") != spec.skill ||
                    skill.Integer("effect") != spec.effect || skill.Integer("star") != spec.level ||
                    skill.Integer("character") != spec.character || skill.Integer("hideTimes") != 0)
                    return false;
            }
            return true;
        }
    }
}
