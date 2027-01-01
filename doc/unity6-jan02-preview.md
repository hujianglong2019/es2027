# 1 月 2 日 Win64 阶段试玩

## 01:24 版

[普通程序](../Program/ESCUnity6/Builds/Preview-20270102-0124/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270102-0124/ESportsClub-Preview-20270102-0124-Win64.zip) · [177 项包和回归校验](unity6-jan02-preview-0124.sha256) · [20 项桌面校验](unity6-jan02-desktop-0124.sha256)

`1936b46a`，输入 `35d9095d8e2ea781`，4,549 项。ZIP 152,996,445 字节，SHA-256 `42be4bd21b800cc0df22de7185413122ffebe81f56cb9c1832e80364f0573c83`。干净解压 150 项逐一比对。同源隔离回归含建档重开和试玩分支 15 段，另验 MobaCupReports、FpsYouth、MobaSponsorNext，共 18 段 735 次指针操作、150 张图。

普通版复用 01:06 已重启过的隔离档。英文 1080p 桌面，Desktop-02-0124/screens/en04–09 对照同名旧图。双方小地图位置完整，代言、公关和赞助没有透出赛前控件。关闭后均为第 2 局，比分 1 比 0，余额 300,000，两条赛果，手动档及自动续玩字段均相同。en10–16 的另一条路径从杯赛详情进名次奖励和赛程，顶部可见下层页签，按钮仍有简化。测试窗口和进程音量均为 0。待后续包复验其余改动。

## 01:06 版及桌面复查

[普通程序](../Program/ESCUnity6/Builds/Preview-20270102-0106/Win64/ESportsClub.exe) · [ZIP](../Program/ESCUnity6/Builds/Preview-20270102-0106/ESportsClub-Preview-20270102-0106-Win64.zip) · [333 项构建和回归校验](unity6-jan02-preview-0106.sha256) · [29 项桌面校验](unity6-jan02-desktop-0106.sha256)

代码 `160a241b`，冻结输入 `905935367ed95ea1`，4,549 项。ZIP 152,996,130 字节，SHA-256 `304e263de0e6e9f00ee519f04650c8c9e39b70d2d4bc7f25039a2779a33869cd`。干净解压 150 个文件逐一核对。包含[交手记录](unity6-club-links.md)、[战报心情](unity6-moba-series.md)、[训练计划](unity6-training-native.md)、[生涯赛前返回](unity6-career-swap.md)和[冬窗通知](unity6-transfer-screens.md)。

同源隔离测试 22 段共 1,055 次指针操作、302 张图。三模式建档、重读和试玩分支 15 段，另有转会、两项目训练信、杯赛战报、联赛战报、世界赛决胜局与生涯 BP。

普通版另走两次桌面并正常退出。简中 720p 在半决赛查看首局战报、MVP、数据和选手资料，回到原局打开杯赛赞助说明。英文 1080p 重启继续第 2 局，比分 1 比 0。结束时两次自动存档数据一致，余额 300,000、赛果两条，原手动档未改。发现英文小地图两个位置名折行，以及投资代言和公关推广页下方仍能看见首发与地图。此版保留问题对照，见 Desktop-02-0106/screens 的 zh01–15、en01–09，分辨率按游戏参数，桌面截屏受系统缩放。测试进程单独归零并回读，无听感验收。

## 00:32 版

[试玩程序](../Program/ESCUnity6/Builds/Preview-20270102-0032/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270102-0032/ESportsClub-Preview-20270102-0032-Win64.zip) · [272 项校验](unity6-jan02-preview-0032.sha256)

代码 `a02aa5e3`，冻结输入 `0e6520a754c2f6b4`，4,547 项。ZIP 152,994,608 字节，SHA-256 `bd91452f46122858404b88127431d3d0af96c9b94021a67140f727fad2bac839`。干净解压后的 150 个文件逐一比对通过。

相较[前版](unity6-jan01-preview.md)增加 [MOBA 研发悬停](unity6-moba-research-native.md)、[FPS 研发满额交换](unity6-fps-research-native.md)、[商店售罄页](unity6-city-shops.md)和[天梯保存重试](unity6-ladder-goals.md)。同一输入隔离测试版跑完三种模式建档重读及试玩分支 15 段，另验研发与交换、六月商店、战棋交互、天梯与读档 6 段。共 909 次指针操作、242 张图，测试进程单独置零并回读。普通版暂未复走桌面流程，听感与最终包验收保留。后续 MOBA 交手记录改动未收入此版。
