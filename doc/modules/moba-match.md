# MOBA 正赛、BP 与战报

赛前可查阵容和战术，通过手动或自动 BP 选择英雄和适用技巧。原生比赛提供观战和战术操作。结束后保留比分、逐局战报与参赛名单，覆盖 BO1、BO3 和 BO5。

## 比赛历史与录像

在俱乐部赛程中打开「历史」。比赛按日期倒序保留实际赛果，MOBA 系列赛逐局列出，FPS 显示各队回合比分。可按年份、联赛及附加赛、杯赛或友谊赛筛选，或只看有录像的记录。赛果沿用现有统计页，录像沿用 MOBA 和 FPS 观战入口。只有比分的旧记录可继续查询赛果。原版 `UIClubMatchResultItem` 按局显示赛果和录像按钮，球队荣誉页为预留。经理模式实际生效的赛季击杀王、助攻王及最佳五人通过 902 邮件复核，平台成就范围按[首发范围](../unity6-release-scope.md)执行。

## 核对与验收

- [MOBA 观战原版核对](../ui-parity-audit.md#2026-12-10-续迁)记录了原结束过场、战场血条和拖动式录像。新原生对局的录像随生涯读档，可在赛果或比赛来信打开。

- [原版匹配轨迹与复现说明](../../Program/ESCUnity6/Migration/OriginalBo1/README.md)。
- [Unity 6 原轨迹对照](../../Program/ESCUnity6/Migration/Unity6OriginalBo1/README.md)。
- 变更技巧、伤病或士气后，重跑健康基线和实际生效用例，覆盖跨局换人与系列赛重载。
- R03／X02 分别追踪新技巧的实际使用和独立 FPS 比赛。

2026-12-13 的 MOBA 专项从实际首场联赛进入。2 月 3 日、种子 1729、未修改临场战术的 Unity 6 比赛与原版均为第 578 步、蓝方胜、击杀 14–8、推塔 6–0。原逻辑在隔离 Unity 6 工程生成的同场轨迹与 Unity 5 样本的 SHA-256 一致（`EEC77C9958A11BACFC778C6B74BA0C472D1258499A1B91CBE2BB6F7F50D5A5B7`）。原事件时机、对线、攻防和兵线分别通过专项。战斗、建筑和野怪函数对照通过 19,174 项断言，兵线对照通过 32,719 项断言。本轮的结果覆盖这套输入和所测字段。

`LegacyLeaguePreviewValidation.RunMobaSpectator` 从重载后的实际赛程进入历史页，核对日期、击杀、年份和赛事筛选、无杯赛结果、仅显示录像和录像快进、回退。FPS `LegacyOpeningFpsReplayValidation.RunKnifeRound` 核对历史按日期返回已归档的实际 28–24 赛果与录像并逐帧重播。经理引导与六种开档组合见[经理模式引导](manager-tutorial.md)及[开档矩阵](career-entry.md)。
