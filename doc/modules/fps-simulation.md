# FPS 正赛与 Train 模拟

## 俱乐部和界面

- 主菜单「新建」选择中国、FPS 和普通财政，进入原亚洲区乙级（31）。2017 春季内含两场友谊赛和原 22 轮 BO1 联赛，各场 08:00 开赛。
- 赛前复用原 `UIPerGame` 和 `UIPerGameOverviewFps` 的日期、队徽、阵容、地图区域和开赛按钮。观战使用 `UIFpsSimMain` 的记分牌、两队人栏、日志和暂停／倍速控制，地图沿用原 `CSGame` 的正交视口尺寸。快进复用 `UIFinishMatch`，实时显示当前比分。
- 终局使用 `GameEndResult` 显示实际轮次比分、K/D/A、总伤害、累计花费、爆头击杀占比、命中率、Rating 和胜方最佳选手。赛历点击已完赛日期可读已保存比分。存档保留比赛种子及双方回合比分。

## 入口与结算

- FPS 俱乐部比赛以联赛当日的实际五人首发和对手为输入，进入 Train 观战。模拟逐 tick 提供网格坐标、比分、阵营、血量、装备、经济、枪击和爆破事件。赛后统计使用最终比赛帧。
- 常规赛每半场 15 回合，先赢 16 回合可结束比赛。15–15 进入加时。每次加时共 6 回合，3 回合后换边，单次先赢 4 回合结束比赛。加时分数累计到总比分。
- 回合按计时、安拆包、爆炸和全队阵亡结算。CT 可根据残局实力、人数与赛点回防或保枪。常规回合上限 230 tick，安包后改用 80 tick 引信。换边与新加时阶段重置装备和经济，保留总比分及累计个人统计。
- 装备和经济使用原数据中的 USP、Glock18、M4A1、AK47、防弹衣、防弹头盔和拆弹包。回合花费与累计花费来自实际购买；伤害、命中、爆头、击杀、死亡和助攻由模拟事件累计。原结算面板的 `AvgDamage` 节点在原逻辑中用于显示总花费。
- `Rating` 按原 `CSPlayerStatistics.GetRating` 计算，包含击杀、存活和已结算回合的击杀数平方和。原分母在回合初始化与每个实况 tick 增加，原评级死亡字段沿用 `CSPlayerCombat.Killed` 的赋值规则。独立的 K/D/A 死亡字段记录实际击杀事件。

## 地图与重放

- 原始 `Assets/StreamingAssets/FpsMapDataFile/train.data` 以结构读取转换为 Unity 资源 `Resources/Configuration/LegacyFps/train.json`。原图为 40×40，含 420 个可行走格、双方各四个出生格、A/B 两个包点、五套 CT 与五套 T 战术。模拟复用原 A* 路径节点及原网格视线判定。Train 观战背景采用原 `Train_1024.png`。
- 相同引擎版本、固定种子、双方相同的有序首发能力和同一战术设置会重算同一过程。回放重建可使用 `LegacyFpsMatchInput`、`AdvanceTick()` 和 `Capture()`。逐回合结算由 `Rounds` 提供，保留当时的攻防和结束原因。

## 核对与验收

| 日期 | 依据 | 核对内容 |
| --- | --- | --- |
| 2026-12-10 | `train.data`、`CSMap.cs`、`CSTeamTacticBuild.cs` | 原图格子、出生区、包点、十套战术五人路线 |
| 2026-12-10 | `CSGame.cs`、`CSTeam.cs`、`CSPlayerEconomic.cs`、`CSPlayerCombat.cs`、`CfgWeapon.lua.txt` | 常规赛、换边、加时、货币奖励、攻防、安拆包、爆炸与装备 |
| 2026-12-10 | Unity 6 `ESportsClub.Editor.LegacyFpsSimulationValidation.Run` | 27 场完整比赛、原战术变化、固定种子逐 tick 重放、逐局比分、三种实测终局、统计与事件对账 |

专项中的双方对称测试阵容在种子 1729 下结束于 46–44。固定种子的完整帧指纹为 `CA3AF9D0EE5D74FC595A94E427C4493360032ADDAF82F7A46E9B4F9F43138EB8`。赛程中的实际球队和首发通常产生不同比分。

Unity 6 `ESportsClub.Editor.LegacyOpeningFpsLeagueValidation.RunSeason` 跑完 2 场原生友谊赛、22 场原生联赛和 110 场联赛 AI 结算。5 月 29 日积分榜 132 场全部完成，逐轮比分与积分读档一致。全季测试有一场达到 161–163，需要用原版对局校准加时分布。

Unity 6 `ESportsClub.Editor.LegacyLeaguePreviewValidation.RunFpsPresentation` 覆盖从新建 FPS 俱乐部到推进赛历、点开赛、观战、暂停、倍速、快进结算和继续存档。

## 待迁移

- 赛前媒体预测和历史对战明细、战术页、赛中战术暂停、买枪面板、完整枪声与地图特效、赛果邮件及历史技术统计／回放仍需迁移。
- 其他原版 FPS 地图、赛前地图 BP、原行为树全部战斗和走位分支、完整枪械采购/派发、投掷物以及基于训练熟练度的战术挑选。
- 原 Unity 5 真实对局的同种子逐 tick 对照；专项当前验证 Unity 6 同输入重放一致性。
