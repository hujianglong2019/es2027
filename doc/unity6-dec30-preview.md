# 12 月 30 日 Win64 阶段试玩
## 22:54 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-2254/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-2254/ESportsClub-Preview-20261230-2254-Win64.zip) · [校验表](unity6-dec30-2254.sha256)

版本 `0a8d1ce`，输入 `18c04f0714dd1bf5`。完整 ZIP 解压后核对普通包 149 个文件。压缩包 149,371,697 字节，SHA-256 为 `9ef8f6d6fd9dec93b133c21053d6658d45a018dfb7052872d4d50456ec02da21`。

- 在 16:01 基础上补上城市赛场票选、结果重查和酒吧付款反馈，导师的分步说明、成对解锁与次日训练。FPS 支持沿用上局战术、预设采购明细和复购预览。经理模式下，选择的文件已改动时会刷新并要求重新选择。
- `Review-30-2250/Standalone` 同源独立测试产品通过 23 段，813 次指针、193 张界面。主线 15 段覆盖 MOBA、FPS、选手生涯的保存与重开，LG 线付费、直播、落败、重试、夺冠、回退、新开、重载和退出。另 8 段覆盖简英 1280×720、1920×1080 的午间和晚间自由活动。
- [224 项本机证据](unity6-dec30-2254.sha256)以 `Program/ESCUnity6/Builds` 为根。普通包与隔离测试包产品名、检查开关和存档目录不同。未启动普通包，未经真人听音。23:00 集中回归及更多专项另列，后续提交不在此包内。

## 16:01 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1601/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1601/ESportsClub-Preview-20261230-1601-Win64.zip) · [校验表](unity6-dec30-1601.sha256)

版本 `ee92811`，输入 `bf130ac5633f3568`。完整 ZIP 解压后核对普通包 149 个文件。压缩包 149,364,666 字节，SHA-256 为 `3b13bbaf9c760846926b52d14f6531a5aa054b29b70d62def8113bc9d2150243`。

- 含晚间卧室活动、教练选项和城市地图移动。没有后续导师对话、票选结果、酒吧反馈、经理档刷新和 FPS 局间采购改动。
- `Review-30-1601/Standalone` 已完成主线 15 段及简中 720p 午晚外出两段，共 648 次指针操作、103 张图。另有一次中断日志单列，英文午间启动未完成。其他组合沿用未验，不能按 23 段计。
- 清单以 `Program/ESCUnity6/Builds` 为根，包含原中断记录。普通包没有自动启动。

## 15:29 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1529/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1529/ESportsClub-Preview-20261230-1529-Win64.zip) · [224 项校验](unity6-dec30-1529.sha256)。文件在构建机本地，清单路径相对 `Program/ESCUnity6/Builds`。

版本 `1b146b6`，输入 `207d97846885a613`。包含 15:10 的战棋平衡、图鉴和关系页，以及[早期导入档重存、手机双邀约和到场继续](unity6-career-invitations.md)修复。建议备份旧档并用副本体验。

- 普通版和两份隔离包构建输入相同。ZIP 149,361,931 字节，SHA-256 为 `9a7ab1ccd97daa07e6203bd7fc1cc9ad7d1dc54cc8ae513a6d5d53dc59d7ddc0`。空目录解压及 149 个文件逐一验证通过。
- 隔离 Win64 的主线、B6 及 F2 共 15 段、593 次指针和 73 张图。另跑简英 720p、1080p 的午间和晚间外出 8 段，两组合计 23 段、813 次指针和 193 张图。邀约专项另计 12 段、84 次指针和 92 张图，合并为 35 段。
- 晚间基地地图、卧室和教练仍在修复。常用产品目录、真人听音及最终综合回归待验，未打试玩标签。

## 15:10 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1510/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1510/ESportsClub-Preview-20261230-1510-Win64.zip) · [216 项校验](unity6-dec30-1510.sha256)。文件在构建机本地，清单路径相对 `Program/ESCUnity6/Builds`。

版本 `a1551de`，输入 `9969e986193f8c77`。在生涯午间外出打开[英雄图鉴和人物关系](unity6-career-catalog.md)，查看英雄技能、强势期和关系奖励，再到训练或天梯试[原版发行数据校正后的战棋](unity6-career-hero-balance.md)。旧对局保留各自规则。建议用独立新档体验。

- 普通版和两份隔离测试包输入一致。ZIP 149,361,882 字节，SHA-256 为 `826097fae0353a25003465d92776620faba094c3a9e1287723082626b9889ebb`。已解压至空目录，逐项核对 149 个文件。
- 隔离 Win64 主线及 B6、F2 共 15 段、593 次指针和 73 张图。简英 720p、1080p 天梯自动对战、续局和午间外出另 12 段。合计 27 段、789 次指针和 181 张图。同输入的 20 段图鉴和奖励独立计数。
- 之后查出早期导入生涯缺性格字段时可能首次存盘后无法继续，手机邀约目的地和晚间基地也有缺口。此包不含后续修改。常用产品目录、真人听音和最终综合回归待验，未打试玩标签。

## 14:41 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1441/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1441/ESportsClub-Preview-20261230-1441-Win64.zip) · [216 项校验](unity6-dec30-1441.sha256)。程序和压缩包在构建机本地，清单路径相对 `Program/ESCUnity6/Builds`。

版本 `0fdb7e0`，输入 `31e24ad71ba4ad96`。从宿舍的下场赛程或菜单里的状态、本队进入[选手英雄池](unity6-career-member-heroes.md)，试职业筛选、熟练度、排序和技巧管理。含[手机快速翻页和旧帖定位修复](unity6-career-social.md)。建议用独立新档体验。

- 普通版与隔离测试包输入清单一致。ZIP 149,360,725 字节，SHA-256 为 `95d1d3649d5b93a003c4dafc0fc5d5af9564b7b6445932ec04355065d55a5f5d`。核对目录和 CRC 后解压至空目录，149 个文件逐一校验通过。
- 隔离 Win64 主线及 B6、F2 共 15 段、593 次指针和 73 张图。另有简英 720p、1080p 的设置与社交共 8 段。两组合计 23 段、845 次指针和 185 张图。14:36 同输入的选手英雄池独立计数。
- 外出图鉴的底栏和背景修复在本包之后。旧版实机与迁移数据有英雄射程及移动差异，待按版本核对。未运行常用产品目录，听音、最终综合回归和全量入口仍待验，未打标签。

## 14:10 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1410/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1410/ESportsClub-Preview-20261230-1410-Win64.zip) · [294 项校验](unity6-dec30-1410.sha256)。程序和包在构建机本地，校验路径相对 `Program/ESCUnity6/Builds`。

版本 `f6b3344`，输入 `79e80f2b943a1389`。在上版基础上增加[团建结果信](unity6-activity-letters.md)、[原生涯设置](unity6-career-settings.md)、[餐厅和背包重试](unity6-city-shops.md)、[外出取消回原地点](unity6-career-social.md)。建议用新档体验。快速滚动社交手机可能越界，后续已在独立包修复。

- 普通版和测试版核对输入清单。ZIP 149,338,812 字节，SHA-256 为 `b6827559bc85bba55dc80329e732913ec94ca569a419e6c83f6f059b0a1b0360`。核对压缩目录、CRC，解到空目录后核 149 个文件。
- 同源独立测试产品跑过 25 段、869 次指针和 261 张图。其中 B6、F2 等主线 15 段、593 次指针、73 张图，另 10 段为代言、杯赛、局间换人和战术重开。未在常用产品目录运行。真实听音和最终同版回归仍待验收。

## 13:18 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1318/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1318/ESportsClub-Preview-20261230-1318-Win64.zip) · [294 项校验](unity6-dec30-1318.sha256)。程序与档案保存在构建机，路径相对 `Program/ESCUnity6/Builds`。

版本 `0440122`，输入清单 `35314f3ec0c5683e`。在前版基础上增加[赞助收款](unity6-sponsor-payments.md)、[冠军工资结算](unity6-title-payroll.md)、[球探信内考察和签约](unity6-scout-letter.md)、[俱乐部商谈及集训成果](unity6-club-letters.md)。不含后续团建和生涯设置。建议用新档体验。

- 普通版独立打包，ZIP 149,319,625 字节，SHA-256 为 `b15bb2036953737b7b11bb0c977817750a9d5c548fd781a1531537557e02d87c`。校验压缩目录和 CRC，再解压到空目录，149 个文件逐一核对 SHA-256。
- 独立测试产品和普通版的源码输入清单相同。第一组 15 段包含 MOBA、FPS 和故事存读档、第一章继续、失败重试及回退等关键路径，共 593 次指针操作、73 张图。另 10 段检查代言、杯赛、局间换人及战术恢复。总计 25 段、869 次操作、261 张图。邮件另有 [20 段独立实测](unity6-club-letters.md)。
- 实际输入发生在带检查入口的独立测试产品中。未在常用产品目录启动游戏，没有改动个人存档。最终同包回归、声音和剩余原版界面尚待验收，本包不打试玩标签。

## 11:54 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1154/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1154/ESportsClub-Preview-20261230-1154-Win64.zip) · [379 项校验](unity6-dec30-1154.sha256)。程序及档案在构建机本地，校验表相对 Program/ESCUnity6/Builds。建议使用新档体验。

版本 `199d44a`，源码清单 `569f05ca8924c164`。包含[杯赛备战和赞助](unity6-cup-preparation.md)、[撤牌与代言期款定位](unity6-endorsement-return.md)、[职业卡与局间换人](unity6-manager-tactics.md)和 903 战队赛季信的秘书头像、领奖底栏。后续流水高亮和 904/905 已领取按钮尚未收入本包。

ZIP 共 149,284,185 字节，SHA-256 为 `73c86e7242c7852a268870cba1e2bd4cdb4a78a6f1a9a3d4949a449b18eaac1d`。全新目录解压后逐文件核对 149 项。普通包与 1154、1154s 的输入清单完全一致。

| 隔离 Win64 | 核验范围 | 通过段数 | 指针操作 | 图 |
| --- | --- | ---: | ---: | ---: |
| Review-30-1154s | 中英两档报价、战队和赞助款、续季与分笔回查 | 20 | 376 | 224 |
| Review-30-1159 | B6、F2 关键路径，含 MOBA、FPS 和选手生涯读写与结局 | 15 | 593 | 73 |

**首次回归中断**　1154 的 MOBA 资料页检查仍要求点职业卡时隐藏其他职业。按原版修正测试后，实点职业卡保留 36 格与全部筛选，再点角色仅保留一个职业卡和该类英雄，切回全部后逐个编号核对原顺序。第一次失败的日志和 34 张图单独归档，未计入通过数。1159 清单 `1ea3670590747415` 对比 1154 差一份编辑器脚本、三份仅隔离测试编译的脚本，发行路径未变。上述测试保留独立产品目录。普通产品下的实操、真机听音和全范围同版验收尚未完成，未打标签。

## 10:35 版

[启动普通版](../Program/ESCUnity6/Builds/Preview-20261230-1035/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-1035/ESportsClub-Preview-20261230-1035-Win64.zip) · [1,134 项校验](unity6-dec30-1035.sha256)。程序和 ZIP 在构建机本地，校验路径以 Program/ESCUnity6/Builds 为根。

版本 `cc2ca10`，源码清单 `629a35e63993a6ed`。补齐英文生涯日期、月账和季报、公关起止天数、[经理选禁与交换](unity6-manager-draft-detail.md)、[终场图表](unity6-moba-charts.md)、[战报逐局选手](unity6-world-mvp.md)、超宽屏和卡顿后的翻日动画。后续英雄池操作和战术资料右栏调整尚未包含。普通版使用常规存档位置，建议先以新档体验。

ZIP 共 149,282,616 字节，SHA-256 为 `5d2ac0e42d032bb07054450d9a15de64253547f55e811a68ea77190e9c28d8f3`。已在全新目录解压并核对 149 个文件。Release、Teams、Visual 的输入清单相同。普通包不启用测试入口，以下由三个独立产品目录执行。

| 隔离 Win64 | 流程 | 通过段数 | 指针操作 | 图 |
| --- | --- | ---: | ---: | ---: |
| Review-30-1035 | B6、F2 主线 15 段，宿舍与故事存档 16 段，采访与 LG 胜败 12 段 | 43 | 1,330 | 392 |
| Review-30-1035s | 杯赛、历史录像、世界赛第五局，含 2560×1080 简英 | 14 | 859 | 541 |
| Review-30-1035c | 章节解锁、经理和生涯加载 | 13 | 190 | 120 |
| 合计 | | 70 | 2,379 | 1,053 |

10:27 候选的翻日测试未捕捉到任何动画位移。新增单帧延迟保护并注入一次 5 秒延迟后，实际日期列移动至 −200，黑幕至 2,280.629，跨日保存和重开通过。这项保护只作用于过场显示，训练赛计时仍按实际间隔推进。

章节解锁首次在 1035s 因测试已有经理档中止，未清理或改写任何既有存档。在相同源码快照下构建 1035c，确认新产品隔离后通过。校验表包含该次失败，但未计入通过段数。实际听音、常规产品下的桌面操作和全范围同版验收仍待完成。未打试玩标签。

## 09:03 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0903/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0903/ESportsClub-Preview-20261230-0903-Win64.zip) · [607 项证据](unity6-dec30-0903.sha256)。链接指向构建机。普通包使用常规产品目录，建议保留旧档副本，用新档体验。

- 代码 `aaeffbc`，输入 `83e02d89406f1242`。含[宿舍素质和手动存档](unity6-dorm-pc.md)、[加载和章节简介](unity6-profile-load.md)、采访保留问题、压力字幕、决赛舞台、败退黑幕和回到赛前。后续的英文长日期和财务改动尚未包含。
- 普通 ZIP 共 149,280,874 字节，SHA-256 为 `5ddefaa341287be0803deba50acaa8322c9fe325f12648e28e2f52ebfc7360db`。已在新目录解压，149 份文件逐份校验。校验表相对 `Program/ESCUnity6/Builds`。
- Release、Visual、Teams、Main 四份源码输入清单相同。普通包不含测试入口，隔离 Win64 有专用产品名和测试入口。Main 编辑器复验采访、工资、天梯领奖与研发、宿舍、6 月 20 日直播到 24 日 LG 首发。
- `Session-20261226/Review-30-0903/Standalone` 内 43 段，1,330 次指针操作、392 张图。含 B6 和 F2 核心流程 15 段、宿舍及故事档 16 段、采访和 LG 胜负 12 段。另一个独立目录 `Review-30-0903s` 内经理与章节 13 段，190 次、120 张。
- 期间财务快测误用了 Visual 测试产品目录，月账样本的维护费日期晚于存档，未能载入。时间重叠的简中 720p 败退和英文 720p 采访已在新产品目录 `Review-30-0903r` 单独重跑通过，78 次、25 张，作为对应两段的复核，未重复计入 56 段和 512 张。财务快测失败不算 09:03 包的通过证据。
- 这版尚缺普通产品下实际听音、其余入口对照、更广的历史档和同版本完整回归，未打试玩标签。

## 07:52 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0752/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0752/ESportsClub-Preview-20261230-0752-Win64.zip) · [验收证据](unity6-dec30-0752.sha256)

- 代码 `e8e18d6`，输入 `c61bb369cba193c6`。包含[战队侧栏与士气](unity6-team-mood.md)、[FPS 采购与实况收据](unity6-fps-shop.md)、[选图和刀局首回合](unity6-veto-sides.md)。
- Visual 和 Release 输入一致。Review-30-0752 31 段通过，1,644 次指针操作、740 张图。B6 和 F2 共 15 段，FPS 自动及手选首局 8 段，双项目名单 8 段。
- 普通 ZIP 全新解压后逐文件核对 149 项，SHA-256 为 `9dbc36a1b3d8f34e6d0d53a6810e902f91d65e85b638bcdcb462fb86474388e6`。本版尚无后续宿舍改动。未替代普通产品目录启动、听音和最终同版回归。
## 07:05 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0705/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0705/ESportsClub-Preview-20261230-0705-Win64.zip) · [验收证据](unity6-dec30-0705.sha256)

- 代码 `b122e17`，输入 `d4472a10d3b25794`。经理禁选可[看双方阵容与技巧](unity6-manager-draft-detail.md)，战队页可[查看和编辑对手、离队选手](unity6-rival-and-release.md)。修复挂牌后改名以及解约后再改名的账目重载。
- 同源隔离包 `Review-30-0701` 43 段通过，1,356 次指针、508 张图。含 B6 与 F2 共 15 段、双项目选手编辑与解约 16 段、MOBA 杯赛禁选 4 段、日历推进 8 段。Visual 的 MarketRoster 和 RenewalContracts 通过。Visual 与 Release 的输入清单一致。
- 普通 ZIP 全新解压并比对 149 个文件，SHA-256 为 `6901a9914751943b6bf4f922e7d94173f14172f7a2bcf87e64440afb8a5c79a1`。本版教练侧栏会挡住积分榜边缘，本队侧栏切换选手需先关闭。后续修订另验。普通产品存档目录、人工听音与最终同包回归未完成。
## 06:15 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0615/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0615/ESportsClub-Preview-20261230-0615-Win64.zip) · [验收证据](unity6-dec30-0615.sha256)

- 代码 `cdf928b`，输入 `3e331a1cf753d45d`。经理主页可[暂停日历](unity6-manager-calendar-advance.md)，两项目正式开赛前恢复[双方首发加载页](unity6-manager-match-loading.md)，选手生涯修正技能选中标记、熟练度颜色和战棋剪影。经理禁选详情版式稍后修订。
- 同源隔离 Win64 36 段通过，1,220 次指针操作、358 张图。B6、F2 共 15 段，日历暂停 8 段，比赛加载 8 段，首章授权 1 段与选手生涯禁选 4 段。编辑器 ManagerPause、FpsPresentation、CareerLive、PDraftMode、ChessView、TitleCards 通过。Main、Release、Visual 三份输入一致。
- 常规包 ZIP 干净解压 149 个文件比对通过，SHA-256 为 `c5cd90cfc5ace83938d786edbc79cb41caee6e8846ad450d8484d16cd4517ea8`。同一隔离目录先跑过经理开档，首次 ChapterGrant 因要求无经理档退出，原测试目录另存，换空目录后通过。证据保留 Setup 诊断，不计作通过。仍需最终同版完整回归、普通产品目录实机和听音。
## 05:30 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0530/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0530/ESportsClub-Preview-20261230-0530-Win64.zip) · [验收证据](unity6-dec30-0530.sha256)

- 代码 `68a3b59`，输入 `db0a1c11e89d5630`。新增[经理存档预览](unity6-manager-save-card.md)、[选手生涯确认和删档保护](unity6-story-save-prompts.md)，以及[从自由市场直接考察](unity6-free-agent-scout.md)。
- 同源隔离 Win64 共 39 段，1,139 次指针操作、355 张实屏。B6、F2 共 15 段，市场及合同 12 段，经理存档卡片 8 段，生涯存档 4 段。编辑器 MarketRoster、TitleCards、ManagerPause、AutoSlots、Practice 五项通过。三份构建输入清单一致。
- 常规包 ZIP 解压核对 149 个文件，SHA-256 为 `e894b020c3ea45102b557dc6775d15cb315347c23be8ad1ef1099e0f132f1ff1`。测试使用单独产品目录，首次 B6 启动检查发现该测试目录已有市场记录，保留原记录另存后用干净目录跑完。未在真实存档目录试删。此包未包含后续生涯禁选选中框调整。保留实机听音、普通产品环境实操和最终同版综合回归。
## 04:49 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0449/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0449/ESportsClub-Preview-20261230-0449-Win64.zip) · [验收证据](unity6-dec30-0449.sha256)

- 代码 `aea8fe9`，构建输入 `e0fbd7506ec75779`。可从训练、研发、队徽和伤员资料[编辑队员](unity6-player-editor.md)。修正高好感的联赛赞助报价、战棋 901 攻击倍率与说明、FPS 战术标记及交火日志。
- 同源隔离 Win64 共 41 段，1,198 次指针操作、461 张实屏。B6 和 F2 共 15 段，队员资料及伤病 16 段，联赛报价 4 段，战棋、FPS 实况和商务 6 段。另有 Training、LeagueSponsorBusiness、CupSponsorBusiness、ChessView、ChessCombat、FpsPresentation 六项通过。四份输入清单逐字节相同。
- 常规包 ZIP 通过 CRC 及全新解压后 149 个文件逐项校验。SHA-256 为 `252d3853e7f3dacfc4cdaaf0ef96a5a1be16091acc115d4c8be554aefc70f595`。经理存档卡片尚未包含。未验常规产品目录实操、实机听音、最终同版综合回归。
## 03:40 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0340/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0340/ESportsClub-Preview-20261230-0340-Win64.zip) · [验收证据](unity6-dec30-0340.sha256)

- 代码 `ae6467c`，输入清单 `2c397fa4542138ce`。包括[已学技巧直接装备](unity6-equipped-skills.md)、[战棋双侧资料、技能、状态和定位](unity6-chess-feedback.md)、手动教学与重看。
- 同源隔离 Win64 共 35 个流程，1,279 次指针操作、494 张实屏。包括 B6、F2 共 15 段，战棋双语两档 4 段，研发信和 MOBA 技巧 4 段，转会 4 段，职员、健康及经营 8 段。另有战棋、生涯和经理 MOBA 的 10 项编辑器专项，三份构建输入清单一致。
- 常规包 ZIP 通过 CRC 及解压后 149 个文件逐项比对。SHA-256 为 `3693d1c435f00f202e040f474ebcedc82b87fffb7190665be7d76a84e4a9dc63`。此版战棋 901 仍按早期资源使用总攻击 × 5，发行版实测为 × 4.8，修正另计。常规产品目录实操、实机听音、最终同版综合回归未完成。
## 02:32 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0232/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0232/ESportsClub-Preview-20261230-0232-Win64.zip) · [验收证据](unity6-dec30-0232.sha256)

- 代码 `506c4cd`，输入清单 `b5545b16b78c18f2`。包含 1080p 职员分栏修正、原版研发成果邮件、熟练度前后对照、满容量替换、按选手回到研发总览及周日分组。新增流程和原版差异见[研发信记录](unity6-research-mail.md)。
- 同源隔离 Win64 共 29 个流程，1,108 次指针操作、359 张实屏。包括 B6、F2 的 15 段、转会市场 4 段、职员与健康和商务 8 段、研发信 2 段。另有[两项目双语与两档尺寸](unity6-research-mail.md)交叉实测，统计不重复相加。
- 常规包 ZIP 通过 CRC 和解压后 149 个文件逐个核验。SHA-256 为 `b63e5231172dd0d525dcff6478d5db5e71b46b586477cc18af7fd1d6248ec37e`。常规产品存档目录、实机听音和最终同版本综合回归未完成，本包不打试玩标签。
## 01:59 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0159/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0159/ESportsClub-Preview-20261230-0159-Win64.zip) · [验收证据](unity6-dec30-0159.sha256)

- 代码 `26545d9`，常规包、隔离 Win64 和人员专项初轮使用同一份源文件清单 `d357fd3d0a5ceb69`。增加职员编辑与资料、任务、城市招聘、招聘信和报价、必须回复提示及商务页面修订。
- 同源隔离运行 27 项，1,051 次指针操作、319 张图。包含 B6、F2 的 15 段，4 个市场入口及教练和分析师资料、两种招聘、伤病与商务的 8 个补充流程。常规 ZIP 共 149 个文件，校验 CRC，干净解压后逐文件比对。ZIP 的 SHA-256 为 `175186b6433f30b76786616f9a96a824a9b749aa2e0befa44ad002e07c7811d6`。
- 已知在 1080p 的职员侧栏，训练能力、训练计划、团建及考察能力标题可能空白，建议本包先用 720p。修复 `29dd448` 在 [16 组实机复测](unity6-staff-profiles.md)未再出现，本包未包含该修复。发行平台、正式产品存档目录运行、听音和最终同版综合验收不在以上结论内。
## 00:40 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0040/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0040/ESportsClub-Preview-20261230-0040-Win64.zip) · [验收证据](unity6-dec30-0040.sha256)

- 源码 `e9635d2`，常规包、隔离测试包和转会专项的 4,198 行输入清单一致，标识 `550c9ae0aa6e03b8`。常规 ZIP 共 148,063,648 字节，干净解压后逐项核对 149 个文件。SHA-256 为 `efc22958d38bda4690ecf38a917a35cb8296849b792805a9efed4c45078e3ebe`。
- 新增[全球转会名单](unity6-world-market.md)。经理开档 MOBA 可浏览 2,400 人，FPS 可浏览 1,920 人。支持查看本队、直接谈自由合同、跨级别报价限制、连续滚动和关窗后看资料及考察。
- 19 个同源隔离 Win64 流程通过，744 次点击、158 张图。B6、F2 的 15 个流程为 592 次点击、72 张图。另测 MOBA 简中与 FPS 英文名单 720p、窗外 MOBA 英文与 FPS 简中 1080p，共 152 次点击、86 张图。上一轮的完整 16 组名单场景属于单独的较早输入。
- 仅作阶段试玩。常规产品目录的交互、听音、全部入口对照和同版综合验证未完成。没有打标签。证据清单从 `Program/ESCUnity6/Builds` 起算。
## 00:08 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261230-0008/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261230-0008/ESportsClub-Preview-20261230-0008-Win64.zip) · [验收证据](unity6-dec30-0008.sha256)

- 源码 `cbd77c9`，常规包、隔离包与原版前端专项的 4,198 项输入一致，标识为 `518517941b2032a5`。ZIP 为 148,059,962 字节，在干净目录解压后核对 149 个文件。SHA-256 为 `39c84458444eb0b7d79efe543e90cfbe03161cb81fa52efcb6351bb763e056a4`。
- 相对 23:39 版新增[财务工资预估与版式](unity6-dec29-finance.md)、[设置语言预览和放弃修改确认框](unity6-title-settings.md)。全球转会名单修复还未进入本包。
- 同源隔离 Win64 的 B6、F2 通过 15 次启动、592 次点击、72 张截图，覆盖 MOBA 经营、新建和重启、FPS 重读与 Train V3、Mirage V4、第一章采访、工资、直播和 LG 失败重试与胜利回退。原版前端专项也通过。普通产品存档和偏好保持不变。
- 常规产品目录的交互、听音与最终同源全回归仍待验，未打标签。

[前一天的版本](unity6-dec29-preview.md) · [已覆盖与未验项](unity6-dec29-assessment.md)
