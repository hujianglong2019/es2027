# 杯赛赛程与原版页签

## 1 月 2 日　独木桥杯同日三轮即时榜

3d28bac6 对照 UICupRoundRobin.Show、OnRankingUpdate 和 UICupRoundRobinTeamItem。抽签前仍预览奖金位置，单阶段循环赛一旦开打，全组赛完前不标最终名次。同胜场先排少赛者，场数相同沿用平均评分顺序。仅调整即时榜，不提前改变晋级或结算。

输入 `82f6a42212c0a5a6`。CupMail 走三场实际 BO1，第一场可查战报并返回，终场只标两个获奖名次。[首战后](../Program/ESCUnity6/Builds/Session-20261226/Staff/CupMail-82f6a42212c0a5a6/plank-live-zh.png) · [全部完赛](../Program/ESCUnity6/Builds/Session-20261226/Staff/CupMail-82f6a42212c0a5a6/plank-final-en.png)。Win64 另用同日其他三场先完的可控情景，两项目简英 4 段 324 次输入，180 图。[MOBA](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1407/Standalone/Screens/MobaDrawPlankLive-zh-1280x720.png) · [FPS](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1407/Standalone/Screens/FpsDrawPlankLive-en-1920x1080.png) · [210 项校验](unity6-jan02-plank-places.sha256)。其他届次仍按实际参赛记录统计。

## 1 月 2 日　从赛前查看未抽签的轮次

`cf6b1509`。01:24 普通版英文 en11–14 暴露两个问题。对阵页仍有通用文本行和矩形翻页，透过杯赛窗口还能看到赛前标题和阵容。详情、报名、翻页分别借用 UIPerGame 的详情、UIEmailContentCupSignUp 的报名操作和 UIFinance 的左右箭头。原版没有这一组扩展返回路径，沿用现有路径。签表未知队标取自 cup_schedule。未抽签也用 cup_record_item 展示轮次、日期、BO 局制与两侧待定，不预设胜者，禁用战报，回收行时清除上一局的点击。回到冠军之路保留该届筛选。

Review-02-0140 输入 `72b8dd0ed5cc2a2b`。MobaDraw、FpsDraw、MobaCupReports、FpsYouth 均验简中和英文 720p、1080p，另有 MobaSponsorNext、MobaWorldKeep、FpsWorldKeep。19 段、955 次指针操作、525 张图。[552 项校验](unity6-cup-record-controls.sha256)。编辑器首轮仍在找旧纯文本，补验日期、局制、未知双方、不能点战报和不触发报名。输入 `d6c1d380938fe5b3` 下 Cups 和 CityCupRegistration 指向同一个检查，均通过，按一套计。

## 1 月 1 日　从日历看世界赛

在月历选择世界赛，按组查看名次、积分和晋级对阵。点排名行或淘汰赛两侧的队名，可查战队与选手，再回到原组。历史比赛保留当届比分，点击链接看到的是现在的阵容。未抽签时显示待定，查看不会提前抽签或重新结算冠军。

原版 UICalenderDay 有杯赛入口。本层世界赛双栏和跨年回看是扩展，复用 UICupOverView 的赛事图，UICupRoundRobinTeamItem、RecordItem 的队徽和记录以及 UICenter 的日期箭头。

- e7540d1f，输入 5dfafdfca610f952。2207 ProbeQA 的 MobaDraw、FpsDraw、MobaWorldKeep、FpsWorldKeep 各验简中与英文 1280×720、1920×1080，16 段、884 次指针、452 图。查找 WorldCalendar、WorldCalendarFinals、WorldCalendarGroupB、WorldCalendarMidseason、CalendarRankClub 与 CalendarPlayoffClub。
- Ledger 的 PromotedSummer2017 重开到 2018，回看 2017 的十队、三场及决赛七战，切到 B 组。[474 项校验](unity6-world-calendar-rows.sha256)。此项在 22:06 普通包之后。

## 1 月 1 日　名次奖励与赛事图

原 UICupOverView 的 Top、评级条和 Bottom/Rank1–3 只列有奖名次。迁移版的积分分档、赞助另计、待领取和已入账提示属扩展。现在从总览或赛程查看名次，赛事图、等级、星级与总览一致。每档单列名次、奖金和积分，数字由当届目录提供，玩家已得的档位另作标记。没有奖金的档位保留金额和积分，隐藏奖杯。

- 1e968c04，[2157 ProbeQA 和报名复核](unity6-cup-prize-bands.sha256)。输入 c271c834d4fd22e5，MobaDraw、FpsDraw 简英 1280×720、1920×1080，共 8 段、616 次指针、328 张图。Glory Cup 第 3–4 名都为零，切到上海站同一行显示有奖金的铜杯，返回原组别和赛程时不遗留奖励卡。2152 的初稿零奖金有铜杯，2155 的脚本在首帧就点到了尚未布局的按钮。最后一轮还保存切换前的总览。
- Ledger 的 CityCupRegistration 用 e28b6013feacc9f1，覆盖换赛、报名、待领取和已到账，早于隐藏零奖金奖杯的显示修订。

## 1 月 1 日　从参赛签表查球队

`36c13102`。原 UICupOverViewTeamItem.Show 调 UIClubIcon.ShowIcon，在队名处写入 ai_club 链接。UICup.prefab:50019 的 11462998 引用 11443338，186712 上启用可接收射线的 UITMPTextSelector。选择后 UITMPTextSelector.cs:127 传球队编号，UITeam.cs:58 和 UITeamHome.cs:152–166、262 读当前队员和当前联赛。

- 签表的本队和对手队名都能进球队，点球员看资料。关闭回原届和滚动位置，右列保留赛程入口。未定名额没有队伍链接。往届比赛仍按当时的参赛名单显示，点开另标查看日期和当前战队。
- [310 条证据](unity6-cup-entrant-clubs.sha256)。16:08 Win64 输入 `0c8c5ef0a4fb677f`，FpsDraw / MobaDraw 中英双尺寸 8 段、520 次指针、296 图。另用相同界面与检查脚本和更新后的编辑器用例 `f033b50d7b94b900` 跑 CityCupRegistration 通过。FPS 1004 游轮挑战赛逐年开办，见 CfgCompetition.lua.txt:3232。验证跨年重开后从往届查当前队伍，本届报名、签表与两届冠军。
- 首轮快进跳过 12 月 27 日五名首发到期，账本校验拒绝该样本。正常日历会限制首发不足时推进。现按正常流程从 22 日起签五位替补，核对离队消息、接班和读回。保留原有工资校验。

## 1 月 1 日　月初电脑队报名和递补

`023af348`。按原发行 GameManager._simCup=1、EMGame.cs:1618–1667、EMClub.cs:604–665、EMCompetition.cs:2154–2196，月初倒序生成邀请，同级且当月没有入杯的电脑队有 10% 概率选杯。移出首组第一队，把递补队放到组尾。保留已开赛签表，洲际迟报只占预留末位。旧档生成过的签表不重抽，世界赛资格和仅有世界赛的月份不变。月初抽取使用独立随机流，原版全局随机序列没有做逐位对齐。

[15:16 记录](unity6-monthly-cup-draw.sha256)，输入 `976ce9fdec17db4e`。两项目 Draw 各中英双尺寸、Advance 各两组，共 12 段 504 次指针、280 图。CupMail、CityCupRegistration、FixedJanuaryCups、SmallGroupPlayoffs 和 SummerCups 五组编辑器通过。二月种子 1729 检查递补唯一性、重载、错池拒绝及保留资格。此处未逐届实打全部 FPS 杯。

## 1 月 1 日　首页奖杯打开冠军之路

原 UIGameMain:106、148 的 Cup 按钮在 game_main.prefab:6381 仍存在。恢复该入口和 UIChampionshipJourney 三列卡片，支持全部、城市、地区、洲际、世界五种筛选。从赛事进入赛程再返回，保留筛选和位置。历届最佳、最近名次与最佳名次出现次数按届次汇总。淘汰赛半决赛出局按原展示并列，奖励和账簿仍用实际名次。

- `0c838e0a`，`d8eece4a565aa86e`。Review-01-1307 的 MobaDraw、FpsDraw 双语双尺寸八段，以及 CupPlacement、CupEditions 两个编辑器验证通过。包含跨届青年赛双冠和第三、四名的差异。[第一轮清单](unity6-cup-journey.sha256)。复查截图发现英文标题只显示 Championship，首轮没有覆盖标题实际生成字数。
- `27a90d52`，`c8864b071c8823f3`。标题底图随文字扩展，补足 Intercontinental 的间距，长赛事名在卡片内适配。逐行检查双项目 78 项名称、标题、筛选和底图。Review-01-1323 八段全过，复查 720p 的 Journey、JourneyWorld，标题已完整。[416 次指针、240 图](unity6-cup-journey-full-title.sha256)。

2026-12-29，源码 `4820571`。[文件哈希](unity6-cup-schedule.sha256) 相对 `Program/ESCUnity6/Builds/Session-20261226`。原图、比赛中间存档和日志只留在本机。

## UI09 和 A11

从原工程 UICup 提取 Schedule 和赛事星级，转换入口为 `Migration/Validation/convert_club_panels.py --cup-schedule`。原版实机参照在 NativeUI/Test/ChineseCupPageB 中的 2、23、31、11 号赛事总览与赛程。赛制、赛期、资格和星级取自实际赛事。分组页上方显示排名，下方展示对局，成绩按胜场计分。抽签前保留待定位置。按队名查该队比赛，保留全部赛程、奖励入口和 FPS 已赛战报。

淘汰赛沿原版节点绘制。青训资格赛四场胜者要重新抽签，单列晋级队，半决赛另页。其余按实际轮次、赛制、日期和晋级记录展示。上海杯可切分组及淘汰赛预览，伦敦赛事覆盖完整名次与赛程回退。测试含受控日期和推进，未用这些截图证明玩家完成整季。

## 原版页签

原始 UICenter 多处停用了页签背景射线。恢复点击区，负间距的重叠部分按相邻按钮平分，标题和装饰不拦截。赞助连续切换四页共 14 次后按来源返回，核对资金及合同没有误变。两侧取点也验证射线命中，覆盖自由市场和队内页。

## 实测范围

- 编辑器分步验证包括城市杯报名和上海杯。构建前两次检查使用各自快照，时间见清单。未把它们当作最终同版全回归。
- 15:19 隔离 Win64 输入 `0d0100e70b00f40e`，Review-29-1519 共 18 次启动、477 次指针操作、335 张画面。MobaDraw、FpsDraw、SponsorTabs 各覆盖中英文 1280×720 和 1920×1080。另测 FPS 转会、MOBA 队内、两种系列赛各两个起点。
- MOBA 杯赛 BO3 与世界赛 BO5 取自编辑器比赛进度。两条路径分别从赛前及打完首局的存档启动，走战术、设置、自动补齐、实战加速、暂停与恢复、结算、MVP 和回放。第二个起点另查前后局战报。手选路径单列后续记录。
- 此次未覆盖世界赛详情图、全部杯赛与每种分辨率。继续保留 UI09 局部状态。

## 世界赛原版详情与显示纠正

2026-12-29 15:43。943ffa9 的世界赛文件与 15:39 构建逐项核对。见[原图和运行记录哈希](unity6-world-draw.sha256)。15:43 增加半决赛签位验证和英文标题修订。

- 原版 NativeUI/Test/ChineseWorldCupId37XCupId38X 的 Overview37、Overview38、Schedule37、Schedule38 是资格确定前的参照。恢复概况、标志、三项星级、实际奖金、资格日期和参赛队。日历保留历届年份和排名选择，经“赛事详情”进入原版页。邀请信、赛事新闻、两项目赛前直接打开对应年份。
- 日历切全球总冠军赛，资格确定前显示 16 个待定席位。切至 D 组，4 队双循环共 12 场，淘汰图 7 场。MOBA 淘汰赛 BO5，FPS 为 BO3。赛程预览根据阶段配置列出日期，无须先抽签。
- 真实旧档 2018 年 6 月 1 日的邀请信打开季中冠军赛，已确认 10 队。点队名列 9 场，全组 45 场，淘汰图 3 场。检查窗口尺寸、居中、四边未出屏，关闭回到原邀请信，继续查奖金和账目。半决赛首局结束时，另一场的胜者进入决赛位，本队仍在原签位，0–1 未判淘汰。关闭后可继续比赛。
- Review-29-1539 对应 a9dc5c5e6de40490，3 次启动、104 次点击、65 张图。Review-29-1543 对应 0709729e835e40b7，18 次启动、543 次点击、350 张图。后者含双语双尺寸世界赛邮件及 MOBA、FPS 日历，另有 BO3、BO5 各自赛前和第二局起点。编辑器 Cups、WorldCup2018 分别验证赛前入口与跨季规则，后者早于图形修复。
- 画面仍使用 Unity 6 字体和有色遮罩。UI09 保留局部状态，世界赛新闻入口和所有往届组合未逐一录屏。

## 12 月 31 日　新闻、分组和淘汰赛战报

- 从 MOBA 季中冠军赛的官方开赛公告、秘书提醒进入当届赛事。10 支入围队、45 场小组赛，只有本队已打的 9 场有战报。半决赛 2 比 2 回看第四局和第三局，依次返回淘汰树和原信，决胜局仍待赛。两封信的正文提亮，详情窗口遮暗底层，减少赛前页签干扰。
- 赛事列表、分组对阵及淘汰树均可打开本队已经打完的 MOBA 单局。点金色比分看战报，可用录像随战报打开。赛前和邮件只读，不触发继续比赛。检查 BO3、BO5 的实际首局完成、打开战报、重看录像、退到原签位再回赛前。保留 FPS 的战报、分图和比分单位。没有战报的签位仍可查战队赛程。
- 取回 UICupSchedule 的 Tips 图标，移到标题栏避开奖励按钮。悬停用原 UIHint 显示当届实际规则，包括青训杯按评分重排和世界赛晋级名额。简英两档检查图标射线、提示字符完整性和退出。原版用下拉框切换阶段和分组，新增金色提示、奖励、战报及返回路径。遮罩深浅、部分字体、资格状态与说明文字按迁移版呈现。原版欧元与本轮美元的金额不能直接比较。

### 证据范围

- 以 Builds/Session-20261226 为根。[原版和 Win64 对照](unity6-cup-draw-pair.sha256)收录 NativeUI/Test 下 Chinese 或 English 开头的 CupDraw31、FpsLabDraw31，1080p 追加 1080。原版隔离队伍六项赛事各看两页，MOBA 的 7、18、23、37、38、501 号，FPS 对应加 1000。双语双尺寸共 96 图。对应 31-0335 的 MobaDraw、FpsDraw 各四段，328 次点击、224 图。示例为 Overview23 对 MobaDrawOverview、Schedule1038 对 FpsDrawWorldPools。
- [新闻及战报](unity6-cup-report-links.sha256)的 Review-31-0335 使用 ba0bda1bf19a83cf。MobaWorldNews、MobaCupReports 各四段，加 FpsDraw 英文 720p、FpsCupDecider 简中 1080p、MobaWorld 英文 1080p 和 MobaCup 简中 720p，共 12 段 311 次指针输入 220 图。其中一段 FpsDraw 与上一清单重叠。两表合计 19 段，不重复计数。
- Review-31-0328 使用 0efbbe09354db8b7，修订提示与明暗前的四段 158 次点击 114 图，以及 Cups、CupMail 编辑器专项。原版隔离副本仅取本地界面，联网统计组件未提供。未穷举历史赛季、存档中缺失的录像或全部赛制组合。
