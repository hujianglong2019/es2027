# 经理观战与终场统计

## 1 月 2 日　图表关闭后恢复原播放状态

`d50f2402`。发行版 3483620 的 UITeamDetailsDynamicManager 在 ShowEconomic 和 ShowStatistic 暂停，Close 重新播放。移植版按打开前的状态决定是否继续，保留玩家的手动暂停。播放时在[两种图表间切换](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaChartsNextChartSwitch-zh-1280x720.png)，关闭恢复。查看选手、拖到末帧、终局和读取暂停中的存档时仍停在当前位置。

[新版本的实战及录像复验](unity6-jan02-moba-lineup-charts.sha256)含 Editor MobaSpectate 和 MobaDetails。使用 15:48 独立测试进程留下的四份输入，包含[经济](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaGoldResumeRestored-zh-1280x720.png)、[统计](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaStatsResumeRestored-en-1920x1080.png)、[指令](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaOrdersResumeRestored-zh-1280x720.png)和下一局。与局间换人一起，两种语言共 10 次启动，312 次操作、206 张实屏，未用新生成的空白比赛代替旧进度。

## 1 月 2 日　普通版暂停时恢复两列伤害

09:35 同一个进程应用指令后，03:57 [再次暂停](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r07.jpg)。从[只看承伤](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r08.jpg)切回[两列均显示](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r09.jpg)，直接关窗。[重启](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/s04.jpg)回到相同时间、面板、十人数据和两列开关。两次退出时的手动档、恢复档和设置三个文件逐一相同，恢复档 liveTick 79，open 1，hideDealt、hideTaken 均为 false。[四次桌面记录](unity6-jan02-desktop-0935.sha256)。

## 1 月 2 日　悬停读取经济差和同一分钟的事件

`15de2314`，UI150。对照原版 PointShowEconomicDetails、UIMobaGameController 和 UIEconomicMoba。点位在中线两侧时分别用原版 BlueDetal 或 RedDetal，箭头指向选中分钟，Hline 同时穿过击杀、推塔栏。详情不挡选手榜，不占用指针。移出、拖动或滚轮时收起。沿用平局提示与生涯原路径，不把这次覆盖算入生涯。

[原版经济图](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseMobaCharts30/EndGold.png) · [红方领先](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0627/Standalone/Screens/MobaCupGoldLeadRed-zh-1280x720.png) · [蓝方领先](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0627/Standalone/Screens/MobaCupGoldLeadBlue-zh-1280x720.png) · [英文第二场](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0627/Standalone/Screens/MobaChartsNextGoldLeadRed-en-1920x1080.png)。

Review-02-0627，Visual 输入 `8a9cc67ca8d5c867`，MobaCup、MobaCupNext、MobaChartsNext 合计 6 段，634 次指针、470 图。核对实际领先方、分钟、文字、边界、竖线和事件栏，按对局中实际可触达的阵营取图。[491 项校验](unity6-moba-gold-lead.sha256)含 8 张原版赛中与赛后对照图，原版图用于对照图表，悬停行为另核脚本。

2026-12-30　隔离 Win64 Review-30-1014，输入 `1e63c6b399978952`。简体中文、英文各测 1280×720 和 1920×1080，24 段通过，712 次指针操作、468 张截图。

## 赛中到赛后

原版杯赛在统计页关掉输出，终场仍保留承伤列。此前迁移版到战报后重建图表丢了选择。现在每局分别保存图表选择，进入终场、切到前一局再切回来维持本局设置。保留暂停中查表的操作，原版关表会自动继续。

| 场景 | 实际检查 |
| --- | --- |
| MobaCup | 选手建议、全部技巧、交换和拖回。暂停开统计，切掉输出列后检查双方十人。经济页、战术暂停、改变打野指令和上路自定义分路、放弃提示、返回继续编辑、再放弃。继续后进入五分钟冷却。检查终场经济、伤害、战报和录像。 |
| MobaStatsResume、MobaGoldResume | 从同场自动保存的两份快照分别重启，保留筛选、曲线、暂停帧和关闭后的操作。 |
| MobaOrdersResume | 回到放弃确认和待应用的分路指令，返回编辑再放弃。 |
| MobaChartsNext | 从上一段生成的含录像首局进入第二局。首局两列独立，本局仍为一列。 |
| MobaCupNext | 旧首局只有统计存根，隐藏无依据的历史图表。 |

## 对照和边界

原版从经理杯赛实机读取。NativeUI/Test 下 ChineseMobaCharts30、ChineseMobaCharts301080、EnglishMobaCharts30、EnglishMobaChartsB301080 各有 12 张图及日志。用同种操作核对十人位置、图例、两色经济曲线、事件栏及底部按键，两边比赛阵容与数值不同。字体、重播说明和战报导航保留迁移设计。终场逐局选择在本次战报内有效，关闭后另开战报不承诺保存筛选。

[550 项哈希](unity6-moba-charts.sha256)相对 Builds/Session-20261226，含成功记录、构建日志和源码清单。原版英文 1080p 首次写图超时、三个开发探针的层级、回放时序和旧样本误判各留一条失败日志哈希，均未计通过。未归档存档、账号或日志正文。
