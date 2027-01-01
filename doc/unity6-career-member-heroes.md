# 选手资料、对手和英雄池

## 1 月 1 日　英雄池候选悬停

53e8ebb2。原 UICareerHeroPool 在候选列表绑定 UICareerChampionHint，右侧选中详情没有同一悬停。现在指向列表英雄时预览其技能，右侧当前英雄和技巧保持不变。滚动重定位，职业卡不显示英雄提示，换筛选或右键进入资料后清掉提示。

[2200 Career](unity6-career-roster-hint.sha256) 输入 9cb661d3cce89b74。CareerRoster 简中、英文 1280×720 和 1920×1080，共 4 段、184 次指针、112 图。见 CareerRosterHeroHint。

12 月 30 日，`0fdb7e0`。此前选手详情能列英雄与比赛天赋，但英雄行禁用。对照 `UICareerTeamMember`、`UICareerHeroAndSkillItem.OpenHeroPool` 和 `UICareerHeroPool` 后接回角色专属入口，独立于“全部英雄”。

## 入口和规则

- 日程进入宿舍，查看下一场对手。原版 Match 的两条动画同时播放。隔离原版测得起点 x 为 600，透明度为零，约 0.05 秒时位置为 300 左右。按原预制体半秒 OutExpo 滑入、渐显到 x 为零。状态和队伍保留原来的半秒淡入。
- 切换选手、天赋和英雄池，选择英雄行进入本人、队友或对手的资料。原预制体从 `UIPrefabs/Career/Champion/UICareerHeroPool` 转换，保留左右区域、职业、筛选、排序、选择框和分组。专属按英雄，通用按职业，实际兼容再按技巧标签检查。悬停查看效果，再点已选英雄或用详情入口查看搭配和前后页。职业通用卡没有单个英雄详情。
- 只有本人可进入技巧管理。复用研发界面的确认与落盘逻辑，午间也可管理，不改变开启研发的时段限制。取消时原存档逐字不变。确认遗忘后从磁盘读回核实，返回重算技能列表。对手不能打开食品，本队选手可打开背包。
- 返回时保留人员和地点。测试副本使用长姓名、昵称及队名，检查字符完整性。原版和新样本的人物等级、首发顺序、技能及知识不完全一致，按实际存档显示。

## 对照证据

相对 `Program/ESCUnity6/Builds/Session-20261226`。简中、英文均有 1280×720 及 1920×1080。旧版取图使用独立原版，Win64 使用独立测试产品。[191 项 SHA-256](unity6-career-member-heroes.sha256)含首次失败日志。

| 来源 | 文件 |
| --- | --- |
| 原版人物与队伍 | `NativeUI/Test/{Chinese,English}RosterA30{,1080}/` 下的 Next、Opponent、NextOpponent、Talent、Heroes、Status、Self、Team、Member |
| 原版本人与对手 | `NativeUI/Test/{Chinese,English}{Home,Away}PoolB30{,1080}/` 的 Sheet、Pool、Fighters、Inspect。本人进入技巧管理，对手进入英雄详情 |
| Win64 | `Review-30-1436/Standalone/Screens/CareerRoster*`。Next、Opponent、Talent、AwayPool、SkillHint、Sort1、Filter1、Common、Inspect、HomePool、Manage、Question、Forgotten、Updated、TeamPool、Restored 等 |

14:27 首轮发现旧版自定义下拉控件在转换中丢失。将原有两组模板、文字和选项绑定到标准 Dropdown。14:32 基本流程通过后，实屏比对又修正颜色单位、对手页背景和技能说明。14:36 基于 `31e24ad71ba4ad96`，四组各 26 张图，总计 176 次指针、104 张图。实点更改熟练度和排序，检查英雄详情返回、本人遗忘取消和确认、重读、队员食品入口和返回宿舍。悬停另用指针事件触发，未当作人工输入。战棋内英雄行仍由战斗页面处理，另列 UI27。