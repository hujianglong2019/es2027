# 旧剧情的自由活动地点

## 1 月 2 日　4 月 10 日入夜后的续玩与当面问候

`b58c1915`、`3c48ece3`。发行副本在隔离进程中定位到第 3 天，调用原版晨训结算，等四步对话结束、七个数值事件及研发引导回调，再进宿舍保存。此为受控进度，非从序章无干预通关。[原版训练](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseEarlyNight02C/Training.png)和[回宿舍](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseEarlyNight02C/Room.png)。导入样本后从床进入 11 日，不重播 10 日晨训，四个早晨到 15 日 FFG 前累计新增 42.4 经验。[四份新输入与导入、实战两项 Editor 记录](unity6-jan02-third-evening.sha256)。

Win64 从 10 日[宿舍](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1558/Standalone/Screens/Night5Entry-zh-1280x720.png)到训练室，点赵峰先显示[教练立绘和问候](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1558/Standalone/Screens/Night5Greeting-zh-1280x720.png)，首击补齐文字，确认后才显示五项选择。键盘方向跳过隐藏项，进入[英文交谈](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1558/Standalone/Screens/Night5Chat0-en-1920x1080.png)后逐句推进，结束回选择，退出不改动宿舍进度。普通夜间地图另验同一入口。[两条路线及一次开档准备](unity6-jan02-training-coach.sha256)，共 5 次进程、91 次操作、56 张图。此组保留了修正问号前的画面。

## 1 月 2 日　4 月 10 日晚宿舍电脑存档

已核对发行版 3483620 的 `career_data`（SHA256 `98acdb6d3e82a84b87c7ff1de584e4e505a1f18f607a070ee535a7dc86d53f89`）。`DT_PlayerComputer` 节点 4 在首日走 9 → 13，后续走 17 判断夜间 → 95 存档。4 月 8 日仍走原有宿舍休息，9 日自动过场且无晚间活动。10 日午间没有电脑存档选项。当天 `ScheduleDay_StoryStart_002` 晚间依次入训练室、讲解目标、开放四档天梯目标与三支练习队、完成研发引导。原工程 `EMCareerActionManager` 的回调交给 `EMCareerGame` 将事件序号推进到 10，玩家此时可回宿舍。

只新增故事日 3、时段 2、事件 10、场景 5 的入口。核对练习队与天梯目标，保留原余额、训练、队伍、技能和午餐加成。4 月 10 日仍是日历偏移 0，用独立标记区分已导入的晚间和旧版空记录。睡觉进入 11 日，保留当天训练奖励选择。天梯单独记录 10 日用餐加成，避免以后无加成的战报重复计入。

隔离发行包受控副本 `NativeUI/Test/ChineseEarlyNight02C/April10Room.savCareer` 在原版晨训结算、研发回调和宿舍存档后生成。六人各 4 经验，英雄 1 理解 5，体力 50，余额 2,000 G。02B 只扣体力，保留该中间样本的原始经验作回归，不把固定经验值设为玩家导入条件。02A 缺少训练计划，午间、晚间事件 1 和 9 也均保持只读。

三项轻编译通过（警告 8/8/1）。临时 .NET 测试用替身提供 Unity 资源、JSON、语言和随机接口，35 个副本共 422 项断言通过，覆盖原档不变、重复导入、床、电脑、外出、教练、天梯与 11 至 14 日晨训。按默认奖励、12 和 14 日选最后一项，15 日 FFG 赛前新增 42.4 经验。未运行 Unity 或游戏。

总控执行 `ESportsClub.Editor.LegacyOriginalStoryImportValidation.Run`，`ES2027_STORY_COPIES` 指向会话的 `OriginalCopies`，`ES2027_STORY_THIRD_EVENING` 指向上述 02C 目录，可设 `ES2027_STORY_THIRD_EVENING_SAMPLES` 到空目录输出 `April10Room.json`。Win64 简英待验。独立副本导入 → 4 月 10 日晚宿舍 → 床 → 中途重开继续 → 4 月 11 日，确认没有重播 10 日晨训。

## 1 月 2 日　晚间去网吧找卢明

发行版 3483620 的 `npc-stories.json` 里，卢明自 2017 年 6 月 20 日起周一、三、五晚在网吧，场景 6，对话 `-2534903435167121390`。原工程 `NPC_13_网吧老板-卢明.asset` 的同名排班用 2018 年。沿用发行版日期和原版 `EMCareerGame.Reload` 按地点续读的行为。

主线 `fd4a16f0` 已显示排班地图点，但保存只认网吧固定的午间时段。复现时从宿舍进入网吧，卢明拒绝接待或玩家拒绝聊天后续读都回到宿舍。现在地图、交谈存档与继续游戏共用排班。仅看地图不写盘，交谈后离开再继续能点卢明，换日清除旧地点。旧档导入入口和格式未改。

三项轻编译通过（警告 8/8/1）。临时 .NET 测试替换 Unity 资源、JSON、语言和随机接口，真实对话与存读通过 653 项断言，覆盖简英、未排班、属性 179/180、拒绝与接受。接受后分别进入 6 月 22 日训练、24 日 LG 赛前。赵峰邀约回归 885 项通过。这组轻检在 Unity 外执行。

[中英 Win64 续读通过](unity6-jan02-evening-cafe.sha256)，含解锁共 5 段、45 次指针操作、12 图。[到网吧](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1501/Standalone/Screens/ContactQueueNetbarVisit-zh-1280x720.png) → [交谈](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1501/Standalone/Screens/ContactQueueNetbarChoice-en-1920x1080.png) → [重启返回网吧](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1501/Standalone/Screens/ContactReloadNetbarReturn-zh-1280x720.png)。独立 `PhoneVisit.json` 副本先跑 `ContactQueue -checkNetbarVisit`，同档再跑 `ContactReload -checkNetbarVisit`。6 月 21 日晚宿舍 → 基地 → 城市 → 网吧 → 卢明 → 第二项“还好吧，我还不是很累。” → 继续游戏 → 返回日程 → 外出。检查 NetbarCity、NetbarVisit、NetbarChoice、NetbarReload 和 NetbarReturn，确认时间不变，卢明仍可交谈。

## 晚间读档

原版 EMCareerGame.Reload 结束时按存档中的场景编号直接进场。此前只接受训练室，进入后还需要重新点外出。现按原时段开放实际场景，地图分区不是有效落点。初夜宿舍仍走原开场分支。

- 旧版隔离副本 ChineseSceneTripA 在 2017 年 5 月 19 日晚依次进场并调用原版 SaveData。测试覆盖酒吧、训练室、烧烤摊、书馆、健身馆、电影院。保留来信、对局和回执的优先级。旧 Unity 6 档缺少地点时沿用原流程。
- 地图浏览不写盘。切到新地点后，下一笔真实交易保存所在位置，换时段清除。5 月 19 日晚的网吧没有卢明排班，仍不接受为晚间落点。
- 对照原版 UICareerMain，训练室恢复赵峰头像、姓名、对话气泡和预约提示，点人物卡进入教练菜单。保留新增的返回日程入口，右上对战卡沿用可点击的查看对手文案。

## 复验

Play Mode 输入 `647906b313804fe0`，20 份隔离旧档中 19 份可续玩、1 份不支持、5 份打到正式赛。六处落点均验证访问、切换、赠送物品后读回与隔日清理。

| 输入 | Win64 | 实测 |
| --- | --- | --- |
| `f3d6d9ac0565d266` | Review-29-1953 | 简中 720p、英文 1080p，六处各两次。12 组 86 次指针操作、38 张图。进场、退出、再次进入、回图点回原处，原槽内容不变。训练室仍是旧按钮。 |
| `e4813f967a2393e9` | Review-29-1958 | 训练室改人物卡后简英分别测 720p 和 1080p。4 组 32 次指针操作、16 张图。验证卡片的姓名、头像和实际点击进入教练菜单。 |

[证据 SHA-256](unity6-career-scene-resume.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。样本为受控场景，未覆盖任意历史剧情、模组和所有来信组合。

## 白天自由活动

普通日的第 2 个时段（从 0 开始编号的时段 1）若已完成进场事件，按所在地点打开。餐厅、宿舍、地图共用当天日历，晨练收入和消耗沿用原档。保留正式比赛、特殊解锁、未结事件及不支持字段的限制。送礼记录从实际导入时段开始校验，用餐恢复从原档现有行动力起算。

- 原版测试在 2017 年 5 月 19 日使用 25/90 行动力进场，ChineseDayTripB 保存 11 份隔离样本。取图时改用原版时段属性刷新时钟，同条件另开进程 ChineseDayTripC 取图。两批为独立创建的测试档。
- 输入 `4dc705107211a1ff` 的导入和日历 Play Mode 均通过。总计 31 份，30 可续玩、1 不支持，5 份正式赛。覆盖首笔白天赠礼、地点移动、三家餐厅消费、当天傍晚和次日。首次复验发现按晚间校验白天首笔赠礼导致槽位拒读，修复后重跑上述组合。
- Win64 `84c2450c324c13f5` 的 Review-29-2005 在简中 1280×720、英文 1920×1080 分别跑完训练室、宿舍、城市赛场、网吧、烧烤摊、火锅店、快餐店、面馆、书馆、健身馆、电影院。22 组，228 次指针操作，90 张截图。餐厅实际点餐后重读，行动力 25 → 65，支出 50G，进入傍晚后不再扣款。
- [对照图、日志及桌面截图摘要](unity6-career-day-resume.sha256)。测试场景不等同于所有自然年份、任务链、修订版旧档或实际用户档。
