# 独立选手生涯

主菜单中的「选手生涯」进入原版 MOBA 故事模式。第 1 章沿用原经理模式解锁条件，已有有效俱乐部存档即可进入。第 2、3 章在原版菜单中预留。

## 可玩范围

- 2017 年 4 月 8 日晚上接听赵峰的电话。可选择接受邀请，也可完整查看原版拒绝分支再进入选手登记。原登记表提供五个位置及各自的起始能力。
- 4 月 9 日上午到基地报到，认识原班人马并选择战队名和队标。玩家占据所选位置，原队员进入替补位。
- 4 月 9 日中午使用原 `TrainPlan_10001`，从原选手生涯的 30 名英雄中选 1 名。结算时消耗 40 行动力，六名队员各获 4 选手经验，所选英雄增加 5 专用理解。原 `Train` 动作内的 `_trainAddHeroUnderstand=10` 没有进入原结算函数。
- 首次「开发英雄技巧」沿用原 20 步说明和等级成本，显示临时演示理解。教学结束后保留训练实际获得的理解。自由合成技巧和晚间棋盘制训练赛仍待迁移。

选手档使用 `legacy-player-career.*.json`，和俱乐部档独立。训练计划、英雄、行动力扣除、经验确认和教学进度分别写入当前存档。应用重新打开后可从结算页或教学页继续。早期档的建队结束位置保留，并可由该处进入中午日程。

## 原版依据和验收入口

- `ModScheduleManager`、`ModPlayerManager`、`ModChampionManager`、`ScheduleDay_StoryStart_000/001` 与原章节／登记表 Prefab。
- `EMCareerActionManager.TakeAction(Train)`、`UICareerTrainPlanSelect`、`UICareerHeroSelectPanel`、`UICareerTrainResult`、`UICareerResearch` 的首次教程。
- Unity Play Mode 方法 `ESportsClub.Editor.LegacyPlayerCareerValidation.Run` 覆盖菜单、身份登记、建队、训练、结算重载及研究教学。
