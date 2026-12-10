# 独立选手生涯

主菜单中的「选手生涯」进入原版 MOBA 故事模式。第 1 章沿用原经理模式解锁条件，已有有效俱乐部存档即可进入。第 2、3 章在原版菜单中预留。

## 可玩范围

- 2017 年 4 月 8 日晚上接听赵峰的电话。可选择接受邀请，也可完整查看原版拒绝分支再进入选手登记。原登记表提供五个位置及各自的起始能力。
- 4 月 9 日上午到基地报到，认识原班人马并选择战队名和队标。玩家占据所选位置，原队员进入替补位。
- 4 月 9 日中午使用原 `TrainPlan_10001`，从原选手生涯的 30 名英雄中选 1 名。结算时消耗 40 行动力，六名队员各获 4 选手经验，所选英雄增加 5 专用理解。原 `Train` 动作内的 `_trainAddHeroUnderstand=10` 没有进入原结算函数。
- 首次「开发英雄技巧」沿用原 20 步说明和等级成本，显示临时演示理解。教学结束后保留训练实际获得的理解。通用技巧合成仍待迁移。
- 4 月 9 日晚接通原训练赛对手选择。首场为对 Gaint（原资源拼写，队伍 100）的 BO1，固定对手为 Grrr、CelerD、BigFoot、HugeMouth、BigEye。界面显示原代码计算的友谊赛次数，Gaint 没有额外首胜物品。
- 可交换己方上场选手与替补，并保存全自动、自定义自动、手动三种 BP 预设。自定义自动可填写最多六项禁用优先级及每位首发的选用优先级。首场赛前教学按原规则覆盖为手动并从蓝方禁用开始。

选手档使用 `legacy-player-career.*.json`，和俱乐部档独立。训练、赛前阵容、英雄优先级和教学进度分别写入当前存档。早期档可从建队或午间教学结束的位置继续。当前边界为首场 BP 教学入口。后续实际 BP 回合、棋盘走子和赛后结算仍待迁移。

## 原版依据和验收入口

- `ModScheduleManager`、`ModPlayerManager`、`ModChampionManager`、`ScheduleDay_StoryStart_000/001` 与原章节／登记表 Prefab。
- `EMCareerActionManager.TakeAction(Train)`、`UICareerTrainPlanSelect`、`UICareerHeroSelectPanel`、`UICareerTrainResult`、`UICareerResearch` 的首次教程。
- `EMCareerActionManager.TakeAction(PracticeMatch)`、`Team_Frist`、`UICareerPractice`、`UICareerPreMatchOverView`、`UICareerPreMatchBP` 和 `UICareerStartMatch`。
- Unity Play Mode 方法 `ESportsClub.Editor.LegacyPlayerCareerValidation.Run` 覆盖菜单、身份登记、组队、首训与重载、晚间对手、换人、BP 优先级和首场教学入口。
