# 生涯自由活动与日程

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
