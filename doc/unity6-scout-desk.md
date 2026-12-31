# 球探考察的俱乐部与选手长名单

## 1 月 1 日　派单时查看和编辑选手

原版 `UITransferObserverInvestigatePlayer.ShowTeammember` 打开选手资料时，左侧的 `UIObserverTaskPanel` 留在屏幕上。旧迁移页会盖住分析师，只剩一张摘要卡。`71bacd08` 改为沿用原版 `player_side` 和 `player_information`，保留已选分析师、任务按钮和返回位置。可看总览、能力、合同和人际关系。关系仍受了解度限制，零了解度也不显示潜力目标的条数。上游邮件或合同会虚化，迁移版保留费用、考察周期及退役风险说明。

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
