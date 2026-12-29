# 12 月 29 日 Win64 阶段试玩
[更新的 12 月 30 日阶段包](unity6-dec30-preview.md)
## 23:39 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-2339/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-2339/ESportsClub-Preview-20261229-2339-Win64.zip) · [验收证据](unity6-dec29-2339.sha256)

- 源码 `9085742`，三份输入各 4198 项一致，标识为 `8ea4be8699496e7c`。ZIP 共 148,058,627 字节，解压到新目录后 149 个文件散列一致。ZIP 的 SHA-256 为 `cbf36ae6662a484e5eb79332d1633fd93a3fcd464438a90f070da1aac3b70ffa`。
- 在 22:54 版基础上恢复历史赛果类型、[晚间天梯奖励和标题](unity6-ladder-goals.md)，续约对话逐字显示使用实际经过时间，避免低帧率或暂停阻塞回复。
- 同源隔离 Win64 的 B6、F2 实测通过 15 次启动、592 次点击、72 张图。核对 MOBA 建队、赞助、人员与读回，FPS 读回和 Train V3、Mirage V4，生涯采访、工资、直播、LG 失败重试与胜利回退、新建和重进。另有同源编辑器[冠军和四月路线](unity6-dec29-champion.md)。
- 未操作用户存档。转会专项、完整原版画面对照、常规产品操作和听音见[评估](unity6-dec29-assessment.md)，尚未打标签。
## 22:54 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-2254/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-2254/ESportsClub-Preview-20261229-2254-Win64.zip) · [验收证据](unity6-dec29-2254.sha256)

- 源码 `3f3936c`，输入 `dca3e55e8a60763c`。五份清单各 4198 项一致。压缩包 148,058,303 字节，干净解压后逐项核对 149 个文件。SHA-256 为 `b0caab412d619701f882f0b9d6d1de4f47de98fffc76767161bd7aab9281d2b7`。
- 修正[第一场训练赛和 4 月 9 日到 10 日日程](unity6-career-first-scrim.md)，更新战棋与 BP 提示，恢复[经理历史赛果和回放](unity6-match-archive.md)、[日历交锋行](unity6-calendar-meeting.md)和[FPS 暂停预约](unity6-fps-match-day.md)。
- 同源隔离 Win64 通过 B6、F2 共 15 次启动、592 次点击、72 张图。覆盖经理初建和读回、赞助与人员、FPS 回放 Train V3 40-36 和 Mirage V4 16-13、故事读回与采访、工资与直播、LG 败局、重试、胜局回退和新建生涯重进。
- 常规产品包未操作用户档。隔离测试不能证明用户设备的实际听感、所有交互和任意历史档兼容。未打试玩标签。
## 21:53 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-2153/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-2153/ESportsClub-Preview-20261229-2153-Win64.zip) · [验收证据](unity6-dec29-2153.sha256)

- 代码 `7d2749f`，输入 `9367ea7b0222f20f`。发布包、隔离测试包和编辑器清单一致，共 4188 项。ZIP 干净解压，149 个文件的 SHA-256 全部相同。
- 隔离 Win64 走完 15 次 B6 和 F2，592 次点击、72 张图。覆盖赞助、俱乐部及职员、球探、FPS 旧录像与 Train V3 40 比 36、Mirage V4 16 比 13、故事读回、工资直播、LG 败局重试、胜局回退、新建生涯与重新进入。
- 另有 9 次隔离启动、724 次点击、240 张图，覆盖[英雄池和教练侧栏](unity6-manager-roster.md)、标题返回及战棋。新开档仍包含旧预览版的 4 月 9 日训练教学，待按发行包日程校正。
- 仅为阶段包。普通产品目录未写入用户存档，不计作普通版全流程实测、听音或最终验收。
## 20:31 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-2031/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-2031/ESportsClub-Preview-20261229-2031-Win64.zip) · [验收证据](unity6-dec29-2031.sha256)

- [直接进入自由活动](unity6-career-exploration.md)、[剧情旧档地点](unity6-career-scene-resume.md)、[研发和英雄池](unity6-career-research-pool.md)、[FPS 赛前](unity6-fps-match-day.md)及[杯赛赞助品牌](unity6-sponsor-brands.md)已包含在本版。常规包输入 `62685a69002fb542`，4176 项，ZIP 145,989,053 字节。解压至新目录后逐项核对 149 个文件，SHA-256 `5236ae7826395ac05f116f74319cbb2069a713928ab35c73da3aa2ea885fae8c`。
- 20:41 独立测试包 `91a497f2a6d30ac7` 与常规包对照源清单。仅有两项编辑器测试和两个仅供检查的 Preview 脚本不同，提交 `f66772f`。第一次脚本沿用旧入口，无法完成转会或晚间休息。补上对手俱乐部、页面加载和跨时段点击后全程重跑。清单包含常规包与两次隔离构建、Review-29-2041 的 15 条通过记录和截图。失败运行未收入通过清单。
- 1280×720，15 个全新或重启进程，共 596 次点击、71 张图。英语经理赞助、球队、转会和助理建议，中文 FPS 的 Train V3 40–36、4973 tick 及 Mirage V4 16–13、1681 tick。故事从 6 月 11 日晚间进入次日采访，复读、发薪、直播、败局、重试、冠军、退回、建新角色、重读和退出均通过。
- 重点实屏复核发现英雄经验、职员合同、考察窗口标题等缺字线索，需另行修正。常规发行目录未启动，未将隔离档写进用户档。B6、F2 这些操作的通过记录不覆盖所有待验分支、听感和全 UI，未打试玩标签。
## 19:11 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1911/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1911/ESportsClub-Preview-20261229-1911-Win64.zip) · [验收证据](unity6-dec29-1911.sha256)

- 本版加入[生涯比赛地图、战报和战术暂停](unity6-career-live.md)。输入 `fe0802d39547c63d` 共 4170 项。提交 `b67da3c` 包含之后修正的编辑器结算检查，运行时代码、预制体和美术与包一致。
- 同源隔离 Win64 简英 720p、1080p 走确认路线，简中 720p 和英文 1080p 另走放弃路线。含前置共 7 次启动、731 次点击和 144 张截图。常规 ZIP 145,984,724 字节，149 项解压后逐文件核验，SHA-256 `88819e3fb1995e2a45f46aaf74421b8349b604628a56b1a8be585abc2f44fdaf`。
- 结算检查首次未处理赛后升级，测试修正后二次运行分别覆盖有、无升级。常规包未启动用户目录，本版未重跑完整 B6、F2，未打试玩标签。
## 18:47 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1847/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1847/ESportsClub-Preview-20261229-1847-Win64.zip) · [验收证据](unity6-dec29-1847.sha256)

- 源码 `151a485`，输入 `0f642ea71b273829` 共 4098 个文件。[生涯换英雄、备战及首场遭遇](unity6-career-swap.md)和[地图、剧情手机](unity6-career-social.md)已合入。训练赛内的战术暂停、经济与统计尚未并入此版。
- 同源隔离 Win64 共 9 次启动、579 次点击、120 张画面，含 FPS-save 前置与简英 720p / 1080p 各两条路线。五项定向编辑器测试通过。常规包 143,016,562 字节，解压到空目录逐一复核 149 个文件，SHA-256 `502f6a76a58dfa802ab562b15eec2bd3d74c4c7d7aae95c655b142efd2aca3f7`。
- 常规用户目录未启动，未操作已有存档。阶段包未打试玩标签，早期 B6 / F2 记录不代替这版的完整回归。
## 18:08 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1808/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1808/ESportsClub-Preview-20261229-1808-Win64.zip) · [验收证据](unity6-dec29-1808.sha256)

- 源码 `364a179`，输入 `d3005ae90a69e155` 共 4092 个文件。日历 → 积分榜已恢复[联赛四页与常规赛个人榜](unity6-league-competition.md)。
- 同源隔离 Win64 的 MobaTable、FpsTable 两项目简英 720p / 1080p 共 8 次进程、120 次点击、80 张画面。常规 ZIP 143,015,007 字节，SHA-256 `6294de142a46036fd30793665ddbea8a1cfab6df1b95c3ec01d067284447c894`，独立解压 149 文件逐一校验一致。未接触玩家目录，最终验收与集中回归待完成。
## 17:43 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1743/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1743/ESportsClub-Preview-20261229-1743-Win64.zip) · [验收证据](unity6-dec29-1743.sha256)

- 源码 `891175d`，输入 `98502b2a414c9bdb` 共 4080 个文件。合入[医疗中心与选手资料](unity6-health-center.md)及[交锋星级、录像和侦察隐藏](unity6-moba-series.md)。
- 同源隔离 Win64 的 MobaHealth、FpsHealth、MobaBattle 共 12 次启动，简英各 720p、1080p，260 次点击、156 张图。MobaSpectate 编辑器另验空白报告、固定头像切换、回看与重开。
- 常规 ZIP 142,966,114 字节，SHA-256 `064036573b37412e9ee6bce031baf0020149ff1701aed81927a68f920dfd45ca`，干净解压逐文件比对 149 份通过。未在玩家目录试跑，夜间回归和最终验收另计。
## 17:14 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1714/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1714/ESportsClub-Preview-20261229-1714-Win64.zip) · [验收证据](unity6-dec29-1714.sha256)

- 源码 `8ab914e`，同源输入 `4c5e170d17d5988b`。包含餐厅买卖、背包使用、训练商人和付款回执。[训练商店、领奖和复验](unity6-training-merchant.md)共 20 次独立 Win64 启动、428 次点击和 136 张截图。普通包默认存档目录未做写入测试。
- ZIP 142,964,390 字节，SHA-256 `3946ab1b0b23b954dbd0d51a5ea78cafd8be0e58ea6cca6825c44912dcc0201c`，解压校验 149 份文件。未打标签。
## 16:36 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1636/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1636/ESportsClub-Preview-20261229-1636-Win64.zip) · [验收证据](unity6-dec29-1636.sha256)

- 源码 `7518509`，构建和实点输入 `8723db690888b50f`。ZIP 142,958,683 字节，SHA-256 `ca4dcff50f9431ef0219c3781346c17cccedb85ff8285d7ba3c0c8c1c8f4f0fe`，解压后核对 149 个文件。
- 可从经理模式进入 MOBA 观战，切手动交锋，看双方命中动画，随后从比赛结果点开左侧 MVP 或右侧选手。原版战报恢复了队徽比分、英雄、补刀、伤害和赛事信息。[实点 12 组及已知边界](unity6-moba-series.md)。本包尚无后续餐厅改动，也未完成常规目录、系统音频和整体回归。
## 15:55 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1555/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1555/ESportsClub-Preview-20261229-1555-Win64.zip) · [验收证据](unity6-dec29-1555.sha256)

- 源码 `9d34f60`，正式目录、隔离验收和赛季项目输入均为 `6974297904267b9e`。ZIP 142,925,068 字节，SHA-256 `845af80f0f6c3f8caf6526057812d7f64964e7b07b31b3b38fbdfa318f03ec37`。解压后核对 149 个文件。
- 先从主界面杯赛或世界赛看签位，再进 MOBA 系列赛试局间换人。已补回原版分组、淘汰赛树、商业和转会页签的点击范围，修复世界赛邀请信打开小窗、英文赛前标题截断等问题。[赛事验收](unity6-cup-schedule.md)。
- 同源隔离版从 BO3 第二局换上 land1n，核对上单转入替补、非本位扣减 10%、赢球奖金从 0 到 415、两局首发互相独立。中英 720p 和 1080p 各一次，共 98 次实点、66 张图。完整赛季、后续交锋表现、正常目录桌面测试和声音听验分开记录。本包未打试玩标签。
## 14:46 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1446/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1446/ESportsClub-Preview-20261229-1446-Win64.zip) · [实机记录](unity6-team-building.md) · [证据清单](unity6-dec29-1446.sha256)

- 源码 `14fc358`，含交流集训、队内关系、薪资再谈和团建。本版实点覆盖队内与团建，交流的独立实点在[14:33 版](unity6-club-communication.md)。
- ZIP 共 142,896,359 字节，SHA-256 `cddb615e5dac23d86ad6487edbd41a54ce45b3f6dd80105fa38bf1debcdead8e`。干净解压后 149 个文件逐一核对通过。输入 `6d5b386d23aa699d` 共 4,023 个文件，普通与隔离版一致。未使用玩家目录，B6、F2 和系统声音仍需最终同版复验。
## 14:11 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1411/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1411/ESportsClub-Preview-20261229-1411-Win64.zip) · [实机记录](unity6-transfer-screens.md) · [证据清单](unity6-dec29-1411.sha256)

- 源码 `35cc55a`。从球探页浏览对手，打开队员侧栏、派单、看合同和报价。从续约邮件或转会页修改七项条款，接受后确认签字。新签自由选手后可以直接比较并调整首发。
- ZIP 共 142,894,567 字节，SHA-256 `0d8c5144b6ce4ce9ebbf4a22ef212be7a4ccf37e0941c9aba244773816056ca9`。压缩自检、干净解压、149 个文件逐一比对通过。正式启动目录与隔离测试版使用不同产品名，未使用玩家存档启动。
- 构建输入 `b256cbceac868992`，4,019 个文件，隔离版和常规版一致。隔离版通过中英文、720p／1080p 的 6 组市场测试。完整编辑器回归另记。尚未在此版重做最终 B6、F2，不打标签。
## 13:16 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1316/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1316/ESportsClub-Preview-20261229-1316-Win64.zip) · [战棋验证](unity6-chess-feedback.md)

- 源码 `7d4a467`，输入 `cb83a2d7934cdf4d`，包含此前各项和[自由球员合同及考察侧栏](unity6-transfer-screens.md)。可从主页球探进入自由市场点击绿色协商按钮。生涯比赛点参战详情看战斗属性。
- ZIP 为 142,888,378 字节，SHA-256 `201bdfd1f4d80be5693cdd8d3e78417ed2443690523aff85e28a02dd42dda116`。自检和干净解压后 149 个文件的 SHA-256 均通过。常规、隔离和编辑器输入清单 4,011 项一致。
- 同源隔离版战棋 4 次、60 次点击、48 图。未让普通版读写玩家目录，未做同版最终 B6 和 F2 复核，未打标签。
## 12:22 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1222/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1222/ESportsClub-Preview-20261229-1222-Win64.zip) · [原版对照与验证](unity6-transfer-screens.md)

- 源码 `271e7c5`，输入 `1cd7e2cdb3ffbc74`，覆盖前版、[餐厅和书店](unity6-city-shops.md)和转会主页两张表。进入方法为经理模式 → 主页球探图标 → 自由市场或转会市场。
- 常规包大小 141,976,393 字节，SHA-256 `0128ab930db87c549745d750a0dc443874eaf467119c7ef465683c3ec48f72ba`。ZIP 自测通过，干净解压逐文件 SHA-256 比对 149 项相同。包旁有 `Win64.sha256`，压缩包须整个解压。
- 同源独立版实点 13 进程、426 次点击、164 图。普通版未使用玩家档启动。合同详情、原图逐项还原、正式音频与全量回归仍待完成，未打标签。

## 11:27 版

[直接启动](../Program/ESCUnity6/Builds/Preview-20261229-1127/Win64/ESportsClub.exe) 或下载本机[完整 ZIP](../Program/ESCUnity6/Builds/Preview-20261229-1127/ESportsClub-Preview-20261229-1127-Win64.zip) 后解压运行。源码 `f9d7a2c`，含 10:38 的功能、[导师、城市票选、酒吧和问答](unity6-city-activities.md)，以及宿舍床铺、电脑、角色立绘和姓名条。四月自由午间进宿舍，在右侧点床或电脑。第三天教学仍走原有引导。

- 原发行版同场核对了宿舍、电脑和赵峰对话。床铺午睡减 30 压力，电脑放松减 10 压力并随机加 3 点单项素质，按发行版取值。论坛由电脑进入，旧存档可以从原停留点继续。电脑保留手动存档，详见 L047。
- 正常包、隔离包、主测试和独立快照输入均为 `0c882466a48cca9c`。复查正常包和独立解压目录 149 个文件，ZIP SHA-256 为 `e9e9151d353ef019552d38fba510fa9ab414d6d2ff6aa49295a8084b49103c8f`。
- 日历和采访编辑器专项通过。隔离 Win64 在简英、1280×720 和 1920×1080 四组中跑午睡、电脑保存与放松、论坛、答题、答题重启、手机赴约，24 个进程、260 次指针、132 张图。核对了赵峰及 IceSword 的立绘、姓名条和台词。隔离包右下角可见 trial version 字样。
- [归档校验清单](unity6-dec29-1127.sha256) 相对本机 `Program/ESCUnity6/Builds`。含原版对照、隔离实点、测试和构建日志的摘要。未提交日志、个人存档或二进制。未复测本版全部 B6/F2、常规档案下交互及系统声音，暂不打试玩标签。

## 10:38 版

[常规 Win64 压缩包](../Program/ESCUnity6/Builds/Preview-20261229-1038/ESportsClub-Preview-20261229-1038-Win64.zip) 解压后运行 `Win64/ESportsClub.exe`。源码 `85fd110`。包含[导航](unity6-home-history.md)、[故事档战术](unity6-story-free-time.md)、[杯赛结算](unity6-cup-mail-decider.md)和[手机赴约](unity6-story-appointments.md)，不含后续训练方案。保留 12 月 28 日版。

- 常规包、测试包与编辑器输入一致，标识 `67f7b71f1b9d5d18`。常规 ZIP 141,824,875 字节，SHA-256 `429c0c3480d50f72bfa899aedfb1511efdd6f7ab0beda1c114f735ec4841a8d7`，干净解压后逐项比对 149 个文件。见[校验清单](unity6-dec29-1038.sha256)，路径相对本机 `Program/ESCUnity6/Builds`。
- 同源 Win64 隔离版 Review-29-1038 在 1280×720 完成 15 进程、595 次点击、70 张截图。经理 MOBA 与 FPS 存取档、故事新档与读回、工资、直播、败局、重试、胜局、回退、新章、接续和退出均通过。LG 第 483 步败、第 594 步胜。英文商业页实屏可见两行三份报价及联赛赞助区，查看 `Standalone/Screens/Sponsors-en-1280x720.png`。
- FPS 历史 Mirage V1、V2，V4 的 16–13 和 1,681 步，Train V3 的 40–36、4,973 步、6 次落点、3 类可见粒子及清场均通过。实点 FPS 研发。另有同源 Career、Import 及[双语言双分辨率赴约验证](unity6-story-appointments.md)。
- 这些操作由隔离产品执行。没有用常规版读写玩家目录，也未为此版重录系统音频。历史 B6、F2 验收记录适用于当时版本，仍需同版最终验收。未打试玩标签。
