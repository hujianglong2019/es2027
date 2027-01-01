# 从玩家截图复核二级页面

## 1 月 2 日　战队奖金回单和流水的点击范围

UI153，`04f867d6`。从赛季流水访问已过期的战队赛季结果，沿用原版 Content_TeamSeaonEnd 的[前三名栏](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0655/Standalone/Screens/MobaFinanceArchivedPrize-zh-1280x720.png)，按队伍编号查看[冠军](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0655/Standalone/Screens/MobaFinancePrizeTeam1-zh-1280x720.png)、[亚军](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0655/Standalone/Screens/MobaFinancePrizeTeam2-en-1920x1080.png)、[季军](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0655/Standalone/Screens/MobaFinancePrizeTeam3-zh-1280x720.png)和成员，关窗返回原笔。保留赛季、金额、时间和入账状态。回单没有重领奖金的按钮。

日期、科目、事项和金额都可查看有回单的流水，只显示一页时隐藏分页。用两笔相邻 FPS 代言收入核对四列命中同一行，避免跨行误点。Win64 将查账日置于原信过期后，不推进经营日。[06:55 校验](unity6-finance-podium-clubs.sha256)含 10 段、312 次指针、149 图与公关复验。

## 1 月 2 日　纯色替代页复核

从 9,742 个带语言和分辨率的画面键合并运行编号，按页名、语言和分辨率取最近 4,724 个键。按用户截图附近的背景、按钮和列表色初筛 27 个可疑项，缩图为 128×72、最近邻。对照新画面，25 项（含回单和战棋）已不再命中。余下两项是历史留图或改名，补跑相同入口。

- 战棋弃牌详情的[旧图](../Program/ESCUnity6/Builds/Session-20261226/Review-01-1456/Standalone/Screens/DiscardDraftCompare-en-1920x1080.png)与[新图](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0648/Standalone/Screens/DiscardDraftCompare-en-1920x1080.png)。另查[完整对比](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0648/Standalone/Screens/EncounterFullComparison-en-1280x720.png)。
- 英雄技能的[旧图](../Program/ESCUnity6/Builds/Session-20261226/Review-30-0244/Standalone/Screens/MobaSkillsCompare-en-1280x720.png)与[新图](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0648/Standalone/Screens/MobaSkillsCompareSkill-en-1280x720.png)。新截图名多出 Skill。
- [06:48 复核清单](unity6-reference-blue-recheck.sha256)含两张旧图。与 06:41 同输入，7 段、517 次指针、202 张新图。此方法只能发现相近配色的替代页。入口、遮挡、滚动和交互仍需分别比对原版并实操。

## 1 月 2 日　从主窗口继续点到二级入口

在工作树运行 `python -B Program/ESCUnity6/Migration/Validation/audit_ui_parity.py --strict --screens Program/ESCUnity6/Builds/Session-20261226/Review-02-0401/Standalone/Screens`。可在参数后追加多份截图或目录。仅这一选项用到 Pillow 9.1 以上。目录递归取 PNG，找不到图片或无法读取时报错。默认静态检查仍不依赖 Pillow。

脚本将图片按最近邻缩到 160×90，检查旧财务页同时出现的底板、按钮填色，以及旧转会页的选项行。任一组颜色占比达到 4% 即列入人工排查。游戏里也可能正常用到相同颜色，颜色结果不影响退出码。动画、遮罩、压缩、缩放和不同颜色均可能造成漏检。按同一版本的真实操作逐页核对，并保留入口、返回、选中项和账本变化。

- 已用反馈截图和 Review-01-1939 的 FpsTermsChooseSlot 验证两种旧式样均命中。Review-02-0331、0342、0345、0401、0402 共 1,711 张 PNG 未命中。这些测试不含所有入口。
- 新增实点“自由市场 → 选手本人 → 阵容与合同 → 预选位置 → 改回替补”。Review-02-0405 的 FPS 实际命中 Squad、Planned 和 Bench 三图。MOBA 初始列表滚动位置不同，首项被裁掉，需先滚到目标再点。此批仅作修复前对照。

## 1 月 2 日　按反馈的日期、金额、赞助商复现

[湖秀科技首笔签约和重开](unity6-sponsor-payments.md)验收两条路径。从报价信签约查流水，以及重新启动后从赛季财务按类别查看。另一份续季档实测下拉切季、回到原高亮行。杯赛实测旧版第二处穿透，赛事详情和签表已遮住赛前页。[普通包、对比位置和校验](unity6-jan02-preview.md)。

## 1 月 1 日　从按钮到选手本人

[UI115 分析师和考察对象](unity6-scout-desk.md)及 [UI116 MOBA 双方首发](unity6-cup-preparation.md)分别按当前任务和对战名单找人。验收看点包括人物是否正确、对手保密、是否误开合同或再次派单、换人后阵容与资料是否一致。FPS 倍速特效、研发悬停和战棋头像遮挡分别见 UI112–114。

## 1 月 1 日　对比页和团建人选

- UI109、110　原版 UITraining 中的 UITeamTacticsDevelop、UIHeroSkillResearch、UITeamTacticsDevelopFps、UIMapKnowledgeResearchFps 与 UIFpsMapSkillResearch 提供卡片和申请页。原版没有同布局的并排对比窗口。保留迁移版增加的比较入口，使用原版选手脸、技能类别、英雄或定位、五星效果条、地图、教练及成果卡。已学技巧悬停和总览使用同一技能预览，只在已选英雄适用时按该英雄算效果。FPS 分开当前研发消耗与已完成成果，切换目标不领取、不遗忘。主申请和领取的规则未变。
- [22 段验证](unity6-research-comparison-cards.sha256)　2109 Visual 98fb324be14de6e4 跑 FpsDiscard、FpsResult 简英双档。2110 初稿可运行，但橙色勾盖住页签。改为底边细线并检查高度和文字，2114 Ledger f9a5461a560307e9 再跑 MobaDiscard、MobaSkills、MobaResult 简英双档及两条 FPS 交叉流程，合计 907 次指针、553 图。核对 Plan、HeroPlan、AtCapacity、CompareSkill、Compare、History、Warning 和 Discarded。
- [2123 Visual 双项目复测](unity6-research-comparison-plans.sha256) 376b3f9e2a75fbd6 的 FpsDiscard、FpsResult、MobaDiscard、MobaResult 与 MobaSkills 简英 720p、1080p 共 20 段、864 次指针、520 图。SkillPlan 按下一技巧预览材料、教练及容量，切回地图仍能领取待办，已领取库存不变。MOBA 最后一行与翻页键留出间隔，空页不响应上一页、下一页。
- UI111　原 UITeamBuilding 两排 Bg 同绑 ShowUITeamMember 和 Select。手动点组织者、参加者后打开同一个人的资料，返回保留人选，资料变更后按 ID 对齐，初次打开及从关系图回草稿不弹出。[2115 Staff](unity6-building-member-profile.sha256) 7b303943f6271d6b 的 MobaTeam、FpsTeam 简英双档、MobaRate 英文 720p 和 FpsRate 简中 1080p 共 10 段、849 次指针、414 图。Participants、PartyEdited、PartyReturn 和 FullParty 校验满员十人、编辑、返回、侧栏打开时仍能确认，含保存读回。

## 1 月 1 日　20:24 之后

[UI97–104](unity6-ui-restoration.md)补齐自由市场在职分析师、禁选与天梯悬停、赛前分析和逐局名单、FPS 经济提示、集训邀请、转会合同、全球赛公告及经理建议。原版实屏中的赛前信右侧曾有独立队名，迁移稿只剩队徽，现已补回。核对页面时请对照每个点击区，保留历史信息、资料与结算的分工。

## 1 月 1 日　队名交互复核

[UI92–96](unity6-club-links.md)覆盖联赛、杯赛、月历、主页、赛前、职工、转会历史和邮件的具体路径。原版同名控件不一定启用，逐项检查是否绑定了真实队伍，再按原版可操作范围恢复。

2027 年 1 月 1 日。16:26 普通试玩包仍可见旧面板。18:48 普通包基于 `7140aaae`，包含财务、研发、战报、训练、战棋及图鉴修订。采购和到队信在此之后。下述分批冻结的专项不能代替普通包桌面验收。图、构建记录和日志的校验路径均相对 `Program/ESCUnity6/Builds/Session-20261226`。下文 Win64 的编号对应 `Review-01-编号/Standalone/Screens`，截图名后接语言及分辨率。

## 财务流水和六类回单

玩家截图来自「赛季财务 → 流水 → 联赛赞助明细」。原版 `UISeasonFinanceReport.Show` 与 `UIClubFinanceIncomeItem` 显示汇总。逐笔核账是迁移版的扩展。旧实现关闭财务框，再拼接独立的深蓝面板。复查同构页面时又找到工资、维护、投资代言、宣传和过期联赛奖金五种回单。旧流水和回单的图已编入[533 项证据](unity6-finance-original-frame.sha256)，可对比 `Review-30-1206s/Standalone/Screens/MobaRenewalPairReceipt0-zh-1280x720.png`。

`47b35d27` 保留 UICenter、资金状况和赛季财务页签、返回、关闭、季报底图、翻季箭头与收支配色。汇总、流水、单据一次只显示一个正文。科目、页码、来源及高亮跟随返回。原版参照在 `NativeUI/Test/{Chinese,English}FinanceLab30[1080]` 的 Season、Current、Payroll、Upkeep。新增单据按相邻原版窗口、合同及邮件组件复核，不主张原版有同名逐笔页面。

| 入口 | 实际核对 | 代表截图 |
|---|---|---|
| 资金 → 赛季财务 → 流水 | 空科目、正负号、翻季、返回当前财务和已选行 | MobaFinanceEntries、MobaFinanceReturned |
| 签约 → 流水 → 一份合同 | 原 Content_LeagueSponsorGet 签约卡，品牌、期限、基础款、好感加成及已付合计，禁用重签 | LeagueQuotesSigningContract、LeagueQuotesSigningLedger |
| 续约和赛季奖金 | 切换签约、续季及奖金，原信、对应合同、待领款分开处理 | MobaRenewalPairReceipt0/1、FpsPrizeFromBusinessReceipt |
| 工资、维护费 | 员工分页，最后一人可查。八个已完工房间逐行显示并核对合计 | MobaBillsPayrollReceipt、MobaBillsPayrollReceipt2、MobaBillsConstructionReceipt |
| 投资代言、宣传 | 产品图、媒体原卡、入账或支出日期、再投禁用状态和返回 | FpsEndorsementResultLedgerReceipt、FpsPublicityReceipt |
| 邮件过期后的联赛奖金 | 复用 903 原前三名奖杯、队徽、名次和金额。用隔离样本将报表日期设为第 31 天，读回历史流水，不更改实际游戏日期。不能重新领取，进赞助页须收起奖杯 | MobaFinanceArchivedPrize |

输入 `4c1b350b0410eaef`，1824、1826 两批共 32 段、783 次指针记录、471 张图。表内主路径在简中及英文 1280×720 和 1920×1080 都实际点击，另补 MOBA 代言、MOBA 宣传、FPS 赞助信和 FPS 宣传结果。Editor Maintenance 和 Finance 均通过。首页签约样本的 $22,000 基础款加 $2,200 实收 $24,200。测试只在隔离目录使用，不提供玩家私档。

## 研发、FPS 战报与战棋

| 入口与变更 | 已验范围 | 原版及仍待核对处 |
|---|---|---|
| FPS 技巧研发选教练，`ffc05072` | [1817，53 项](unity6-fps-research-coach-profile.sha256)。`6f6b42d2c1093eb6`，一次建档加四组合，共 183 次指针记录、44 图。FpsResearchCoach、CoachClosed、CoachReturn、Active 核对资料、关闭、重新选择、在研项目 | 原 UIFpsMapSkillResearch 同次点击先 ShowStaffDetail 再 OnClickCoach。原版四组主窗在[研发对照](unity6-fps-research-native.md)。18:45 新录四组 Choice、Coach、Closed，均核到打开教练与单独关闭 |
| 分图战报 → 成长、换人和历史回看，`72e09953` | [1825，300 项](unity6-fps-result-growth-cards.sha256)。`2b9a34c1aeb081b3`，FpsCupDecider 四组合、572 次指针记录、292 图。FpsReportReadOnly、FpsIntermissionGrowth、Select、Other、Changed、Played 核对记录与当前首发分开、换人及返回 | 原 GameEndResult、Statistics、MVP、Endurance、Exp。旧记录缺上限时保留实录值。对照 FpsLabMvp31 的 MvpFirst 和 FpsLabResultMail31 的 Result，逐项复用原战报横幅、头像和能力条，换人栏为扩展 |
| 天梯战果 → 参战者，`42e643e3` | [1822，226 项](unity6-chess-participant-result-cards.sha256)。`9f123a2dda1eb4ca`，LadderPlayer、LadderTeam 英文 720p 和简中 1080p，另跑 LadderAuto 及 ChessFX，共 6 段、365 次指针记录、216 图。实点对手及己方、英雄池、返回 | 原 BattleResult 红蓝镜像、选手卡、头像、等级、位置和选框，1839 补跑简中 720p 和英文 1080p 的两模式共 4 段，232 次指针记录、128 张图 |

## 子页复测与原版补图

本节的四组合指简中、英文分别运行 1280×720 及 1920×1080。原版入口在 `NativeUI/Test` 下按 Chinese 或 English 前缀、1080 后缀定位。新增交互只对照可复用的原窗口、素材和相邻操作，不把扩展画面描述成原版截图。

- [原版依据与战果补测 170 项](unity6-secondary-ui-reference.sha256)。原版隔离副本的 FpsLabCoach01 以测试材料满足研发门槛，调用原教练按钮事件，画面记录选择、资料与关闭。简英均校验当前语言和图像尺寸。该副本停用平台服务，原日志中的统计插件初始化提示不计为游戏功能。FpsLabMvp31、FpsLabResultMail31、FullEncounter31、ResultC31 对应原版 MVP、属性条、遭遇双方与结算卡。战棋详情样本均经过红队末位、蓝队首位、英雄池和退回。
- [全队训练 181 项](unity6-training-history-frame.sha256)。原 TrainingMail31 与 FpsLabTrainingMail31 的 Report、Profile、Plan 共 24 图。旧图见 Review-31-2314、Review-31-1731。代码 `9a77dc22`，1837 输入 `a48aee9e5b234e6f`，MobaTrainingMail、FpsTrainingMail 四组合共 8 段、288 次指针记录、140 图。在 Detail、Effects、Changes、Comparison、ComparePlayer、CompareCoach、Return 逐项复核。原 UITraining、计划图标、报告能力条、头像、两类按钮与 UICenter 页签接回。本轮首测发现斜边多出的点击区域会落在相邻页，改用原有 PrepareTab 和镜像关闭按钮处理，再跑两项目。Training、Tutorial 在 1832 输入 `20b30f9976bdd578` 通过，运行文件与编辑器用例同版，1837 另增强隔离用例切人和年龄衰退断言。
- [赛前对比 286 项](unity6-encounter-compare-cards.sha256)。原 Duel01 的 Event、Ally、Opponent，另核 FullEncounter31 的 Teamfight。代码 `efbe625d`，1834 输入 `ad743245b1d90bf0`，先建经理档解锁生涯，再测 Preview-draft、FullEncounter 四组合。共 9 段、763 次指针记录、260 图。DraftCompare、DraftAlly、DraftOpponent 以及三种 Encounter…Comparison 核到双方原卡、换人、箭头、撤退、快速结算、手操与返回。原版提供遭遇卡和资料，对比区为扩展。
- [图鉴 219 项](unity6-hero-catalog-effects.sha256)。对照 CatalogB30 的 Detail 和旧 HeroCatalogGold。代码 `7140aaae`，1838 输入 `2612c7799d3162cc`，HeroCatalog 四组合及 ChessFX 简中 720p、英文 1080p，共 6 段、314 次指针记录、204 图。Detail、Talent、LevelReturn、Gold 在图鉴核对橙色加成、红色敌方效果、圆点及头像间距和图标热区。棋盘内的 SoloAttributes 同用此页，1852 相同输入补英文 720p、简中 1080p [138 项](unity6-hero-catalog-board.sha256)，2 段、194 次指针、132 图。四种组合均核对过当前等级和金钱、敌我颜色、加成与侧栏。
- [FPS 采购 165 项](unity6-fps-order-player-cards.sha256)。原 FpsLabShop30 的 Store。代码 `5e28d5c6`，1846 输入 `b3ff871be3af70f0`，FpsSpareShop 四组合加 640×480 英文、2560×1080 简中，共 6 段、546 次指针记录、150 图。Partners、OrderName、CardBuyer、CardRecipient、CardAssigned、HelmetOrders、Repriced 实点五人装备栏，核对付款、接收、撤单、换枪与护甲重新计价。核对页为扩展，原版入口是局间自定义采购。640×480 下长昵称压缩，悬停可见全名。

## 19:02 后续分支

- 旧图的蓝底候选按入口逐一复验。18:48 同源包重走续约进账、宣传结算、联赛冠军奖和跨季流水。1907 的 MobaRenewalMail、MobaCampaignResult、FpsTitlePay 和 WorldEntry 在原先出现蓝底的英文尺寸和互补简中尺寸均打开财务框。共 8 段、148 次指针、76 图，[88 项核验](unity6-finance-return-paths.sha256)。此处仅指上述八组，未把颜色采样当成通过依据。
- 天赋装备格 `db0eea2e`。原版参照为四张 Duel01/PreTalent，技能槽、空槽、选手行和职责页签沿用原版，搭档交换预览是扩展。1902 的输入 `c2c862bd9527aa27`，MOBA-save 后 Preview-draft 简英各 720p 与 1080p，关引导再拍 DraftTalents、DraftTalentPartner、DraftTalentEquipped，5 段、583 次指针、188 图。指针悬停恢复已装备组合，未写盘。Editor 输入 `a7afb0287733fc78` 验天赋 10003、30003、换装、卸下和重载，商人付款及重试回单核对解锁后余额与晨训消耗。[203 项核验](unity6-preparation-slot.sha256)。
- [405 到队信](unity6-transfer-screens.md)复看原版 Joined 后发现右侧少本队操作。已补资料编辑、挂牌、续约和解约的原按钮，1905 简英 720p、1080p 打开编辑取消、切信和查合同。由此继续查到查阅现合同时直接落在合同管理页，原版直达 UIContractPlayer。该分支分开核对。

## FPS 赛前战术的首发资料

`b2ae9e81`。原 UIPerGame、UITeamTacticFPSLineup、UITeamMemberItemBaseinfo 允许从首发资料进入编辑。现在仅本队首发使用该入口，临时换位预览不提供编辑。1912 输入 `96ba4d525f1a73ec`，FpsMatch 四组和 FpsOpening 简中 720p、英文 1080p，6 段、678 次指针、340 图，[350 项](unity6-fps-lineup-profile.sha256)。核对第二张地图上选择第三名首发、编辑取消、实际保存、概况、切回战术等一帧再点击，最后还原昵称。1908 在布局重绘前点到背景，未算入。

## 查看已签合同和返回管理

1905 在队资料直接进入管理页。1913 恢复签约原表，1927 恢复管理名单原条目和头像跳转。前者已进入 19:20 普通版，后者在下一个版本。原版的续约申请和迁移版新增只读查阅有区别，详见[转会核对记录](unity6-transfer-screens.md)。

## 核验方法

先沿玩家路径核对构建源、普通入口与实际打开的子窗口，再核对原工程挂载、模板、字号、语言、前后状态和点击区域。复用单个素材、只有顶层截图、仅编译通过、脚本可调用均不替代子页实屏。新增页面须标明扩展范围。未齐部分留在[界面逐项清单](unity6-offline-checklist.md)。
