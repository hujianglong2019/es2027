# 球探考察的俱乐部与选手长名单

## 1 月 2 日　普通版复核派单和资料层

[06:41 普通版](unity6-jan02-preview.md)从前版已关注的 Faint 开始，[完整资料](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/r08.jpg)已无底层名单。选择球探后[确认七天派单](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/r10.jpg)，[退出重开](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/s08.jpg)，[撤销](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/s10.jpg)后仍定位同一人，名额 [0/3](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/s12.jpg)。再次退出，三份 JSON 与派单前逐字节相同。另有 ListedTransferFilters 两次和 TransferScreens 一次，[六项校验](unity6-scouting-editor-checks.sha256)。包含早期输入，不能替代当前单包验收。

## 1 月 2 日　球探桌打开资料与返回

06:04 普通版，[Amaya 的原目标](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/r06.jpg) → [点 Ending 队徽](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/r07.jpg) → [Faint](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/r08.jpg) → [回到 SandeN](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/r11.jpg) → [定位关注的人](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/r12.jpg)。重开后可取消关注并派球探。

[派单后打开资料](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/t10.jpg)和[撤单后的资料](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/t13.jpg)可见后方名单。此前点击路径通过仍漏掉这个显示问题。`c9f1c4a3` 在原版资料打开时隐去并禁用底层名单，返回恢复交互和位置。Review-02-0611，Finance 输入 `f4221c914f71813d`。两项目简英 720p、1080p 等共 10 段，1,518 次指针、766 图，断言覆盖层透明度和射线拦截。修正后 [MOBA](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0611/Standalone/Screens/PlayerMarketDeskTarget-zh-1280x720.png)与 [FPS](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0611/Standalone/Screens/FpsMarketDeskTarget-en-1920x1080.png)。[785 项校验](unity6-scouting-profile-cover.sha256)包含修前两帧。

## 1 月 2 日　从球探考察的队徽进对手俱乐部

`beba3568`。[05:31 普通版旧入口](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/r17.jpg)还能看到大块单色操作。按 UIClubIcon 的 UITeam 入口，在每行队名左侧绑定队徽，队名仍负责选择考察对象。自由球员搜寻、安排、撤回和其他操作分别取自 free_market、observer_search 及 market_filter_conditions 的原控件。考察工作区拼合这些原控件，并非原版有同样的独立面板。切换档案前移除上次队伍层。

[原版队伍](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseRivalFps30/RivalTeam.png) · [末队和末位选手](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0549/Standalone/Screens/PlayerMarketRivalLast-zh-1280x720.png) · [点队徽](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0549/Standalone/Screens/PlayerMarketRivalClub-zh-1280x720.png) · [英文资料](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0549/Standalone/Screens/FpsMarketRivalMember-en-1920x1080.png) · [返回原位](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0549/Standalone/Screens/PlayerMarketRivalClubBack-zh-1280x720.png)。

Staff `ec2dc5df628e36a8` 共 12 段、1,630 次指针、835 张图。PlayerMarket 和 FpsMarket 覆盖简中、英文 720p 和 1080p。点最后一队、最后一位成员，再从队徽看该队首位，依次关闭两层，校验原昵称、两列滚动位置差小于 0.5、资金、积分与日期。另测考察调动及来信。[911 项校验](unity6-scouting-rival-club.sha256)相对 Builds/Session-20261226，含原版 8 组 56 图、旧页面及音量 0 的 Win64 测试。编辑器的三参数市场入口保留，返回对手改用专门入口。关注图标校验按 Unity 的空对象规则过滤无图底层，仍要求关闭后 0 个、重开后 1 个选中标记。

## 1 月 2 日　零了解度时保留尚未看清的目标

`6555d990`。派单页和自由市场对同一位待考察选手应给出相同的信息。按原版 `UITeamMemberEvaluation` 和 [8 组原版对照](unity6-market-player-profile.md)，每个目标各占一行。当前评分按总体了解度大于 0 显示。目标星级按潜力了解度达到 10% 显示。条件和难度只显示前 ⌊潜力了解度 × 目标数⌋ 行。显示未知、已知、再未知时，沿用同一个遮挡文字。没有目标才显示“暂无潜力目标”。

[683 项校验](unity6-scout-goals-refresh.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。原版 `NativeUI/Test/*ScoutedD31*` 双项目简英两档 96 图。Win64 `Review-02-0345` 输入 `88ddaa8778b09f90`，简中和英文 × 720p 和 1080p × MOBA 与 FPS × FreeScout 和 ScoutMail 共 16 段，908 次指针、564 张图，测试进程音量均为 0。两个目标的样本看 Goals0、9、10、50、100。另从调查目标进资料，再返回派单，检查未知字段和空目标互斥，没有额外保存。

## 1 月 1 日　点分析师和考察目标

17b24a93。对照 UIObserverTaskPanel 的两张原卡，在考察台显示各自的头像、国籍、年龄与对应职责或星级。点分析师查本人、合同或任务，点选手查对应资料。界面传入的 0 代表当前任命，打开资料时解析为该分析师的实际 ID，避免点到另一人。查看和返回都不重新派单。

[2125 Teams](unity6-scouting-desk-cards.sha256) 与 Cups 的 TransferScreens 同一输入 72e6eab5f4954761。PlayerMarket 与 FpsMarket 跑简英两档，MobaStaffUnlock、FpsStaffUnlock、MobaScoutMove、FpsScoutMove 交叉语言尺寸，合计 12 段、1454 次指针、734 张图。完整经营校验另看[复开市场](unity6-market-reopen.sha256)。

## 1 月 1 日　翻看三批报告

- 本轮修复了历史也按三个在办名额截断的问题。分析师任务页打开历史后，先保留当前任务栏，再按完成日倒序，每组三名。已完成显示报告日期，不出现取消。每位分析师对同一名选手保留最近一次状态，未新增重复派单的逐次档案。离市对象不可继续操作。原版的当前任务和空位见[两栏任务页](unity6-analyst-desk.md)与[派单和取消](unity6-analyst-slots.md)，往期分组是迁移版扩展。
- 从开档连续派三批不同选手，按经营日推满 21 天，再开一个新任务。经界面滚到第九份报告，打开同一名选手，关注后读档，核对资金、在办数量和返回路径。简中、英文 MOBA 和 FPS 各跑 1280×720 和 1920×1080。隔离 Win64 输入 `73863c148926ad3b`，目录 `Review-01-0238` 与 `Review-01-0239` 的 `Standalone/Screens` 下见两个项目的 ScoutHistoryReports、Oldest、Read、Active。连同跨年和换队共 24 段、532 次指针操作、128 张图。首轮 `Review-01-0235`（`9f1d4e39685ee444`）另跑历史、跨年、退役 12 段、314 次指针操作、96 张图，已在终版把完成提示移到姓名下方。
- [279 项校验清单](unity6-scout-history.sha256)涵盖两轮和对应构建记录，另附之前的战棋视图与两次转会界面编辑器结果。原版和 Win64 的资料、金额、续约跨年、在途退役及换队对照分别见下方对应记录。UI06 的入口与状态已核完，跨赛季所有交易组合仍由 A12 单列。

## 1 月 1 日　续约后的跨年考察

- 从真实经理开档按五年验证的赛程和受控赛果推进。签下替补补足空缺，给原分析师续约，2017 年 12 月 31 日考察其他战队的同一名目标。输入生成只在隔离副本执行。两份快照均从标题页进入，开局准备阶段确认积压的合同、解约、杯赛和解锁通知，暂缓交流邀请。未将积压信件处理计作鼠标测试。
- 隔离 Win64 `385d364cfd3b3aeb` 在简中、英文各 1280×720、1920×1080 运行 MOBA 和 FPS，共 8 段、372 次点击、48 图。每天操作继续、暂停和必要回信。12 月 31 日看目标和剩余 7 天，1 月 1 日重读仍为同一分析师和目标，剩余 6 天。1 月 7 日恢复档余额与当前一致，任务空位恢复，历史仅一份，报告按能力和潜力各自加成并封顶。初次校验错误地要求已到 100% 的能力继续上涨，已按原公式复核。
- [66 项 SHA-256](unity6-observer-year.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226/`。脚本、样本及校验表中所列文件均已核验。此版仍把最近报告列在三格中，较早报告入口另补。

## 1 月 1 日　派单时查看和编辑选手

原版 `UITransferObserverInvestigatePlayer.ShowTeammember` 打开选手资料时，左侧的 `UIObserverTaskPanel` 留在屏幕上。旧迁移页会盖住分析师，只剩一张摘要卡。`71bacd08` 改为沿用原版 `player_side` 和 `player_information`，保留已选分析师、任务按钮和返回位置。可看总览、能力、合同和人际关系。关系仍受了解度限制。此时的版本在零了解度隐藏目标行数，经原版实屏复核已纠正，见本页 1 月 2 日记录。上游邮件或合同会虚化，迁移版保留费用、考察周期及退役风险说明。

资料编辑支持放弃或保存。保存后立即写入恢复档，刷新两侧和原信，单独返回不派单。对手和自由选手均查了取消，实际改名、读回和付费签约使用自由选手。签字费流水保留成交时昵称。老档缺少该字段时，仅在同一球员的已存改名、日期、科目和金额相符，且原名无对应收据时，采用改后的名字。老档中若改过数次且成交时的名字已无法从记录确认，不推测中间姓名。

首次在 `bd74207895aaf845` 的 720p 和 1080p 简中 MOBA 复现改名签约后账簿重建失败。修复后输入 `85a6f233f22ae63d` 的 `MobaScoutMail`、`FpsScoutMail`、`MobaObserverExit`、`FpsObserverExit` 在简中、英文的 1280×720 和 1920×1080 共 16 段、600 次指针、364 图全部通过。八次签约均覆盖补旧字段、签后第二次改名、重读金额，以及拒绝损坏的扣款。兼容分支使用移除新字段后的隔离样本。MarketRoster 和 Finance 编辑器检查通过。

[472 项 SHA-256](unity6-observer-profile.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226/`。包含原版隔离副本双项目双语两档共 64 张图、原始对照脚本、两份失败记录、修复后的截图和日志索引，并补前一输入 `ad157103a86ca400` 的 TransferScreens 检查。逐项校验并核 428 张图的尺寸及非空画面。这里没有将旧输入的长测记成新输入的验证。

## 1 月 1 日　考察对象退役

- 之前在关窗期打开考察报告，只会看到转会窗已关，不能判断等下一窗是否有用。现在转会与职员的考察行、球探页写明即将退役，报价说明优先显示退役原因，并禁止从该报告报价。仍能查看能力、管理派单。安排考察页说明退役后考察中止、名额释放。不预告具体退役日，不覆盖分析师离职和名额不足等阻止操作的原因。
- 复用五年检查的真实日历、转会和赛季登记规则，按受控赛果走 2017 至 2018，年底前为分析师续约，跨年读档，找到 2018 年 5 月 31 日两名可考察、次日退役的 AI 替补。样本生成用隔离编辑器加临时导出方法，基础输入 `aa2bfa38397f1ee3`，保存真实待考察档。非任意改写退役记录。
- 输入 `ad157103a86ca400`，隔离 Win64 通过标题菜单进入两档。转会 → 分析师任务 → 考察对象 → 管理考察 → 返回，确认任务和资金保留。分支一通过管理日结推进至 6 月 1 日，核对已释放，读档后原编号不可派单，接替者不继承任务。分支二实点取消和确认，读档无占用。次日分支为运行时规则检查，未把它记为逐天点击。另复测两项目中途换队和原买家报价。
- [109 项校验](unity6-scout-retirement.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。Review-01-0147 下 MobaObserverExit、FpsObserverExit、MobaScoutMove、FpsScoutMove，简中和英文 720p、1080p，16 段、184 次指针、80 图。参照 Tasks、Profile、Manage、Return、Stop 和 Cancelled。含 MarketRoster、样本与导出源校验。

## 入口及对照

经理 → 转会 → 球探考察。原版转会选手列表的 `TeamMember/Scroll View` 使用遮罩、纵向滚动条和每条 60 的高度。原版[分析师任务](unity6-analyst-desk.md)和[三个考察位](unity6-analyst-slots.md)有各自的入口。按联赛浏览俱乐部、选人和跟踪任务的三栏总览是迁移版扩展。

- 原来两份名单分别按队数和人数均分空间，人数越多，行高越小。本轮直接实例化转会页的滚动容器和滑块。两栏独立滚动，选手、国旗与关注开关共用同一份内容。
- 关注未选中的末行不改变当前资料和滚动位置。跨队定位和从考察位打开人员时，选中行自动回到可见范围。原有玩家编号定位和离队后选择仍由原逻辑处理。
- 这次未改原版交易价格、技能、球员生成、转会窗口与存档格式。

## 验证范围

`af42931c` 输入 `725d28dd7b53305b`，MarketRoster 通过。隔离 Win64 `Review-31-0730` 中的 PlayerMarket 与 FpsMarket 实走简英 × 1280×720、1920×1080，共 8 段、992 次指针、536 张图，计数涵盖整条市场路线。对照 Screens 中各项目的 Rivals、RivalLast、SlotsFull、SlotConfirm、SlotsAfter。

- 滚轮经真实命中的行向下滚动，选末队，滚到最后一名选手。对其关注、恢复关注状态，检查未跳到队长，再点末名打开匹配的资料卡。验证姓名与关注控件纵向对齐，回首队可见第一名选手。
- 这些样本包含首发和替补。超长自定义名与其他季节的数据不从本次 Win64 的结果外推。跨赛区与升降级另查 ListedTransferFilters。
- [549 项校验表](unity6-scout-desk.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　赛区和合同补测

同一输入 `725d28dd7b53305b` 的 ListedTransferFilters 在 Play Mode 跑完 MOBA 和 FPS 的名单、球探、跨赛区接洽、自由选手与预签、宣传、空缺及续约检查。挂牌筛选、购买与重读通过。Tutorial 另核经营赞助、训练研发、报告及已完成引导读回。属于流程检查，桌面范围沿用上文。

[源文件清单和两份日志校验](unity6-scout-divisions.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。

## 12 月 31 日，派单后选手换队

- `e6bf1a3a`。挂牌池里其他俱乐部出价时，球探仍跟进原队。交割后，转会中心与球探任务显示“已转会 / Transferred”，个人资料给出交割日、原队和新队。依据成员编号及最近一次派单日找已交割记录，不把已撤单、未交割或重新派单前的旧交易显示为本次转会。
- Review-31-1035 使用 Ledger 输入 `b9edadb7cafcc20a`。MOBA、FPS 各简英 720p 和 1080p，8 段、72 次指针、32 张图。用挂牌池的真实待交割出价派单，交割后从继续游戏进入分析师任务。Tasks、Profile、Offer、Terms 核对剩余天数、买卖双方、报价对象、合同选手和取消返回。余额、积分与日期不变。两项目此样本都有新报价，暂无报价的分支未计实机通过。
- 另一条隔离存档由玩家补足所需杯赛积分并实际购买，验证只留一名队员，AI 竞价取消且考察位释放。原分支完成后读回仅一份进度，重派不重报旧转会。跨季退役与换队组合另验。
- 原编辑器检查仍按字段读取 Candidate.Player，已改用现有属性读取。Release 输入 `4a177ac3c6e47fee` 的 ScoutSearch 和 ReserveAuction 通过。[48 项校验](unity6-scout-transfer.sha256)含该项早期失败记录，证据相对本机 Program/ESCUnity6/Builds/Session-20261226。

## 12 月 31 日，目标退役时释放球探名额

- c58be601 为现有退役换人和考察任务增加跨季回归，未修改玩家规则。MOBA 开档购入一名对手替补，控制本队赛季结果，按人员续约流程留住 2017 年 12 月到期的球探。进入 2018 年，23 名 AI 选手提出退役，23 人得到接替，其中 18 人来自境外队伍。
- 5 月 31 日派球探考察一名次日将退役的 AI 选手，保存、读档后仍占一个名额。6 月 1 日完成退役后立即检查，再读档复查。球探空闲，旧编号无法再派单，接替者不继承考察报告。这名选手与前条转会测试的目标分开取样。
- 编辑器 LegacyOpeningRegularSeasonValidation.ValidateAiRetirement 通过。[源码清单与日志校验](unity6-scout-retired.sha256)相对 Program/ESCUnity6/Builds/Session-20261226 的 Ledger 目录及其父目录。首次未续约没有可用球探的运行未计入。此项未覆盖 FPS 退役当天的相同组合或玩家界面。

## 12 月 31 日，签约前的队内关系预览

在球探报告、自由市场、挂牌及其他球队球员资料中点“查看关系”。当前能力与潜力了解程度平均达到 50% 就能进。头部名单的第一格是候选人，后接本队首发和替补。点名单切换图中心、右侧资料和情绪，点关系网头像只换资料。名单和关系图分别支持横向滚动和光标处缩放。未完全了解时遮住候选人的潜力。未签约时四项团建都上锁，薪资和出场诉求可收起，不能从预览发起谈判。

- 原版对照为 UITeamMemberInvestigate.ViewRelation、UITeamRelation.Show 和 ResetEmotion、UITeamRelationActivityItem.Show、UITeamRelationPlayer.OnClick。保留独立 Target 槽、选中标记、星级、从 150 度展开的连线、每五点一段、关系文字、情绪条和原资料页。原版关窗时右栏可能停在刚查过的队员，本次关窗回发起预览的球员，保留报价和考察上下文。
- 隔离原版在简中、英文各 1280×720 和 1920×1080 跑 MOBA 和 FPS。把了解度分别设为 33.5% 和 50%，通过原入口触发名单、图中头像和关闭。NativeUI/Test 下 Chinese 或 English，FPS 追加 FpsLab，接 MarketRelation31，1080p 追加 1080。查看 Locked、Half、Candidate、ClubMember、CandidateAgain、GraphMember、Close。[原版 56 张截图、8 份日志及采集代码校验](unity6-candidate-relation-original.sha256)。
- 11cbdf2e，输入 0babf9a5111c80bf。Review-31-1553/Standalone/Screens 下 MobaRelationFull、FpsRelationFull、PlayerMarket、FpsMarket、MobaIdentity 和 FpsIdentity。简英双尺寸 24 段，1,640 次指针、952 图。另在相同输入通过编辑器 TransferScreens。满员档签满十人，当天市场耗尽后等次日补货，核对候选人加十名队员、最后一名替补、缩放、返回、资金、杯赛积分及关系数据不变。
- 858f9b11，输入 6a0594fb340f6fb0。逐图检查发现还漏了原情绪条，补回同一原版控件。外队和自由选手与资料页一致使用平静表情，不按市场编号套本队诉求。本队成员绑定真实情绪，跟随关系图中心。Review-31-1558/Standalone/Screens 同名满员两项目简英双尺寸 8 段，另加英文 720p 自由市场、中文 1080p FPS 市场、英文 1080p MOBA 资料及中文 720p FPS 资料，共 12 段、516 次指针、286 图。复核标题、表情、两次收折和只读限制。
- [两轮 Win64、编辑器与输入共 1,282 项校验](unity6-candidate-relations.sha256)。两份清单均相对 Program/ESCUnity6/Builds/Session-20261226。早期的空关系标签、空市场及滚轮方向写反的检查均未计入。此次名单未自然触发双诉求，未把主列表及所有跨季的人事路径计为通过。
