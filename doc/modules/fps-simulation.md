# FPS 正赛及五图选图

## 俱乐部和界面

- 主菜单「新建」选择中国、FPS 和普通财政，进入原亚洲区乙级（31）。2017 春季内含两场友谊赛和原 22 轮 BO1 联赛，各场 08:00 开赛。
- 赛前复用原 `UIPerGame` 和 `UIPerGameOverviewFps` 的日期、队徽、阵容、地图区域和开赛按钮。观战使用 `UIFpsSimMain` 的记分牌、两队人栏、日志和暂停／倍速控制，地图沿用原 `CSGame` 的正交视口尺寸。快进复用 `UIFinishMatch`，实时显示当前比分。
- 原 `UIFpsBanPick` 处理 BO1 的三禁一选。双方交替，电脑回合沿用原 3 秒提示，玩家可手动点选或用「跳过选图」完成剩余步骤。签入版本用比赛种子生成选图顺序和自动选择。预览保留原媒体卡和历史交锋，媒体按双方首发枪法总和、10% 和 20% 原档位生成。
- 终局使用 `GameEndResult` 显示实际轮次比分、K/D/A、总伤害、累计花费、爆头击杀占比、命中率、Rating 和胜方最佳选手。赛历和原 801 赛果邮件均可打开已保存比分。存档保留实际地图编号、比赛种子及双方回合比分。

## 入口与结算

- FPS 俱乐部比赛以联赛当日的实际五人首发和对手为输入，在选中的原版地图观战。模拟逐 tick 提供网格坐标、比分、阵营、血量、装备、经济、枪击和爆破事件。赛后统计使用最终比赛帧。
- 常规赛每半场 15 回合，先赢 16 回合可结束比赛。15–15 进入加时。每次加时共 6 回合，3 回合后换边，单次先赢 4 回合结束比赛。加时分数累计到总比分。
- 回合按计时、安拆包、爆炸和全队阵亡结算。CT 可根据残局实力、人数与赛点回防或保枪。常规回合上限 230 tick，安包后改用 80 tick 引信。换边与新加时阶段重置装备和经济，保留总比分及累计个人统计。
- 装备和经济使用原数据中的 USP、Glock18、M4A1、AK47、防弹衣、防弹头盔和拆弹包。回合花费与累计花费来自实际购买；伤害、命中、爆头、击杀、死亡和助攻由模拟事件累计。原结算面板的 `AvgDamage` 节点在原逻辑中用于显示总花费。
- `Rating` 按原 `CSPlayerStatistics.GetRating` 计算，包含击杀、存活和已结算回合的击杀数平方和。原分母在回合初始化与每个实况 tick 增加，原评级死亡字段沿用 `CSPlayerCombat.Killed` 的赋值规则。独立的 K/D/A 死亡字段记录实际击杀事件。

## 赛中战术与历史回放

- 观战的「战术暂停」复用原 `UIFpsRoundTacticSetting`。战术按地图和下一回合的阵营列出，换边时展示换边后的预设及 800 起始经济。可选择自动、经济局、半强起、钢枪或长枪。确定后改动在下一回合首次模拟步生效，走位和购买使用实际模拟数据。
- 新结算的比赛保存规则版本、地图、种子、开赛阵容的能力及外观，以及引擎接受的战术／购买指令。赛果页和原 801 录像按钮打开 FPS 回放，可暂停、倍速、跳到上一局或下一局。FPS 回放沿用原有观战控件，原 Unity 5 的共用录像按钮实际只走 MOBA 录像加载。
- 回放使用开赛快照，现役阵容或选手能力变化不会改写录像。播放到末尾核对历史终局步数及双方回合比分。旧 FPS 档保留历史比分入口。未能通过规则版本或数据检查的录像不提供回放。

## 地图与重放

| 原编号 | 地图 | 原 CT／T 战术数 |
| --- | --- | --- |
| 1 | Dust2 | 8／12 |
| 2 | Cache | 7／5 |
| 3 | Mirage | 5／5 |
| 4 | Train | 5／5 |
| 5 | Inferno | 4／6 |

五张 40×40 地图沿用原出生点、A/B 包点、行走格、A* 寻路及各自预设路线，观战与赛前都用原 1024 像素贴图。旧 FPS 档缺地图编号时按 Train 恢复。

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

Unity 6 `ESportsClub.Editor.LegacyFpsSimulationValidation.RunMaps` 用同一种子在每张图各打两次，逐 tick 重放一致，五图都实际触发击杀、拆包与爆炸。

Unity 6 `ESportsClub.Editor.LegacyLeaguePreviewValidation.RunFpsPresentation` 覆盖推进赛历、点原预览、手动禁图、跳过剩余步骤、按所选地图进入观战、结算、从 801 打开比分和继续存档。


Unity 6 `ESportsClub.Editor.LegacyFpsTacticsValidation.Run` 验证真实选用与购买生效、中场换边、同一模拟步覆盖命令和完整指令回放。`ESportsClub.Editor.LegacyOpeningFpsReplayValidation.Run` 以 Mirage 的 16–13 对局验证开赛阵容快照、1,681 步读档重放，及旧比分档兼容。

## 待迁移

- 地图战术实力对比和熟练度、俱乐部长期战术编辑、逐人自定义发枪面板、完整枪声与地图特效、赛前分析邮件及可单独查看的历史技术统计。
- 原行为树全部战斗和走位分支、完整枪械采购／派发、投掷物、基于训练熟练度的战术挑选与后续赛季。
- 原 Unity 5 真实对局的同种子逐 tick 对照；专项当前验证 Unity 6 同输入重放一致性。
