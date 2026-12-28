# MOBA 观战与邮件的原版差异

核对日期为 2026-12-08。原版使用 Steam 已安装 Build 3483620，在独立本地测试生涯中走到 2017 年 1 月 22 日首场中国 MOBA 乙级友谊赛。实机核对了欢迎信、队员随机事件、联赛与杯赛赞助来信、赛前准备、BP、原生观战、经济、伤害统计、英雄详情和赛中战术。Unity 6 以 Win64 CareerSystems 所用的运行时为参照。两边阵容按各自开档随机生成，赛果数字没有用作界面对齐证据。

2026-12-17 补充。下文赞助验证只覆盖邮箱相关入口。商业经营主面板及其他功能入口的差异见[全项目界面还原清单](unity6-ui-restoration.md)。

## 2026-12-08 首轮迁移

| 模块 | 原工程中实际使用的资源 | Unity 6 接入与验证 |
| --- | --- | --- |
| MOBA 主界面 | `UIPrefabs/Sim/UIMobaSimMain.prefab`、`UIPrefabs/Sim/UIMobaGameController.prefab`、`Resources/Sim/MobaGame.prefab` 的 `MapMobaBg.mat` 和 `Assets/Moba/map.png` | 沿用原记分牌、队徽、十人栏、战报和控制条的 Prefab 节点与贴图。地图使用原 PNG，绑定原生模拟的单位轨迹、生命、阵亡、击杀、塔、龙和选手经济。完成实战 Play Mode 的暂停、倍速、重进、战术和结算验收。 |
| MOBA 属性与统计 | `UIMobaSimMain/Ability`、`UIPrefabs/Team/UIEconomicMoba.prefab`、`UIPrefabs/Team/UIStatisticsMoba.prefab` | 两种属性面板随选手选择切换。经济使用真实金币差、击杀及推塔事件，统计使用英雄间实际伤害。完整 BO1 验证了 18 个经济曲线节点、32 个地图事件标记和 57,270 点伤害。固定种子 1729 的 1,116 行比分轨迹与原版逐字节一致。 |
| MOBA 战术暂停 | `UIPrefabs/Sim/UIMobaDynamicTacticSetting.prefab`、`UIPrefabs/Team/UIMobaTacticSettingPrefab.prefab`、`UIPrefabs/Base/UIDialog.prefab` | 保留前期下拉项、后期常用／自定义分路与防御、取消二次确认。Play Mode 覆盖了取消、确认、五比赛分钟冷却、已选分路和存档回读。 |
| 邮箱外壳 | `UIPrefabs/Email/Email_Content.prefab` 和原分类图集 | 已接通同一列表的本周、上一周、本月分组、分类色条、共享发件人及正文容器。优先打开最新未读，再打开最近需要回复的邮件，最后打开最新已读。专项验证覆盖混排、筛选、已读、确认与重新打开。 |
| 联赛／杯赛赞助 | `Email_Content.prefab` 内 900 和 1002 的活动内容树、`UI/UISponsorLogo/SponsorLogo.png` | 用实际候选填充品牌卡。联赛先选卡再确认签约，杯赛提醒显示六个品牌，可确认或进入商务。完整 Play Mode 覆盖来信、卡片、直接跳转、入账、自动回复和存档恢复。 |
| 队员训练事件 | `Email_Content.prefab/Content_Event`、事件配置和原多语言文本 | 已接入特训性格、练习达人和说唱三种事件。特训选项可改变训练倍率、体力或士气。说唱信沿用单个确定动作，发信时确定的属性在确认后减少 0.25，读档保留这次预览与回复。 |

## 2026-12-10 续迁

| 模块 | 原工程入口 | 本轮接入 |
| --- | --- | --- |
| MOBA 结束过场 | `UIPrefabs/Loading/UIFinishMatch.prefab` | 复用双方队徽、十名首发头像布局、原提示和进度条。等待过场后快进当前对局，完成时打开真实赛果。 |
| MOBA 回放 | `UIMobaSimMain/Progress`、`MobaUIProgress`、`UIClubMatchResultItem` | 新进行的原生对局记录首发、初始指令和实际生效的战术变更。录像随生涯存档，从赛果或赛果信打开，可暂停、倍速、前后拖动。回放核对终局比分与时钟，退出回到赛果页。 |
| 战场状态 | `Assets/Moba/hp/HPBar.prefab`、`hp.png`、`hpbox.png`、`UI/moba.png` | 英雄使用原血条和阵亡贴图。受损且存活的塔与野怪显示血条，画面由当前播放帧驱动。 |
| 赛前分析 800 | `Email_Content.prefab/Content_PreGameAnelyze` | 联赛与附加赛赛前一天发送，正文绑定实际对手、五名队员和历史战绩，沿用必须回复。 |
| 赛果 801 | `Email_Content.prefab/Content_GameEndResult` | 玩家完成整场后发信，实际比分关联逐局统计和录像，支持回复、自动回复与读档。 |
| 本轮赛果 901 | `Email_Content.prefab/Content_ThisRoundResult` | 轮次结束次日发信，含同轮真实比分与投递当日积分榜快照。查看标记已读，不改变俱乐部资金。 |
| 赛季总结 902 | `Email_Content.prefab/Content_ThisSeasonResult` | 最后一个相关升降级附加赛日结束后投递。正文包含实际升降级、个人奖项和最佳五人，联赛详情可展开 12 队最终积分榜。旧档缺少逐局技术统计时提示数据缺失。 |

## 待核对的原始资源

| 模块 | 原工程入口 | 验收场景 |
| --- | --- | --- |
| MOBA 世界表现 | `MobaGame.prefab`、`MobaCoreMapRender`、`MobaCorePlayerRender` | 用同一时刻对照单位位移、受击、阵亡、战斗特效与声音。 |
| MOBA 录像管理 | `MobaUIRecord`、`UIMobaRecords.prefab` | 独立录像列表、文件管理，以及旧版本录像的读取。当前从生涯赛果或邮件进入新录像。 |
| 比赛类邮件 | `Content_GameEndResult` 及独立的 903 战队赛季结果邮件 | 赛后体力、经验、粉丝、声望、收入明细和战队赛季奖金信。 |
| 其他事件和业务邮件 | `CfgEvent.lua.txt`、`Email_Content.prefab` 中各类别专用正文 | 对照触发、必须回复、选项效果和资源。工资、建设、训练、伤病、外交、研发按现存业务流程逐封验收。 |

其他模块按各自的 [模块文档](README.md) 跟踪。

## 复验入口

- `LegacyLeaguePreviewValidation.RunMobaSpectator` 从真实赛前入口走完 BP、观战、结算和录像回读。另有 `LegacyMobaSpectatorDetailsValidation.Run` 核对每项实时数据。
- `LegacyOpeningMailboxTimelineValidation.Run` 核对同日跨类别混排、原始色条、未读和必回的自动打开顺序、筛选与折叠。
- `LegacyLeaguePreviewValidation.RunMatchMail` 和 `LegacyOpeningMailboxTimelineValidation.RunLeagueRound` 验证赛前、赛果和本轮来信的投递、操作与存档。
- `LegacyOpeningMailboxTimelineValidation.RunLeagueSeason` 以 22 场玩家原生比赛及 110 场 AI 比赛验收赛季总结、个人奖项、积分榜及旧档。
- `LegacyLeaguePreviewValidation.RunLeagueSponsorMail` 验证两种原版赞助信在实际日历中的来信、签约、自动确认和读档。
- `LegacyOpeningMailboxTimelineValidation.RunMemberEvent` 与 `RunRapMemberEvent` 验证原版队员事件的发信、正文、回复和存档。
- Unity 6 已用 1280 × 720 实际渲染检查观战、结束过场、录像拖动和队员邮件。原版实机与迁移版验收使用各自的测试阵容，尚无同一档案同一比赛帧的像素比对。

## 迁移前基线

下列“Unity 6 现状”和“差异”记录 2026-12-08 首轮迁移之前的状态。改动后的行为见对应日期的表格。

## MOBA 观战

| 项目 | Steam 原版 | Unity 6 现状 | 差异 |
| --- | --- | --- | --- |
| 地图与比分 | 中央绘制有河道、野区、基地的地图。塔、野怪、英雄、小兵有独立显示。顶部是红蓝横幅、双方队徽、VS，以及用图标区分的击杀、塔、龙和时钟。 | 赛场按可走格铺色，塔、野区和兵线用通用色块，英雄保留头像。顶部为队名、阶段和文字总计。 | 地图美术、单位图形、队徽和比分区都存在明显差异。 |
| 十人名单 | 两侧分队色，行内同时显示选手肖像、英雄、位置、等级、个人经济、K／D／A。可点击换人；选中行与右下详情联动。 | 玩家行显示英雄头像、选手名、K／D／A 和血条。 | 缺选手肖像、等级、位置和个人经济列，行无法联动详情。 |
| 选手／英雄属性 | 右下可切换选手五维雷达与英雄属性。后者显示英雄头像、等级、输出、生存及原版的经济和大小龙图例。 | 观战页无详情分区。 | 两个信息页及切人功能缺失。 |
| 经济页 | 底栏经济入口打开按比赛时间绘制的经济差图和十人经济排行。普通暂停时仍可查看。 | 仅顶栏显示双方当前总金币。 | 缺时间历史、经济差曲线、个人排行和入口。 |
| 统计页 | 底栏统计分红蓝两组，分别查看对英雄造成伤害与总承受伤害，可单独切换指标。 | 观战只显示 K／D／A 和总计；实时帧不提供该两项伤害序列给 UI。 | 缺统计入口及从正确的伤害口径到界面的连接。 |
| 比赛战报 | 左下有独立比赛战报分区。本次实机可见开赛条目，实时文字由 MobaUIGameLogger 显示，MobaUIProgress 负责独立进度和战报。 | 底部文字区只保留最近三条动态，以集结、击杀、塔和龙为主。 | 可回看的信息量、事件呈现和布局不同。 |
| 战术与播放 | 战术暂停按对线及中后期分区，含常规／自定义分路与防御，取消有二次确认，确认后显示冷却。另有普通暂停、倍速及结束比赛。 | 已接真实赛中战术、暂停、加速和快速结算。战术窗使用新布局。 | 主要战术执行链已存在，面板和取消确认交互仍需核对与对齐。 |

待验收的目标包括可辨认的地图和单位状态、可切人的十人详情、经济曲线、伤害统计、可读战报、不同暂停与加速状态下的观战操作。历史赛果保留原有记录语义。原版战斗结果与技能计算的既有自动验证继续单独运行。

实现依据见 [Unity 6 观战界面](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningMobaSpectatorView.cs) 和 [实时帧](../Program/ESCUnity6/Assets/Scripts/Simulation/LegacyMobaLiveFrame.cs)。原版源码对应 MobaUIMain、MobaUIPlayerInfo、MobaUIGameScoreBoard、UIMobaSimMain。

## 邮件

| 项目 | Steam 原版 | Unity 6 现状 | 差异 |
| --- | --- | --- | --- |
| 邮箱外壳与欢迎信 | 左栏筛选、未读旗帜和本周／上一周／本月。右栏有发件人头像／标志的头部、正文、两张含队徽的比赛卡片；俱乐部背景保留。 | 已有 mailbox 预制体、图标、原有欢迎信结构和两张真实友谊赛卡片。 | 属于已有原版资源的区域。后续核查尺寸、字距、日期和缩放，重排时须保留真实赛程绑定。 |
| 收件箱顺序 | 实机同一“本周”栏目内，队员事件、联赛赞助、杯赛赞助和欢迎信混排。源码按日期周期分组，每个邮件类型使用自己的类别标签和色条。 | 欢迎信用日期桶，工资、训练、伤病、外交、赞助等各自建组。布局按模块固定顺序排放。 | 不同类型来信无法像原版按日期混排，选择、未读和滚动位置也由各模块分别维护。 |
| 发件人与正文模板 | 原版由 Email_Content 按邮件类型装配模板，多数俱乐部通知显示秘书肖像；类别色条、题头、正文区、操作条随模板变化。 | 欢迎信仍用原有内容树。多种后来接入的邮件在右侧用代码新建矩形、标题、文本和按钮。 | 区域大小大致复用，通用面板缺少原版题头、肖像、图示、逐项结构和专用动作。 |
| 联赛赞助 | 三张横排品牌卡，含赞助商标志、每赛季金额、升级奖金、赛季数、选中态和单独确定。 | 已有联赛赞助邮件和签约结算，邮件通过文字选项直接执行签约。 | 品牌资源缺失，卡片排版、字段呈现及“先选后确定”交互不同。 |
| 杯赛赞助 | 实机来信展示两排赞助商标志，可“选择赞助”进入业务，也可单独确定邮件。 | 有独立杯赛赞助业务、合同和奖励。当前邮箱未检出 CupSponsorRemind 的生产、列表或正文接入。 | 邮件闭环缺失，商界页面仍可用。 |
| 队员事件 | 实机随机产生队员事件，秘书邮件显示事件对具体属性的变化。确认前显示“必须回复”。本次样本显示判断 -0.25。 | 有团建、训练、伤病及研发邮件。当前没有对应随机事件来信和属性变化的邮件结算。 | 属于游戏功能缺口，换皮不足以补齐。 |
| 赛前、赛果和联赛事务 | 原版有赛前分析、比赛结果、本轮结果和赛季结果的发送与内容处理。 | 赛程、赛前、即时赛后战报和积分榜可用。四项在设置中定义了类型，当前邮箱未检出其发信链。 | 设置项与实际来信缺少连接。不同比赛类型的投递条件应以源规则核对。 |
| 工资、建设、训练、伤病、外交、研发 | 原版按类装配财务单、设施、选手和交流内容。 | 已有对应业务、记录和部分邮件动作。许多正文使用简化版，有的动作只跳转到模块页。 | 应逐封核对金额、肖像、属性变化、状态和按钮，不能用任意一封通用面板代表完成整套邮件。 |

实现依据见 [Unity 6 邮箱外壳和排序](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningMailbox.cs)、[赞助邮件](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningMailbox.Sponsors.cs) 和 [邮件类型](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningSettings.cs)。原版源码对应 UIEmail、UIEmailContent、EMEmail，资源组织见 UIPrefabs/Email/Email_Content。

## 后续回归场景

1. 新档首场友谊赛验证队伍横幅、地图单位、十人可选详情、战报、经济、统计、战术取消与确认，并实际完成一局。
2. 同一天注入欢迎、随机事件、赞助和比赛类来信，验证周／月分组、筛选、未读、逐封选择和阅读位置。
3. 分别验证联赛赞助选择后确定、杯赛赞助去办理或确认、队员事件确认后才影响属性、比赛报告点开能读到实际比赛。
4. 原版截图只作为界面和交互参照。验收记录区分实机看过的行为、从原版源文件确认的规则及尚待实机验证的邮件类型。
