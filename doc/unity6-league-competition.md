# 联赛详情与常规赛个人榜

## 1 月 2 日　08:23 小窗口的联赛总结

UI159、UI163 普通版复查。相同六月档下[点轨道下行](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s06.jpg)到[榜单](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s07.jpg)，再从滑块[拖回页首](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s08.jpg)，从滑块左缘[拖到底](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s09.jpg)，点上方[返回页首](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s11.jpg)。实际窗口内容区约 854×480。记录见 [桌面核对](unity6-jan02-desktop-0823.sha256)。

## 1 月 2 日　联赛邮件点击翻页

UI163，`b9883edc`。小窗中拖动结果不稳定，原 Scrollbar 的轨道图形默认禁用。保留图像宽度和颜色，只启用透明的点击区域，拖动和滚轮继续沿用原控件。鼠标点滑块下方[向下翻页](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0814/Standalone/Screens/MobaTableEndDigestPageDown-zh-1280x720.png)，点上方[返回页首](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0814/Standalone/Screens/MobaTableEndDigestPageUp-en-1920x1080.png)。这项扩展供小窗用户使用，没有改原版通用邮件。

[08:14 校验](unity6-league-mail-track-clicks.sha256)含 9 段、481 次指针、221 图。逐方向在滑块外按下并松开，验证最多两次可走完此信、读信对象和余额不变。含两项目财务和赞助兼容检查。普通版鼠标实测另记。

## 1 月 2 日　赛季总结小窗口拖动

UI159，`d8cbce5c`。07:45 的 854×480 客户区用滚轮能读完，滑块只有约 3.6 像素，三次拖动未使榜单滚动。仅在联赛信件克隆原 UIEmail 的滑块，保留 8 单位图像宽度和原有滚轮步幅，把可抓取区域扩至 24 单位。对齐 Scrollbar 实际使用的 handleRect，避免只改射线范围使起点跳动。

[07:54 校验](unity6-league-mail-scroll-grip.sha256)含 6 段、284 次指针、142 图。MobaTableEnd 四组组合分别验证滚轮一步，从左右两侧超出图像 5 单位处射线按下，四步拖动至[报告底部](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0754/Standalone/Screens/MobaTableEndDigestReport-zh-1280x720.png)和回顶。另验两项目活动信。

## 1 月 2 日　赛季总结的队名、获奖人和正文滚动

UI152。原 UIEmailContentSeasonResult、UIClubIcon 和 UITeamMemberHead 分别填表及提供队名、人名链接。修复 `3698f000` 将 902 信中晋降级名次、两名赛季之星和最佳五人挂回可见的文字，跳过同名的禁用 Text。显示获奖当时的姓名、头像，按成员编号查在籍、对手或已有离队记录。缺个人统计时不造头像和获奖人。

- [06:53 清单](unity6-season-digest-player-links.sha256) 5 段、240 次指针、98 图。区分受控名次和有实际选手数据的赛季。后者 22 轮、种子 17729/38467，重载后检查[晋级队](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0653/Standalone/Screens/MobaTableEndDigestPromotedTeam-zh-1280x720.png)及 7 个姓名入口，含仅让两个显示昵称临时相同的情形。按编号核实[选手资料](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0653/Standalone/Screens/MobaTableEndDigestPlayer-zh-1280x720.png)。关闭后保留原信、位置、已读和余额。此处没有为退役者另造赛季。FPS 另测其原有战队结果。
- `6cc3ddf2`，[06:59 术语核验](unity6-season-digest-terms.sha256) 6 段、257 次指针、113 图。[简中](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0659/Standalone/Screens/MobaTableEndDigestAwards-zh-1280x720.png)和[英文](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0659/Standalone/Screens/MobaTableEndDigestAwards-en-1920x1080.png)区分场均击杀、助攻与赛季评分。见 [L248](unity6-localization-review.md)。
- `635c1b16`，普通版 07:01 的邮件能点人，但实际滚轮每格只走 1，脚本定位名单绕开了这一点。原版 UIEmail 的 Scroll View Content 为 50，且有独立的右侧滑块。联赛战报、赛季总结和战队赛季结果共用该正文，现沿用原参数和原滑块，视口留白也可滚动。欢迎信独立。[07:14 校验](unity6-league-mail-scroll.sha256) 8 段、308 次指针、129 图，空白位置射线命中后派发滚动事件，核实移量 50，再用滑块到[报告底部](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0714/Standalone/Screens/MobaTableEndDigestReport-zh-1280x720.png)和页首。另经 Editor 读档和邮件自动确认、关闭、过期复验。

## 1 月 1 日　UI127 个人榜查选手

`ece1335c`，[原版与 Win64 实屏](unity6-league-stat-profiles.sha256)，输入 `3df33e8cb55ef028`。对照原版 UICompetitionDetail 的 Home/StatItem 和 UICompetitionStatItem。前五行恢复交替底色，按当前本队成员 ID 高亮。评分、击杀、助攻、死亡前三的数字用原配色，分类卡和榜单首名保持一致。

个人榜前 15 行原件没有绑定底色。本队高亮和整行点开选手是迁移版扩展。保留历史成绩和当时队徽，点开后按 ID 显示现队及球探可见资料。无现役记录则提示，关闭后保留分类与位置。右侧原本停用的球队统计与奖项没有强行打开。

MOBA、FPS 各跑四种语言和分辨率组合，另各跑两种赛季末组合。简中、英文 1280×720 与 1920×1080 共 12 段、754 次指针、478 张图。验证切换四类、从助攻榜末行查对手、返回原榜单、联赛级别及结算。另附原版同布局的 8 张图。实测点击样本为对手，未据此认定所有转会历史和离队情况均已手测。

## 1 月 1 日　联赛排名和对阵中的战队名

[UI92–96 操作与实屏](unity6-club-links.md)。从排名、签表、月历、赛前和多种邮件查队伍，历史记录仍显示当时比分，阵容按当前日期查询。

## 1 月 1 日　开档和跨季专项

[15:22 同源六项](unity6-jan01-seasons.sha256) `cdcefc10`，输入 `42ce42618d154567`。以下为隔离 Unity 验证及逐年报表。普通版桌面实玩另列。

- MOBA 高级开档按中、韩、德、美、澳五个起点，各测甲级与顶级双向变化，首战、二月杯赛、七月读回。欧洲顶级另验世界赛资格、第一轮和读回。FPS 中、德、美、沙特各两个级别，共八个原队，首战、七月与读回。
- FiveYear 对 2017–2021 两项目各出五行，逐年检查期初加收入减费用等于期末。MOBA 280 场、FPS 274 场，两项各有 1,100 场电脑队比赛和 4 次联赛变化，期末为 7,669,220 和 7,651,163。RetireEnd 另验 FPS 赛季末退役、空位。
- Career2024 从旧节点完成 44 场原生常规 BO1，748 场电脑常规赛，五月与十一月季后赛、两张世界赛资格表，进入 2025 年 1 月。以上没有覆盖每个海外旧档连续五年的组合，也不代表逐个档位的 Win64 验证。

## 1 月 1 日　赛季总结信回看历史联赛

`b67c9546`、`f7b5a4ca`。原 UIEmailContentSeasonResult.cs:120 以 EMSeasonId 生成联赛链接，Content_ThisSeasonResult.prefab 的 UITMPTextSelector 承接点击。MOBA 902 信保留最终榜快览，可进入原联赛的总览、赛程、统计与规则，再回原信。903 领奖不变。

核联赛标识、信件前一天、所属赛季、完赛和名次。春季升入 221 后 7 月 1 日仍回 231；夏季降级按原 30 天信期处理。拒绝同级异区和空榜，旧赛季统计不掺当前阵容。SeasonDigest 隔离编辑器 `08dfa4f41110f8d1` 通过。实测长队名 North River Athletics。

Review-01-1356 输入 `a3279832000e7dd4`，MobaTableEnd 四段过，后续 SettingsApply 因上一步留英文而失败。1359 逐文件复用相同测试包，联赛四段以简中结束，设置应用与重启先英后中。8 段全过，172 次指针、80 图，见 DigestOverview、Schedule、Stats、Rules、Return。[含首轮设置失败的清单](unity6-season-mail-table.sha256)。

## 2027 年 1 月 1 日 联赛冠军直升的情绪影响

`c676d0cf`。按 EMCompetition 922–939 和 EMTeamMemberEmotion 268、330、581，联赛冠军直升一级才对首发和替补逐个判定 20% 兴奋，正常 7 天，观望 3 天，有未解决不满则阻断。独立判定不占比赛随机数。关闭 903 结果信不影响生效，同日读档不再判定，旧档缺失值按无效果处理。

Review-01-1210 的 Career 输入 `170cd0d943fc0e5f`。双项目 TableWinter 验冠军、首发和第六人、关闭邮件后重读、观望和不满、第 6/7 天。TableEnd 验亚军经附加赛晋升不触发。简中 1080p、英文 720p 共 8 段，180 次指针、80 图。个人情绪及期限以运行断言为据，画面为联赛等操作页。[92 项校验](unity6-promotion-mood.sha256)，路径相对 `Program/ESCUnity6/Builds/Session-20261226`。

12 月 29 日，A10、UI38、L063。[18:08 版](unity6-dec29-preview.md) · [111 项校验清单](unity6-dec29-1808.sha256)。路径相对 Program/ESCUnity6/Builds。

## 日历里的四个页签

从日历点积分榜。概览可以浏览前后轮、选对阵、打开战报或备战，也可以从右侧任一前五名卡片进入对应个人榜。赛程页支持按轮次选择，统计页可以切换评分、击杀、助攻和死亡榜。关于页按所在赛区展示赛期、轮次、赛制、奖金和升降级说明。点日历回原日期。

- 以原版简中 MOBA 720p、英文 FPS 1080p 的 LeagueHome、LeagueSchedule、LeagueStats、LeagueAbout 为参照。convert_club_panels.py --league 从已校验的 UICompetitionDetail 导入 360 个节点。复用原版赛事主页、对阵、页签、轮次菜单、个人榜、奖项与文字区域。保留战报、备战、覆盖统计和日历快捷操作。
- 个人榜按日期汇总本届联赛常规赛的 AI 和玩家记录。MOBA 读逐局结果，FPS 读 AI 统计和玩家计分卡。按原版 EMSeason.TeamMemberStatsData 累加后计算（击杀＋助攻）÷（死亡＋1），四榜均按数值降序。保留赛季结算自身的 MVP 公式。只存比分的旧记录不推算个人数据，显示缺失提醒。友谊赛、杯赛不进联赛榜。
- 原版未开放的战队统计和关于页空白组件不补造数据。积分按胜 3、平 1、负 0，原说明误写的负场分值已订正。跨赛区切换、超长自定义队名和全部附加赛版面尚未逐屏对照。

## 复验

- Review-29-1804 与 18:08 常规包同源 d3005ae90a69e155。MobaTable、FpsTable，简英各 720p 和 1080p，共 8 次进程、120 次实点、80 张图。各组从日历进入，切换轮次，实际打开下拉框、点回第一轮，查看个人四榜和关于，核对返回及浏览未改比赛记录。早期能看到列表却点不到轮次的构建未计入。
- 较早的 Main 148bcfc87e551d0e 复验 CityCupRegistration，ProbeQA af3a3f80284502c3 复验 Potential。Teams a8001289ba96664e 通过升降级日历和升班后 2018 春季，含 22 场实际 BO1、374 场 AI、三季读盘。以上分别列输入，不能代替发包版本的整批回归。

## 18:37 跨季回归

[日志和输入清单](unity6-league-spring-summer.sha256)相对 Builds/Session-20261226。ProbeQA 的 MobaSeason 从 17:59 跑到 18:37，输入 67fdb7348c900b05。独立重算了零记录、首轮六场共 60 条出场记录的四项前五名，友谊赛不影响联赛榜。2018 春夏各 22 场原生 BO1、374 场 AI，5 月 29 日与 11 月 26 日结算及三季、四季读盘通过。附加赛另验分区 231 与 221，得到 7 月分区 231 的两个分支。此轮起于下拉菜单最后一次命中修正之前。

## 12 月 31 日 · 晋级赛与保级赛

[708 项证据校验表](unity6-league-phases.sha256) · 实现 `a6e99286`，输入 `61f52fcedd6ea97b`。12 月 29 日的跨赛区切换疑问已核对，原 `UICompetitionDetail.Open` 只在调试模式开放选择器，普通模式隐藏。

- 原 `UICompetitionSchedule` 在常规赛外，按 promotionGame、relegationGame 展示适用阶段，晋级赛取高一级的保级赛。隔离原版 5 组、32 图，含中文 MOBA 和英文 FPS。直接用中级创建原版初始阵容时在 `UITeamInit.RandomTeamMember` 越界，保留失败记录。改用正常初始队伍，再按明确的赛季编号打开上级联赛，核对菜单和开季待定对阵。没有启用调试选择器。
- 迁移前只能看玩家参与的那一场附加赛。现在低级有晋级、高级有保级、中间级别两者都有。在上级赛历原日期显示双方级别、名次、问号队徽。名额确定后用实际队伍，已赛时取已有赛果。沿用 24 小时时间、未开赛显示短横线，保留概览的赛季标题及返回日历等入口。赛程、统计、关于显示原联赛缩写。中文名次用“第 11 名”一类表达，不混排英文序数。
- `convert_club_panels.py --league` 将原图集的 question 绑定到赛程模板队徽，未新增替代图。首次 `Review-31-0614` 菜单交互通过，目检发现原问号有黑底、页签标题用联赛缩写，修复后 `Review-31-0618` 重新验证。两批各 8 段、472 次指针、320 图。最终简英 × 720p、1080p × 两项目，逐一进入 3 个级别，检查阶段下拉、前后切回、四榜和关于，24 个开局样本浏览前后的积分记录一致。
- PromotionCalendar 分别通过 `87c7d43e4192a503` 和最终输入。联赛 231 直接晋级时，读已结算的 AI 对阵及赛前日期，进入页面不会预先模拟。另一档打完 5 月 31 日玩家 BO1 再读盘。联赛 221 另核 11 月 28 日两条晋级与保级赛，比较两边所属联赛、名次、实际对手、赛果和次年存档。赛季末场景为 MOBA 编辑器验证，Win64 本轮从首轮查看，未覆盖所有赛区、超长自定义名和赛季末实机画面。

## 12 月 31 日，退役空位和夏季升降级

- `17d2241c` 恢复测试中候选人资料的读取，使用现有 Candidate.Player 属性。Ledger 输入 `beee227abd87ecdb`，Retirement、RetireEnd 编辑器通过。[校验](unity6-winter-vacancy.sha256)相对本机 Program/ESCUnity6/Builds/Session-20261226。
- 开局退役样本、再生青年与重载，以及无替补时的首发空缺。退役后保留原四人及注册顺序，读回四人时仍可签自由选手，补满后重载保留五人。另核对 FPS 夏季 22 场玩家赛、110 场 AI 赛和升降级附加赛。只覆盖这些受控赛季与编辑器流程，未据此认定全赛区和全部历史存档通过。

## 12 月 31 日，常规赛亚军的五月附加赛

- `533bc616`。原版 UICompetitionDetail.Show 中的跨联赛选择仅在 _debugMode 时显示，普通经理仍按所在联赛查看。保留原榜单和末轮赛程，扩充排行榜中队名的竖向空间，长名允许换行，队名中的符号按原文显示。保留原排名与积分。
- Review-31-1059，Ledger 输入 `78a86ca41916d3c0`，MobaTableEnd 和 FpsTableEnd 简英各 720p、1080p。8 段、92 次指针、48 图。[59 项校验记录](unity6-league-finish.sha256)相对本机 Program/ESCUnity6/Builds/Session-20261226。中文使用“星河远征电子竞技俱乐部”，英文 North River Athletics。
- AI 赛果正常模拟，玩家仅在该测试控制常规赛胜负至第二名。Automatic、Calendar、Overview、LastRound、Schedule、Promotion 分别核赛末自动打开、返回并再进榜单、末轮切换和附加赛。实队出现在原位置，升入方在右，附加赛前不显示虚假比分。退出后待打比赛和排名不变。首轮 Review-31-1056 误将已经打开的榜单关闭，进入无效按钮检查后终止，未计通过。
- 这八组覆盖五月晋级实屏，冬季保级赛仍只有编辑器验收。其他联赛名称、个人榜长昵称并未穷举。

## 12 月 31 日 11:12　从春季直升到冬季保级

- MobaTableWinter 和 FpsTableWinter 各跑简英、720p 和 1080p。8 段、92 次指针、48 图。[59 项校验记录](unity6-league-winter.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。
- AI 正常模拟，仅控制己方胜负。春季夺冠直接晋级，续约到期选手，跨季读回，夏季到第 11 名。从自动打开的榜单回日历再进入，检查末轮、赛程和保级赛阶段。11 月 28 日待打对阵中上级队伍在左，挑战者在右，无虚构比分。退出后核对名次和待打对阵均未改变。
- 补齐前条的 11 月实屏。原版 UICompetitionDetail 的跨联赛选择只在调试状态提供。此处未把调试入口加入正式菜单，未验证保级赛打完后的实屏和原版同状态对照。

## 12 月 31 日 12:08　附加赛赛后和 FPS 地图胜场

- `d0e293ea` 在概览区分晋级成功、未能晋级、保级成功和降级。只有当前日期已到比赛日且已经结算时才显示结果。待打保留短横线。概览总是本队在前，原版赛程是上级队在左。下赛季归属按已结算的结果读回，关闭和再打开都不重赛。
- 原版 `UICompetitionScheduleItem` 取对局的胜场。隔离原版 MOBA 与 FPS 各以简中、英文 720p、1080p 完成对照。每组用逐轮接口模拟上下两级各 132 场常规赛，5 月 31 日由原版 SimMatch 结算同一场升降级赛，再从两张阶段表核对双方、队徽、排名、时间和比分。8 组都为 1 比 0。上级赛程用隔离参照程序打开，普通菜单中没有增加调试联赛入口。未以原版初始队伍的名次作为本队获胜的依据。[原版 8 组及脚本](unity6-league-outcome-original.sha256)。首次使用无轮次接口取得空列表、另一次未写完最后一张图，均未计入。原版离线副本未加载 Mixpanel，不作为在线功能测试。
- 迁移版 [改前 31-1145](unity6-league-outcomes.sha256) 的 FPS 本队单图显示回合数 16 比 9 或 9 比 16，AI 同表为地图胜场。`0a30162e` 将联赛概览、赛程和附加赛统一为地图胜场，适用于单图和多图。单图日历详情继续用回合数，未改变战斗、个人统计或存档。MOBA 仍按单局胜场计算。
- [改后 31-1159](unity6-league-map-scores.sha256) 输入 `40251d0b3cd01866`。改前和改后各 16 段、360 次指针、160 张 Win64 图，独立计数。简中与英文各 1280×720、1920×1080，MOBA 和 FPS 均从春季亚军或冬季第 11 名进入待赛页。各自从同一份待赛数据分支获胜和失利，保存再读，核末轮胜场、结果字样、左右方向、次季联赛和不可重赛。控制本队胜负，AI 正常模拟。实测均为单局或单图，并未覆盖附加赛多图打到一半。清单路径相对 Program/ESCUnity6/Builds/Session-20261226。
- 先前有关保级结果和晋级赛后画面待查的记录由本条更新。概览中当天备战和本队战报的实际点击另计。

## 12 月 31 日 12:41　联赛标题、规则和战报入口

从日历的积分榜进入 UICompetitionDetail。源码 9791f3bc，输入 5a6da89e918bc490。以下路径相对 Program/ESCUnity6/Builds/Session-20261226。三次功能测试各用独立版本，不相加当作同包验收。

- [原版 8 组](unity6-league-desk-original.sha256)。NativeUI/Test/ 下 Chinese 或 English，加 LeagueDesk31 或 FpsLabLeagueDesk31，1080p 再加 1080。核 LeagueHome、LeagueSchedule、LeagueStats、LeagueAbout。Win64 对照 Review-31-1230/Standalone/Screens/ 下 MobaTable 或 FpsTable 加 Overview、Schedule、Rating、Rules，再加语言与尺寸。例如 EnglishFpsLabLeagueDesk311080/LeagueAbout.png 对照 FpsTableRules-en-1920x1080.png。
- [受控赛果](unity6-league-actions.sha256)。Review-31-1211 输入 a4ecd48845d60711，8 段、532 次指针、344 图。验证备战、缺个人数据时的提示和回程。没有给只有比分的场次伪造名单。
- [实际首轮](unity6-league-reports.sha256)。Review-31-1226 输入 fe8f26d579d6d39b，8 段、532 次指针、344 图。先实际进入赛前，再在独立测试档模拟首轮，保存读回后从概览进入战报。按真实对局核双方十名首发。FPS 战报在主页画布外，名字使用 TextMeshPro。9d1ab4a3 修正检查的父级和文本组件。
- [规则和附加赛](unity6-league-rules.sha256)。Review-31-1230 共 10 段、577 次指针、364 图。含上述首轮交互，简中和英文各 1280×720、1920×1080，两项目都查三个级别的四个页签、切轮、选阶段、四项个人榜、未赛轮次无战报、退出。另验英文 FPS 720p 和简中 MOBA 1080p 的冬季保级胜负分支。CityCupRegistration、FpsCalendar、PromotedSpring2018 通过。相关年度校验从原版排名标题节点取赛季，未逐年重跑。
- 目检四页及 MiddleRules、TopRules、EnteredPregame、OpenedReport。页首统一保留联赛缩写，排名标题独立显示。转会日期取自当年市场窗口，升降级名次和附加赛日期取自赛程。两档未见文字切掉或主要控件相互遮挡。保留迁移版的背景虚化、日历及世界赛快捷入口和备战按钮。原版开局与迁移版已赛轮次的数据不做像素比较。调试专属的跨联赛下拉、多图附加赛进行中和任意自定义长名未纳入本入口结论。
