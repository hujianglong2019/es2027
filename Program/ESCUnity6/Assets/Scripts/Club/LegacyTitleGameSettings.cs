using System;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;

namespace ESportsClub.Club
{
    internal enum LegacyCurrency { USD, CNY, EUR, GBP }
    internal enum LegacyDateOrder { DayMonthYear, MonthDayYear, YearMonthDay }
    internal enum LegacyAutoSaveFrequency { Daily, Weekly, Fortnightly, Monthly, Yearly, Never }

    internal static class LegacyTitleGameSettings
    {
        internal const string LanguageKey = "ESC2027.Language";
        internal static bool English => LegacyLocalProfile.ReadInt(LanguageKey, 0) == 1;
        internal static string Localize(string chinese, string english) => English ? english : chinese;

        internal static string FormatContractSeasons(int count) =>
            Localize($"{count} 赛季", count == 1 ? "1 season" : $"{count} seasons");

        // EMGame_A4 english.po, STRINGS.CONFIG.POSITION_MOBA and POSITION_FPS.
        internal static string Position(string key, string chinese) => !English ? chinese : key switch
        {
            "Top" => "Top",
            "Jungle" => "Jungler",
            "Mid" => "Mid",
            "Adc" => "ADC",
            "Support" => "Support",
            "EntryFragger" => "Entry Fragger",
            "Lurker" => "Lurker",
            "IGL" => "IGL",
            "Sniper" => "Sniper",
            _ => chinese
        };

        internal static string TeammateRequirement(string count, string stars, string role)
        {
            string position = LegacyOpeningCoachView.TrainingPositionName(role);
            return English ? $"At least {count} {(count == "1" ? "player" : "players")} at {position} rated {stars} stars or higher" :
                $"队内至少有{count}名评级不低于{stars}星的{position}选手";
        }

        // Several original 30 px headings clip a whole line at 1080p with the replacement font.
        internal static void FitCaption(Text label)
        {
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.resizeTextMinSize = Math.Min(12, label.fontSize);
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextForBestFit = true;
        }
        // Capture only prefab captions, before save names and other player text are bound.
        internal static Action BindCaptions(GameObject root) => BindCaptionsFor(root, () => English);

        internal static Action BindCaptionsFor(GameObject root, Func<bool> useEnglish)
        {
            var captions = new List<(Text Label, string Chinese, string English)>();
            foreach (var label in root.GetComponentsInChildren<Text>(true))
            {
                // Some imported prefabs still carry the original lookup token, including a trailing CR.
                string chinese = label.text switch
                {
                    "游戏组模" => "游戏模组",
                    "word.determaintodo:" => "招聘目标",
                    "staff.selectrecruitway:" => "招聘方式",
                    "word.name:" => "姓名",
                    "word.traingchoose" => "选择训练",
                    "word.overview" => "总览",
                    "word.id:" => "ID",
                    "word.ability" => "能力",
                    "word.position:" => "位置",
                    "word.position" => "位置",
                    "word.futureguess:" => "未来潜力",
                    "word.transfercontract" => "转会合同",
                    "word.task" => "任务",
                    "word.listing" => "挂牌",
                    "word.expnotenough" => "经验不足",
                    "word.finished" => "完成",
                    "word.followers:" => "粉丝",
                    "word.league:" => "联赛",
                    "word.notask" => "暂无任务",
                    "word.playercontract" => "选手合同",
                    "word.region:" => "赛区",
                    "word.age:" => "年龄",
                    "word.nationality:" => "国家",
                    "word.playervalue:" => "身价",
                    "word.rating:" => "评分",
                    "word.mcm_DiffcultyTitle" or "word.mcm_DiffcultyTitle\r" => "难度",
                    "word.unknown" => "未知",
                    "word.hint" => "提示",
                    "word.credit" => "信用币",
                    "word.detail" => "详情",
                    "word.total" => "总计",
                    "word.currentcredit" => "当前信用币",
                    "word.chooseendosementplayer" => "选择代言人",
                    "word.creditnotenough" => "信用币不足",
                    _ => label.text
                };
                string translated = chinese switch
                {
                    "新手引导" => "Tutorial",
                    "专项训练" => "Special training", "训练报告" => "Reports", "训练计划" => "Training plans",
                    "开始训练" => "Start training", "停止训练" => "Stop training",
                    "选手训练报告" => "Player training report", "查看状态" => "View condition",
                    "选手状态" => "Player condition", "生理" => "Physical", "心理" => "Mental",
                    "训练效率" => "Training", "伤病与恢复" => "Injury and recovery", "无伤病" => "Healthy",
                    "研究对象" => "Target", "熟练度" => "Mastery", "技巧类型" => "Skill type",
                    "技巧效果" => "Effect", "总览" => "Overview", "下一步" => "Next",
                    "技巧管理" => "Manage skills",
                    "当前理解" => "Knowledge", "继续研发" => "Research more", "遗忘" => "Forget",
                    "选择技巧" => "Select skill", "确定要遗忘这项技巧吗？" => "Forget this skill?",
                    "选手资料" => "Player profile", "比赛能力" => "Match abilities",
                    "当前精神 / 精神上限" => "Spirit / Max", "当前压力 / 压力上限" => "Stress / Max",
                    "英雄池" => "Hero Pool", "比赛天赋" => "Match talents",
                    "设置" => "Settings",
                    "音效" => "Effects",
                    "主音量" => "Main Volume",
                    "图像质量" => "Graphic Quality",
                    "音乐" => "Music",
                    "确定" => "OK",
                    "声音" => "Audio",
                    "游戏" => "Game",
                    "后台运行" => "Run in background",
                    "视频" => "Video",
                    "版本 " => "Version ",
                    "时间格式" => "Time Format",
                    "分辨率" => "Resolution",
                    "关" => "Off",
                    "货币" => "Currency",
                    "取消" => "Cancel",
                    "常规" => "Common", "自定义" => "Customize",
                    "上路" => "Toplane", "中路" => "Midlane", "下路" => "Botlane",
                    "射手和辅助" => "ADC & Support",
                    "对线期" => "Laning Phase", "中后期" => "Mid/Late Game", "线上态度" => "Laning Attitude",
                    "防御" => "Defense", "防御策略" => "Defense Strategy", "游走和进攻" => "Ganking and Pushing",
                    "进攻分路" => "Lane Push Arrangements", "由系统根据场上局势自动分派路线。" => "Assign lanes automatically as play develops.",
                    "取消将不会保存和应用所做出的改变，确定要返回吗？" => "Discard these changes and return?",
                    "自动保存" => "Auto Save",
                    "开" => "On",
                    "窗口模式" => "Display mode",
                    "语言" => "Language",
                    "进入游戏" => "Enter Game",
                    "游戏模组" => "Mods",
                    "本版本未开放" => "Unavailable in this build",
                    "敬请期待" => "Coming Soon",
                    "选手注册" => "Player Registration",
                    "退出" => "Quit Game",
                    "经理模式" => "Manager Mode",
                    "故事模式" => "Story Mode",
                    "联机模式" => "Online",
                    "继续游戏" => "Continue",
                    "杯赛积分" => "Cup points",
                    "保存游戏" => "Save game",
                    "游戏另存为" => "Save as",
                    "存档自定义" => "Game settings",
                    "退出到主界面" => "Main menu",
                    "退出新手引导" => "End tutorial",
                    "退出游戏" => "Quit game",
                    "恢复默认" => "Defaults",
                    "屏蔽邮件" => "Blocked mail",
                    "自动确定邮件" => "Auto-confirm mail",
                    "选手设置" => "Player settings",
                    "AI战队设置" => "AI team settings",
                    "已订阅" => "Subscribed",
                    "新建游戏" => "New Game",
                    "载入游戏" => "Load Game",
                    "返回" => "Back",
                    "是否退出游戏？" => "Quit the game?",
                    "存档预览" => "Save preview",
                    "存档名称" => "Save name",
                    "保存" => "Save",
                    "载入" => "Load",
                    "删除" => "Delete",
                    "云存档" => "Cloud saves",
                    "本地存档" => "Local Save File",
                    "打开本地存档目录" => "Open save folder",
                    "选择存档" => "Select a save",
                    "是否载入游戏？" => "Load this game?",
                    "修改时间" => "Modified",
                    "创建时间" => "Created",
                    "存档时间" => "Saved",
                    "文件大小" => "File size",
                    "资金" => "Funds",
                    "总计" => "Total", "当前资金" => "Current funds",
                    "需要建造康复中心设施！" => "Build a recovery center first.",
                    "无存档" => "Empty",
                    "返回市场" => "Back",
                    "转会历史" => "History",
                    "筛选" => "Filters",
                    "赛程" => "Fixtures",
                    "联赛选择" => "Select League",
                    "参赛队伍数量" => "Number of Teams",
                    "联赛战队" => "League Teams",
                    "冠军奖金" => "Champion Bonus",
                    "英雄技巧信息" => "Hero Skill Info",
                    "综合" => "Overall",
                    "星期日" => "Sunday",
                    "星期一" => "Monday",
                    "星期二" => "Tuesday",
                    "星期三" => "Wednesday",
                    "星期四" => "Thursday",
                    "星期五" => "Friday",
                    "星期六" => "Saturday",
                    "历史" => "History",
                    "杯赛" => "Cups",
                    "世界赛" => "World cups",
                    "确认报名" => "Register",
                    "上一页" => "Prev",
                    "下一页" => "Next",
                    "选手" => "Player",
                    "FPS 研发" => "FPS research",
                    "MOBA 技巧研发" => "MOBA skill research",
                    "发起研发" => "New project",
                    "进度与成果" => "Results",
                    "英雄或定位" => "Hero or role",
                    "换教练" => "Coach",
                    "上一项" => "Prev",
                    "下一项" => "Next",
                    "学习技巧" => "Learn",
                    "地图理解" => "Maps",
                    "技巧研发" => "Skills",
                    "上一个" => "Prev",
                    "下一个" => "Next",
                    "放弃成果" => "Discard",
                    "领取成果" => "Claim",
                    "开始研发" => "Research",
                    "提交续约报价" => "Make offer",
                    "确认" => "Confirm",
                    "挂牌出售" => "List player",
                    "阵容承诺" => "Squad role",
                    "月薪" => "Monthly pay",
                    "合同长度" => "Length",
                    "违约金" => "Release fee",
                    "签字费" => "Signing fee",
                    "胜场奖金" => "Win bonus",
                    "联赛冠军奖" => "League title bonus",
                    "挂牌转会筛选" => "Transfer filters",
                    "新条件" => "New rule",
                    "清空" => "Clear",
                    "应用" => "Apply",
                    "转会中心 · 自由市场" => "Free agents",
                    "挂牌转会" => "Listed players",
                    "合同续约" => "Renewals",
                    "返回考察" => "Scouting",
                    "球探考察" => "Scouting", "自由市场" => "Free agents",
                    "联赛俱乐部" => "League clubs", "所属选手" => "Roster", "切换" => "Switch",
                    "安排考察" => "Assign scout", "取消当前考察" => "Cancel assignment", "搜寻选手" => "Find players",
                    "上一局战报" => "Previous report", "下一局战报" => "Next report", "观看录像" => "Watch replay",
                    "旧版赛果仅含队伍统计" => "This older result contains team totals only.",
                    "英雄" => "Hero", "补刀" => "CS", "金币" => "Gold",
                    "自由选手" => "Free agents",
                    "俱乐部替补 · 点击换入推荐位置" => "Bench · Select to start in the recommended role",
                    "合同赛季" => "Length",
                    "提交报价" => "Make offer",
                    "确认签约" => "Sign player",
                    "设置选手挂牌价" => "Set asking price",
                    "出售该选手可能引发以下队友的不满" => "Selling this player may upset these teammates",
                    "选手在不擅长的位置上，比赛中的能力值会受到一定的影响" => "Playing out of position reduces a player's match performance.",
                    "位置" => "Position",
                    "首发" => "Starters",
                    "选手信息" => "Player Info",
                    "战术设置" => "Tactics Settings",
                    "禁用 & 选用设置" => "Ban & Pick Settings",
                    "禁用优先级" => "Ban Priority",
                    "选用优先级" => "Pick Priority",
                    "请拖动相应数量英雄到选择框中" => "Please drag corresponding number of heroes into the slots",
                    "强势期" => "Powerspike",
                    "装备需求" => "Item needs",
                    "输出能力" => "Damage",
                    "生存能力" => "Defense",
                    "所有" => "All",
                    "所有英雄" => "All heroes",
                    "英雄技巧" => "Hero Skill",
                    "优势英雄" => "Strong against",
                    "劣势英雄" => "Struggles against",
                    "推荐搭配英雄" => "Works well with",
                    "搭配" => "Interactions",
                    "战士" => "Fighter",
                    "法师" => "Mage",
                    "刺客" => "Assassin",
                    "坦克" => "Tank",
                    "路人" => "Amateur",
                    "路人王" => "Top amateur",
                    "普通职业" => "Pro",
                    "职业高手" => "Expert Pro",
                    "职业顶级" => "Elite Pro",
                    "王者级" => "Master",
                    "身价" => "Value",
                    "评分" => "Rating",
                    "难度" => "Difficulty",
                    "未知" => "Unknown",
                    "提示" => "Tip",
                    "了解程度" => "Knowledge",
                    "出售选手" => "Sell player",
                    "初始分析师" => "Initial analysts",
                    "初始教练" => "Initial coaches",
                    "初始选手" => "Initial players",
                    "团队建设" => "Team building",
                    "年龄区间" => "Age range",
                    "开始游戏" => "Start game",
                    "当前评分" => "Current Rating",
                    "无" => "None",
                    "无潜力" => "No Potential",
                    "更多" => "More",
                    "深度" => "Depth",
                    "潜力" => "Potential",
                    "特性" => "Characteristics",
                    "状态" => "Status",
                    "经验" => "XP",
                    "经验消耗" => "EXP Cost",
                    "考察当前状态" => "Scout current ability",
                    "考察未来潜力" => "Scout potential",
                    "考察选手" => "Scout player",
                    "耐力消耗" => "Stamina cost",
                    "解雇" => "Dismiss",
                    "训练效果" => "Effect",
                    "训练时长" => "Duration",
                    "赛区知识" => "Division Knowledge",
                    "选择战队的初始选手和职员" => "Choose your starting roster and staff",
                    "随机" => "Random",
                    "选择训练" => "Choose training",
                    "ID" => "ID",
                    "能力" => "Ability",
                    "未来潜力" => "Future Potential",
                    "转会合同" => "Transfer contract",
                    "任务" => "Tasks",
                    "挂牌" => "Transfer listing",
                    "经验不足" => "Not enough XP",
                    "完成" => "Done",
                    "粉丝" => "Fans",
                    "联赛" => "League",
                    "暂无任务" => "No tasks",
                    "选手合同" => "Player contract",
                    "赛区" => "Region",
                    "招聘目标" => "Recruitment target",
                    "招聘方式" => "Recruit channel",
                    "年龄" => "Age",
                    "职员中心" => "Staff",
                    "秘书" => "Secretary",
                    "教练" => "Coach",
                    "分析师" => "Analyst",
                    "编辑" => "Edit",
                    "职员编辑" => "Edit staff",
                    "选手编辑" => "Edit player",
                    "姓" => "Last name",
                    "名" => "First name",
                    "洲" => "Continent",
                    "国家" => "Nationality",
                    "大洲" => "Continent",
                    "头像" => "Avatar",
                    "姓名" => "Name",
                    "招聘" => "Recruit",
                    "招聘教练" => "Recruit Coach",
                    "招聘分析师" => "Recruit Analyst",
                    "教练招聘中" => "Recruiting a coach",
                    "分析师招聘中" => "Recruiting an analyst",
                    "考察" => "Scout",
                    "获得一个城市级杯赛冠军" => "Win a city cup",
                    "时间" => "Time",
                    "费用" => "Cost",
                    "协商耐心" => "Patience",
                    "谈判要求" => "Requirement",
                    "合同时长" => "Contract Length",
                    "合同条款" => "Contract Terms",
                    "续约" => "Renew",
                    "解约" => "Dismiss",
                    "BP设置" => "BP Settings",
                    "打野" => "Jungler",
                    "调整" => "Adjust",
                    "辅助" => "Support",
                    "概况" => "Overview",
                    "技巧克制说明" => "Skill counters",
                    "克制" => "Counters",
                    "交手记录" => "Head-to-head",
                    "禁用" => "Ban",
                    "开始比赛" => "Start Game",
                    "媒体预测" => "Media Prediction",
                    "全自动" => "Full Auto",
                    "赛前准备" => "Pregame",
                    "上单" => "Top",
                    "射手" => "ADC",
                    "手动" => "Manual",
                    "跳过" => "Skip",
                    "详情" => "Details",
                    "选用" => "Pick",
                    "战术" => "Tactics",
                    "中单" => "Mid",
                    "自定义自动" => "Customized Auto",
                    "最近没有比赛" => "No recent games",
                    "选择" => "Select",
                    "请先在经理模式中存档或完成一场比赛，即可解锁故事模式。" => "Save a game or finish a match in Manager Mode to unlock Story Mode.",
                    "故事模式-第一章" => "Story Mode - Chapter 1",
                    "故事模式-第二章" => "Story Mode - Chapter 2",
                    "故事模式-第三章" => "Story Mode - Chapter 3",
                    "初创战队，一路征程获得城市赛冠军，获得参加地区级赛事参赛资格！" => "Form a team and win the city championship to qualify for the regional tournament.",
                    "从地区级赛事突围而出，获得全国赛的参赛资格！" => "Advance through the regional tournament to qualify for nationals.",
                    "成为全国赛的一匹黑马，一路闯进全国赛决赛！" => "Defy the odds and reach the national final.",
                    "新" => "New",
                    "免费" => "Free",
                    "继续选手生涯" => "Continue career",
                    "读取选手存档" => "Load career",
                    "主菜单" => "Main menu",
                    "选手ID" => "Player ID",
                    "选手登记表" => "Player registration",
                    "选手姓名" => "Player name",
                    "擅长位置" => "Preferred role",
                    "输入选手姓名" => "Enter player name",
                    "输入选手ID" => "Enter player ID",
                    "传奇级" => "Legendary",
                    "不能超过20个字母或10个汉字" => "Up to 20 letters or 10 Chinese characters",
                    "战队创建意见书" => "Team registration",
                    "战队名" => "Team name",
                    "队标" => "Team logo",
                    "输入战队名" => "Enter team name",
                    "选手宿舍" => "Dorm",
                    "外出" => "Go out",
                    "社交" => "Social",
                    "返回日程" => "Schedule",
                    "背包" => "Bag",
                    "购买" => "Buy", "出售" => "Sell",
                    "提升选手比赛能力" => "Improve match abilities",
                    "上一级" => "Back",
                    "附近见闻" => "Nearby",
                    "继续" => "Continue",
                    "购买特制商品" => "Buy specials",
                    "神秘人" => "Stranger",
                    "社交动态" => "Social feed",
                    "暂无动态" => "No posts yet",
                    "外交" => "Club relations",
                    "商谈" => "Trades",
                    "集训" => "Joint training",
                    "拒绝" => "Decline",
                    "队内关系" => "Team relationships",
                    "选手关系" => "Relationships",
                    "安排团建" => "Plan activity",
                    "进行中的团建" => "Active events",
                    "阵容" => "Roster",
                    "队友对该选手的关系" => "How teammates feel about this player",
                    "选择队员" => "Select players",
                    "团建活动" => "Team building",
                    "活动选择" => "Choose activity",
                    "活动参与者" => "Participants",
                    "活动发起者" => "Organizer",
                    "关系要求" => "Relationship",
                    "人数限制" => "Players",
                    "花费时长" => "Duration",
                    "花费资金" => "Cost",
                    "活动效果" => "Effect",
                    "活动风险" => "Risk",
                    "总结" => "Summary",
                    "活动中" => "Busy",
                    "不可选" => "Unavailable",
                    "参与者必须拥有观望情绪" => "Choose a player who is reconsidering.",
                    "需要先选定一个组织者" => "Choose an organizer first.",
                    "需要先选择一项活动" => "Choose an activity first.",
                    "当前财务" => "Finances",
                    "关闭" => "Close",
                    "商业经营 · 联赛赞助" => "League sponsors",
                    "联赛赞助" => "League sponsors",
                    "杯赛赞助" => "Cup sponsors",
                    "商业经营" or "商务" => "Business",
                    "赞助商" => "Sponsors",
                    "解锁商业方案" => "Unlock plans",
                    "商业方案" => "Business plans",
                    "无可用的商业方案" => "No plans available",
                    "产品代言" => "Endorsement",
                    "投资" => "Investment",
                    "选择代言人" => "Choose a player",
                    "信用币不足" => "Not enough credits",
                    "信用币" => "Credits",
                    "当前信用币" => "Available credits",
                    "全部" => "All",
                    "等级1" => "Level 1",
                    "等级2" => "Level 2",
                    "等级3" => "Level 3",
                    "制定宣传计划" => "Plan campaign",
                    "本次宣传计划" => "Campaign",
                    "当前各方对俱乐部的好感度" => "Club reputation by audience",
                    "无宣传计划" => "No campaign",
                    "投放平台" => "Media outlet",
                    "宣传进度" => "Progress",
                    "宣传周期" => "Duration",
                    "宣传力度" => "Intensity",
                    "花费" => "Cost",
                    "选择投放平台" => "Choose a media outlet",
                    "影响力" => "Reach",
                    "影响力：" => "Reach",
                    "预计效果：" => "Expected impact",
                    "公关推广" => "Publicity",
                    "投资代言" => "Endorsements",
                    "确认领取" => "Claim payment",
                    "俱乐部资金" => "Club funds",
                    "资金可支撑" => "Payroll coverage",
                    "每月合同工资" => "Monthly salaries",
                    "替补工资小计" => "Reserve salaries",
                    "每月合计" => "Monthly total",
                    "赛季财务" => "Season finances",
                    "上赛季" => "Previous",
                    "下赛季" => "Next",
                    "期初资金" => "Opening balance",
                    "收入" => "Income",
                    "支出" => "Expenses",
                    "盈亏" => "Net",
                    "期末资金" => "Closing balance",
                    "收支分类" => "Categories",
                    "全部收支" => "All transactions",
                    "流水明细" => "Transactions",
                    "日期" => "Date",
                    "科目" => "Category",
                    "事项" => "Details",
                    "金额" => "Amount",
                    "本赛季暂无入账记录" => "No transactions this season",
                    "移动" => "Move",
                    "普攻" => "Attack",
                    "待机" => "Wait",
                    "撤销" => "Undo",
                    "返回比赛" => "Back to match",
                    "保存并返回" => "Save and return",
                    "天梯积分" => "Ladder points",
                    "友谊赛对手选择" => "Choose a friendly opponent",
                    "开始" => "Start",
                    "指挥全队" => "Control the team",
                    "专注自身" => "Control my player",
                    "敷衍一下" => "Play automatically",
                    "天梯训练进行中……" => "Ladder match in progress…",
                    "无法保存天梯结算，请重试" => "Could not save the ladder result. Try again.",
                    "重试" => "Retry",
                    "邮件" => "Mail",
                    "邮件类型" => "Email Type",
                    "无邮件" => "No mail",
                    "本周" => "This Week",
                    "上一周" => "Last Week",
                    "本月" => "This Month",
                    "属于您的电竞时代开始了" => "Your Esports Dynasty Has Begun",
                    "最近有几场友谊赛临近" => "You have a few friendly matches coming up.",
                    "希望战队能有出色的表现" => "Let's hope that we can do our best.",
                    "祝你好运！" => "Best of luck!",
                    string body when body.StartsWith("在游戏中您需要创建俱乐部，签约选手", StringComparison.Ordinal) =>
                        "Create your own club, sign players, organize training, set tactics and compete for the world title. " +
                        "Manage your facilities and finances as you build your team. Your esports dream starts here.",
                    _ => null
                };
                if (translated != null)
                {
                    // The original fixed boxes clip longer captions with the fallback font.
                    if (chinese is "赛前准备" or "射手和辅助" || (chinese == "状态" && label.name == "Title") ||
                        (chinese == "杯赛积分" && label.name == "name"))
                        FitCaption(label);
                    captions.Add((label, chinese, translated));
                }
            }
            void Refresh()
            {
                bool english = useEnglish();
                foreach (var item in captions)
                    item.Label.text = english ? item.English : item.Chinese;
            }
            Refresh();
            return Refresh;
        }

        internal static LegacyCurrency Currency => (LegacyCurrency)Read("currency", 0, 3);
        internal static LegacyDateOrder DateOrder => (LegacyDateOrder)Read("timeformat", 0, 2);
        internal static LegacyAutoSaveFrequency AutoSaveFrequency => (LegacyAutoSaveFrequency)Read("autosave", 1, 5);
        internal static bool TutorialEnabled => LegacyLocalProfile.ReadInt("tutorial", 1) == 1;
        internal static event Action PresentationChanged;

        internal static void Store(LegacyCurrency currency, LegacyDateOrder dateOrder,
            LegacyAutoSaveFrequency frequency, bool tutorialEnabled, bool english)
        {
            bool presentationChanged = Currency != currency || DateOrder != dateOrder || English != english;
            if (LegacyLocalProfile.Selected is { } profile)
                profile.StoreGame(currency, dateOrder, frequency, tutorialEnabled, english);
            else
            {
                PlayerPrefs.SetInt(LanguageKey, english ? 1 : 0);
                PlayerPrefs.SetInt("currency", (int)currency);
                PlayerPrefs.SetInt("timeformat", (int)dateOrder);
                PlayerPrefs.SetInt("autosave", (int)frequency);
                PlayerPrefs.SetInt("tutorial", tutorialEnabled ? 1 : 0);
            }
            if (presentationChanged)
                PresentationChanged?.Invoke();
        }

        internal static string FormatDate(DateTime day, bool includeTime = false) =>
            Format(day, DateOrder switch
            {
                LegacyDateOrder.MonthDayYear => "MM/dd/yyyy",
                LegacyDateOrder.YearMonthDay => "yyyy/MM/dd",
                _ => "dd/MM/yyyy"
            }, includeTime);

        internal static string FormatShortDate(DateTime day, bool includeTime = false) =>
            Format(day, DateOrder == LegacyDateOrder.DayMonthYear ? "dd/MM" : "MM/dd", includeTime);

        internal static string FormatMoney(long dollars, bool showPositiveSign = false)
        {
            var currency = Currency;
            var (prefix, suffix) = currency switch
            {
                LegacyCurrency.CNY => ("", " CNY"),
                LegacyCurrency.EUR => ("\u20ac", ""),
                LegacyCurrency.GBP => ("\u00a3", ""),
                _ => ("$", "")
            };

            decimal amount = decimal.Round(dollars * CurrencyRate(currency), 0, MidpointRounding.ToEven);
            string sign = amount < 0 ? "-" : amount > 0 && showPositiveSign ? "+" : "";
            return sign + prefix + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture) + suffix;
        }

        internal static decimal DollarsFor(decimal amount, LegacyCurrency currency) => decimal.Round(amount / CurrencyRate(currency));

        private static decimal CurrencyRate(LegacyCurrency currency) => currency switch
        {
            LegacyCurrency.CNY => 6.95582m,
            LegacyCurrency.EUR => 0.957034m,
            LegacyCurrency.GBP => 0.817157m,
            _ => 1m
        };

        private static string Format(DateTime day, string pattern, bool includeTime) =>
            day.ToString(includeTime ? pattern + " HH:mm" : pattern, CultureInfo.InvariantCulture);

        private static int Read(string key, int fallback, int max)
        {
            int value = LegacyLocalProfile.ReadInt(key, fallback);
            return value >= 0 && value <= max ? value : fallback;
        }
    }

    // The original Next Day view stores independent day and month counters for the loaded career.
    internal sealed class LegacyAutoSaveSchedule
    {
        private int days;
        private int monthChanges;
        private LegacyAutoSaveFrequency? pending;

        internal bool ShouldSave(DateTime previousDay, DateTime currentDay)
        {
            int elapsedDays = (currentDay.Date - previousDay.Date).Days;
            if (elapsedDays <= 0)
                return false;

            days += elapsedDays;
            monthChanges += (currentDay.Year - previousDay.Year) * 12 + currentDay.Month - previousDay.Month;
            var frequency = LegacyTitleGameSettings.AutoSaveFrequency;
            bool due = frequency switch
            {
                LegacyAutoSaveFrequency.Daily => days >= 1,
                LegacyAutoSaveFrequency.Weekly => days >= 7,
                LegacyAutoSaveFrequency.Fortnightly => days >= 14,
                LegacyAutoSaveFrequency.Monthly => monthChanges >= 1,
                LegacyAutoSaveFrequency.Yearly => monthChanges >= 12,
                _ => false
            };
            pending = due ? frequency : null;
            return due;
        }

        internal void MarkSaved()
        {
            if (pending is LegacyAutoSaveFrequency.Monthly or LegacyAutoSaveFrequency.Yearly)
                monthChanges = 0;
            else if (pending.HasValue)
                days = 0;
            pending = null;
        }
    }
}
