# 第一章训练方案、票选和深夜酒吧

## 1 月 1 日　背包里的城市报名凭证

`946e2897`。按原 Goods_MMP_P_01 至 03、CareerUI2/icon_The props 和发行版 strings.pot 5849–5877，背包的道具页列出尚未查榜的报名表，逐月可看。无票时隐藏详情。重新开档、跨月仍保留，查榜后只回收当月一张，旧档沿用原导入的月份位图。第一章早于 6 月 28 日结束，六月只覆盖凭证显示。原六月编号差异见 L209。

[Review-01-1449](unity6-career-registration-slips.sha256) 与 14:50 普通包同输入 `b933d0f242fd1dbf`。BallotRegistered、BallotEligible、AprilWin 双语双尺寸，BallotClosed、CityVote、FoodPressure 各两段及 AprilLoss、BallotLoss 各一段。20 段、462 次指针、172 图。另核 125 组内存状态及 6 个简英名称，未拿内存检查代替章节实战。

## 2027-01-01　六处导师与四至六月的课程

按发行版 3483620 的 career_data 和原对白核过 33 课、39 份方案，重提取后与 mentor-plans.json 逐项一致。训练室赵峰有独立的开场、选择、成功、门槛和重访对白。其他导师说明职业、技巧种类和当前进度。书店第二课同时要求两个职业时，先提示不足的技巧格。通用技巧按职业分别占格，双职业英雄的专用技巧仍可同时满足两个职业。

| 原版同场景 | 迁移版入口与样本 | 原版对应领取编号 |
| --- | --- | --- |
| CoachMay | 训练室，506 的 Coach、Topics、CoachPlan 和 CoachReward，502 另试条件不足 | 40201 |
| NetJuneStageTwo | 网吧，606 第二课 | 20108 |
| BookAprilStageTwo | 书店，414 第二课，同时领取两份 | 20202、20602 |
| GymJune | 健身房，615 第一课 | 20307 |
| MovieApril | 电影院，416 第一课 | 20401 |
| GrillMayStageTwo | 夜宵摊，507 第二课 | 20505 |

- 原版 [24 组、180 张](unity6-mentor-original-jan01.sha256) 位于 `NativeUI/Test/{Chinese,English}Mentor<场景>01D[1080]/{Place,Choice0,Back}.png`，按启动后实际语言和领取编号复核。两端名称条、地点图、人物、选择框、关键词和通过后的对白可对照。迁移版选项出现时隐藏继续箭头，门槛下补当前进度。原版探针只作画面和到账参照。
- Win64-Test 输入 `39d307dff721ae77`，[68 段、1676 次指针、1032 张图](unity6-mentor-tour.sha256)。证据根为 `Program/ESCUnity6/Builds/Session-20261226/`，`Review-01-{0035,0036,0038,0039}/Standalone/Screens/MentorTour<月><两位场景>*.png` 依次为英文 720、简中 720、英文 1080、简中 1080，实际分辨率 1280×720 和 1920×1080。每月网吧样本先走训练室。条件不足、拒绝、领取、成对回执、再访问及读档分别检查，领取不消耗午间，重访不重领。文字按实际可见长度检查。514 通过关系等级 4 的第六格满足门槛。
- 0031、0032 发现测试样本值类型未回写，0033 发现四月预领方案会跳课。修正样本后从头重走，前批不计。各月独立准备达标样本，未以此代替单档从第一天养成。训练计划的选用与结算另见[训练商人和晨练](unity6-training-merchant.md)。

2026-12-29 11:08。10:38 阶段包之后的开发版本。对应 A02、A08、A17、UI57–59、L044–045。

## 玩家可操作的变化

- 午间在训练室、网吧、烧烤摊、闲适书馆、花花健身馆、星光电影院找相应导师。根据发行版 4 至 6 月的 33 组条件，可领 39 份方案。保留技巧的星级、类型、英雄定位，坦克与辅助按原条件判断并成对授予。晨训列出实际可选项，扣减相应品格，计入压力。
- 原版人物卡复用于商人、场所、导师、活动和其他访客。深夜酒吧区分酒保、神秘人和限日期的推广。每次消费 250G，压力最多减 90，随机一项品格最多加 3。谢绝后仍在现场，消费后切换到次日。
- 城市赛场可消耗午间时间报名。每月 28 日至月底查询。四、五、六月分别要求 2,000、5,000、10,000 粉丝，达标后有 35% 机会获得 3,000G。原版已有的 90001 至 90003 报名凭证可带入，查询结果落盘。当前章节结束早于六月查榜。
- 旧档保留玩家五项品格、已领方案和报名凭证。修正旧档跨到首次晨训时，初期剧情的奖励条件阻断训练结算的问题。原始存档只读。修订清单见[语言与逻辑差异](unity6-localization-review.md)。

## 验收范围

证据根为 `Program/ESCUnity6/Builds/Session-20261226/`。按[236 项校验表](unity6-city-activities.sha256)验证相对路径。原始日志、存档和图片留在本机隔离目录。

| 输入与环境 | 复现与结果 |
| --- | --- |
| 原版独立副本 | `NativeUI/Test/*ContactUI*/` 各 13 张实屏，简英 720p、1080p 与额外的周一对照。脚本在打开场景前指定日期和时段，上方日期沿用初始化时的显示。用角色卡和头像记录核对当日名单。另有 TradeMentorB、TradeBallotHighA、TradeBallotLowA 三个原版生成样本。 |
| 7aaa326b3756a34c | Career、Import、PResearch、PCalendar、PCoachScout 通过。Review-29-1052 的 MentorVisit、MentorTrain、PhoneVisit 各跑简中、英文的 1280×720 与 1920×1080。12 进程 120 次点击 60 张实屏。领取战士两个阶段、拒绝重复领取、选取 20105 进入英雄选择，并复查电话赴约。 |
| 13b1b5688b6d4ad7 | Import 14 份故事副本，13 份可续玩，1 份保留只读，5 场实战。检查周六领 20104、20105、20204、20604、40201，周一训练后品格 125 → 120，压力 0 → 5，读档不再扣。五月 28 日晚两份报名档经采访进入 29 日午间，4,999 粉丝直接落选，5,000 粉丝用受控抽签覆盖获奖，重开不再领钱。 |
| 同一输入的隔离 Win64 | Review-29-1103 的 CityVote、BarVisit、BallotLoss、BallotEligible 各跑简英两档分辨率。16 进程 184 次点击 64 张实屏。覆盖谢绝、报名、消费、回到日程、读档和重查。例图为 Screens 下的 CityVoteOffer-en-1280x720、BarVisitConfirm-zh-1280x720、BallotLossResult-en-1280x720。 |

两次构建均用隔离产品名。编辑器按分支断言和 Win64 点击覆盖相互补充。首轮实点遇到界面布局尚未完成，等待一帧后重测。未逐一走完全部导师阶段、月份和收件人，赵峰问答、宿舍物件和普通人物对话仍须还原。此记录不授予试玩标签。

## 11:16 补验赵峰问答

午间从训练室赵峰选择“想要更快地成长”，确认后在原版的 100 题里抽 3 题，本轮不重复。每答一题都写入当前槽，答题期间不能回到地图或另开一轮。按发行版 EMCareerActionManager 的 StartQuestion 和 EndQuestion 结算。答对 0、1、2、3 道分别获得当前升一级所需经验的 0%、10%、17.5%、25%，压力分别增加 30、10、0、0。画面显示整数经验，内部保留小数。

- ab013316fb4b7670 的 PCalendar、PResearch 通过。3f80e7332f1f5bb5 的 Import 逐题重开，验证全部四档、重复答题拦截、队友经验不变和晚间接续。只对发生升级的样本检查加点。
- 22a39048fc95e991 在 Review-29-1112 下跑 QuizStart、QuizResume、MentorVisit。简英 720p 和 1080p 各一组，第一题后关进程，再次启动自动显示第二题，三题答对后结算并回到日程。共 12 进程 148 次点击 72 张图。示例为 QuizResumeQuestion2-zh-1280x720 和 QuizResumeAnswer3-en-1280x720。见[校验表](unity6-career-quiz.sha256)。逐题数据已比对，实屏覆盖随机抽取的题目。

## 12 月 30 日　赛场和深夜酒吧实屏（UI59）

入口为第一章午间进城市赛场与深夜去酒吧。普通预览 22:54 对应的源码 `0a8d1ce`，隔离输入 `18c04f0714dd1bf5`。原版独立副本 17 组 209 张图。Review-30-2256 对每种语言与分辨率各跑 12 段，48 段全部通过，940 次指针点击，412 张不同的实屏。两边的截图、日志、原版取样脚本和构建依据见[691 项清单](unity6-city-ballot-bar.sha256)，路径相对 `Program/ESCUnity6/Builds/Session-20261226/`。在隔离 Player 中控制日期、余额、粉丝和抽签样本，走真实界面。没有把抽签样本当作概率统计。

| 操作 | 原版 Test 目录及画面 | Review-30-2256/Standalone/Screens 画面 | 核对结果 |
| --- | --- | --- | --- |
| 赛场报名、拒绝、再次到访、导入当天午间 | VoteApril30C/Choice0、Line0、Back | AprilVoteOffer、AprilVoteSlip、CityVoteOffer、BallotNoonOffer、BallotClosedInfo、BallotRegisteredInfo | 原舞台、上下选项、底部对话位置一致。报名会消耗午间。已登记及关闭时无重复报名按钮。 |
| 赛场查榜、再次查榜 | VoteAprilResult30C/Result0、Back | AprilWinResult、AprilLossResult、AprilWinRepeat、BallotEligibleResult、BallotLossResult | 四月抽中加 3000G，粉丝不足直接落选。五月达到门槛仍可落选。重查沿用首次结果和已写入的金额。 |
| 酒保报价、付款、结算、返回 | BarMay30C/Choice0、Amount0、Result2、Back | BarVisitOffer、BarBrokeConfirm、BarExactChange、BarVisitTrait、BarVisitRelief、BarVisitReturn | 柜台、人物、上下选项和底部对话对应。249G 拒付并保留时段，250G 刚好付清。实际品格 +3、压力不低于零。 |

原版目录在 `NativeUI/Test/`，上表前缀选 `Chinese`、`English`，1080p 再在目录名末加 `1080`。新版文件名附 `-zh` 或 `-en` 和 `-1280x720.png` 或 `-1920x1080.png`。已逐组对照主选项、查榜结果、余额不足与减压反馈，未见挡字或截断。英文原版场景仍有中文，保留画面组织，修订对话和实际数值含义。额外五组原版 720p 中文保留高粉四五月结果、已报名、闭榜和低余额样本。原版报名和查榜用独立日期样本，六月底不在第一章自然时段内。

上述版本零压力时显示“压力减少0。”，虽与数值相符，容易被理解为效果未生效。后续 `ca34701` 单独调整这条提示，不改变收费及属性规则，结果另记。

## 12 月 30 日　网吧、书店和夜宵摊导师（UI58）

原版独立副本 20 组、128 张图。Win64 使用 `0a8d1ce`，输入 `18c04f0714dd1bf5`，8 段 332 次点击，192 张图。两者的[357 项清单](unity6-mentor-activities.sha256)基于 `Program/ESCUnity6/Builds/Session-20261226/`。中文版 720p 的 MentorVisit、MentorTrain 取 Review-30-2250，其余组合取 Review-30-2256。原版样本使用指定日期、位置和资格，新版实际点击地点、人物和选项，走完领取与使用。核对了两种不同职业要求、单项领取、成对领取、谢绝、重复交谈、进晨训和点选英雄。

- 原版 `NativeUI/Test/` 中，NetMay30E 资格不足，NetQualifiedMay30E 增加 20104，NetQualifiedDeclineMay30G 谢绝后仍只有 10001。BookQualifiedMay30E 增加 20204 与 20604。夜宵摊用 ChineseGrillMay30E、ChineseGrillMay30G1080、EnglishGrillMay30G、EnglishGrillMay30G1080。其他目录按简英前缀、1080 后缀组合，取 Line1、Choice0、Result0、Back 等实际存在的图。早先中文谢绝样本退出超时，采用 G 组重测。
- 新版 `Standalone/Screens/` 中对照 MentorVisitOfferRequirements、MentorVisitBothRoles、MentorVisitPairRefused、MentorVisitPair20604、MentorVisitGrillRefused 和 MentorTrainReward，按语言和分辨率附加后缀。原英文版条件中仍有“如果你能开发”及无间距的 CommonFighter。已说明每项需求和已达到的条件。22:54 版同时使用 Pro 和 1-star，后续统一为 Pro，并明确显示进度，见 L044。

尚未逐个对照其余导师及所有后续星级，UI58 仍为局部。

## 12 月 31 日，导师进度和零压力

`Review-30-2353/Standalone/Screens` 的 MentorVisitOfferRequirements 将导师要求和实际进度分开，去掉重复评级，保留真实的达标数量。BarExactRelief 在压力为零时显示“目前没有压力。”或“You're already stress-free.”。简中和英文各 720p、1080p 实测，含相邻 MentorTrain、BarVisit。[本机证据范围](unity6-city-shops.md)覆盖此次四组截图。其他星级、分支和长名待核。

## 12 月 31 日　电影院、健身馆和导师方案消耗

原版隔离副本 ChineseGymQualifiedMay31 和 EnglishMovieQualifiedMay31 共 14 张图。先设置五月午间、相应社会属性和职业技巧，观察进入、问候、要求、选项、成功、方案和返回。只用于核对导师与显示，不代表原版自然成长。旧版电影院五月第二层的判断引用训练方案 20104，而两次实际奖励是 20404、20405。迁移沿用按实际授予的方案推进的修订，避免与网吧互相干扰。

本次 `816a4760` 在本月有两阶段的导师问候中显示阶段。方案解锁时逐份列出晨训体力和属性消耗。来访、拒绝和领取不消耗这些数值。简英语义差异见 [L151](unity6-localization-review.md)。

| 入口 | 观测 |
| --- | --- |
| MentorCinema | 只在隔离启动副本里把五项一星通用技巧设为三项刺客、两项法师。从训练室返回基地，再回城市、进入购物广场。先领两份电影院方案，逐次读回后网吧仍为第一课。再领 20304，第二课显示 2/3，尝试未达标的 20305，回到导师且存档不变。首跑少退出一层基地，未到商场，不计通过。 |
| MentorVisit | 先看训练室、烧烤摊、闲适书馆及网吧。核拒绝和重选、坦克与辅助各自回执、下一级被拒、网吧两次领取及重复访问。网吧完成后电影院仍为第一课。 |
| MentorTrain | 另用晨训样本核已获方案与真实扣费。 |

Win64 输入 `5b4df0cd125c62ef`，Review-31-1012 的前两条路线各简中和英文 720p、1080p，晨训英文 720p 与简中 1080p，合计 10 段、410 次指针和 264 张图。[294 项校验](unity6-mentor-cinema.sha256)含启动记录与旧版画面。全部 33 组课程尚未自然逐个解锁，六月及部分四月条件仍待实战。

## 12 月 31 日，四月和六月书店的两种条件

`7866024c` 在导师拒绝时说明还少哪些技巧或社会属性。领取时按每一份方案列出选手经验、英雄理解、行动力、属性和非零压力，晨训练习才结算。角色和星级判断沿用原版 EMCareerUtility.SkillCheck，通用技巧与英雄专用技巧分开，双职业英雄能分别计入两个职业。

- 4 月 30 日，闲适书馆第一阶段任一职业达标即可解锁 20201、20601。第二阶段显示坦克差 1 或辅助差 4，拒绝后仍在第二阶段且存档未改。
- 6 月 11 日，智力 3 级、二星坦克 3 项、辅助 2 项可领 20207、20607。下一课只提示少一项辅助。双职业 21、22 凑齐两边后，20208、20608 各出一份回执。读回后不重复领取，不倒填当天晨训。
- 5 月 20 日同时复核训练室、书店、网吧、烧烤摊、电影院与健身馆，涵盖拒绝、改选、一人多阶段、不同导师独立以及未达标的劳动属性。

Win64 测试输入 `be9b7dbc98ba1e25`。Review-31-1435 的 MentorVisit、MentorApril、MentorJune、MentorPair、MentorCinema 均过简英 720p 和 1080p，共 20 段、596 次指针、392 张画面。[415 项校验值](unity6-mentor-bookshop.sha256)。只在隔离副本调整日期、解锁进度、技巧和属性。首轮四月日期早于可导入范围，六月误按五月日期核对，另有智力不足时预期领取的样本，均已修正重跑。未改变存档准入条件。33 组课程未逐个自然解锁。
