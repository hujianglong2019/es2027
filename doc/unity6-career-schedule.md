# 生涯自由活动与日程

## 1 月 2 日　A08 从日程查看下一场对手

原版 `UICareerMain.prefab` 第 3248 行绑定 `OpenOpTeam`。`UICareerMain.cs` 的 `OnDateChanged` 从次日开始找第一场 PlayMatch，`OpenOpTeam` 按对方名单打开第一名选手。原版没有迁移版的整页日程。主线 `aabde6b3` 已有场景比赛卡，日程页的下一场比赛只读。现在点日程的对方队徽或“查看对手 / Scout”可打开同一名单，返回资料页上一级时仍在日程。没有后续赛事时两个入口随比赛信息隐藏。

Win64 复验用 `CareerRoster` 的 `FreeNoon` 副本。4 月 14 日午间进宿舍 → 返回日程 → 点对方队徽 → 向左切到末位 → 返回 → 查看对手（应从第一位重新打开）→ Esc → 外出，仍在原宿舍。检查点 `ScheduleScout`、`ScheduleOpponent` 会核对简英按钮、队名、首末两人、对手无食品操作和存档不变。第二次返回调用 Esc 对应处理函数。[简英 720p、1080p](unity6-jan02-career-opponent.sha256)四组及解锁共 5 段，247 次指针操作、136 图。核对[日程](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1425/Standalone/Screens/CareerRosterScheduleScout-en-1920x1080.png)和[下一场对手](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1425/Standalone/Screens/CareerRosterScheduleOpponent-zh-1280x720.png)。Esc 调用返回处理，未实按键盘。

## 1 月 2 日　UI167 第一次晨训

4 月 10 日 `morning3` 曾直接进入下段。`0f8477d7` 按原 `EMCareerActionManager.cs` 364–382、`UICareerTrainResult.cs` 104–114 和计划 10001 接回[选英雄](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0845/Standalone/Screens/AprilCoachHero-zh-1280x720.png)、[黑场](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0845/Standalone/Screens/AprilCoachInProgress-zh-1280x720.png)、[行动值](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0845/Standalone/Screens/AprilCoachStamina-zh-1280x720.png)、[扣除后](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0845/Standalone/Screens/AprilCoachSpent-zh-1280x720.png)、[午间教练](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0845/Standalone/Screens/AprilCoachNoon-zh-1280x720.png)。复用常规训练结算，行动值 90 → 50，经验 +4、理解 +5，重开无重复奖励。

[08:45 专项](unity6-first-morning-training.sha256)对应 `e1c756ca6cdb4d11`。修正编译命名冲突、等待午间按钮出现后，Editor 的 PracticeSettlement 和 Win64 7 段通过，321 次指针操作、44 张图。`AprilCoach -checkAprilMorning` 从 `AprilMorning.json` 走简中、英文两分辨率，另保留中午起点教练、早期和常规训练。

## 1 月 2 日　晚间训练赛预约

`5ed7d81b`。按原版 EMCareerActionManager.PracticeMatch 及 UICareerDialogueCustomItem，约好训练赛后先记当晚次数，再显示无署名无立绘的 PRACTICE.DIALOG.START01。点过才进入选对手界面。读回预约或从阵容返回时直接开列表，不重复占用次数。量词见 L240。

[27 项校验](unity6-career-coach-booking.sha256)相对 `Builds/Session-20261226`。Win64 `Review-02-0436` 输入 `12830b7cfb3e51d9`，沿用 AprilCoach 样本（摘要前 12 位 85a79e5efdb7），简中、英文 720p 和 1080p 四段、164 次指针、16 图。新增 AprilCoachScrimPrompt，经过对手列表、阵容返回、重新选择、赛后与次日。未强制图形参数，四次默认启动均为 D3D11、音量 0。

## 1 月 2 日　首场晚间自选训练赛后的旁白

`be7f50d9`。4 月 10 日选 R.O.S.E. 训练赛，结算、升级或暂缓分点后，在训练室显示原版无署名疲劳旁白。按原版 EMCareerActionManager 的 END02 接次日，不加教练姓名或立绘。仍可外出的日期不走这条捷径。第一次点击补全文字，第二次进入次日，重开不重复结算。

[26 项校验](unity6-career-first-scrim-close.sha256)相对 `Builds/Session-20261226`。Review-02-0327 输入 `af61c92065d8b3e5` 的 AprilCoach 用实点进入选人、自动 BP、训练赛，遭遇用现有棋盘规则跑出结果。确认赛果后读旁白，继续至 4 月 11 日。简中、英文各 720p 和 1080p，4 段、148 次指针、12 张图，音量为 0。仅在编辑器重开后等待一帧再检查真实指针，`PracticeSettlement` 在 `7874b8d7d8344c83` 通过，导出的午间存档与前一份逐字节一致。

## 1 月 2 日　4 月 10 日赵峰的两次谈话

`d64d6659`。4 月 9 日友谊赛后经晨训到达第一段。午间让赵峰介绍自由活动并提醒去网吧找卢明。进入宿舍休息，晚间由赵峰说明当月天梯目标。两段都挂在训练室的原版字幕与立绘上。第一下补齐当前句，下一下继续。自由活动、休息扣压力与晚间菜单仍使用原事件。

项目里的 `PlayerCareer/Training/third_noon.json` 有四句，`third_evening.json` 两句，发言人均为 16。ModSceneManager 中训练室的午晚时段缺专用资源，原 EMCareerSceneRender 回落首个时段。隔离原版在 4 月 10 日分别调用两个日程，午间只显示两个自由活动提示，晚间两句。保留项目里的卢明剧情。原版画面用于比对训练室、赵峰、姓名牌、字幕框、继续箭头，不能作为六句逐字一致的证据。语言差异见 [L235](unity6-localization-review.md)。

- 编辑器 `PracticeSettlement` 在 `0e31fc60d01e5ff0` 从正式开局导出 `AprilCoach.json`，SHA-256 为 `85a79e5efdb70f80c770da794c80f9fcb309cb7b88f03e948e5b01ce4e519688`。使用同一剧情代码，指针检查等到压力提示的下一帧再点时间字幕。
- `Review-02-0316` 输入 `432fb363a8164f52`。AprilCoach 简英各 720p、1080p，实点六句并逐句核对姓名、文本、完整显示和立绘。读回后确认只休息一次、行动值 50、现金和经验不重复增加，2250 目标和三名对手在教练讲完才出现。另跑两段 AprilTraining。
- [50 项校验表](unity6-career-april-coach.sha256)和[英文环境复查](unity6-career-april-locale.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。6 段 Win64 共 194 次指针、12 图，原版 16 图及复查 4 图。测试音量均为 0，未验听感。

## 1 月 2 日　4 月 12 日、13 日晨训和行动值

`cbdbd5bf`。日历训练沿用原训练室、对白和结算条。选中英雄后报出英雄名，训练时渐暗，结算时显示行动值减少和带符号的实际消耗，确认加点后恢复训练室，到当天中午。依据 EMCareerActionManager 的训练过程与 UICareerTrainResult 的结果提示，扣除发生在进入结果时，后续点击只显示数值。

PCalendar 两次通过。输入 `f5906d39660fe5e5` 和 `7c40f4ade80d950a` 从日历导出的 11、12、13 日入口分别逐字节相同。12 日原版分支分别给本人或队友额外经验，13 日走常规训练。Review-02-0148 在 720p 和 1080p 简中及英文均实点 12 日本人分支与 13 日，行动值由 90 变为 50，检查经验、收据和重复结算被拒，另复跑 11 日三项。Review-02-0150 输入 `14ea931b067f7a1c` 加验商店和导师计划实际消耗 90 的字幕以及两种晨训。共 17 段、551 次指针操作、94 张图。[125 项校验](unity6-morning-training-room.sha256)。

## 1 月 2 日　4 月 11 日训练对白与经验

`7146ded9`。Dig_06_b 的节点 12 有三个选项，旧入口只创建两个按钮。现在训练室复用 UICareerDialogue，保留 Anword 的上一句，三项都能点。按原 EM 的 TakeAction，22 是主角，30、39 对应 IceSword 和 Anword。主角按实际增量显示 +20，两名队友的奖励直接入账。该额外经验和常规晨训的 4 点分别核算。

PCalendar 从实际日历到 digA:2，导出的 AprilTraining 在输入 `26cc62f24378df7b` 与 `239586e0ed6cc4c5` 两次逐字节相同。此前两次被售罄、卖空后的旧详情断言先后拦住，改验 UICareerStorePanel 的标题、隐藏详情、购买确认消失和另一交易页可用。两次完整日历通过。

Win64 Review-02-0137 用后一个输入，AprilTraining、AprilTrainingMid、AprilTrainingJungle 走同样本，实点计划和英雄、三选一，读回后重复领取被拒。Choices 和 Outcome 简中及英文 1280×720、1920×1080。另跑 FreeNoon 简中 720p 和 FreeEvening 英文 1080p，共 14 段、727 次指针操作、60 张图。[84 项证据](unity6-april-training-reward.sha256)。

12 月 31 日，`77844b3b`。从训练室或其他可外出地点点“返回日程”。原版的地点、状态、队伍和手机是对照来源。日程是迁移版的快捷入口，原版没有同名整页。

## 从哪里来，回哪里去

- 原先从场景退出后露出临时文字面板。现在沿用同一地点的插图、`scene_time`、`scene_bottom`、场景行动键和 `status_panel`。场景图里的上下黑边只在日程背景裁去。选手属性、下一场比赛、社交等级和工资加成共用队伍状态页的计算。
- 从日程点队伍，切设置再点队伍，返回仍在日程。页签切换先关闭上一页，避免“关闭设置”拦住返回。手机关闭后能再选队伍或外出，浏览前后存档内容相同。点外出或用 Esc 对应处理函数回到原地点。实际按键仍需人工确认。
- 午间可进宿舍，晚上可找教练。午间结束进入当天晚上，休息只推进一天。[教练备战与查看对手](unity6-career-bp-rows.md)另记，不计入本页的宿舍及日程复测。

## 核对

[310 项校验表](unity6-career-schedule.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。原版隔离副本的 RosterA30 四组 36 图用于对照状态、队伍与导航。Win64 均为隔离产品，简中、英文各 1280×720 和 1920×1080。

| 输入 | 复现及记录 |
| --- | --- |
| `04824d81122efd97` | Review-31-1356，DormNap、DormPC 合计 8 段、158 次指针、100 图。PCalendar 和 PInterview 另在编辑器通过，含午睡取消、确认、电脑及读档。 |
| `b6f212c7d8fdd039` | Review-31-1401，FreeNoon、FreeEvening 合计 8 段、270 次指针、144 图。Schedule、ScheduleTeam、ScheduleBack 对照页签与底栏。中文在场景结束时段，英文重新进入日程按底栏结束时段。 |

两份输入按清单逐项比对，只差受 `ES2027_STANDALONE_CHECK` 保护的 ExplorationCheck 脚本。早期发现设置按钮挡住队伍返回，已修复。编辑器逐帧脚本改为等待宿舍行动键滑入。1356 的英文同帧打开日程和按休息未命中，改为等一帧再按。错误轮次及当时地图动画未结束的 NightMap 未计入。
