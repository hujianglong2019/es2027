# MOBA 系列赛、局间换人和手动交锋

## 1 月 2 日　撤退失败之后查成功率

`05b3bed1`。原版 UIMobaSimBattleOptionItem 及 UIMobaSimBattleOptionDetail 在我方撤退旁保留 i。现在实战及战报回看都可查发令时的基础概率、意识差、适用时的态度修正、总概率和失败结果。未记录原始概率时只给结果。未改判定、随机数或存档格式。

[384 项校验](unity6-moba-failed-retreat.sha256)相对 `Builds/Session-20261226`。原版四组 84 图覆盖发令前提示和成功撤退，未拍到原版失败局。Win64 `Review-02-0418`、`Review-02-0425` 合计 8 段、571 次指针、280 图。简中 720p、1080p 及英文 1080p 自然触发失败。看 MobaBattleRetreatOdds、MobaBattleRetreatOrderHint、MobaBattleRetreatReplayHint。英文样例基础 80%，意识差 −7.6%，屏显 72%，两处均保留同一组数。英文 720p 未走到失败。

## 1 月 2 日　逐局战报和赛后心情

`a3844f5e`。战报操作回到 UIMobaGameController 的 Btn_Finish 与 Btn_GameResult。原版 Content_GameEndResult 的 Morale 区、MoraleItem 和邮件的 UIClubGameEndMoraleItem 共用同一套队员、前后表情与点击资料。读历史局不使用当前首发覆盖当局阵容。世界赛首局五人，第三局换入选手也可查。

Win64 输入 `746f2e8491b30c55`。MobaWorldDecider 简中、英文各两种尺寸，另跑 MobaTable 英文 1080p 和 MobaCupReports 简中 720p，6 段共 438 次指针操作、261 张图。编辑器 MobaSpectate 与 WorldCup2018 通过。[275 项校验](unity6-moba-morale-native.sha256)。

## 1 月 1 日　逐次击杀的实际助攻

`61fd6bf9`。对照原 MobaGame.cs 658–675、MobaLogger.cs 145–180 和 MobaCorePlayer.cs 2241–2244。按阵亡事件携带该死者在该次战斗的助攻名单，排除最后一击者。直播、保留进度再开以及回看沿用当时顺序。不能从旧记录的总助攻数补出具体人名，故不推算。

Editor 输入 `a9276fe89d05d2cb` 的 MobaSpectate、MobaDetails 通过。1914 测试包 `cf0da7954617b0a2` 跑 MobaCup 简英 720p、1080p 及 MobaBattle 简中 720p、英文 1080p。共 6 段、630 次指针、437 图，回看可查 MobaCupReplayAssist。[450 项校验](unity6-moba-live-assists.sha256)。

## 1 月 1 日　相邻分路标签与阵亡标记

普通 15:22 的 lg41、44、59、101 分别显示分路名压头像、复活时两人挤在一起、阵亡十字覆盖活人以及推塔时标记相叠。见[普通包记录](unity6-jun24-candidate.md)。修复 `45b1b055`，生涯和经理使用同一观战图。泉水按画面所在格分组，根据地图比例、血条和分路标签分开角色。重叠的阵亡标记让开存活英雄，回城复位。移动按当前插值重算，暂停和回放不累计位移。只改显示，不改比赛坐标与赛果。

[Review-01-1558](unity6-moba-map-spacing.sha256)，`930653e7c50900eb`。MobaCup 简英各两种分辨率，Preview-draft 和 MobaBattle 各两组，共 8 段、876 次指针、521 图。实查 DraftMovement、MobaCupLiveMovement、ReplayMovement、ReplaySpawn、ReplayTrade、ReplayFountain 与 FirstBloodReplay。控件边界按头像、分路标签、血条和阵亡十字检查。密集交叉时仍可能有短距离跳动，普通包同局另验。

## 1 月 1 日　对线消耗与可替换技能

`cdcefc10`。经理与选手地图都按原版 MobaCorePlayer.Consume:1620–1778、MobaCorePlayerRender.Update 和 moba_consume.anim，恢复对线消耗的红圈。使用原 cirle 贴图，透明度一秒内从 1 降至 0 再回到 1。状态跟随攻击者，目标死亡、回城或离开一格范围时清除。沿用比赛时间和旧档数据，暂停、拖动不改伤害或结果。

- [15:21 记录](unity6-moba-lane-trades.sha256)，输入 `42ce42618d154567`，9 段 883 次指针、520 图。MobaCup 中英 720p 和 1080p 检查实战回放的消耗圈、暂停、拖到结束、回看。另有两组普通 BP、下一场和手动交锋。15:15 首测已保留，第三组抽到只有一个合法技能的上单，原验收误判必须换技。现按 Catalog.AppliesTo 比对可见选项，改在有第二项的首发实际换技，保留克制筛选和回退检查。
- 区分原版可达事件。MobaCorePlayer.cs:610–621、845 载入的 Behavior_PlayerAI.asset 共 39 节点，根分支覆盖 0–21。MPlayerKillCore、MPlayerCombatCore、MPlayerKillMonsterCore 各在断开的 24、27、32 子树。MPlayerPushLane.TryKill:254 直接返回 false，MPlayerBaseAction 能加入已有交战，发起部分已注释。MobaEventController:1562、1648 另行触发经理快速战斗与选手遭遇，沿用现有入口及回放 1–3。静态对照没有发现需要从 TickTeamFights 额外发起一次的依据。

## 1 月 1 日　回城读条与回泉水

`cb27dcd9`，原 MPlayerBackBase.OnStart/OnUpdate、MobaCorePlayerRender.cs:120、277–284、MobaCorePlayer.Backbase → OnRespawn。按两步还原原动画 basebase.anim 的 7 张往返帧。施法时图标跟随英雄，暂停保持当前帧，拖动直接显示所在状态，回城完成立即落到本方泉水。7 张图及对应 .meta 与原工程逐字节核过，原 .meta 的 28 行空值行尾空格一并保留。

[Review-01-1448](unity6-moba-recall-rings.sha256)，输入 `b933d0f242fd1dbf`。MobaCup 简英 720p、1080p 真实回放查找读条，再倒回前一步播放，暂停检查第 7 帧、回泉水位置、再次倒回清圈。另验 MobaCupNext 英文 720p 与 MobaBattle 中文 1080p。共 6 段、600 次指针、425 图。此时经理地图分路角标和边缘留白仍待修。

## 1 月 1 日　观战和录像的连续走位

`eb8125a4`。对照 MobaCorePlayerRender.cs:50–56、166–235、MobaCoreCreepWaveRender.Update 及 MobaGame.TickWaitTime，按当前倍速和步长移动英雄、选中圈与同批次兵线。用出生秒、阵营和路线识别同一批兵，避免在复用标记时跨图。暂停、统计与拖动时冻结，恢复存档、跳转和复活按当时位置显示。比赛结算和存档不变。

[观战样本](unity6-moba-map-motion.sha256) `Review-01-1430`，输入 `96b2f473ade7fa81`。MobaCup 与 MobaCupNext 中英各 720p 和 1080p，另含 MobaBattle 英文 720p 和中文 1080p。共 10 段、801 次指针、559 图。实测同一计时内英雄与兵线移动，选圈跟随，暂停至少 0.25 秒不移动，回放定位到一血不重复计数，并检查手动交锋。

## 1 月 1 日　禁选、比赛和录像中的英雄定位

`aa12e5fa`。原 UIHeroMember.cs:63–83、MobaUIHeroAbility.cs:65–97 和 CfgContentText 的 roleAbility 对应强势期、装备需求、各定位评分和说明。禁选时指向英雄和定位，观战及回放中分别切红蓝队悬停核对。移开还原，不抢后续点击。

首轮 1351 查找选手未考虑姓名后附熟练度。改为核对带后缀姓名并校验头像。Review-01-1353，`a982510cec41e9fc`，MobaCup、MobaCupNext 各简英 720p 与 1080p 共 8 段，653 次指针、485 图。见 DraftPower、DraftRole、LiveBlueRole、ReplayRedRole 等[校验记录](unity6-moba-hero-roles.sha256)。

## 1 月 1 日　下指令前在兵线定位交锋

`b3ab8452`。按 UITeamDetailsDynamicManager.ShowBattleCO:269–284 的 GetLaneCreepPosition 和 MobaGame.prefab 的 Gantanhao、Te-xiao_1，恢复手动经理交锋的地图警示。先停表，在进攻方兵线前沿按 Warning.anim 显示一秒，随后进入对应交锋。自动、录像及读档时已在等指令的交锋直接继续。

Review-01-1303，`7e0e1214f117a85c`。MobaBattle 简英 720p 和 1080p 四段全过，四倍速时仍按实际时间显示。Approach 和 Prompt 可对照地图位置、参战双方和待选行动。[267 次指针、134 图与复查文件](unity6-moba-battle-warning.sha256)。

## 12 月 29 日的验收范围

- [15:55 阶段包](unity6-dec29-preview.md)用 BO3 第二局读档检查替补转首发、换人前后奖金、手选和自动选人。换回第一局时，原首发记录与第二局独立。这个包尚未包含下面的动画。
- 两次隔离项目的 MobaSeason 均从赛季入口跑到第二年夏季及争夺席位的附加赛。主检查使用 `ecbb209ce936f4a0`，复核使用与 15:55 包一致的 `6974297904267b9e`。各自核对青年杯 BO3 中途读档、上海杯同日多场、两个项目洲际观赛、世界赛五赛区和跨年升降级。2018 春夏两季分别走完 22 场玩家 BO1 和 374 场其他对阵。跨季样本不代表任意旧档已通过。
- 源码 `2274f0c`，`4e242d5c8724ef12` 为交锋更新后的隔离版。MobaSpectate、Win64 BuildTest 通过。Review-29-1609 的 MobaBattle 和 MobaBenchNext 各简英 720p、1080p，共 8 个进程、224 次指针操作、148 张截图。[文件哈希](unity6-moba-series.sha256)以程序目录下 Builds/Session-20261226 为根。

## 交锋显示与操作

原 UIMobaSimBattleItem 逐击动画取自双方攻击、受击、命中提示和血条闪光六条曲线。攻击启动前取生命快照，交锋判定用现有原版克制关系。到命中帧才换到本击扣血后的状态，回看重放从原击重新开始。暂停固定、逐击和快速结束均清理位移和闪光。没有给结算额外扣血，也不改变存档结构。

首轮真实点击在显示交锋指令的同一帧落到上一层，等待新面板布局后通过。随后发现非 Legacy 曲线在无 Animator 的 Win64 内无法采样，改为 Legacy 片段。可在 Migration/Validation 中执行 `python convert_moba_clash.py <原版 Assets 目录>` 核对原始曲线。新实点检查要求头像越过起始位置、命中图标可见、暂停复位、逐击、重播、返回并继续比赛，日志出现采样拒绝即失败。换人浮窗加深底色，避免下层体力条透出。

剩余可见问题包括英文观战位置分行、手自动按钮溢出以及日志标题残留中文。原版悬停窗、增益图标和系统音效另验。当前未对整个 A06 或 UI45 签收。

## 观战文字复核

Review-29-1618 使用输入 b188aa9f0356dfa3，交锋中英双分辨率与中文换人实点通过。L058 已修复上述位置、底栏和标题，见[验收索引](unity6-moba-hud.sha256)。此时已暂存新的结算预制体，尚未切换结算页。

## 16:36 包的原版结算页

用原程序隔离副本在真实俱乐部环境加载 `UIMobaGameEndResult`，分别绑定测试用的两队和联赛、杯赛。对照图的基础数值是夹具数据，原预制体尚未被对局填充的统计占位不得用于验算。参照 `SimUIGameEndResult.Show`、`SimUIMobaGameEndResultStat` 与 `UICompetitionKDA`，提取 273 个界面对象，去掉原来隐藏的 Record 列表。运行 `python convert_club_panels.py <原版 Assets 目录> --moba-score` 可核原文件和外部图片引用。

- 顶部胜负图取决于这局结果，两个分数只累计至选中局。友谊赛、杯赛和联赛分开填充。右边按两队上下排列，十行取每局的首发、英雄和结算数据。未记伤害的旧记录显示破折号，仅有队伍统计的记录不生成出场行。
- 左侧按胜方选 MVP，头像优先读取核对过队员及英雄的本局录像。没有快照时仅能用同 ID 的已知外观，再缺失时用英雄。地区和国别来自可查到的队员资料，未声称这些字段是历史快照。姓名或 MVP 卡可进入分局资料。底部新增逐局、士气、详细数据和录像导航。
- 早期截图暴露出写入禁用姓名控件、中文页显示 TUN 的问题。改用 `MVP/Head/name`，按原配置显示国名。英语恢复 MVP 与 CS，死亡和助攻之间保留间距。文字检查需要标签实际生效，姓名必须和点击后的资料一致。
- [本包证据](unity6-dec29-1636.sha256)使用 Builds 为根。Review-29-1633 由 12 个进程实点 391 次，留图 251 张。MobaWorldNext 半决赛第二局、MobaBenchNext 青年杯替补、MobaBattle 手动交锋各跑简英两种分辨率。包括 1 比 1 续局与 0 比 2 结束，查看上一局、对手、MVP、录像，确认查看不再次记分。常规存档目录与系统音频未验。
- 编辑器 MobaSpectate 重跑通过，源码输入 `8fb1ad115ee488fc`，在最后三项英文列头与布局调整之前。上海杯同日多场测试原先读取已移除的标签，另用 `438a431` 改为核对第二个队徽旁实际显示的队名。

## 17:21 跨赛季与世界赛长测

- WorldCup2018 使用 16:36 版同源输入 `8723db690888b50f`。两项世界赛事均从五赛区积分取得参赛资格，执行原版 BO1 与 BO5，完整五局读盘和两项冠军奖励通过。
- MobaSeason 使用独立输入 `c250e32395381f98`。2018 春季与夏季各 22 场玩家 BO1、374 场 AI 比赛，核对 1 月与 7 月薪资、5 月 29 日和 11 月 26 日结束、第三和第四个赛季重新读盘。5 月两场附加赛的对手分别为 1029 和 2，结算后都进入 7 月 231 级别。
- [两份编辑器日志和各自的输入清单](unity6-moba-score-season.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。这些是专项测试，未计入 23 点集中回归或桌面同包验收。

## 17:40 交锋选手详情和录像

- 对照 `UIMobaSimBattleHeroDetail.Show` 与 `UITeamMemberItemBaseinfo`，用 `convert_club_panels.py --moba-battle-stars` 取回 `Default/Detail/Player/overall` 的五个原节点。星级分为基础能力和潜力两层，排在昵称和本局职责之间。未侦察对手隐藏星级和五项能力。悬停、固定、切换、解除均保留对位及增益说明。
- 新录像保存当局潜力，不改变战斗计算和随机序列。旧录像未提供潜力时只显示当局基础能力可算出的综合星级，不从现有阵容反推旧值。侦察沿用观战按比赛日取报告的口径。
- 输入 `98502b2a414c9bdb` 的 MobaSpectate 实际验证两侧头像、能力和潜力遮罩宽度、交锋暂停重进、战果回看、录像与退出。固定对方球员后单独注入空白侦察报告，验证星级与五项能力同时隐藏，再恢复该场报告。此空白样本只在编辑器验证。
- 隔离 Win64 `Review-29-1740` 的 MobaBattle 简英各 720p 和 1080p 均过，共 160 次点击、100 张图。两侧头像分别为 `HomeStars`、`RivalStars`。仍待覆盖罕见超长名、多行对位滚动及所有特殊效果。

交锋评级和医疗中心均已收入 [17:43 阶段包及证据](unity6-dec29-preview.md)。

## 12 月 30 日　战报逐局核对

[世界赛决胜局的选手肖像和出场历史](unity6-world-mvp.md)已覆盖五张卡、第三局替补、第四局换回、未出场禁用、士气跳转和单人录像回看。新增简英超宽屏样本。

## 12 月 31 日，手动交锋与撤退

用局间换人后的比赛切入手动交锋。恢复原版两列两行指令和撤退按钮右侧几率。移到几率旁可看基础值、战力差和最终值，改选或重开不执行指令。新版另保留预选与执行、固定选手和战报回放入口。

- 原版 `NativeUI/Test/{ChineseMobaRetreatH30,EnglishMobaRetreatJ30,ChineseMobaRetreatJ301080,EnglishMobaRetreatJ301080}` 的 Odds 和 Success。每组 21 图，记录的 0.6879559 四舍五入到 69%，四场均撤退成功。早期英文 H 组中断，补采 J 组替代。
- Win64 `2defc50`，Visual 输入 `b123548c993ee57b`，`Review-31-0000/Standalone/Screens/MobaBattle*`。简中、英文各 1280×720、1920×1080，共 4 段、267 次指针和 120 张图。核对 RetreatOdds 的指令次序、几率、提示框及换行。三组 EscapeSuccess，一组英文 1080p EscapeFail，均可返回或回看。两版队伍和战力有别，不直接比较取胜率。
- 此前快进时按钮还没显示，随后发现 1080p 提示框截断末行，第一次修正只让文字露出，背景仍短。最后修正补齐底框与文字包围检查。旧失败和最终证据见 [223 项清单](unity6-moba-retreat.sha256)，以 `Program/ESCUnity6/Builds/Session-20261226` 为根。范围限本次交锋，UI45 未据此整项通过。

## 12 月 31 日，交锋选手与效果详情

- `5eee5501`。手动交锋前、逐击回看复用原来的 BuffDetail。标题固定，说明超出时可以滚到末行。更换目标从顶部开始，短内容隐藏滚动条并让出滚轮。长姓名可用两行，姓名和星级留出独立空间。
- 从正常交锋进入，检查固定与解除、切换选手、前后翻击和返回。长名和五列多行效果为测试层构造的显示压力样本，未改阵容或交锋结果。首轮换回短说明后滚动条会自行出现，Review-31-1021 不计通过。
- Visual 输入 `df2cf3f05b81abd9`，Review-31-1024 的 MobaBattle 简英各 1280×720、1920×1080，4 个进程、257 次指针、131 张图。LongEffects、LastEffect、EffectsReturn 对照长说明的首尾与换人。见[140 项校验](unity6-moba-effect-scroll.sha256)，含初版输入 `4f1a0da4f268d81c` 的编辑器 MobaSpectate 日志。
- 编辑器输入 `6c044a7b3d9468c2` 发现短说明在首帧仍可能接收指针。`8c6e5ab2` 即时同步可见性。输入 `4a177ac3c6e47fee` 的 Visual 编辑器 MobaSpectate 和 Review-31-1038 四组 Win64 复测通过，共 276 次指针、130 张图。[141 项复测记录](unity6-moba-effect-recheck.sha256)含该次失败。证据相对本机 Program/ESCUnity6/Builds/Session-20261226。UI45 保留其他特效和实际赛事极端组合。

## 12 月 31 日，交锋出手与命中记录

`a6793675`，经理 MOBA → 实时观战 → 手动交锋 → 开战。原版 `UIMobaSimBattle.BattleCo` 常速开场等待 0.5 秒，攻击和受击依次为 0.42 和 0.25 秒。迁移版原来每击用时 1.1 秒，起手时文字和固定资料就已显示结算。现在常速按原间隔出手，命中时同步更新伤害、击杀、生命条和人物卡。逐击检查或暂停时取该击结算值。上方滚动记录只显示先前已发生的攻击，回退和重播不会带入后文，结算页仍可查整段。此次只改显示，不重算指令。

[实测目录索引](unity6-moba-strike-log.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。

- Review-31-1302/Standalone 的 MobaBattle，简中和英文各 1280×720 与 1920×1080，四段 300 次指针、134 图。对照 Screens 下 MobaBattleAttack、Impact、Hold、NextHit、Summary 与 Replay。英文 1080p 首击实屏从 418/522 经 188 伤害到 230/522，第二击才在上方显示第一击结果。
- 首次编辑器检查仍要求重播立即显示已结算的第一击，故未过。拆成重播起手与暂停核对两步，同一场重播不重复下令。Ledger 的 MobaSpectate、MobaDetails 均通过，含固定、读档、翻击和重播。实机 `637fb25340324bc5` 与复核 `75d6bb0c4500c63d` 的输入清单只有 Editor/LegacyMobaSpectatorValidation.cs 不同。
- 原版节奏依据代码，此处没有用重播对照代替所有技能、慢放与长姓名的原版逐帧比对。

## 12 月 31 日，十位长昵称、三种命中和战报

`20a00717`。旧的详情压力测试只替换卡片文字。本次用联赛编辑接口给两队全员按人改名，中文使用俱乐部与训练队长头衔，英文含编号共 26 个字符。改名在隔离副本，进入交锋前完成。首次发现统计页只绘出 23 个字符，实况换行压住图标，加载页也曾截断。

- 加载与模拟过场在头像下显示两行。实况和录像均核十行完整单行姓名。交锋选项沿用 82 单位的小条，极长时保留首尾，中间用省略号。完整名字在点开或悬停的详情、交锋战果和日志。面板与原版布局差异仍保留。
- 统计页把击杀、死亡和助攻列整体右移，表头随列对齐，详细战绩另给 MVP 前缀留出空间。实测选择 MVP 和对手，关闭后回到战报。
- 交锋表现每帧最多推进 0.1 秒，避免载入或卡顿跳过起手和受击，正常间隔照旧，不改结算。曾有一轮中文首攻未捕获，不能据此确定是慢帧。修订后四组均通过。

| 首次实战命中 | 画面和日志 |
| --- | --- |
| 攻击方受克制 | 简中 720p、1080p，icon_attack_be suppressed |
| 防守方受克制 | 英文 720p，icon_attack_to suppress |
| 普通命中 | 英文 1080p，icon_attack_ordinary |

输入 `66f339c855c79ca8`，Review-31-1447，MobaBattle 简英 720p 与 1080p。附共用加载页 FpsMatch 简中 720p 和英文 1080p。总计 6 段、509 次指针、240 张画面。[249 项实机校验](unity6-moba-long-names.sha256)。对应画面见 Loading、Prompt、Impact、Summary、Finish、Report、Performance 与 Replay。Main 的 MobaSpectate 和 MobaDetails 均通过，[编辑器及之前失败日志校验](unity6-moba-name-checks.sha256)。十人均在实况栏出现，首击按实际参战人数排版。满员同时交锋、音效另核。

## 12 月 31 日，交锋操作音

`7b1350dd`。原版 `UIMobaSimBattleOptionItem` 的七个选项与 `UIMobaSimBattle`、`UIMobaSimBattleNew` 的确认、快速结束、返回、撤退提示使用 click1。原 click1 预制体引用的 Click12 与迁入的标题和生涯点击音逐字节相同。交锋复用 `LegacyTitleSettingsView.PlayClick` 和现有音量设置，读档恢复待确认状态只预览。

`Review-31-1503`，同源输入 `77c78ed5083cc143`，两种语言各 1280×720 与 1920×1080，共 4 段、287 次指针输入、131 张截图。每种受测操作只触发一次，隔离用例临时静音跳过时为零次，随后还原。按日志中的 `Battle click1 confirmed` 判断，未做人工听感验收。本次画面早于熟练度色条修订。见 [校验清单](unity6-moba-click-sound.sha256)。

## 12 月 31 日，交锋的熟练度、局内等级和选手姓名

`b75a53b7`，输入 `2d138292926da419`。更正上文的昵称小条处理。原版 `UIMobaSimBattleHero.Show` 调用 `UIHeroPoolItem.Show`，头像色条显示选手对英雄的熟练度，局内等级在单独的 Level。双方下令和结算现在沿用禁选的六档文字和颜色，把动态 Lv. 放在血量条。名字仍见于中央资料、详情、战果和记录。战果等级层不接收点击。

- UI45 对照目录为 `NativeUI/Test/{ChineseMobaRetreatH30,EnglishMobaRetreatJ30,ChineseMobaRetreatJ301080,EnglishMobaRetreatJ301080}/Odds.png`。新版见 `Review-31-1507/Standalone/Screens/MobaBattle{Prompt,RetreatOdds,RetreatReplay}-语言-分辨率.png`。简中、英文各 1280×720 和 1920×1080。英文 1080p 撤退回看含十人、两队多档熟练度及不同局内等级。核过色条整行、战果血条、点击详情与返回。队名、中央详情、撤退解释和战果导航保留移植版补充，非像素复刻。
- 隔离 Win64 共 4 段、299 次指针、132 张图。编辑器 MobaSpectate、MobaDetails 同源通过，核对选手英雄熟练度与对位关系。结合前述三种命中、长姓名、效果滚动、撤退、战报回看和返回，UI45 所列入口按本轮实屏验收。此项不代替 MOBA 赛季长测。见[校验记录](unity6-moba-battle-mastery.sha256)。
