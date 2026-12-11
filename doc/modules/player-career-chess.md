# 独立选手生涯棋盘

## 原版比赛入口

赛事由 `EMCareerActionManager` 的比赛事件建立。赛前在 `UICareerStartMatch` 提交天赋后，经 `UIPerGame.StartTrueGame` 和 `UICareerLoadingMatch` 加载 `SimMOBANew`，从 `MobaGame.StartGame_Normal` 开始地图对局。地图内出现单杀、抓人或团战事件时，`MobaEventController` 将对应的参战名单交给 `UIMobaSimBattleNew`。后者进入 `EMMobaWarChessManager.Init`，使用外层对局随机数流和参战选手当时的状态。原版棋盘结算再回到外层地图对局。

## 棋盘与战斗

- 四个 `CfgChampionObstacle` 棋盘模板和五个 `CfgChampionDistribution` 团战站位模板按原注册顺序导入。棋盘为 12×7，保留障碍、随机形状、水平翻转和防守塔的 2×2 占格。
- 团战按人数、技巧星级、击杀和开战值选模板，以英雄赛场职责选择位置。单杀和抓人按防守态度、参与者意识及攻守关系布阵。
- 行动条按速度积累，达到 100 后激活棋子。保留抓人的初始行动值排名和首回合修正，以及原站位模板的行动条修正。
- 移动沿四邻格，可经过队友，敌方和地形阻挡路径，终点须空闲。手动棋子每回合可移动一次并可撤销。待机按判断恢复行动值并交还行动队列。
- `ChampionData` 提供 30 名英雄的等级成长与关键等级属性。按参战选手装备的原九种普攻资源计算英雄攻击范围、物理或法术伤害、穿透、技巧克制、熟练度和角色等级。普通攻击结算后结束行动。研发后装备的效果由参战快照传入。模拟期属性、攻击前后条件、行动值变化和有时效的属性变动读取原效果表。
- 阵亡后释放棋格。每次击杀向对方存活者分摊 800 经验，给最后攻击者 250 金币，给每名记录的攻击参与者 100 金币，原版记录包含击杀者。事件结果记录参战者生命、等级、经验、金币、击杀、助攻、伤害及精神和压力变化。
- 防守塔以 2.5 格范围和 100 基础物理攻击打击攻击方，按目标物抗结算。非团战消灭守方后，攻方仍须退出对手安全区和塔区再结束。抓人和单杀可由攻方在满足原连续无伤行动条件时撤退。

## 接入

创建 `LegacyCareerChessBoard(System.Random, LegacyCareerChessEventInput)` 时，传地图事件的共享随机数、事件类型、攻方、线路、原防守态度及参与者状态。参与者字段由外层对局提供，包括实际英雄、位置、职责匹配数值、技巧星级、击杀、意识、判断、行动速度、移动力及当前生命值。传入 `LegacyCareerChessCombatStats.LoadOriginal` 以启用战斗，可传当前英雄经验和已经装备的原效果 ID。只有全部参战者具备战斗数据时，`CanFight` 才会启用。

`Capture()` 提供地格、棋子、当前行动者及终局胜方，地格以 `y * Width + x` 索引。用 `Advance(float)` 推进行动条，`GetLegalMoves()`、`GetMovePath(Vector2Int)`、`GetLegalAttackTargets()` 提供可操作项。移动、撤销、待机、普攻和撤退分别由 `TryMove`、`TryUndoMove`、`EndTurn`、`TryAttack`、`TryRetreat` 提交。非手动棋子可通过 `TryAutoTurn` 执行合法移动与普攻。终局从 `Outcome` 读取，含实际全歼或撤退结果。

## 验证

- `ESportsClub.Editor.LegacyCareerChessValidation.Run` 使用原 `0_TEST/TeamBattleData/GankTest_a/WarChessTestData_gank_gv_less-2.asset` 的 3 对 2 抓人名单及角色、英雄和能力数据。固定棋盘输入种子 1729，重复验证 15 个行动回合，并检查合法落点、阻挡、撤销、待机、四张原棋盘、均势站位、防御塔占格及抓人先手。
- `ESportsClub.Editor.LegacyCareerChessCombatValidation.Run` 使用同一原抓人资源的英雄及普攻资源跑完事件。种子 1729 下蓝方在第 9 个行动结束后胜出，5 次有效命中、2 次阵亡，获得 1600 经验和 900 金币。同输入逐帧重放一致。专项还验证防守塔对英雄 4 的 87.719 实际伤害，攻方撤退时生命和原精神与压力变化，以及装备「战意勃发」增加实际伤害与攻击后降低目标行动值。

- `ESportsClub.Editor.LegacyCareerChessTalentValidation.Run` 覆盖 FFG 的五项原天赋及 CrazyPink 的 `25201` 和 `25202`。后者按原运行数据消耗 50 精神，在 1.5 格内对单个敌方结算伤害与行动值损失。25201 临时降低物攻、提高魔攻，25202 临时降低物防和魔防，两项均在目标第二次轮到行动前移除属性变化。

## 待迁移

- 其余天赋主动技能、被动效果、护盾、攻击动画及完整棋子职责决策。当前自动行为覆盖基础移动与优先攻击低生命敌人。
- 原 Unity 5 真实生涯首战到终局的逐帧对照。棋盘专项使用的是原作者的抓人场景测试资产。
