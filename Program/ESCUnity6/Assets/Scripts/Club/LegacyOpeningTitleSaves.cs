using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTitleSaves
    {
        internal readonly struct Slot
        {
            internal readonly string Name;
            internal readonly DateTime? Day;
            internal readonly DateTime ModifiedAtUtc;
            internal readonly UnityAction Open;
            internal readonly Func<bool> Delete, Overwrite;
            internal readonly bool Automatic, ManagerCopy;
            internal readonly string Preview;
            internal readonly int PendingTacticsGame;
            internal readonly LegacyOpeningCareerLibrary.Entry Card;

            internal Slot(string name, DateTime? day, DateTime modifiedAtUtc, UnityAction open,
                Func<bool> delete = null, Func<bool> overwrite = null, bool automatic = false, string preview = null,
                int pendingTacticsGame = 0, bool managerCopy = false, LegacyOpeningCareerLibrary.Entry card = null)
            {
                (Name, Day, ModifiedAtUtc, Open, Delete, Overwrite, Automatic, Preview, PendingTacticsGame, ManagerCopy) =
                    (name, day, modifiedAtUtc, open, delete, overwrite, automatic, preview, pendingTacticsGame, managerCopy);
                Card = card;
            }
        }

        internal static Slot PreviewCopy(string path) => OriginalSlot(path, null);

        internal static Slot OriginalSlot(string path, Action<string, string> importStory) =>
            ReadOriginalSlot(path, importStory, null);

        internal static Slot ReadOriginalSlot(string path, Action<string, string> importStory,
            Action<string, string> importManager)
        {
            string label = Localize("原版副本", "Original copy");
            try
            {
                var copy = LegacyOriginalSavePreview.Read(path);
                string mode = copy.Story ? Localize("故事模式", "Story Mode") : Localize("经理模式", "Manager Mode");
                string level = Localize("等级", "Level");
                string details = $"{level} {copy.Level}";
                void Counts<TKey, TValue>(string caption, KeyValuePair<TKey, TValue>[] entries)
                {
                    if (entries == null)
                        return;
                    details += $"\n{caption} {entries.Length}";
                    if (entries.Length == 0)
                        return;
                    var shown = new string[Math.Min(entries.Length, 8)];
                    for (int i = 0; i < shown.Length; i++)
                        shown[i] = FormattableString.Invariant($"{entries[i].Key} = {entries[i].Value}");
                    details += "    " + string.Join(" / ", shown) + (shown.Length < entries.Length ? " …" : "");
                }
                if (copy.Story)
                {
                    string role = copy.StoryPosition switch
                    {
                        "Top" => "上单", "Jungle" => "打野", "Mid" => "中单", "Adc" => "ADC", "Support" => "辅助",
                        _ => copy.StoryPosition
                    };
                    string draft = copy.DraftStep switch
                    {
                        0 => Localize("手动", "Manual"), 1 => Localize("全自动", "Full auto"), _ => Localize("自定义自动", "Custom auto")
                    };
                    details += $"    {Localize("原槽位", "Original slot")} {copy.SaveIndex}    {Localize("资金", "Funds")} {copy.Funds}" +
                        $"\n{Localize("日序号", "Day index")} {copy.StoryDayIndex}    {Localize("时段", "Period")} {copy.TimeBlock}    {Localize("事件序号", "Event index")} {copy.EventIndex}" +
                        $"\n{Localize("体力", "Stamina")} {copy.Stamina}/{copy.StaminaLimit}    {Localize("天梯", "Ladder")} {copy.LadderScore}    {Localize("工资", "Salary")} {copy.Salary}" +
                        $"\n{Localize("品格点", "Character points")} {copy.CharacterPoints}    {Localize("游戏点", "Game points")} {copy.GamerPoints}    {Localize("技巧上限", "Skill limit")} {copy.SkillLimit}" +
                        $"\n{Localize("角色经验", "Character XP")} {copy.CharacterExperience}    {Localize("场景", "Scene")} {copy.SceneId}    BP {draft}" +
                        $"\n{Localize("战队", "Team")} {copy.StoryTeam}    {LegacyTitleGameSettings.Position(copy.StoryPosition, role)}" +
                        (copy.TeamMemberCount == 0 ? "" : $"    {Localize("名单人数", "Roster size")} {copy.TeamMemberCount}");
                    if (copy.TeamMemberIds != null)
                    {
                        var members = new List<string>();
                        for (int i = 0; i < Math.Min(copy.TeamMemberIds.Length, 8); i++)
                            members.Add(copy.TeamMemberIds[i] == 0 ? Localize("玩家", "Player") : copy.TeamMemberIds[i].ToString());
                        details += $"\n{Localize("成员编号", "Member IDs")} {string.Join(" / ", members)}" +
                            (copy.TeamMemberIds.Length > members.Count ? " …" : "");
                    }
                    else if (copy.TeamMemberCount > 0)
                        details += Localize("（仅人数）", " (count only)");
                    if (copy.GamerExperience is { } gamerExperience)
                        details += $"\n{Localize("游戏经验", "Game XP")} {gamerExperience}";
                    if (copy.Fans is { } fans)
                        details += $"\n{Localize("粉丝", "Fans")} {fans}";
                    if (copy.Spirit is { } spirit && copy.SpiritLimit is { } spiritLimit)
                        details += $"\n{Localize("精神", "Spirit")} {spirit}/{spiritLimit}";
                    if (copy.Stress is { } stress && copy.StressLimit is { } stressLimit)
                        details += $"\n{Localize("压力", "Stress")} {stress}/{stressLimit}";
                    if (copy.CharacterAbilities != null)
                        details += $"\n{Localize("品格属性", "Character attributes")}    {string.Join(" / ", copy.CharacterAbilities)}";
                    if (copy.GamerAbilities != null)
                        details += $"\n{Localize("游戏属性", "Game attributes")}    " +
                            string.Join(" / ", Array.ConvertAll(copy.GamerAbilities, value =>
                                value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                    if (copy.TeamInstructions != null)
                        details += $"\n{Localize("战队指令编号", "Team instruction IDs")}    {string.Join(" / ", copy.TeamInstructions)}";
                    void Activity(string caption, LegacyOriginalSavePreview.StoryList list)
                    {
                        if (list == null)
                            return;
                        details += $"\n{caption} {list.Count}";
                        if (list.Count == 0)
                            return;
                        if (list.Ids == null)
                        {
                            details += Localize("（仅数量）", " (count only)");
                            return;
                        }
                        int shown = Math.Min(list.Count, 8);
                        details += "    ID " + string.Join(" / ", new ArraySegment<uint>(list.Ids, 0, shown)) +
                            (shown < list.Count ? " …" : "");
                    }
                    void Skills(string caption, LegacyOriginalSavePreview.SkillGroup[] groups)
                    {
                        if (groups == null)
                            return;
                        details += $"\n{caption} {groups.Length}";
                        for (int i = 0; i < Math.Min(groups.Length, 8); i++)
                        {
                            var group = groups[i];
                            string roleName = group.Character switch
                            {
                                1 => Localize("战士", "Fighter"), 2 => Localize("法师", "Mage"),
                                3 => Localize("刺客", "Assassin"), 4 => Localize("坦克", "Tank"),
                                5 => Localize("射手", "Marksman"), 6 => Localize("辅助", "Support"),
                                _ => "ID"
                            };
                            details += $"    {roleName} {group.Character}";
                            if (group.Levels is { Length: > 0 } values)
                                details += " = " + string.Join(" / ", new ArraySegment<int>(values, 0, Math.Min(values.Length, 8))) +
                                    (values.Length > 8 ? " …" : "");
                            else if (group.Count is { } size)
                                details += $" ({size})";
                            else
                                details += Localize("（仅编号）", " (ID only)");
                        }
                        if (groups.Length > 8)
                            details += " …";
                    }
                    Activity(Localize("待处理邀约", "Pending invitations"), copy.PendingInvitations);
                    Counts(Localize("邀约进度", "Appointment progress"), copy.Appointments);
                    Counts(Localize("背包物品", "Inventory"), copy.BagItems);
                    Counts(Localize("关系值", "Relationship scores"), copy.Relations);
                    Counts(Localize("关系等级", "Relationship levels"), copy.RelationLevels);
                    Skills(Localize("专属技巧组", "Specific skill groups"), copy.SpecificSkills);
                    Skills(Localize("通用技巧组", "Common skill groups"), copy.CommonSkills);
                    if (copy.SocialNoticeCount is { } posts)
                        details += $"\n{Localize("社交动态条数", "Social posts")} {posts}";
                    if (copy.SocialFanChange is { } change && copy.SocialNoticeCount > 0)
                        details += $"    {Localize("动态粉丝净变化", "Net fan change")} {change:+0;-0;0}";
                    Activity(Localize("可练习队伍", "Practice teams"), copy.PracticeTeams);
                    Activity(Localize("已领奖队伍", "Teams rewarded"), copy.RewardedTeams);
                    Activity(Localize("可用训练计划", "Training plans"), copy.TrainingPlans);
                    Activity(Localize("已激活技巧效果", "Active skill effects"), copy.ActivatedEffects);
                    Activity(Localize("比赛天赋", "Match talents"), copy.Talents);
                    Activity(Localize("禁用英雄", "Bans"), copy.Bans);
                    Activity(Localize("选用英雄", "Picks"), copy.Picks);
                    Counts(Localize("英雄理解", "Hero knowledge"), copy.HeroKnowledge);
                    if (copy.StoreCount is { } stores)
                    {
                        details += $"\n{Localize("商店数", "Stores")} {stores}";
                        for (int i = 0; i < Math.Min(8, stores); i++)
                        {
                            var store = copy.Stores[i];
                            Counts($"{Localize("商店库存", "Store inventory")} {store.Key}", store.Items);
                        }
                    }
                    void Numbers(string caption, int[] values)
                    {
                        if (values == null)
                            return;
                        details += $"\n{caption} {values.Length}";
                        if (values.Length > 0)
                            details += "    " + string.Join(" / ", new ArraySegment<int>(values, 0, Math.Min(values.Length, 8))) +
                                (values.Length > 8 ? " …" : "");
                    }
                    Numbers(Localize("已消耗物品编号", "Consumed item IDs"), copy.ConsumedGoods);
                    Numbers(Localize("可用天梯目标分数", "Available ladder targets"), copy.AvailableLadderGoals);
                    Numbers(Localize("已领奖天梯分数", "Claimed ladder targets"), copy.RewardedLadderGoals);
                }
                else
                {
                    string finance = copy.OpeningFinance switch
                    {
                        LegacyOpeningConfig.Finance.Poor => Localize("拮据", "Poor"),
                        LegacyOpeningConfig.Finance.Normal => Localize("普通", "Normal"),
                        LegacyOpeningConfig.Finance.Rich => Localize("富裕", "Rich"),
                        _ => throw new InvalidDataException("Unknown opening finance.")
                    };
                    string kind = copy.SaveType switch
                    {
                        1 => Localize("快速存档", "Quick save"), 2 => Localize("自动存档", "Auto save"),
                        _ => Localize("普通存档", "Normal save")
                    };
                    string origin = copy.NationCode == copy.CurrentNation && copy.Region == copy.CurrentRegion
                        ? "" : $"    {Localize("开档地区", "Started in")} {LegacyRegionLabels.OriginalSave(copy.NationCode, copy.Region)}";
                    details += $"    {Localize("资金", "Funds")} {FormatMoney(copy.Funds)}\n" +
                        $"{LegacyOpeningConfig.SavedCompetitionName(copy.Competition)}    {Localize("粉丝", "Fans")} {copy.Followers}\n" +
                        $"{copy.Project}    {Localize("开档", "Started")} {copy.StartDay:yyyy-MM-dd}    {Localize("俱乐部编号", "Club ID")} {copy.PlayerClubId}\n" +
                        $"{Localize("初始财政", "Starting finances")} {finance}    {Localize("联赛级别", "League level")} {copy.LeagueOption}\n" +
                        $"{LegacyRegionLabels.OriginalSave(copy.CurrentNation, copy.CurrentRegion)}{origin}\n" +
                        $"{kind}    {Localize("队伍索引", "Team index")} {copy.TeamIndex}" +
                        (copy.GameVersion == null ? "" : $"    v{copy.GameVersion}");
                    if (copy.HasManagerFinance)
                    {
                        if (copy.HasFinanceStatus)
                            details += $"\n{Localize("信用", "Credit")} {copy.Credit}    {Localize("杯赛积分", "Cup points")} {copy.CupPoints}" +
                                $"    {Localize("财务状态代码", "Finance status code")} {copy.FinanceStatusCode}";
                        details += $"\n{Localize("已用流动资金", "Operating funds spent")} {FormatMoney(copy.SpentFunds)}" +
                            $"\n{Localize("工资预算", "Salary budget")} {FormatMoney(copy.SalaryBudget)}    {Localize("已用", "Used")} {FormatMoney(copy.SalaryUsed)}" +
                            $"\n{Localize("转会预算", "Transfer budget")} {FormatMoney(copy.TransferBudget)}    {Localize("已用", "Used")} {FormatMoney(copy.TransferUsed)}";
                    }
                    if (copy.SponsorContractId is { } sponsor)
                    {
                        details += $"\n{Localize("赞助合同编号", "Sponsor contract ID")} {sponsor}    {Localize("等级", "Level")} {copy.SponsorContractLevel}";
                        if (copy.SponsorStart != default && copy.SponsorEnd != default)
                            details += $"    {copy.SponsorStart:yyyy-MM-dd} – {copy.SponsorEnd:yyyy-MM-dd}";
                    }
                    if (copy.RecoveryLevel is { } recovery)
                        details += $"\n{Localize("恢复等级", "Recovery level")} {recovery}";
                    if (copy.TransferPoolLimit is { } pool)
                        details += $"\n{Localize("转会池上限", "Transfer pool limit")} {pool}";
                    void DirectoryKeys(string caption, long[] keys)
                    {
                        if (keys == null)
                            return;
                        details += $"\n{caption} {keys.Length}";
                        if (keys.Length > 0)
                            details += "    ID " + string.Join(" / ", new ArraySegment<long>(keys, 0, Math.Min(keys.Length, 8))) +
                                (keys.Length > 8 ? " …" : "");
                    }
                    void ManagerIds(string caption, int[] values)
                    {
                        if (values != null)
                            DirectoryKeys(caption, Array.ConvertAll(values, value => (long)value));
                    }
                    if (copy.CoachSlots is { } slots)
                        details += $"\n{Localize("教练席位", "Coach slots")} {slots}    {Localize("分析师席位", "Analyst slots")} {copy.AnalystSlots}";
                    ManagerIds(Localize("教练编号", "Coach IDs"), copy.CoachIds);
                    ManagerIds(Localize("分析师编号", "Analyst IDs"), copy.AnalystIds);
                    if (copy.UnlistedCoachIds is { Length: > 0 })
                        ManagerIds(Localize("职员目录未匹配的教练", "Coaches missing from staff directory"), copy.UnlistedCoachIds);
                    if (copy.UnlistedAnalystIds is { Length: > 0 })
                        ManagerIds(Localize("职员目录未匹配的分析师", "Analysts missing from staff directory"), copy.UnlistedAnalystIds);
                    if (copy.OtherClubCoachIds is { Length: > 0 })
                        ManagerIds(Localize("资料俱乐部不符的教练", "Coaches with a different recorded club"), copy.OtherClubCoachIds);
                    if (copy.OtherClubAnalystIds is { Length: > 0 })
                        ManagerIds(Localize("资料俱乐部不符的分析师", "Analysts with a different recorded club"), copy.OtherClubAnalystIds);
                    if (copy.Project == "MOBA")
                        ManagerIds(Localize("禁用英雄编号", "Banned hero IDs"), copy.HeroBans);
                    ManagerIds(Localize("已参加杯赛编号", "Entered cup IDs"), copy.JoinedCupIds);
                    ManagerIds(Localize("合作组别", "Cooperative groups"), copy.CooperativeGroups);
                    ManagerIds(Localize("对立组别", "Opposing groups"), copy.OpposingGroups);
                    DirectoryKeys(Localize("联赛目录", "Leagues"), copy.LeagueIds);
                    DirectoryKeys(Localize("杯赛目录", "Cup competitions"), copy.CupCompetitionIds);
                    Counts(Localize("杯赛赞助积分", "Cup sponsor scores"), copy.CupSponsorScores);
                    DirectoryKeys(Localize("队伍目录", "Teams"), copy.TeamIds);
                    DirectoryKeys(Localize("选手目录", "Players"), copy.PlayerIds);
                    DirectoryKeys(Localize("退役选手目录", "Retired players"), copy.RetiredPlayerIds);
                    DirectoryKeys(Localize("职员目录", "Staff"), copy.StaffIds);
                    if (copy.PlayerClubLevelValue is { } progress)
                        details += $"\n{Localize("俱乐部等级进度", "Club level progress")} {progress:0.##}";
                    if (copy.PlayerClubTeams is { } teamIds)
                        details += $"\n{Localize("本俱乐部队伍编号", "Club team IDs")} " +
                            (teamIds.Length == 0 ? Localize("无", "None") :
                                string.Join(" / ", new ArraySegment<int>(teamIds, 0, Math.Min(teamIds.Length, 8))) +
                                (teamIds.Length > 8 ? " …" : ""));
                    if (copy.CurrentTeamId is { } currentTeam)
                        details += $"\n{Localize("当前队伍编号", "Current team ID")} {currentTeam}";
                    if (copy.CurrentTeamRoster is { } roster)
                    {
                        DirectoryKeys(Localize("当前队伍名单", "Current roster"), Array.ConvertAll(roster, id => (long)id));
                        if (copy.MatchedRosterCount is { } matched)
                            details += $"    {Localize("在役编号匹配", "Active IDs matched")} {matched}/{roster.Length}";
                        if (copy.DifferentTeamIds is { Length: > 0 })
                            ManagerIds(Localize("当前队伍不符的在役选手", "Active players with a different current team"), copy.DifferentTeamIds);
                        if (copy.RetiredRosterIds is { Length: > 0 })
                            ManagerIds(Localize("名单中的退役编号", "Retired IDs in roster"), copy.RetiredRosterIds);
                        if (copy.UnlistedRosterIds is { Length: > 0 })
                            ManagerIds(Localize("人员目录未匹配的名单编号", "Roster IDs missing from both directories"), copy.UnlistedRosterIds);
                    }
                    if (copy.ClubRelationValue is { } relationValue)
                        details += $"\n{Localize("俱乐部关系值", "Club relationship")} {relationValue:0.##}    {Localize("组别", "Group")} {copy.ClubRelationGroup}";
                    void TeamValues(string caption, int[] values)
                    {
                        if (values == null)
                            return;
                        details += $"\n{caption} " + (values.Length == 0 ? Localize("无", "None") :
                            string.Join(" / ", new ArraySegment<int>(values, 0, Math.Min(values.Length, 12))) +
                            (values.Length > 12 ? " …" : ""));
                    }
                    TeamValues(Localize("建队人数参数", "Squad size parameters"), copy.CurrentTeamCount);
                    TeamValues(Localize("建队固定成员编号", "Fixed member IDs at setup"), copy.CurrentFixedMembers);
                    TeamValues(Localize("建队随机模板编号", "Random member template IDs"), copy.CurrentRandomMembers);
                    TeamValues(Localize("阵容原始值", "Lineup values"), copy.CurrentLineup);
                    TeamValues(Localize("队伍指令原始值", "Instruction values"), copy.CurrentInstructions);
                    TeamValues(Localize("战术地图编号", "Tactic map IDs"), copy.CurrentFpsMapIds);
                    if (copy.CurrentFpsPositions is { } fpsPositions)
                        foreach (var role in fpsPositions)
                            details += $"\n{Localize("位置设置", "Position settings")} #{role.Position}    " +
                                string.Join(" / ", role.Settings);
                    if (copy.CurrentFpsPlans is { } lineupPlans)
                    {
                        details += $"\n{Localize("阵容战术", "Lineup tactics")} {lineupPlans.Length}";
                        foreach (var lineupPlan in lineupPlans.Take(3))
                        {
                            details += $"\n  #{lineupPlan.Id}    {Localize("经验", "XP")} {lineupPlan.Experience:G}    " +
                                (lineupPlan.Used ? Localize("启用", "Active") : Localize("停用", "Inactive"));
                            TeamValues(Localize("  选手索引", "  Player indices"), lineupPlan.PlayerIndices);
                        }
                        if (lineupPlans.Length > 3)
                            details += "\n  …";
                    }
                    if (copy.CurrentFpsMaps is { } maps)
                    {
                        var plans = maps.Where(map => map.TacticId.HasValue || map.Statistics != null || map.Settings != null).ToArray();
                        foreach (var map in plans.Take(4))
                        {
                            details += $"\n  {Localize("地图", "Map")} #{map.MapId}";
                            if (map.TacticId.HasValue)
                                details += $"    {Localize("战术", "Tactic")} #{map.TacticId}";
                            if (map.Groups is { } groups)
                                details += $"    {Localize("分组", "Groups")} {groups.Length} / " +
                                    $"{Localize("动作", "Actions")} {groups.Sum(group => group.Actions.Length)}";
                            if (map.StarRequirements is { } stars)
                                details += $"\n    {Localize("位置编号 / 所需星级", "Position ID / stars required")} " +
                                    (stars.Length == 0 ? Localize("无", "None") :
                                    string.Join(", ", stars.Take(5).Select(pair => $"{pair.Key} / {pair.Value}")) +
                                    (stars.Length > 5 ? " …" : ""));
                            if (map.Statistics is { } stats)
                                details += $"\n    {Localize("熟练度 / 胜场 / 使用次数", "Proficiency / wins / uses")} " +
                                    string.Join(" / ", stats.Select(value => value ?? "—"));
                            if (map.Settings is { } flags)
                                details += $"\n    {Localize("启用 / 手枪 / 经济 / 强起 / 全起", "Active / pistol / eco / force / full")} " +
                                    string.Join(" / ", flags.Select(on => on ? "1" : "0"));
                        }
                        if (plans.Length > 4)
                            details += "\n  …";
                    }
                    if (copy.CurrentFpsPowers is { } powers)
                    {
                        details += $"\n{Localize("地图战术强度", "Map tactic ratings")} {powers.Length}";
                        foreach (var rating in powers.Take(3))
                            details += $"\n  #{rating.Map} / #{rating.Tactic}   {Localize("强度", "Power")} {rating.Power:G}   " +
                                $"{Localize("当前", "Current")} {rating.Current:G}   {Localize("消耗", "Cost")} {rating.Cost:G}";
                    }
                    if (copy.CurrentMobaMentalities is { } settings)
                        details += $"\n{Localize("战术心态原始值", "Mentality values")} " +
                            (settings.Length == 0 ? Localize("无", "None") :
                             string.Join(" / ", settings.Take(12).Select(value => value?.ToString() ?? "—")) +
                             (settings.Length > 12 ? " …" : ""));
                    if (copy.CurrentTeamTactics is { } tactics)
                    {
                        details += $"\n{Localize("战术原文", "Tactics (original)")} {tactics.Length}";
                        if (tactics.Length > 0)
                            details += "    " + string.Join(" / ", tactics.Take(4).Select(value => value ?? "—")) +
                                (tactics.Length > 4 ? " …" : "");
                    }
                    if (copy.CurrentMobaDraft is { } teamDraft)
                    {
                        TeamValues(Localize("队伍禁用原始值", "Team ban values"), teamDraft[0]);
                        TeamValues(Localize("上单选择", "Top picks"), teamDraft[1]);
                        TeamValues(Localize("打野选择", "Jungle picks"), teamDraft[2]);
                        TeamValues(Localize("中单选择", "Mid picks"), teamDraft[3]);
                        TeamValues(Localize("射手选择", "ADC picks"), teamDraft[4]);
                        TeamValues(Localize("辅助选择", "Support picks"), teamDraft[5]);
                    }
                    if (copy.CurrentBenchPicks is { } bench)
                    {
                        details += $"\n{Localize("替补选择组数", "Bench pick groups")} {bench.Length}";
                        for (int i = 0; i < Math.Min(bench.Length, 3); i++)
                            TeamValues($"  #{i + 1}", bench[i]);
                    }
                    string ListLabels(string[] entries, bool positions)
                    {
                        var displayed = new List<string>();
                        foreach (string entry in entries)
                        {
                            if (string.IsNullOrWhiteSpace(entry))
                                continue;
                            if (displayed.Count == 5)
                            {
                                displayed.Add("…");
                                break;
                            }
                            string role = entry switch
                            {
                                "Top" => "上单", "Jungle" => "打野", "Mid" => "中单", "Adc" => "ADC",
                                "Support" => "辅助", "EntryFragger" => "突破手", "Lurker" => "自由人",
                                "IGL" => "指挥", "Sniper" => "狙击手", _ => entry
                            };
                            displayed.Add(positions ? LegacyTitleGameSettings.Position(entry, role) : entry);
                        }
                        return displayed.Count == 0 ? Localize("无", "None") : string.Join(" / ", displayed);
                    }
                    void AbilityRow(int key, string type, string field, string caption)
                    {
                        if (copy.PersonnelAbility(key, type, field) is not { } values)
                            return;
                        details += $"\n  {caption} " + (values.Length == 0 ? Localize("无", "None") :
                            string.Join(" / ", values.Take(12).Select(value => value.ToString("G", System.Globalization.CultureInfo.InvariantCulture))) +
                            (values.Length > 12 ? " …" : ""));
                    }
                    void PersonnelRow(int key, string type, string field, string caption)
                    {
                        if (copy.PersonnelValues(key, type, field) is not { } values)
                            return;
                        details += $"\n  {caption} " + (values.Length == 0 ? Localize("无", "None") :
                            string.Join(" / ", values.Take(12)) + (values.Length > 12 ? " …" : ""));
                    }
                    void ProfileCodes(string nation, string game, int? role = null)
                    {
                        if (nation != null)
                            details += $"    {Localize("资料国籍", "Recorded nation")} {nation}";
                        if (game != null)
                            details += $"    {Localize("资料项目", "Recorded game")} {game}";
                        if (role.HasValue)
                            details += $"    {Localize("职员类型代码", "Staff type code")} {role.Value}";
                    }
                    void ResponseCode(int? response)
                    {
                        if (response.HasValue)
                            details += $"    {Localize("谈判回复代码", "Negotiation response code")} {response.Value}";
                    }
                    int shownPlayers = 0;
                    foreach (var pair in copy.MemberProfiles)
                    {
                        if (shownPlayers == 8)
                            break;
                        if (copy.CurrentTeamRoster == null || !Array.Exists(copy.CurrentTeamRoster, id => id == pair.Key))
                            continue;
                        shownPlayers++;
                        details += $"\n{Localize("选手资料", "Player profile")} {pair.Key}    {Localize("资料队伍", "Recorded team")} {pair.Value.Team}" +
                            $"    {Localize("粉丝", "Fans")} {pair.Value.Fans}    {Localize("潜力", "Potential")} {pair.Value.Potential}";
                        ProfileCodes(pair.Value.Nation, pair.Value.Game);
                        if (copy.MemberStates.TryGetValue(pair.Key, out var memberState))
                        {
                            details += $"\n  {Localize("当前队伍", "Current team")} {memberState.Team}    " +
                                $"{Localize("玩家成员标记", "Player member flag")} {(memberState.PlayerMember ? 1 : 0)}";
                            if (memberState.Emotion.HasValue)
                                details += $"    {Localize("情绪代码", "Emotion code")} {memberState.Emotion.Value}";
                            if (memberState.ContractStatus.HasValue)
                                details += $"    {Localize("合同状态代码", "Contract status code")} {memberState.ContractStatus.Value}";
                            ResponseCode(memberState.Response);
                        }
                        if (copy.MemberPositions.TryGetValue(pair.Key, out var positions))
                            details += $"    {Localize("位置", "Positions")} {ListLabels(positions, true)}";
                        if (copy.MemberStyles.TryGetValue(pair.Key, out var styles))
                            details += $"    {Localize("风格代码", "Style codes")} {ListLabels(styles, false)}";
                        AbilityRow(pair.Key, "TeamMemberData", "ability", Localize("资料能力", "Profile abilities"));
                        AbilityRow(pair.Key, "TeamMemberData", "_ability", Localize("资料能力 (_ability)", "Profile abilities (_ability)"));
                        PersonnelRow(pair.Key, "TeamMemberData", "characteristic", Localize("特征代码", "Trait codes"));
                        PersonnelRow(pair.Key, "TeamMemberData", "teamClaim", Localize("战队要求（原始值）", "Team requirements (original)"));
                        PersonnelRow(pair.Key, "TeamMemberData", "upgradeClaim", Localize("升级要求（原始值）", "Upgrade requirements (original)"));
                        PersonnelRow(pair.Key, "TeamMemberData", "upgradePotential", Localize("升级潜力（原始值）", "Upgrade potential (original)"));
                        PersonnelRow(pair.Key, "EMTeamMember", "_appearanceTimes", Localize("出场次数（原始值）", "Appearance counts (original)"));
                        AbilityRow(pair.Key, "EMTeamMember", "abilityBase", Localize("基础能力", "Base abilities"));
                        AbilityRow(pair.Key, "EMTeamMember", "abilityAging", Localize("年龄变化", "Aging values"));
                        AbilityRow(pair.Key, "EMTeamMember", "abilityAgingLast", Localize("上次年龄变化", "Previous aging values"));
                    }
                    int shownStaff = 0;
                    foreach (var pair in copy.StaffProfiles)
                    {
                        if (shownStaff == 8)
                            break;
                        if (pair.Value.Club != copy.PlayerClubId)
                            continue;
                        shownStaff++;
                        details += $"\n{Localize("本俱乐部职员", "Club staff")} {pair.Key}    {Localize("资料工资", "Recorded salary")} {pair.Value.Salary}";
                        ProfileCodes(pair.Value.Nation, pair.Value.Game, pair.Value.RoleCode);
                        if (copy.StaffStates.TryGetValue(pair.Key, out var staffState))
                        {
                            details += $"\n  {Localize("退役标记", "Retirement flag")} {(staffState.Retire ? 1 : 0)}    " +
                                $"{Localize("退役天数（原始值）", "Retirement days (original)")} {staffState.Days}";
                            ResponseCode(staffState.Response);
                        }
                        AbilityRow(pair.Key, "StaffData", "ability", Localize("职员能力", "Staff abilities"));
                        PersonnelRow(pair.Key, "StaffData", "skillPool", Localize("技能池", "Skill pool"));
                        PersonnelRow(pair.Key, "StaffData", "functionPool", Localize("职能池", "Function pool"));
                        PersonnelRow(pair.Key, "StaffData", "teamClaim", Localize("战队要求（原始值）", "Team requirements (original)"));
                    }
                    if (copy.PlayerCommunicationMoney is { } communication)
                        details += $"\n{Localize("俱乐部交流资金", "Club communication funds")} {communication}";
                    if (copy.PlayerCommunicationLimit is { } limitMoney)
                        details += $"    {Localize("交流资金上限", "Communication funds limit")} {limitMoney}";
                    if (copy.PlayerCommunicationExperienceLimits is { } limits)
                        details += $"\n{Localize("交流经验上限", "Communication XP limits")} " +
                            (limits.Length == 0 ? Localize("无", "None") : string.Join(" / ",
                                limits.Take(12).Select(value => value.ToString("G", System.Globalization.CultureInfo.InvariantCulture))) +
                                (limits.Length > 12 ? " …" : ""));
                    TeamValues(Localize("交流技巧上限", "Communication skill limits"), copy.PlayerCommunicationSkillLimits);
                    if (copy.RecentSeasonCount is { } seasons)
                        details += $"\n{Localize("近期赛季记录数", "Recent seasons")} {seasons}";
                    if (copy.RecentSeasons is { } history)
                        for (int i = 0; i < Math.Min(history.Length, 3); i++)
                        {
                            var entry = history[i];
                            details += $"\n{Localize("赛事", "Competition")} {entry.Competition}    " +
                                $"{Localize("起始年份", "Start year")} {entry.Year}    {Localize("起始日索引", "Start day index")} {entry.DayIndex}";
                        }
                    if (copy.SeasonFinances is { } finances)
                        for (int i = 0; i < Math.Min(finances.Length, 3); i++)
                        {
                            var entry = finances[i];
                            details += $"\n{Localize("财务记录", "Finance record")} {entry.Key}    " +
                                $"{Localize("赛季", "Season")} {entry.Season} / {entry.Index}    {Localize("期初资金", "Opening capital")} {entry.Capital}";
                        }
                    if (copy.FinanceSeasonIds is { } financeIds)
                        details += $"\n{Localize("财务赛季编号", "Finance season IDs")} " +
                            (financeIds.Length == 0 ? Localize("无", "None") :
                                string.Join(" / ", new ArraySegment<long>(financeIds, 0, Math.Min(financeIds.Length, 8))) +
                                (financeIds.Length > 8 ? " …" : ""));
                    Counts(Localize("房间等级", "Room levels"), copy.RoomLevels);
                    if (copy.FacilityLevel > 0)
                        details += $"\n{Localize("基地等级", "Base level")} {copy.FacilityLevel}" +
                            (copy.ConstructionDays > 0 ? $"    {Localize("建设剩余天数", "Construction days left")} {copy.ConstructionDays}" : "");
                }
                if (copy.DirectoryIds is { } directory)
                {
                    string caption = copy.Story ? Localize("角色编号", "NPCs") : Localize("俱乐部列表", "Clubs");
                    details += $"\n{caption} {directory.Length}";
                    if (directory.Length > 0)
                        details += "    ID " + string.Join(" / ", Array.ConvertAll(directory,
                            id => id.ToString()), 0, Math.Min(directory.Length, 8)) + (directory.Length > 8 ? " …" : "");
                    if (!copy.Story)
                        details += copy.PlayerClubReference.HasValue
                            ? Localize("    本队编号已匹配", "    Club ID matched")
                            : Localize("    本队编号未匹配", "    Club ID unmatched");
                    if (copy.CoachId is { } coach)
                        details += $"\n{Localize("教练编号", "Coach ID")} {coach}" +
                            (copy.CoachReference.HasValue ? Localize("（已匹配）", " (matched)") : Localize("（未匹配）", " (unmatched)"));
                    if (copy.PlayerRoleId is { } playerRole)
                        details += $"    {Localize("玩家模板", "Player template")} {playerRole}";
                    if (copy.NpcRoles is { Length: > 0 } roles)
                    {
                        var lines = new string[Math.Min(roles.Length, 8)];
                        for (int i = 0; i < lines.Length; i++)
                            lines[i] = $"{roles[i].Id} → {roles[i].RoleId} Lv.{roles[i].Level}";
                        details += $"\n{Localize("角色模板", "NPC templates")}    {string.Join(" / ", lines)}" +
                            (roles.Length > lines.Length ? " …" : "");
                    }
                    if (copy.MemberReferences is { } members)
                        details += $"\n{Localize("队员编号匹配", "NPC roster IDs matched")} " +
                            $"{Array.FindAll(members, id => id.HasValue).Length}/{Array.FindAll(copy.TeamMemberIds, id => id != 0).Length}";
                    if (copy.InvitationReferences is { } invites)
                        details += $"    {Localize("邀约编号匹配", "Invitation IDs matched")} " +
                            $"{Array.FindAll(invites, id => id.HasValue).Length}/{invites.Length}";
                }
                string status = Localize("仅预览，尚未转换为可玩存档。", "Preview only. Conversion is pending.");
                if (!copy.Story && importManager != null)
                {
                    if (LegacyOriginalManager.TryRead(path, out var source))
                    {
                        string id = source.originalCopyId;
                        string ready = Localize("接续经理副本", "Resume manager copy");
                        string hint = Localize(
                            "独立存档，保留原件。再次选择会打开已接续的进度。\n保留队员、在岗职员、合同、资金、积分、日期和联赛战绩。其他俱乐部和未支持的管理记录重新初始化。",
                            "Creates a separate slot. Select the same copy again to resume it.\nKeeps the squad, staff, contracts, funds, points, date and league results. Other clubs and unsupported records are initialized anew.");
                        if (LegacyClubBadgeView.IsCustomBadge(source.badge) ||
                            source.squad.Any(player => !string.IsNullOrEmpty(player.customFigure)) ||
                            !LegacyRosterPortraits.IsStaffPortrait(LegacyOpeningStaff.Role.Secretary, source.secretaryPortrait) ||
                            source.employees.Any(employee => !LegacyRosterPortraits.IsStaffPortrait(
                                employee.type == 1 ? LegacyOpeningStaff.Role.Coach : LegacyOpeningStaff.Role.Observer, employee.portrait)))
                            hint += Localize("\n外部图片缺失时使用默认队徽、职员头像和选手原有五官。",
                                "\nMissing images use a default crest, staff portraits and generated player faces.");
                        return new Slot($"[{ready}] {copy.Name}", copy.Day, File.GetLastWriteTimeUtc(path),
                            () => importManager(path, id), managerCopy: true,
                            preview: $"{hint}\n{mode}    {copy.Name}\n{copy.Day:yyyy-MM-dd}\n{details}");
                    }
                    status = Localize("此经理副本暂时只能预览，无法完整接续当前赛季或阵容。",
                        "Preview only. This season or roster cannot be resumed yet.");
                }
                if (copy.Story && importStory != null)
                {
                    if (LegacyPlayerCareer.TryConvertOriginal(path, out var converted, out string reason))
                    {
                        string ready = Localize("导入故事副本", "Import story copy");
                        string hint = Localize("将另存为独立的故事存档。再次导入同一副本会打开该槽位的最新进度。",
                            "Creates a separate Story Mode slot. Importing the same copy again opens its latest progress.");
                        return new Slot($"[{ready}] {copy.Name}", copy.Day, File.GetLastWriteTimeUtc(path),
                            () => importStory(path, converted.originalCopyId),
                            preview: $"{hint}\n{mode}    {copy.Name}\n{copy.Day:yyyy-MM-dd}\n{details}");
                    }
                    status = reason;
                }
                if (copy.QueueStopReason != LegacyOriginalSavePreview.QueueStop.None)
                {
                    status += copy.QueueStopReason switch
                    {
                        LegacyOriginalSavePreview.QueueStop.MissingNotices => Localize(
                            "\n社交动态正文不完整，无法计算粉丝净变化。",
                            "\nSome social posts are missing. Net fan change is unavailable."),
                        LegacyOriginalSavePreview.QueueStop.PrefixLimit when copy.Story => Localize(
                            "\n已读至 64 KiB 预览边界，部分生涯记录未读完。",
                            "\nThe 64 KiB preview ends before all story records could be read."),
                        LegacyOriginalSavePreview.QueueStop.FieldLimit when copy.Story => Localize(
                            "\n生涯数据已达到预览字段上限。", "\nThe story preview reached its field limit."),
                        LegacyOriginalSavePreview.QueueStop.UnsupportedRecord when copy.Story => Localize(
                            "\n遇到暂不支持的生涯记录，已停止读取。", "\nPreview stopped at an unsupported story record."),
                        LegacyOriginalSavePreview.QueueStop.PrefixLimit => Localize(
                            "\n已读至 64 KiB 预览边界，部分经理记录未读完。",
                            "\nThe 64 KiB preview ends before all manager records could be read."),
                        LegacyOriginalSavePreview.QueueStop.FieldLimit => Localize(
                            "\n经理数据已达到预览字段上限。",
                            "\nThe manager preview reached its field limit."),
                        _ => Localize("\n遇到暂不支持的经理记录，已停止读取。", "\nPreview stopped at an unsupported manager record.")
                    };
                    status += Localize(" 未显示的字段不代表空值。", " Missing fields may still contain data.");
                }
                return new Slot($"[{label}] {copy.Name}", copy.Day, File.GetLastWriteTimeUtc(path), null,
                    preview: $"{status}\n{mode}    {copy.Name}\n{copy.Day:yyyy-MM-dd}\n{details}");
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            {
                return new Slot($"[{label}] {Path.GetFileName(path)}", null, default, null);
            }
        }

        private const float RowHeight = 50f;
        private readonly Action refreshCaptions;
        private readonly GameObject root, dialog, detailPanel;
        private readonly RectTransform content;
        private readonly ScrollRect scroll, previewScroll;
        private readonly LegacyOpeningSaveCard card;
        private readonly Button prototype, confirm, save, delete, openDirectory, cancelButton;
        private readonly InputField nameInput;
        private readonly Text preview, heading, dialogTitle, dialogContent;
        private readonly string rowName;
        private readonly List<(Button Row, Button Delete)> rows = new();
        private IReadOnlyList<Slot> entries = Array.Empty<Slot>();
        private Func<IReadOnlyList<Slot>> refresh;
        private Func<string, bool> create;
        internal Action<Func<bool>, Action<bool>> SaveWithProgress { get; set; }
        private Action confirmed;
        private bool needsLoadConfirmation, restoreDetails;
        private int selected = -1;

        internal LegacyOpeningTitleSaves(Transform parent, Font font, string title, string rowName,
            string confirmName, string cancelName, UnityAction cancel = null)
        {
            this.rowName = rowName;
            root = Instantiate("Title/saves", parent, title, font);
            root.AddComponent<Image>().color = Color.clear;
            root.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var panel = root.transform.Find("Animation");
            panel.localScale = Vector3.one;
            heading = panel.Find("Title/Text_Name").GetComponent<Text>();
            detailPanel = panel.Find("Info").gameObject;
            card = new LegacyOpeningSaveCard(detailPanel.transform, font);
            Bind(panel, "Buttons/Button_Cloud", "Unavailable Career Cloud Saves", null);
            openDirectory = Bind(panel, "Buttons/Button_LocalOpen", "Open Manager Local Save Folder", null);
            panel.Find("Info/cloud").gameObject.SetActive(false);
            nameInput = panel.Find("InputFieldName").GetComponent<InputField>();
            nameInput.gameObject.name = "Manager Save Name";
            nameInput.textComponent = InputLabel("Text Area/Text", new Color32(181, 249, 82, 255));
            var placeholder = InputLabel("Text Area/Placeholder", new Color(1f, 1f, 1f, .45f));
            placeholder.text = "\u5b58\u6863\u540d\u79f0";
            nameInput.placeholder = placeholder;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.onValueChanged.AddListener(text => SelectByName(LegacyOpeningCareerLibrary.CleanDisplayName(text)));
            cancelButton = Bind(panel, "Button_Cancel", cancelName, () => { Hide(); cancel?.Invoke(); });
            confirm = Bind(panel, "Button_Load", confirmName, LoadSelected);
            save = Bind(panel, "Button_Save", "Save Manager Career As", SaveSelected);
            delete = Bind(panel, "Button_Delete", "Delete Manager Save", () => DeleteSlot(selected));

            var info = detailPanel.transform.Find("info");
            var area = LegacyOpeningScheduleView.Rect("Career Save Details", info, new Vector2(.06f, .06f), new Vector2(.94f, .94f));
            previewScroll = area.gameObject.AddComponent<ScrollRect>();
            var viewport = LegacyOpeningScheduleView.Rect("Viewport", area, Vector2.zero, Vector2.one);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            previewScroll.viewport = viewport;
            previewScroll.horizontal = false;
            previewScroll.movementType = ScrollRect.MovementType.Clamped;
            previewScroll.scrollSensitivity = 32f;
            preview = Label("Career Save Preview", viewport, font, "", 22, Vector2.up, Vector2.one, TextAnchor.UpperLeft);
            preview.rectTransform.pivot = Vector2.up;
            preview.resizeTextForBestFit = false;
            preview.horizontalOverflow = HorizontalWrapMode.Wrap;
            preview.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            previewScroll.content = preview.rectTransform;
            preview.supportRichText = false;
            preview.raycastTarget = false;

            scroll = panel.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            content = scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            if (scroll.horizontalScrollbar != null)
                scroll.horizontalScrollbar.gameObject.SetActive(false);
            prototype = scroll.transform.Find("Item").GetComponent<Button>();
            prototype.transform.Find("Type").gameObject.SetActive(false);
            prototype.gameObject.SetActive(false);

            dialog = Instantiate("Title/dialog", root.transform, "Manager Save Confirmation", font);
            dialog.GetComponent<Image>().enabled = true;
            dialog.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var confirmation = dialog.transform.Find("Animation");
            dialogTitle = confirmation.Find("title").GetComponent<Text>();
            dialogContent = confirmation.Find("content").GetComponent<Text>();
            dialogContent.supportRichText = false;
            Bind(confirmation, "btn/btnCancel", "Cancel Manager Save Confirmation", CloseConfirmation);
            Bind(confirmation, "btn/btnConfirm", "Confirm Manager Save Operation", () =>
            {
                var action = confirmed;
                CloseConfirmation();
                action?.Invoke();
            });
            refreshCaptions = BindCaptions(root);
            Hide();

            Text InputLabel(string path, Color color)
            {
                var target = nameInput.transform.Find(path).gameObject;
                var label = target.GetComponent<Text>() ?? target.AddComponent<Text>();
                label.font = font;
                label.fontSize = 22;
                label.alignment = TextAnchor.MiddleLeft;
                label.supportRichText = false;
                label.color = color;
                label.raycastTarget = false;
                return label;
            }
        }

        internal void Show(IReadOnlyList<Slot> slots, Func<IReadOnlyList<Slot>> reload = null,
            UnityAction browse = null, bool confirmLoad = false, Func<string, bool> newSlot = null, string suggestedName = "")
        {
            refreshCaptions();
            refresh = reload;
            create = newSlot;
            needsLoadConfirmation = confirmLoad;
            bool saving = newSlot != null;
            heading.text = saving ? Localize("\u4fdd\u5b58\u6e38\u620f", "Save game") : Localize("\u8f7d\u5165\u6e38\u620f", "Load Game");
            confirm.gameObject.SetActive(!saving);
            save.gameObject.SetActive(saving);
            nameInput.interactable = saving;
            nameInput.placeholder.gameObject.SetActive(saving);
            nameInput.SetTextWithoutNotify(saving ? suggestedName : "");
            openDirectory.gameObject.SetActive(browse != null);
            openDirectory.onClick.RemoveAllListeners();
            openDirectory.interactable = browse != null;
            if (browse != null)
                openDirectory.onClick.AddListener(browse);

            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Populate(slots);
            LegacyOpeningModalBackdrop.Show(root.transform, .94f);
        }

        internal bool TryCancelFromKeyboard()
        {
            if (!root.activeInHierarchy)
                return false;
            if (dialog.activeSelf)
                CloseConfirmation();
            else if (!nameInput.isFocused)
                cancelButton.onClick.Invoke();
            return true;
        }

        internal void Hide()
        {
            CloseConfirmation();
            root.SetActive(false);
        }

        private void Populate(IReadOnlyList<Slot> slots)
        {
            entries = slots;
            if (create == null)
                nameInput.SetTextWithoutNotify("");
            bool allowManagement = refresh != null;
            delete.gameObject.SetActive(allowManagement);
            for (int index = 0; index < slots.Count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                var entry = slots[index];
                var (row, remove) = rows[index];
                row.interactable = create == null ? entry.Open != null || entry.Preview != null : entry.Overwrite != null;
                remove.gameObject.SetActive(entry.Delete != null);
                var type = row.transform.Find("Type").GetComponent<Text>();
                type.text = Localize("\u81ea\u52a8\u5b58\u6863", "Auto Save");
                type.gameObject.SetActive(entry.Automatic);
                var label = row.transform.Find("Text").GetComponent<Text>();
                label.text = entry.Day is DateTime date ? $"{entry.Name}   {SlotDay(entry, date)}" :
                    Localize($"{entry.Name}   \u65e0\u6cd5\u8bfb\u53d6", $"{entry.Name}   Unreadable");
                row.gameObject.SetActive(true);
            }
            for (int index = slots.Count; index < rows.Count; index++)
                rows[index].Row.gameObject.SetActive(false);

            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, entries.Count * RowHeight));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            scroll.StopMovement();
            if (create != null)
                SelectByName(LegacyOpeningCareerLibrary.CleanDisplayName(nameInput.text));
            else
                Select(-1);
        }

        // Keep the archived copy's row consistent with its read-only source details.
        private static string SlotDay(Slot entry, DateTime date) =>
            entry.Preview == null ? FormatDate(date) : date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        private void AddRow(int index)
        {
            var row = Object.Instantiate(prototype, content, false);
            row.name = $"{rowName} {index}";
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() =>
            {
                nameInput.SetTextWithoutNotify(entries[index].Name);
                Select(index);
            });
            var remove = Bind(row.transform, "BtnDelete", $"Delete {rowName} {index}", () => DeleteSlot(index));
            remove.transform.Find("Text").gameObject.SetActive(false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, RowHeight);
            rect.anchoredPosition = new Vector2(0, -index * RowHeight);
            row.targetGraphic.raycastTarget = true;
            row.transform.Find("Text").GetComponent<Text>().supportRichText = false;
            rows.Add((row, remove));
        }

        private void SelectByName(string name)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Overwrite != null && string.Equals(entries[index].Name, name, StringComparison.Ordinal))
                {
                    Select(index);
                    return;
                }
            }
            Select(-1);
        }

        private void Select(int index)
        {
            if (selected >= 0 && selected < rows.Count)
                rows[selected].Row.targetGraphic.color = prototype.targetGraphic.color;
            selected = index;
            confirm.interactable = selected >= 0 && entries[selected].Open != null;
            delete.interactable = selected >= 0 && entries[selected].Delete != null;
            previewScroll.StopMovement();
            bool hasCard = card.Select(selected >= 0 ? entries[selected].Card : null, selected >= 0);
            previewScroll.gameObject.SetActive(!hasCard || entries[selected].PendingTacticsGame != 0);
            ((RectTransform)previewScroll.transform).anchorMax = new Vector2(.94f, hasCard ? .29f : .94f);
            preview.rectTransform.anchoredPosition = Vector2.zero;
            preview.fontSize = selected >= 0 && entries[selected].Preview != null ? 18 : 22;
            if (selected < 0)
            {
                preview.text = Localize("\u9009\u62e9\u4e00\u4e2a\u5b58\u6863", "Select a save");
                return;
            }

            rows[selected].Row.targetGraphic.color = new Color32(70, 124, 175, 200);
            var entry = entries[selected];
            string gameDate = entry.Day is DateTime day ? FormatDate(day) : Localize("无法读取", "Unreadable");
            int game = entry.PendingTacticsGame;
            string tactics = game == 0 ? "" : Localize($"第{game}局 · 战术草稿尚未应用\n\n",
                $"Game {game} · Tactics draft not applied\n\n");
            if (hasCard)
            {
                preview.text = tactics.TrimEnd();
                return;
            }
            preview.text = entry.Preview ?? $"{entry.Name}\n\n{tactics}{Localize("游戏日期", "Game date")}  {gameDate}\n" +
                           $"{Localize("修改时间", "Modified")}  {FormatDate(entry.ModifiedAtUtc.ToLocalTime(), true)}";
        }

        // Never reselect by display name after a refresh. Two different files can share it.
        private bool CheckSelection(Slot entry)
        {
            if (entry.Card == null || entry.Card.MatchesListing())
                return true;
            nameInput.SetTextWithoutNotify("");
            if (refresh != null)
                Populate(refresh());
            ShowFileError(Localize("存档已更改或移除。列表已刷新，请重新选择。",
                "The save changed or was removed. The list has been refreshed. Select a save again."));
            return false;
        }

        internal bool ShowFileError(string detail)
        {
            if (!root.activeInHierarchy)
                return false;
            if (selected >= 0)
                nameInput.SetTextWithoutNotify("");
            Select(-1);
            // With no highlighted row the original card hides its parent, including the message.
            card.Select(null, true);
            preview.text = detail;
            return true;
        }

        private void LoadSelected()
        {
            if (selected < 0 || entries[selected].Open == null)
                return;
            var entry = entries[selected];
            if (!CheckSelection(entry))
                return;
            if (entry.Preview != null)
            {
                string title = entry.ManagerCopy ? Localize("接续经理副本", "Resume manager copy") :
                    Localize("导入故事副本", "Import story copy");
                string message = entry.ManagerCopy ? Localize("独立存档，保留原件。其他俱乐部和未支持的记录会重建。继续吗？",
                    "Use a separate slot and keep the original? Other clubs and unsupported records will reset.") :
                    Localize("将创建独立存档或打开已导入的进度。原文件始终保留。",
                        "Create a separate slot or resume the existing import? The original file will be preserved.");
                Confirm(title, message, () =>
                {
                    Hide();
                    entry.Open();
                });
            }
            else if (needsLoadConfirmation)
                Confirm(Localize("\u8f7d\u5165\u6e38\u620f", "Load Game"), Localize($"\u8f7d\u5165 {entry.Name}\uff1f", $"Load {entry.Name}?"), () =>
                {
                    if (CheckSelection(entry))
                        entry.Open();
                });
            else
            {
                Hide();
                entry.Open();
            }
        }

        private void SaveSelected()
        {
            if (create == null)
                return;
            if (selected >= 0 && entries[selected].Overwrite != null)
            {
                var entry = entries[selected];
                Confirm(Localize("\u66ff\u6362\u5b58\u6863", "Overwrite save"), Localize($"\u66ff\u6362 {entry.Name}\uff1f", $"Overwrite {entry.Name}?"), () =>
                {
                    if (CheckSelection(entry))
                        Save(entry.Overwrite, () => Populate(refresh()));
                });
                return;
            }

            string name = LegacyOpeningCareerLibrary.CleanDisplayName(nameInput.text);
            Save(() => create(name), () =>
            {
                nameInput.SetTextWithoutNotify(name);
                Populate(refresh());
            });
        }

        private void Save(Func<bool> write, Action refreshAfterSave)
        {
            if (SaveWithProgress != null)
                SaveWithProgress(write, ok => { if (ok) refreshAfterSave(); });
            else if (write())
                refreshAfterSave();
        }

        private void DeleteSlot(int index)
        {
            if (index < 0 || index >= entries.Count || entries[index].Delete == null)
                return;
            var entry = entries[index];
            Confirm(Localize("\u5220\u9664\u5b58\u6863", "Delete save"), Localize($"\u5220\u9664 {entry.Name}\uff1f", $"Delete {entry.Name}?"), () =>
            {
                if (CheckSelection(entry) && entry.Delete())
                {
                    nameInput.SetTextWithoutNotify("");
                    Populate(refresh());
                }
            });
        }

        private void Confirm(string title, string detail, Action action)
        {
            confirmed = action;
            dialogTitle.text = title;
            dialogContent.text = detail;
            // The original confirmation extends over the right-hand card. Keep its selection and scroll.
            restoreDetails = detailPanel.activeSelf;
            detailPanel.SetActive(false);
            dialog.SetActive(true);
        }

        private void CloseConfirmation()
        {
            confirmed = null;
            dialog.SetActive(false);
            if (restoreDetails)
                detailPanel.SetActive(true);
            restoreDetails = false;
        }
    }
}
