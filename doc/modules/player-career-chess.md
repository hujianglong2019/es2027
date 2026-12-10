# 独立选手生涯棋盘

## 原版比赛入口

赛事由 `EMCareerActionManager` 的比赛事件建立。赛前在 `UICareerStartMatch` 提交天赋后，经 `UIPerGame.StartTrueGame` 和 `UICareerLoadingMatch` 加载 `SimMOBANew`，从 `MobaGame.StartGame_Normal` 开始地图对局。地图内出现单杀、抓人或团战事件时，`MobaEventController` 将对应的参战名单交给 `UIMobaSimBattleNew`。后者进入 `EMMobaWarChessManager.Init`，使用外层对局随机数流和参战选手当时的状态。原版棋盘结算再回到外层地图对局。

## 已迁移

- 四个 `CfgChampionObstacle` 棋盘模板和五个 `CfgChampionDistribution` 团战站位模板按原注册顺序导入。棋盘为 12×7。保留障碍、随机形状、水平翻转和防守防御塔的 2×2 占格。
- 团战按人数、技巧星级、击杀和原开战值选模板，以英雄赛场职责选择位置。单杀和抓人按防守态度、参与者意识及攻守关系布阵。
- 行动条按速度积累，达到 100 后激活该棋子。保留抓人的初始行动值排名和首回合修正，以及原站位模板的行动条持续修正。
- 移动沿四邻格，路径允许经过友方，敌方和地形会阻挡，最终落点须空闲。手动棋子每回合移动一次，可撤销。待机按判断恢复行动值，并把控制还给行动队列。

## 接入

创建 `LegacyCareerChessBoard(System.Random, LegacyCareerChessEventInput)` 时，传地图事件的共享随机数、事件类型、攻方、线路、原防守态度及参与者状态。参与者字段由外层对局提供，包括实际英雄、位置、职责匹配数值、技巧星级、击杀、意识、判断、行动速度、移动力及当前生命值。

`Capture()` 提供地图、棋子和当前行动者，地格以 `y * Width + x` 索引。由 `Advance(float)` 推进行动条，用 `GetLegalMoves()` 或 `GetMovePath(Vector2Int)` 查看落点，再调用 `TryMove`、`TryUndoMove` 或 `EndTurn`。当前接口允许调用方为活动棋子提交动作，自动战棋行为尚未接入。

## 验证与边界

- `ESportsClub.Editor.LegacyCareerChessValidation.Run` 使用原 `0_TEST/TeamBattleData/GankTest_a/WarChessTestData_gank_gv_less-2.asset` 的 3 对 2 抓人名单及角色、英雄和能力数据。固定棋盘输入种子 1729，双方重复验证 15 个行动回合，并检查合法落点、阻挡、撤销、待机和队列顺序。
- 额外验证四张原棋盘、两种均势站位、防御塔占格以及攻方意识领先时的一次性行动值修正。
- 外层赛内事件产出、角色战斗与技能、塔伤害、撤退、胜负、战斗奖励及回写赛果仍待迁移。保留赛果锁，不从 BP 或移动演示产生生涯首战结果。
