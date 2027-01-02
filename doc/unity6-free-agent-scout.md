# 自由选手身价栏考察

## 1 月 2 日　考察满员时继续点击安排

39bc93db 对照 UITransferObserverInvestigatePlayer 和 EMStaff。每人三项的限制保留，点击已满的分析师会弹出原单按钮提示，关闭保留目标。还有空位时引导换人，全满时提示取消或等候。原有任务可撤，不能安排第四项。

输入 `ccbf9ea0ef81a5fd` 的隔离五人情景依次验前三人满、换第四人、全员满、取消、补满及写入次数。MOBA、FPS 各简中 720p 与英文 1080p，共 4 段 294 次输入、156 图。[单人已满](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1401/Standalone/Screens/MobaFreeScoutInvestigatorFull-zh-1280x720.png) · [全员已满](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1401/Standalone/Screens/FpsFreeScoutAllInvestigatorsFull-en-1920x1080.png) · [167 项校验](unity6-jan02-investigator.sha256)。

2026-12-30，A12、UI73。代码 `68a3b59`，输入 `db0a1c11e89d5630`。可在 05:30 版试用。

## 从列表派单

转会 → 自由市场。此前未完全了解的自由选手只有“待考察”字样。现在沿用原版 `UITeamMemberItemBaseinfo` 的 `value/BtnInvestigate`，点“考察”直接打开 `UIObserverTaskPanel`，预选点击的选手。确认后该行显示“考察中”并禁用重复派单。选手资料也能查看进度、保留或停止该任务。已知身价仍显示数字。

任务面板打开时收起底层列表并阻止穿透。复看英文版截图发现提示与返回键重叠，修订见 [L098](unity6-localization-review.md)。

## 对照与验证

| 范围 | 样本 | 结果 |
| --- | --- | --- |
| 隔离原版 | MOBA、FPS × 简中、英文 × 720p、1080p | 8 次。使用内存中部分已知的选手，确认真实按钮打开考察目标，再关闭返回。每组记录 Known、Partial、Scout、Back。 |
| 隔离 Win64 | MobaFreeScout、FpsFreeScout 同样 8 组 | 120 次点击、56 张图。实点关闭、重开、派单、进度、停止确认、保留和终止。读回临时存档校验任务状态，核对禁用、按钮恢复、现金和杯赛积分。 |
| 编辑器 | MarketRoster | 同一输入通过。另在布局修正前的输入 `12356449976a1300` 跑过 TransferScreens，未并入同版结果。 |

[校验清单](unity6-free-agent-scout.sha256)共 108 项，路径相对 Program/ESCUnity6/Builds/Session-20261226。仅覆盖这条自由选手入口。原版未执行派单结算，分析师主列表、多任务到期、长名单和跨季留待另验。