# Unity 6 简英修订报告

按玩家看到的界面归档。修订记录保留原文与新文、依据、复现路径、验证状态和日期。相同问题更新原编号。普通新增翻译按功能合并，不逐句计数。含义不明的列入待核实，核对原版和实际行为后再定稿。不得记录真实存档内容或玩家个人信息。

## 已修订，待验收

### L001 · 自由签约与续约的单赛季合同 · 2026-12-17

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 球探 → 自由市场 → 选中自由选手 → 合同期限 | 1 seasons · Ends {日期} | 1 season · Ends {日期} |
| 转会中心 → 合同续约 → 合同期限 | 1 seasons | 1 season |
| 自由市场 → 到期日 | yyyy-MM-dd 到期 / Ends yyyy-MM-dd | {设置日期} 到期 / Ends {formatted date} |

`LegacyOpeningRecruitmentValidation.Run` 包含一赛季实际签约分支。原来两处都固定用复数。现在 `LegacyOpeningFreeMarketView`、`LegacyOpeningContractMarketView` 共用 `LegacyTitleGameSettings.FormatContractSeasons`。多赛季仍显示 2 seasons 等，简中保留 1 赛季和 2 赛季，原到期日期、金额及合同逻辑不变。

已在 `LegacyLeaguePreviewValidation.RunListedTransferFilters` 增加简中 → English → 简中往返、单复数断言，待夜间运行。共用格式断言不覆盖界面。12 月 17 日 ValidateMarketLineup 另查自由报价的三种日期顺序、简英单赛季和成交到期日。LegacyOpeningFreeMarketView 改用与现合同相同的 FormatDate，仍读 Terms.EndDate，待运行。两处界面仍需分别切换合同期限并检查到期日、720p 和 1080p 显示。

### L002 · 签约费用、续约提醒与实际阵容 · 2026-12-21

**20261221-081453 · 球员列表或合同续约 → 解约，待验**

| 入口 | 修订前 | 修订后 |
| --- | --- | --- |
| 本人合同 → 解约 | 解约 / Terminate 仅有标签，复用警告标题为「出售该选手可能引发以下队友的不满 / Selling this player may upset these teammates」 | 解约 / Terminate → 解约可能引发以下队友不满 / These teammates may object to termination → 确认解约 / Confirm termination。挂牌仍用出售标题。 |
| 费用、去向与影响 | 无确认，离队资料仍显示旧月薪和到期日 | 资金不足，违约金还差 {金额}。/ Insufficient funds. You need another {amount}. 已解约 / Contract terminated。无生效合同 / No active contract。合并记录补位、撤牌、待生效续约、特训、团建、研发、好友离队悲伤剩余天数和 30 天回签限制截止日期。 |

依据 UITeamMemberItemContractSelf、EMTeamMember.GetPenatly / Termination、LegacyOpeningContractMarketView.Sales、LegacyOpeningContractDepartures 和 TeamRelations。按当前合同扣一次，欠额为正，支出为负，保留姓名、币种、日期格式和 day / days。Transfers 待 ValidatePlayerTermination、ValidateVacantMarketSlot、ValidateRenewedTermination，长姓名、滚动、各币种和简英双分辨率待实屏。

**20261221-071345 · 本队选手资料 → 合同 → 返回资料，待验**

| 入口 | 修订前 | 修订后 |
| --- | --- | --- |
| 代言人头像 → 资料 → 合同 | team_init 的 btnRenewal、btnTerminate 保留乱码，续约键禁用 | 未到窗口「查看现合同 / Current contract」，窗口内「协商续约 / Renew contract」，已签待生效「查看新合同 / New contract」。返回资料 / Back to profile。解约 / Terminate 仍禁用。 |
| 续约后资料 | 新合同 {日期} 生效 · {金额}/月 / New contract from {date} · {amount}/month | {日期} 起月薪 {金额} / {amount}/month from {date}。日期为实际起薪日，金额按当前币种。 |

原 UITeamMemberItemContractSelf.OnClickRenewal 打开本人续约。LegacyOpeningPlayerCardState 与 ContractMarketView.Select 按 90 天窗口和新合同切换。ContractAt 在原到期日仍取旧月薪，Terms.PayrollStartAfter 供资料和协商页共用，保留签约日期与原存档。待 ValidateEndorserRenewal、VerifyEndorserProfile，另核同日续签、长金额和简英 720p / 1080p。

**20261220-201534 · 本联赛直接转会与补强，待验**

| 入口 | 修订前 | 修订后 |
| --- | --- | --- |
| 转会中心 → 合同状态 | 合同期内 / Under contract | 在约未挂牌 / Unlisted。与「挂牌中 / Listed」互斥，保留 NoFreeAgent 键。 |
| 本联赛未挂牌 → 选人 → 核费 | 原先只能进入挂牌报价 | 本联赛未挂牌 / Unlisted rivals。原队标注首发 / Starter 或替补 / Bench。未挂牌 · 原合同与费用 / Unlisted · Contract and fees。基础转会费为身价的 20%，另需杯赛积分。 / The base fee is 20% of market value, plus cup points. |
| 补强、阵容锁定或报价失效 | 暂无该主位置的合适挂牌人选，可返回自由市场。 / No suitable listings for this role. Check free agents. | 此页暂无合适的主位置人选，可切换市场。 / No candidates for this role here. Try another tab. 备赛或比赛期间阵容已锁定。 / Roster locked for the match. 该选手已无法直接转会，未扣费。 / Direct transfer unavailable. No charge. |

UITransferMarket.GetContractStatusFilter 按状态区分，UIContractTransfer 对未挂牌取系数 1。LegacyOpeningContractMarket.DirectOffers、FeeFor、CupPointsFor 与 ContractMarketView.OpenTransferReview 分列当日好感、应付、积分、原合同和本次首发安排。补强仍另列续约签字费，不随本次扣除。合同条件摘要改为字段、比较词、选项顺序。Transfers → ValidateDirectTransfer、ValidateSquadListings 待跑，跨窗、衰退日和长名待简英双分辨率实屏。

**20261220-151239 · 提前补强与承诺核对，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 现合同或续约 → 按要求补强 | 寻找达标自由选手 / Find matching free agents | 按要求补强 / Find teammates。可查自由和挂牌两类，续约开放前或已签新约时不展示虚拟续约费用。 |
| 挂牌报价及原合同确认 | 只列本次转会费和杯赛积分 | 有续约报价时另列「续约时另付 {签字费} · 两笔合计 {合计} / Due separately on renewal: {fee} · Both fees: {total}」及缺额。积分单列，本次只扣转会费及积分。 |
| 队内关系 → 阵容承诺 | 补齐后当天仍显示原人数及评级要求 | 阵容已达标，次日核对承诺。 / Squad meets the target. The promise is checked tomorrow. |

依据 LegacyOpeningContractMarketView.FindTeammate、SquadQuote、LegacyOpeningContractMarket.ApplyPurchase 及 LegacyOpeningTeamRelations.LineupConcernOn、AdvanceThrough。Transfers 的 ValidateSquadListings 待跑，另备 ValidateTeammateRequests。两窗重合时的金额、外币取整、长名、次日解除及简英双分辨率待验。

**20261220-132636 · 延后再谈、换人与多项诉求，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 合同续约 → 队内关系 | 原按钮只显示气泡，谈薪资时隐藏出场换人键 | 谈薪资 / Discuss salary、调整当前阵容 / Adjust lineup、队内关系 / Team relationships 分列。锁定或无人可换时与现合同一致。 |
| 出场 → 下次再谈 | 选手仍对出场机会不满，问题解决前无法续约。 / The player still wants more playing time. Renewal remains on hold. | 选手仍对出场机会不满。可在队内关系中再谈，问题解决前无法续约。 / The player still wants more playing time. Talk again in Team relationships. Renewal remains on hold. |
| 关系明细 → 观望 | Waiting，原薪资提示「可以尝试通过团建活动有机会消除不满，减低涨薪幅度.」 | 观望 / Reconsidering。团建调解有机会降低薪资要求或消除不满。 / Mediation may lower the salary demand or resolve the concern. 标题按当前总情绪另示。 |
| 出场承诺 → 换人 | 只提示合同不变 | 上月系列赛末局首发 {次数/系列赛数} · 至少 {比例} / Last month · Final-game starts {starts/series} · Minimum {target}。无比赛 / No matches 与记录不全 / Incomplete records 分列。换人不会改变上月出场记录，续约仍需兑现承诺。 / This change does not affect last month's starts. Renewal remains on hold. |
| 承诺逾期或未处理 | 选手的情绪无法再调解 / Further talks will not help. | {姓名}因承诺未兑现而愤怒，无法再就此事谈话。 / {name} is angry about the broken promise and won't discuss this issue again. 未处理用「因诉求迟迟未处理」 / angry about being ignored，仅指本项。 |

原 UITeamMemberEmotionItem.Show、EMTeamMemberEmotion.ExpectAppearanceRate 和 EventEmotion.Continue 对照 LegacyOpeningTeamRelations.LineupDialogueFor、AppearanceProgress、UpdateAppearanceConcerns。每项独立，天数按 1 day / N days，出场按当前合同与上月末局首发判断。ContractMarketView 复用原按钮，AppearanceDialogueView 回执按当前诉求提示。Transfers → ValidateRenewalConcerns、ValidatePlayingTimeRenewal 补按钮、状态、目标与换人断言。另备 ValidateAppearanceDialogue、ValidateSalaryDialogue。未运行，逾期回执、长名、锁阵和简英 720p / 1080p 待实屏。

**20261220-112704 · 续约前处理选手诉求，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 到期提醒或自由市场 → 续约 | 无情绪限制和返回入口 | 选手暂不续约，未扣费，未消耗协商机会。 / Renewal on hold. No charge. Offers left unchanged. 按原因列出不满、观望、愤怒 / Unhappy、Reconsidering、Angry。谈薪资、谈出场机会、谈阵容要求 / Discuss salary、Discuss playing time、Discuss the squad。返回合同 / Back to contract 不答复。 |
| 薪资对话 | 希望可以加薪{1:s} / I hope I can get a raise to {1:s}，Agree to raise | 我觉得现在的月薪{0:s}配不上我的身价，希望能涨到{1:s}。 / I think I'm worth more than {0:s} a month. Could you raise my pay to {1:s}? 同意加薪 / Approve the raise |
| 答复与回执 | 解除不满情绪，获得兴奋状态 / Player is now Excited. 原英文 Player remains Discontent, which will gradually negatively affects Morale. | 薪资问题已解决，现合同月薪已调整。 / Salary concern resolved. Monthly pay on the current contract has changed. 延后仍可再谈，团建调解可能降要求或消除不满。过期答复提示「选手情况已变，本次答复未生效。 / The player's situation changed. Your reply was not applied.」 |
| 阵容与出场承诺 | 他对战队不重要 / We can win without him. 原出场提示下月安排足够的比赛 / Letting him play enough games next month | 我们会拿个杯赛冠军证明实力 / We'll prove ourselves by winning a cup. 未出售时用阵容要求 / Squad requirement。补强达标提示次日核对。出场承诺截止 {日期}，上月系列赛最后一局首发占比须达 {比例}。 / By {date}: start the final game in at least {ratio} of the previous month's series. |

原 EMTeamMember.GetContractResponse、HaveDiscontentEmotion 与 EMDialogSystem.EndDialogLowSalary 对应 LegacyOpeningContractMarket.RenewalBlock、LegacyOpeningTeamRelations.TryAnswerSalary。现薪在前，目标月薪在后，不是增加额。其他未解事件可能阻止兴奋。LegacyOpeningAppearanceDialogueView 保留原脚本键、选项顺序和语气，按 UpdateAppearanceConcerns、UpdateTeammateConcerns 和 Mediate 显示当前承诺及调解结果。日期跟随设置，出场比例取合同约定。Transfers → ValidateRenewalConcerns、ValidateSalaryRenewal 待跑。未覆盖多项并存、出场入口、夺冠分支、过期答复、非默认币种和简英 720p / 1080p 布局。

**20261220-100136 · 自由签约和续约拒绝反馈，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 球探候选或队员续约 → 报价被拒 | 选手拒绝了这份报价，未扣费。 / Offer rejected. No fee charged. | 弹窗「{姓名} 拒绝了报价，未扣费。剩余协商机会 {次数} / {name} declined the offer. No fee charged. Offers left: {count}」，确定 / OK。仍可报价时提示「可根据条款旁的表情调整报价。 / Use the faces beside the terms to revise your offer.」 |
| 自由合同 → 次数与截止 | 无 | 协商机会 {剩余}/{总数} / Offers left: {left}/{total}。耗尽时「该选手的协商机会已用完，签约截止前无法再报价。 / No offers left for this player before the deadline.」仅在有效期覆盖下一窗口时提示下期可再报价。 |

UIContractPlayerNew.ConfirmRefuse、UpdateShowSmile 与 EMTeamMember.ContinueContract 对应 LegacyOpeningRecruitment、ContractMarket、FreeMarketView、ContractMarketView。只展示本期试过档位的反馈。拒绝计次，费用不足不计次，确认签约才扣款。Transfers → ValidateScoutOfferRefusal 待跑，未覆盖续约拒绝弹窗、跨窗仍有效的候选和双语 720p / 1080p 长名换行。

**L002 续 · 20261219-201756 · 挂牌带合同转会，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 挂牌报价 → 核对合同与费用 / Review terms and fees | 仅现合同起止、月薪、费用。原 UIContractTransfer 另列签字费、转会费 | 本次签字费 / Signing fee now，本次转会费 / Transfer fee now，违约金 / Release fee，胜场奖金 / Win bonus，联赛冠军奖 / League title bonus。原合同承诺 / Contract role 与本次安排 / Placement 分行。 |
| 费用与确认 | 转会费、余额、杯赛积分 / Transfer fee, Balance, Cup points | 基础转会费 {金额} · 当日俱乐部好感调整 {差额} · 应付 {金额} / Base fee {amount} · Club reputation adjustment {difference} · Due {amount}。还差 / Short by、扣除后剩余 / Remaining 分资金和积分。返回报价 / Back to quote，预选时确认转会并首发 / Sign and start。费用已变，未扣费。请核对新报价。/ Costs changed. No charge. Review the new quote. |
| 卖方答复 | 原 CONFIG.CONTRACT_ATTITUDE 的 “We are very interested in this Trade.”、“Without enough Cup Points, this Trade cannot proceed.” 等 | 我们对这笔交易很感兴趣。/ We're very interested in this deal. 没有足够的杯赛积分的话，交易就无法进行了。/ We can't proceed without enough cup points. 未达条件与资金不足沿用 CLUBNOTCLAIM1、CLUBMONEYSHORTAGE2 语气，英文明确最低要求和转会费。 |

依据原 UIContractTransfer.Open / OnClickOffer、CfgTransferSetting 与 english.po。LegacyOpeningContractMarketView.OpenTransferReview 按 FormatDate、FormatMoney 显示。Terms 不存历史签字费，明确本次为零。FeeFor 以成交日好感计，ApplyPurchase 只扣转会费与积分，差额按两笔整额之差显示。Transfers → ValidateTransfer、ValidatePlannedTransfer、ValidatePublicityTransfer 已补待跑。两项目简英 720p / 1080p 长队名、货币与禁签提示待实屏。

**L002 续 · 20261219-181029 · 自由签约、续约与月末工资，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 自由市场、合同续约 → 报价、现合同或新合同 | 原字段 SeasonPromotedBonus，迁移页缺第七项 | 联赛冠军奖 / League title bonus。四档均显示所选币种金额，首档为零 |
| 赛季预算 → 降档 | 只列胜奖估算，降到最低仍未计冠军奖 | 冠军奖降一档 / Lower title bonus。夺冠时的合同须持续到月末，奖金随工资支付。 / Title bonuses require the same contract at month-end. |
| 财政 → 月度工资账单 | 应付合计 / Total due，已付仍显示应付，工资为正数 | 本月合计 / Monthly total，支出按原交易行显示负数。{昵称} · 冠军奖 / {nickname} · Title bonus 单列，合计覆盖所有页。确认支付 / Pay now 后显示已支付 / Paid |

Build 3483620 的 EMCompetition.Continue 在赛季结束次日按排名首位标记全队当期合同，EMEmail.SendMonthReport 按当前合同发奖。与 CfgContractParam[6] 一致，升级本身不触发。LegacyOpeningRecruitment、LegacyPlayerOfferBudget、LegacyOpeningPayroll 与 LegacyOpeningMailbox.Payroll 分别处理档位、估算及实际支出。Transfers 的 ValidateMarketLineup、ValidateRenewalLineup 和 Finance 的 VerifyLeagueTitlePayroll、VerifyPayrollPages 已补未跑。待简英 720p / 1080p 核下拉、预算长金额、跨页奖金与支付按钮。

20261219-161112 · 自由市场 → 替补指定位置 → 比较。下方标注新选手的位置适应性。点击换人，原首发转为替补。 / Role hints refer to the incoming player. Select a slot to bench its starter. → 点位置直接换人，或先比较双方资料与胜场奖金。 / Select a role to swap now, or compare profiles and win bonuses first. LegacyOpeningFreeMarketView.ReserveComparison 按原首发 → 新首发展示胜场奖金 / Win bonus (out → in) 和同币种差额，非即时扣款。换人失败新增替补合同已到期提示 / The reserve’s contract has expired. ValidateMarketLineup 已补断言未运行，待验简英长昵称、负差额、过期反馈和双分辨率。

20261219-080538 · 自由市场 → 比较选手 → 当前名单。无风格列、关闭不带回顺序 → 风格数 / Styles、按此顺序返回 / Use this order、恢复默认排序 / Reset order。LegacyOpeningFreeMarketView.Comparison 依据 UITransferFreeMarket.SortStyle 取 Development.Styles.Count，按表头方向复制名单顺序，不锁定价格。原关闭动作保留。RunListedTransferFilters 已补简英断言未运行，待验长昵称、金额、箭头和签后回执并排时的按钮宽度。

20261219-050002 · 新签或续约 → 查看合同 → 调整阵容。「点击一行立即调整阵容。合同条款不变。 / Select a row to change the lineup now. Contracts stay unchanged.」→「点位置立即调整，点比较先看双方资料。合同不变。 / Select a role to swap now or compare players first. Contracts stay unchanged.」。LegacyOpeningContractMarketView.ShowSwaps 增加比较 / Compare，返回阵容 / Back to lineup 不换人，确认调整 / Confirm change 才执行比较中的方案。合同无效，无法调整 / No active contract 用于合同限制。RunListedTransferFilters 新断言未运行，简英双分辨率长名、位置警告与合同日期待实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自由市场 → 胜场奖金调到非零 → 报价 | 替补合同 · 转会费 $0 · 无比赛奖金 / Bench · No transfer fee or match bonus | 替补合同 · {补入首发或加入替补} · 免转会费 / Bench contract · {Fills a starting slot 或 Joins the bench} · No transfer fee |
| 首发不足五人 → 确认签约 | {姓名} 已签约并加入首发名单。/ {name} signed as a starter. | {姓名} 已签约并补入首发。/ {name} signed and filled a starting slot. |
| 首发不足五人 → 确认带合同转会 | {姓名} 已携原合同加入替补。/ {name} joined the bench on the existing contract. | {姓名} 已携原合同补入首发。/ {name} joined the starting lineup on the existing contract. |
| MOBA 续约 → 查看主位置 | 简中显示 Top 等内部键 | 上单、打野、中单、ADC、辅助，英文沿用位置译名 |

原表 CfgContractParam 第 5 项含非零奖金。LegacyOpeningRecruitment.OfferRules.Quote 按条款写入 MatchBonus，LegacyOpeningMatchMail 按胜场出场条件结算。签字费才是自由签约即时费用。RegisterPlayerRecruit 优先补首发，合同承诺与实际席位分别显示。LegacyOpeningContractMarketView 续约与挂牌共用 PositionLabel。

待验。Transfers 的 ValidateMarketLineup、ValidateTransfer、ValidateRenewal 增补正常五人开档的奖金、入队提示、积分不足和签字费检查。未覆盖缺员时两种补位提示、各货币及简英 720p、1080p 实屏，需在两项目到期离队后分别签约、买入并核对名单。

19 时补充，待验。挂牌列表「1 pts」→「1 pt」，其余保留 pts。「杯赛积分不足。 / Not enough cup points.」下新增「还差 {差额} 杯赛积分。 / You need 1 more cup point. 或 You need {n} more cup points.」。ValidateTransfer 增零积分差额断言。成交后按 TryBuy 前后余额和积分之差显示已付、已用与剩余，沿用 FormatMoney。Listing.HasCash 比较未取整报价，TrySpend 扣整额 Cash；余额正好等于 Cash 而校验未通过时新增取整说明。未改判定，临界余额、单积分与各币种待实测。

12 月 17 日 01 时补充，待验。MOBA、FPS 共用以下修订。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自由签约或续约资金不足 | 签字费超出可用资金。 / Insufficient funds for the signing fee. | 签字费还差 {差额}，请降低签字费或补足资金。 / Short by {amount}. Reduce the signing fee or raise funds. |
| 续约被拒，最后一次机会用完 | 本转会期的协商机会已用完。 / No offers left this window. | 选手拒绝了报价，未扣费。本期协商机会已用完。 / Offer rejected. No fee charged. No offers left this window. |
| 邮件打开续约页面 | 返回市场 / Back | 返回邮箱 / Back to mail |
| 签完返回同一封提醒 | 请及时完成续约。 / Renew it before it expires. · 续签合同 / Renew contract | 已续约，新合同至 {日期}。 / Renewed through {date}. · 查看合同 / View contract |
| 已签新合同 | 已签新合同 · {日期} 生效 / Signed · Starts {date} | 新合同 {起日} 至 {止日} / New contract {start} – {end}，另列「自 {日期} 起按新月薪结算 / New salary applies from {date}」 |

12 月 17 日，原来仅有五名首发时显示「无人可换 / No substitutions available」，现可点「调整当前阵容 / Adjust lineup」。原「取消换人 / Cancel substitution」改为「取消调整 / Cancel changes」。点选前列出双方姓名 → 新位置或替补 / Bench，点选后显示「阵容已更新 / Lineup updated」。LegacyOpeningContractMarketView 复用 ExchangeMobaStarters 和 TryStartReserve。MOBA 按 LegacyOpeningMobaTacticsPanel.RefreshLineup 标注非主位置 / not primary，FPS 按 CreateFpsStarter 核对全部擅长位置，非擅长 −10% / off-role −10% 只指开赛能力。自由市场与合同列表同步显示位置。待验 Transfers → ValidateStarterExchange，另查长姓名、满十人和双语实屏。

LegacyOpeningContractMarket.TryOfferRenewal 拒绝只记协商次数，TryRenew 成交才付签字费。ContractAt 在原合同最后一天仍用原薪，故单列新月薪起算日。合同页与提醒日期走 FormatDate，金额走 FormatMoney。LegacyOpeningMailbox.RefreshRenewalAction 依据提醒对应的到期日、在队状态与 PendingContract 更新正文，保留历史标题和独立确认。新签回执、待续约计数、队友主位置与最低星级、查看现合同及双向换人按本项合并记录。

待测入口为球探 → 自由市场 → 签约 → 查看新签合同，以及邮箱 → 续签合同 → 比较现合同 → 确认 → 调整当前阵容 → 返回邮箱 → 次日重开。Transfers 的 ValidateMarketLineup、ValidateRenewalLineup 已加断言，尚未运行。最后一次拒绝、队友门槛、离队旧信、到期日签字、不同日期顺序与币种、两种语言 720p 和 1080p 截断均未实测。

20261217-211913 · 续约补强，待验。原来只列主位置、最低星级与人数。LegacyOpeningContractMarket.MatchesTeammateClaim 与在队计数共用 Qualifies，兼任和临时换位不计。LegacyOpeningFreeMarketView.RefreshSearch 沿用普通搜寻，完成日按 SeekDays 和 FormatDate，费用按当前两份报价分别结算。Transfers 增 ValidateRenewalSearch、ValidateRenewalRecruit，未运行。另验双项目多分析师、到期前后、差额与不同币种、简英 720p / 1080p 长名及费用截断。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 续约 → 队友条件未满足 | 仅列要求 | 寻找达标自由选手 / Find matching free agents → 返回续约 / Back to renewal |
| 暂无达标选手 | 无 | 搜寻自由选手 / Scout free agents，预计 {日期} 完成，不保证有人达标。 / Expected {date}. No match guaranteed. 晚于合同到期日时改为提示过期风险。 |
| 补签 → 调整报价 | 只列新援费用 | 续约签字费 {金额} / Renewal fee: {amount}，两笔合计 {总额} / Both fees: {total} 或两笔合计还差 {差额} / Short by {amount} for both fees |
| 补强后返回 → 可续约 | 无 | 已满足队友要求，请提交续约报价。 / Teammate requirements met. Submit a renewal offer. |

**20261218-051238 · 自由签约的阵容承诺 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 普通市场或球探来信 → 自由报价 | 固定替补合同 / Bench contract | 合同定位 / Contract role，首发 / Starter、替补 / Bench。摘要按选择显示首发合同 / Starter contract 或替补合同 / Bench contract，另列实际去向、免转会费、余额和即时签字费 |
| 接受后改条款 | 清空提示 | 合同条款已变更，请重新报价。未扣费。 / Terms changed. Submit a new offer. No fee charged. |
| 承诺首发而先入替补 | 仅报加入替补 | 追加「首发承诺仍有效，可在替补名单换入。」/ Starter role promised. Use the bench list to make the switch. |
| 首发合同 → 预选位置 | 合同承诺仍为替补。 / The contract still promises a bench role. | 确认签约后才换人。选择替补也不会取消首发承诺。 / The swap happens on signing. Choosing the bench keeps the starter promise. |

20261218-070003 待验。LegacyOpeningFreeMarketView.PlacementHint 与 Choice 同读合同下拉首项，首发承诺独立于实际位置，替补合同保留原提示。Transfers → ValidatePlannedSigning 补英文断言，待两项目简英 720p / 1080p 核两种承诺、预选、改回替补及跨日合同。

原 UIContractPlayerNew.OnClickOffer 的 lineUpType 随第一个下拉项变化。LegacyOpeningRecruitment.OfferRules.Quote 按定位计满意度，RegisterPlayerRecruit 和 TryStartReserve 决定席位。Transfers → ValidatePlannedSigning、ValidateScoutMailSigning 增改约撤销确认、费用、实际席位和重载承诺断言。两项目简英 720p / 1080p 核下拉展开、长名、缺员和签约回执。此前通过范围不含本次改动。

20261218-130002 · L002 续，待验。原 UIContractPlayerNew.PayFeeWarning 区分赛季预警和即付门槛。LegacyOpeningFreeMarketView、LegacyOpeningContractMarketView 共用 LegacyPlayerOfferBudget，按现合同 22 场、报价 1 场胜奖估算，续约含新旧合同。新增明细及降档操作共用原币种格式。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自由市场签字费不足 | 提交报价 / Make offer，接受后才提示 | 签字费不足 / Insufficient funds，报价前禁用 |
| 自由或续约最低档仍不足 | 签字费还差 {差额}，请降低签字费或补足资金。 / Short by {amount}. Reduce the signing fee or raise funds. | 签字费还差 {差额}，已是最低档，请补足资金。 / Short by {amount}. The fee is at minimum. Raise funds to proceed. |
| 两项目选人 → 报价 | 仅即付与余额 | 赛季预算 / Season budget，赛季预算不足 / Over budget，返回报价 / Back to offer，签字费降一档 / Lower signing fee；接受后改价提示重新报价、未扣费 |

Transfers · ValidateMarketLineup、ValidateScoutMailSigning、ValidateRenewalLineup 已补未跑。简英 720p / 1080p 核对长金额、最低档、续约改价及退回。第七项含义已核实，见上方 20261219-181029。

### L003 · MOBA 局间阵容、局数、续赛、胜场奖金、士气与逐局战报 · 2026-12-18

**L003 续 · 20261226-130000 · 经济图同分钟事件，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 实况或录像 | 点击标记查看{目标} / Click marker to inspect {target} | 左键查看{目标} / Left-click to inspect {target} |
| 经济图 | 无明细 | 右键查看这一分钟的全部事件 / Right-click to view all events this minute。点击英雄头像查看选手 / Click a hero portrait to inspect the player。静态战报用 本分钟事件 / Events this minute。滚动查看更多 / Scroll for more。返回经济图 / Back to chart。 |

LegacyOpeningMobaSpectatorDetails.ShowMinuteEvents 按比赛分钟 m:00 汇总，左键目标依次为阵营、位置、昵称，超过七行提示滚动。InspectMinuteEvent、ValidateMinuteEvents 未运行，待简英双分辨率核长名和返回。

**L003 续 · 20261226-121000 · 手动交锋战果和录像，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 交锋结果、录像交锋回看 | 只列战果与逐击记录，无固定提示 | 点击头像或图标可固定详情，再点取消。效果以交锋开始时为准。 / Click a portrait or icon to pin or unpin details. Effects reflect the start of battle. |

ShowBattleResult 在战果首行追加提示，不占逐击行。ShowSummary 的头像读结算帧，图标读开场 EntryEffects，沿用「交锋开始时 / At battle start」。ValidateBattleOrders 和 CheckBattleReplay 已补断言，未运行。待简英 720p / 1080p 核无出手、长名、说明换行和重开。

**L003 续 · 20261226-112000 · 观战查人，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 经济图击杀或推塔 | 仅同分钟摘要 | 点击标记查看{阵营} · {位置} · {昵称} / Click marker to inspect {side} · {role} · {nickname} |

ShowEconomy 按该队该分钟同类首条定位本局出战位。终场静态图不提示。待简英 720p / 1080p 核长名和点击。

**L003 续 · 20261226-103000 · BP 详情双方名单，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| BP 详情 → 双方队名旁 | 仅位置和昵称，无名单按钮 | 首发阵容 / Starters。五人按实际出战位展示，沿用主板双语位置、熟练度与技巧。 |

LegacyOpeningMobaDraftDetails.OpenLineup 按原 OnMemberListButtonClick 展开五人，不含替补。点对方后返回建议跟随当前对位。SelectDraftStarter 等断言未运行，待简英 720p / 1080p 核队名、列表遮挡、右键和装备返回。

**L003 续 · 20261226-093724 · 手动禁用前对比双方，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| BP 详情 → 预选禁用 | 待禁用 · {英雄} / Ban · {hero}，无对比键 | 标题待禁用 · {英雄} / Ban preview · {hero}，按钮对比双方 · {位置} / Compare · {position}。己方 / Your team、对方 / Opponent 两行均按位置、昵称、英雄、熟练度排列。 |
| BP 完成 → 点对方首发 | 己方技巧 / Your team’s skills 后跟先前己方位置及昵称 | 同标题后跟当前对位的己方位置及昵称，与头像和摘要一致。 |

LegacyOpeningMobaDraftDetails.UpdateSelection、CompareTarget 和 ShowMatchup 区分预选与确认，敌方熟练度排除隐藏技巧。ValidateBanAdvice、ValidateMatchupSkills 已补断言未运行。待简英 720p / 1080p 核长名、两行摘要、切换位置和取消重开。

**L003 续 · 20261221-090003 · 录像回看手动交锋，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 录像底栏 | 战术暂停 / Tactical pause（禁用） | 交锋回看 / Review battles。无记录时禁用，显示无手动交锋 / No manual battles。 |
| 交锋结果 | {时间} · {指令} · {战果} | {时间} · {分路}{事件} · 我方进攻 / Attacking 或我方防守 / Defending · {指令} · {战果}。录像标题为交锋 {序号}/{总数} / Battle {index}/{count}。 |
| 录像 → 交锋结果 | 实况为继续比赛 / Resume game | 录像用返回录像 / Back to replay。新增上次交锋 / Previous battle、下次交锋 / Next battle、定位到此处 / Jump to battle。 |

原 UIMobaSimBattle.Show 读取录像选择。LegacyOpeningMobaSpectatorView.BindReplayBattles 只列真实手动战果，序号从 1 起，时间为比赛分秒，攻守按本方视角。LegacyOpeningMobaBattlePlayback.BindReview 普通返回保留原播放状态，定位停在该次战果。待 RunMobaSpectator → ValidateReplay、ValidateReserveReplay → CheckBattleReplay 和额外 RunWorldCup2018 → ValidateDeciderPause。多次交锋切换、简英 720p / 1080p 底栏、日志换行和五键间距待实屏。

**L003 续 · 20261221-061851 · 逐局战报查选手和定位录像，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 详细数据 → 图例 | 黄色表示本局最高值 · MVP 从胜方选出 / Yellow marks game highs · MVP is chosen from the winning team | 点姓名查看选手 · 黄色为最高值，死亡取最低 · MVP 来自胜方 / Select a name for details · Yellow marks highs or fewest deaths · MVP from winning team |
| 概览或详细数据 → 姓名 | 仅昵称 | 逐局表现 / Game performance、当前资料 / Current profile、考察资料 / Scouting profile。第 {局号} 局 / Game {number} 后列位置和英雄，未出场 / Did not play、仅队伍统计 / Team totals only 分开。未找到当前注册时仅有比赛记录 / Match records only。 |
| 选手 → 录像、关注 | 无对应操作 | 在录像中查看此选手 / Watch this player in replay、本局无可用录像 / No replay for this game、返回战报 / Back to report、关注 / Follow、取消关注 / Unfollow。 |

原 UIEmailContentGameEndResultStat 对两队并列者全部标黄，死亡取最小。LegacyOpeningMobaResultView.ShowPerformance、OpenPlayer 和 FillPlayerCard 取该局数据，补刀和金币分列，金币截断到整数，评分两位小数。当前对手资料按经理日期和球探可见范围，录像按所选局的实际出场位。待 RunMobaSpectator 核 ValidateReportFollow、ValidateReportStarter、ValidatePerformance、ValidateReserveReplay，另待 RunWorldCup2018 核第五局。简英 720p / 1080p 的长名、图例末尾旧档提示、选中态和关闭区域均待实屏。

**L003 续 · 20261221-042529 · 交锋前看对位、逐击固定效果，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 手动交锋 → 预选 | 悬停头像查看详情，点击固定或取消固定。选择指令查看效果。 / Hover over a portrait for details. Click to pin or unpin. Select an order to preview its effect. | 悬停头像查看选手与交锋前的对位效果，点击固定或取消固定。选择指令查看效果。 / Hover over a portrait for stats and matchups. Click to pin or unpin. Select an order to preview its effect. |
| 执行 → 图标与翻击 | 点击效果图标暂停。点击头像暂停并固定详情，再点取消固定。 / Click an effect to pause. Click a portrait to pause and pin details. Click again to unpin. | 点击头像或图标暂停并固定，再点取消固定。翻看上一击或下一击时保持暂停。 / Click a portrait or effect to pause and pin. Click again to unpin. Stepping through hits keeps playback paused. 上一击 / Previous hit，下一击 / Next hit。 |
| 逐击 → 进攻与交锋开始时 | 经济 / Economy，进攻 / Attack，防守 / Defense | 装备需求 / Equipment needs，以带符号百分比表示。本击进攻 / This hit · Attack，本击防守 / This hit · Defense。交锋开始时 / At battle start 单列金币、金币提供的攻击力与生命值 / Gold, Attack from gold, HP from gold。新增对位、配合与克制名单、强势期、双特性和指令前摘要。 |

原 UIMobaSimBattleItem.ShowBuff、MobaCoreCombatBuff.GetBuffDescription 对照 LegacyMobaOriginalBattleRules.EntryEffects、AttackModifiers、DefenseModifiers 和 LegacyOpeningMobaBattlePlayback。对位从选中者攻击各对手的方向读取。保护按实际受击者显示，位置保护沿用攻击方队伍查询。连击按攻击前次数分奇偶，0 属偶数。队友影响已计入能力，不能再相加。待 ValidateBattleOrders 核双方预选、固定、翻击、重开及继续，额外 LegacyMobaOriginalBattleRulesValidation.Run 核 ± 值和保护方向。待简英 720p / 1080p 核五人长名、图标、选框及浮窗，不判截断。

**L003 续 · 20261221-022132 · 交锋选手详情与固定，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 手动交锋 → 指令预选 | 点击头像查看参战选手，选择指令查看效果。 / Select a portrait to inspect a player or an order to see its effect. | 悬停头像查看详情，点击固定或取消固定。选择指令查看效果。 / Hover over a portrait for details. Click to pin or unpin. Select an order to preview its effect. |
| 逐击 → 效果或双方头像 | 悬停查看本击效果，点击图标暂停。 / Hover over an effect icon for details. Click it to pause. | 悬停查看选手或本击效果。点击效果图标暂停。点击头像暂停并固定详情，再点取消固定。 / Hover for player stats or hit effects. Click an effect to pause. Click a portrait to pause and pin details. Click again to unpin. |
| 详情窗 → 换人、能力与技巧 | 仅中央摘要的熟练度 / Mastery | 本局 {位置} / Playing {role}，异位另列主位置 {位置} / Main role {role}。熟练度 / Mastery 与装备星条分开。士气较差，技巧未生效 / Low morale disables this skill. 与士气低落，能力下降 / Low morale reduces player stats. 分开。生命值 / HP 取当前击或战果。 |

原 UIMobaSimBattleHeroDetail.Show 与 UIHeroSkillItem.Show 显示已装备技巧。LegacyOpeningMobaMatchInput.Starter 保留当局技巧，Rules.SkillState 决定熟练度与技巧生效，SpectatorDetails.BattleCard 复用观战页的球探范围。BattlePlayback.SetPaused 取消固定后仍暂停，战果只悬停。待 ValidateBattleOrders 核两侧头像、预选和击次重开。另待低士气、部分考察、异位替补、长名及简英 720p / 1080p 实屏，未判截断。

**L003 续 · 20261221-002609 · 交锋逐击、效果与读回，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 观战 → 手动交锋 → 执行 | 交锋结果 / Battle result，直接列出所有击次 | 第 {i}/{n} 击 / Hit {i}/{n}、目标剩余生命值 {hp}/{max} / Target HP {hp}/{max}。暂停交锋 / Pause battle、继续播放 / Resume playback、快速结束交锋 / Skip to result、回看交锋 / Replay battle。继续比赛 / Resume game 仍在结果页。 |
| 双方指令与攻守图标 | 我方伤害加成 / Our damage bonus，撤退成功率 {p} / {p} chance to escape | 全队伤害加成 / Team damage bonus，描述所属队伍。预选保留概率，已失败显示撤退失败，正常交战。 / Escape failed. Fighting normally. 保护 / Protection，受到压制，本击保护不生效。 / Countered. Protection is ignored for this hit. |
| 点参战头像或查看当前击 | 生命值 / HP 直接取整 | 标签不变，正值向上取整，阵亡为 0。避免生命值不足 1 的存活英雄显示 0。 |

原 UIMobaSimBattleOptionViewer.Refresh、BattleCo、UIMobaSimBattleItem.ShowBuff 对照 LegacyMobaQuickBattle.Attack 与 LegacyOpeningMobaBattlePlayback.Inspect。先手不扣撤退回合。攻击栏按能力、特性与指令、经济、强势期、阵容、熟练度、技巧列带符号百分比，保护被压制时不参与减伤。快速结束仅跳到本次战果，零击无回看。待 RunMobaSpectator → ValidateReserveReplay、额外 RunWorldCup2018 → ValidateDeciderPause 共用 ValidateBattleOrders。简英 720p / 1080p 核双方浮窗、负号、单复数、长名、暂停后读回、焦点和快速结束，未作截断判定。

**L003 续 · 20261220-210009 · 手动交锋、重开与战果，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 经理观战 → 交锋 | 迁移版自动代选，无按钮 | 交锋：自动 / Battles · Auto ↔ 交锋：手动 / Battles · Manual。正面交战 / Fight、放弃进攻 / Call off attack、撤退 / Retreat、边打边撤 / Fighting retreat、全力输出 / All-out attack、防守反击 / Counterattack。执行指令 / Issue order 与预选分开。 |
| 选人、预选、结果 → 继续 | 迁移版只列集结及击杀，无本次指令或收益 | 未装备技巧 / No skill equipped、士气较差，未生效 / Inactive due to low morale。撤退成功率 {p} / {p} chance to escape，立即撤退 / Withdraw immediately 或 1 round、{n} rounds。交锋结果 / Battle result，经验 / XP、金币 / Gold、先手 / Initiative、第 {n} 回合 / Round {n}、继续比赛 / Resume game。 |

原 UIMobaSimBattleOptionItem、PlayerEscape、ShowResult 与 CfgMobaBattleOption 为依据。GiveUp 仅取消本次进攻。按 LegacyMobaOriginalBattleRules.ApplyOption，防守反击吸引攻击的是上单与中单，前 2 回合概率 +25%，前 3 回合全队伤害加成 −30%。边打边撤按实际回合数显示，逐击记录用实受伤害，己方经验按本次累计后取整。原键名不变。待 RunMobaSpectator → ValidateReserveReplay、RunWorldCup2018 → ValidateDeciderPause 共用 ValidateBattleOrders 和 CheckBattleReplay。简英 720p / 1080p 核六种选项、百分号、单复数、长名、低士气、日志滚动及重开焦点，各分支未逐一运行。

**L003 续 · 20261220-181726 · 局间战术草稿、另存与续赛，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 首发换人 → 战术详情 → 重开 | 确定 / OK，重开仅回战术页 | 应用战术 / Apply tactics，应用后生效 / Apply to confirm，已恢复草稿、尚未应用 / Draft restored、Not applied（分两行）。首发或指令不匹配显示草稿无法恢复、保留原战术 / Draft unavailable、Previous tactics kept |
| 详情 → 关闭或取消 | 取消将不会保存和应用所做出的改变，确定要返回吗？ / Discard these changes and return? | 放弃本次修改并保留原战术？ / Discard these changes and keep the previous tactics? 继续编辑 / Keep editing 与放弃修改 / Discard 沿用。放弃不删除另存的槽位 |
| 详情或观战战术暂停 → 自定义 | 仅位置 | {位置} 换行 {本局首发昵称} / {role} then {starter nickname}，无昵称或同名时只列位置。分路仍按位置生效 |
| 详情 → 游戏另存为 / Save as → 选中本地经理档 | 仅名称与日期 | 有草稿时增「第{局号}局 · 战术草稿尚未应用」/ Game {number} · Tactics draft not applied |
| 继续游戏、存档列表、槽位详情 | 游戏日期 yyyy-MM-dd，修改时间 yyyy-MM-dd HH:mm | 游戏日期 / Game date 随设置显示 dd/MM/yyyy、MM/dd/yyyy 或 yyyy/MM/dd。修改时间 / Modified 用本地日期及 24 小时制 HH:mm。默认档名与原版副本详情格式保留 |

原 UIMobaTacticSetting 按位置改指令，UISaveGamesItemInfo.Show 按设置显示游戏日期和修改时间。LegacyOpeningMobaLiveTacticsView 区分备战和临场，TacticsPanel.FinishSettings 确认才应用，CareerLibrary.Describe 按该槽记录标局号，TitleSaves 与 CareerMenu 按 FormatDate 显示。待 RunMobaSpectator → ValidatePreparationSettings、ValidateReserveReplay，另核 ValidateDeciderPreparation、ValidateManagerPauseSaves、LegacyOpeningTitleValidation.Validate。三种日期顺序、双语长昵称、覆盖确认与 720p / 1080p 截断待实屏。

**L003 续 · 20261220-160001 · 重开观战图表，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 经理继续游戏 → 暂停中的经济或统计 → 关闭看事件栏 | 已恢复比赛进度，点击播放继续。 / Game restored. Press Play to resume. | 已恢复图表，关闭后比赛仍暂停。 / Chart restored. Closing it keeps the game paused. |
| 经济曲线 → 悬停领先点 | {阵营}领先 {差额:N0} / {side} leads by {gap:N0} gold | {阵营}领先 {差额:N0} 经济 / {side} leads by {gap:N0} gold |
| 经济图 → 悬停击杀或塔标记 | 仅当前阵营的单类事件，未标阵营 | {分钟}:00 下按蓝方 / Blue、红方 / Red 标明行动方，先列该分钟双方推塔，再列击杀。沿用「最后攻击的选手 / Last attacking player」与「击杀 / defeated」 |

SpectatorView.ShowRecovery 按实际恢复的窗口提示，关闭只回到暂停，播放才推进。SpectatorDetails.ShowEconomy 按 GoldGap 正负取领先方，显示绝对值，持平不显示差额。按原 UITeamKillEventDetails.Show 合并同分钟记录，阵营取事件发起方。待 RunMobaSpectator → ValidateReserveReplay 核简英恢复提示，ValidateFinalReview → ValidateMinuteEvents 核本局已有标记，RunWorldCup2018 → ValidateDeciderPause 另核经济排名。悬停单位、同分钟多条事件及简英 720p / 1080p 截断待实屏。

**L003 续 · 20261220-140001 · 战术暂停中断后继续编辑，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 观战 → 战术暂停 → 经理模式继续游戏 | 确定 / OK，普通暂停提示「已恢复比赛进度，点击播放继续。 / Game restored. Press Play to resume.」 | 应用并继续 / Apply and resume。编辑栏显示 {mm:ss} · 战术暂停 · 确认后生效 / Tactical pause · Confirm to apply changes。恢复时显示 {mm:ss} · 已恢复战术草稿，尚未应用 / Tactics restored for editing. Changes not applied yet.，事件栏为已恢复战术暂停。 / Tactical pause restored. |
| 临场取消 → 放弃确认 | 取消将不会保存和应用所做出的改变，确定要返回吗？ / Discard these changes and return? | 放弃本次修改并按原战术继续比赛？战术暂停仍需冷却 5 分钟（比赛时间）。 / Discard these changes and resume with the previous tactics? The five-minute game-time cooldown still applies. |

原 MobaUIController.CallTacticPause 从开窗计 300 比赛秒，UIMobaDynamicTacticSetting.ConfirmCancel 还原后关闭。LegacyOpeningMobaLiveTacticsView.OpenLive 和 SpectatorView.ShowRecovery 仅在临场编辑时替换提示。普通暂停仍点播放，放弃框可继续编辑，应用或放弃才恢复比赛。待 RunMobaSpectator → ValidateReserveReplay、RunWorldCup2018 → ValidateDeciderPause 及简英 720p / 1080p 实屏核对时间、焦点、提示宽度、放弃和录像。

**L003 续 · 20261220-120001 · 隐藏技巧与本局装备，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 资料英雄池、BP 技巧浮窗及研发成果 | 隐藏 / Hidden | 隐藏概率 {p}% · 剩余 {n} 次 / Hidden · {p}% chance · 1 use left 或 {n} uses left。研发页说明自动选禁时对手可能低估熟练度，英雄仍可被禁用。 |
| 进度与成果 → 学习 → 已掌握 | 固定 yyyy-MM-dd，已学会，可在该技巧适用英雄的 BP 中使用。 / Skill learned. Available for eligible heroes during the draft. | 完成日期跟随 FormatDate。已学会。 / Skill learned.，按实际选用显示本局英雄 / Current hero、本局可用 / Eligible、本局装备 / Equip for game、本局已选 / Equipped 或本局已自动装备 / Auto-equipped for this game。提示同效果隐藏技巧各扣 1 次 / Playing with this effect costs one use from each of this player's hidden skills with the same effect. |

EMTeamMemberSkill.HideProbability 和 LegacyOpeningMobaDraft.ScoutedMastery 按剩余 5、3–4、1–2 次分别以 100%、80%、50% 隐藏，0 次不提示。EMCompetitionMatch 与 LegacyOpeningMobaResearch.RecordGame 按本人选用的效果编号扣次。研发页直接改装为迁移新增，沿用 SetPlayerSkill。待 RunMobaSpectator → ValidateConcealedDraft、RunMobaResearch → RunUi 和简英 720p / 1080p 实屏核对单次、长名、三行反馈、日期顺序与读档回显。

**L003 续 · 20261220-101635 · 替补英雄池技巧与自定义自动首选，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 战术或 BP → 资料 → 能力 → 更多 | 点英雄查看能力与克制关系 / a hero for stats and matchups | 点英雄后悬停技巧查看效果 / Select a hero, then hover over a skill to see its effects. 类别卡提示选择该类别的英雄 / Select a hero in this class。英雄卡按前条 L003 显示实际效果，未公开技巧标隐藏 / Hidden |
| 自定义自动 → 选手英雄池 → 选用优先级 | 拖动头像设置优先级，点击已选头像移除 / Drag portraits to set priorities. Click a selected portrait to remove it. | 编辑此英雄的优先级 / Edit hero priority，设为首选 / Make first choice，已是首选 / First choice，已满，拖动头像替换 / Full · Drag to replace。提示改为选英雄后点“设为首选”。拖到上方添加或替换，点上方头像移除。修改立即生效。 / Select a hero, then click Make first choice. Drag to add or replace. Click a top slot to remove. Changes apply immediately. |

原 UIHeroMemberScroll、UIHeroSkillItem 和 HeroSelectPick 支持查看技巧、编辑九格。下方英雄卡点选只看详情，移除须点上方槽位。首选按钮为迁移新增，LegacyOpeningMobaDraft.AdvanceAutomatic 跳过已禁用或已选用的英雄，依次取首个可用英雄。PreviewMemberSkill 按本人熟练度及士气计算，类别不套用上一英雄。待 ValidatePoolSkills、ValidateBpMemberProfile、ValidateFirstChoice 和简英 720p / 1080p 实屏核对长昵称、星数、提示遮挡、满栏禁用及返回。

**L003 续 · 20261219-210007 · 局间 BP 技巧效果、对位筛选与装备，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 详情 → 查看全部技巧 → 对位 | 点击切换本局技巧，立即生效 / Select a skill to equip it immediately | 点击装备本局技巧 / Select a skill to equip for this game。新增仅看克制技巧 / Show counters、显示全部技巧 / Show all skills、对位技巧未公开 / Opposing skill undisclosed、当前熟练度和士气下没有克制技巧 / No counters at current mastery and morale |
| 主板、建议卡或双栏技巧 → 悬停 | 仅名称和星级 | {星数} 星 · 对线效果 {等级} 级 / {n} star 或 stars · Lane effect Lv. {level}，同熟练度 · 克制 / Equal mastery · Counters、同熟练度 · 被克制 / Equal mastery · Countered by。按效果显示秒、概率、倍数、消耗次数、距离、人数及小兵收益 |
| 选手建议 BPDIALOG3、4、6–8、MORALEEFFECT_BAD、POOR | 发挥的更好、英雄和英雄技巧差不多、技巧无法有效发挥 / Hero Proficiency、pretty similar、won't be able to use my Hero Skill at its best | 我的英雄熟练度比对面高 / My hero mastery is higher、我的技巧能克制对面 / My skill counters theirs、技巧也互不克制 / neither skill counters the other、装备的技巧这局不会生效 / My equipped skill won't work this game。区分未公开、士气较差停用技巧和士气低落降低熟练度 |
| 克制说明 → 普通系、辅助系 | 普通系被其他所有系克制，辅助系受到三系限制 / Every other skill type counters Normal、can counter them | 同熟练度下爆发、远程、近身克制普通系，辅助系与其他系互不克制 / At equal mastery, Burst, Ranged and Melee counter Normal. Support has no type advantage or disadvantage. |

依据原 UISkillDetailHint、UISkillDetail、MobaCorePlayer 与当前 LegacyMobaLaneSkills、LegacyOpeningMobaMatchInput.Rules.SkillState。按 CfgMobaSkillRestrain 非空效果行和双方本局熟练度筛选，较低方按 NONE 处理。技巧星级与英雄熟练度分列，冷却按 LegacyMobaMatchClock 每步 3 游戏秒换算，30 步为 90 秒、15 步为 45 秒。待 ValidateBanAdvice、ValidateCounterSkills、ValidateSkillHint、ValidateDraftLanguage 及简英 720p / 1080p 实屏核对长提示、读档、空筛选、装备与返回。

**L003 续 · 20261219-182943 · 逐局战报终场经济与伤害，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 战报 → 录像两侧 → 终场切图 | 原观战经济、统计、比赛结果 | 经济 / Gold、伤害 / Damage、伤害统计 / Damage stats、比赛结果 / Game result |
| 战报核验与终场时间 | 新增 | 正在核验本局录像… / Checking this game's replay…，第 {局号} 局 · 终场 {分:秒} / Game {局号} · Final {分:秒} |
| 观战、录像与终场 → 伤害筛选、两图关闭 | 对英雄造成伤害、总承受伤害、关闭（英文残留中文） | 对英雄造成的伤害 / Damage to heroes、承受的英雄伤害 / Damage from heroes、关闭 / Close |
| 经济榜、伤害行 | 仅位置，未区分主位置与上场位置 | 经济榜「{昵称} · 主位置 {位置}」/ “{name} · Main: {role}”，伤害行按昵称、上场位置分两行 |

LegacyMobaCombatActor.ReceiveDamage 仅在双方都是选手时累计这两列。LegacyOpeningMobaSpectatorDetails 依据原 UITeamEconomicPlayerItem、UITeamStatisticMobaItem 分别取录像首发 MainPosition 和本局槽位，缺主位置时只显示上场位置与可用昵称。LegacyOpeningMobaResultView 用终场游戏秒数，保留分秒前导零。待 ValidateFinalReview、ValidateScorecardLanguages 及简英 720p / 1080p 实屏核长昵称、错位替补、禁用态、返回与图例。

**L003 续 · 20261219-170002 · 观战与录像属性栏，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 选手行 → 属性页签 | 选手属性、英雄属性（英文仍显示中文） | 选手属性 / Player stats、英雄属性 / Hero stats |
| 英雄属性 → 数值 | 输出能力、生存能力 | 攻击力 / Attack、最大生命值 / Max HP |
| 英雄属性 → 色条图例 | 经济、大小龙 | 经济 / Gold、野怪增益 / Monster buffs |

LegacyOpeningMobaSpectatorDetails.DrawParts 对应 LegacyMobaLiveFrame.Player 的 Attack、HitPoints 总值，非累计伤害或当前血量。LegacyMobaBalance 增益含峡谷先锋。ValidateReserveReplay、ValidateDeciderPause 经 CheckSpectatorView 补双语断言，待跑。待简英 720p / 1080p 核暂停切页、重载、录像、图例宽度和数字遮挡。

**L003 续 · 20261219-150755 · 局间换人比较与战报日期，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 战术 → 首发换人或替补资料 → 候选 | 仅昵称与位置 | 换人比较 / Compare，错位 −{比例}% / Off-role −{rate}%，若获胜，预计奖金支出 / Estimated bonuses if you win，{换前} → {换后} |
| 同上 → 换下已出场者 | 无 | 换下者已出场，仍计入奖金。每人只计一次。 / The outgoing player has played and still counts. Each player counts once. |
| 日历 → 比赛历史、MOBA 逐局战报 | yyyy-MM-dd | 设置日期 / formatted date |

LegacyOpeningMobaTacticsPanel 按 MatchInput.PositionDebuff 和 ProjectMobaSwap 对照 MatchSettlement。区分首发互换、尚未出场、合同到期、缺前局数据及屏蔽邮件，金额用 FormatMoney。LegacyOpeningMatchArchive、LegacyOpeningMobaResultView 与赛前统一 FormatDate，局数和时长不变。ValidateSeriesRotation、ValidateReplay、ValidateHeadToHead 已补待跑。待验简英 720p / 1080p 长昵称、数字单位、菜单遮挡及日期顺序。

**L003 续 · 20261219-131058 · 训练 → 英雄技巧研发 → 选择教练，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 新项目 → 教练 | 换教练 / Coach，默认首人 | 指导教练 / Research coach，未选择 / Not selected，请选择指导教练。 / Select a coach.，尚无教练 / No coaches |
| 研发摘要、总评不足 | {days} days、{stars} stars | 1 day、1 star，其余保留复数。简中天数、星级、理解消耗不变 |

UIHeroSkillResearch 以 SELECTCOACHFIRST 阻止未指定教练的项目。LegacyOpeningMobaResearchView 点头像仅预选，LegacyOpeningMobaResearch.TryStartWithCoach 校验在任人并记录姓名。RunMobaResearch、RunCoach 已补断言，待测无人、双教练切换、英文单位及简英双分辨率长名。

**L003 续 · 20261219-120002 · 战术取消确认，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 备战详情或临场战术 → 取消 → 二次确认 | 确定 / OK、取消 / Cancel | 放弃修改 / Discard、继续编辑 / Keep editing |

LegacyOpeningMobaLiveTacticsView 中 btnConfirm 丢弃未提交指令，btnCancel 留在编辑器。消除两次“取消”的歧义，未改存档和冷却。CheckLiveShortcuts 补临场断言，待验简英 720p / 1080p 两入口按钮宽度、焦点及返回。

**L003 续 · 20261219-100616 · BP 详情英雄池，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 双方英雄池 → 熟练度、定位 | 逐项轮换，结果为空无提示 | 熟练度 · 全部 / Mastery · All、定位 · 全部 / Role · All，保留六档与六种定位。没有符合条件的英雄 · 清除筛选 / No matching heroes · Clear filters |

UIHeroBanPickDetail.Init、ResetHero 与 LegacyOpeningMobaDraftDetails.Side.RefreshPool 按熟练度和任一匹配定位取交集。清除仅影响本侧。ValidateDraftFilters 待跑，空结果随阵容而定，简英 720p / 1080p 待查 Legendary、Marksman、下拉高亮与清除按钮。

**L003 续 · 20261219-081150 · BP 完成后的技巧选择，待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 完成选禁 → 选手建议 → 技巧 | 迁移按钮底稿 ??，未区分当前项 | 装备 / Equip、已选 / Equipped，新增查看全部技巧 / View all skills |
| 技巧详情 → 切换己方或对手 | 英雄技巧选择 / Hero skills | 己方技巧 · {位置} · {昵称} / Your team’s skills · {position} · {nickname} |

LegacyOpeningMobaDraftAdvice.ShowSkills 按本局 SkillIndex 标记，推荐最多六项。LegacyOpeningMobaDraftDetails.ShowMatchup 标题指向可编辑的己方选手，底部可预览对手所在位置。LegacyOpeningMobaDraftBoard.ApplyDetailedSkill 立即应用，完成仅返回。ValidateMatchupSkills 待跑，简英 720p / 1080p 待查第六项、英文按钮和长昵称。

**L003 续 · 20261219-070008 · MOBA 杯赛赛前页，待验**

原概览仅有「杯赛赞助 / Cup sponsors」→ 新增「杯赛 / Cup」，未开赛「本场战绩 · 尚未开赛 / Series · No games played」，已开赛「本场战绩 · 点击查看战报 / Series · Select a game to view its report」。LegacyOpeningFpsCupView.BindMoba 按 GetMobaSeriesScore 列胜局，逐局另列「击杀 / Kills」及本队、对手击杀数，避免误读为地图回合。赞助动作沿用 L005。待 BO3、BO5 读档和逐局返回，简英 720p/1080p 核标题、队徽、金额及选中态。

**L003 续 · 20261219-000522 · 自定义自动选禁的选手资料与编辑提示，待验**

资料新增「编辑选用优先级 / Edit pick priority」。原「请拖动相应数量英雄到选择框中 / Please drag corresponding number of heroes into the slots」没有区分生效时点。LegacyOpeningMobaPickSelector 的移除和拖放直接触发 Changed，LegacyOpeningMobaBanSelector 仅 Confirm 应用草稿。两窗按操作分别覆盖 TipText。

- 选用 →「{昵称} · 拖动头像设置优先级，点击已选头像移除。修改立即生效。 / {nickname} · Drag portraits to set priorities. Click a selected portrait to remove it. Changes apply immediately.」。空结果显示「{昵称} · 无匹配英雄，请调整筛选。 / {nickname} · No matching heroes. Change the filters.」。
- 禁用 →「拖动头像设置禁用优先级，点击已选头像移除。确定后生效，按 Esc 取消。 / Drag portraits to set ban priorities. Click a selected portrait to remove it. Confirm to apply or press Esc to cancel.」。

待 ValidateBpMemberProfile、ValidateSeriesRotation 和简英 720p / 1080p 实屏查长名、空筛选、拖放、Esc、返回与读档。尚未运行。

**L003 续 · 20261218-211132 · 首发资料换人，待验**

首发资料无操作键 →「换人或换位 / Swap players」。LegacyOpeningMobaTacticsPanel.OpenProfileSwap 复用阵容菜单，首发显示当前分路，替补显示擅长位置和合同状态。选首发调用 ExchangeMobaStarters，选替补调用 TryStartReserve。替补资料保留「选择首发位置 / Choose starting position」。待 ValidateSeriesRotation、ValidateBenchProfile、ValidateDeciderPreparation 和简英 720p / 1080p 核对长名、分路、取消、重载后备战按钮与菜单遮挡。

**L003 续 · 20261219-020002 · 建议卡打开英雄池，待验**

「详情 / Details」→「查看英雄池并禁用 / Browse heroes to ban」「查看英雄池并选用 / Browse heroes to pick」。LegacyOpeningMobaDraftAdvice.ShowHeroes 依当前阶段显示，进入详情后仍需确认，关闭不落档。主板详情键不变。待 ValidateBanAdvice、ValidateResumedPick 及简英 720p / 1080p 核对按钮宽度、选中位置与返回。

**L003 续 · 20261218-200002 · 手动禁用切换位置，待验**

「请蓝方战队禁用英雄 / Blue team, ban a hero」→ 手动时「禁用英雄 · 对方{位置} · 点空槽切换位置 / Ban a hero · Enemy {role} · Click an empty slot to cycle」。LegacyOpeningMobaDraftBoard.Refresh 按 GetHeroSuggestions 的对手位置提示，保留重载局号前缀和自动回合原文。待 ValidateBanAdvice 及简英 720p / 1080p 实屏查五位置、重载提示换行和按钮反馈。

**L003 续 · 20261218-180653 · 点选交换英雄，待验**

「拖动己方英雄头像交换英雄 / Drag a hero portrait to swap heroes on your team.」→「点击或拖动己方英雄头像交换英雄 / Click or drag a hero portrait to swap heroes.」。系列赛「拖动头像交换英雄 / Drag portraits to swap heroes」→「点击或拖动头像交换英雄 / Click or drag to swap heroes」，保留第{局号}局 / Game {局号}、蓝方:红方比分及顺序。LegacyOpeningMobaDraftBoard.OpenSwapMenu 按发起选手显示四名队友英雄的熟练度，DraftHero 沿用等级译名并适配长词。待 ValidateHeroExchange 和简英 720p / 1080p 实屏查决胜局提示、Legendary、取消及重开。

**L003 续 · 20261218-161358 · 选禁完成后的对位技巧，待验**

「己方技巧选中即生效，关闭后保留。 / Skill changes apply immediately and are kept when you close this panel.」→ 底栏按「己方 / Your team」「对方 / Opponent」分别显示位置、昵称、英雄、熟练度和已装备技巧。操作提示「点击切换本局技巧 / Choose a skill for this game」→「{昵称} · 点击切换本局技巧，立即生效 / {nickname} · Select a skill to equip it immediately」，避免浏览不同位置时误认操作对象。新增「查看双方本局技巧 / View matchup skills」「未装备技巧 / No skill equipped」「技巧未公开 / Undisclosed skill」「隐藏 / Hidden」。LegacyOpeningMobaDraftDetails 按真实锁定英雄定位，SetPlayerSkill 只改己方，HiddenUses 大于零时对手详情不列出该技巧。待 ValidateMatchupSkills、LegacyOpeningMobaResearchValidation.Run 及简英 720p / 1080p 对照双方不同位置、长名、隐藏标记、翻页与重开。

**L003 续 · 20261218-150002 · 局间理解值与替补上场，待验**

「点类别查看通用技巧，点英雄查看能力与克制关系 / Select a class for shared skills or a hero for stats and matchups.」→ 前加「绿色数字为理解值。 / Green numbers show knowledge.」。「没有符合条件的英雄，仍可点类别查看通用技巧 / No matching heroes. Select a class to view shared skills.」→「无匹配英雄。绿色数字为理解值，点类别查看通用技巧。 / No matching heroes. Green numbers show knowledge. Select a class for shared skills.」。LegacyOpeningMobaPickSelector 取 HeroUnderstanding，LegacyOpeningMobaPickCard 以 {值}/1000 显示，与熟练度分开。LegacyOpeningMobaTacticsPanel 新增「选择首发位置 / Choose starting position」「替换 · {位置} / Replace · {position}」，显示被替换者当前分路。不可用时显示「阵容已锁定 / Lineup locked」或「合同已到期 / Contract expired」，提交失效显示「换人失败，请重新选择选手 / Swap failed. Reselect player.」。待 ValidateBenchProfile、Substitute 及简英 720p / 1080p 实点替补 → 更多 → 返回 → 选位置，核对长名、数值、提示与失效反馈。

**L003 续 · 20261218-130932 · 局间英雄池类别，待验**

「选择英雄查看能力、克制关系和技巧 / Select a hero to view stats, matchups and skills.」→「点类别查看通用技巧，点英雄查看能力与克制关系 / Select a class for shared skills or a hero for stats and matchups.」。「没有符合条件的英雄 / No matching heroes」→「没有符合条件的英雄，仍可点类别查看通用技巧 / No matching heroes. Select a class to view shared skills.」。LegacyOpeningMobaPickSelector 按 HeroId 为 0 且 Character 相同取技巧，熟练度仅筛英雄。新增「类别 / Class」「暂无该类别通用技巧 / No shared skills for this class」，六类沿用 MCM 键。待 ValidateBenchProfile 及简英 720p / 1080p 实点替补 → 能力 → 更多 → 类别 → 英雄 → 返回，核对标签、空态及换行。

**L003 续 · 20261218-112417 · 手动 BP 目标，待验**

「确认 / Confirm」→「确认禁用 / Confirm ban」或「确认选用 / Confirm pick」。「已选择 {英雄} / Selected {hero}」→「待禁用 · {英雄} / Ban · {hero}」或「{位置} · {昵称} → {英雄} · {熟练度} / {position} · {nickname} → {hero} · {mastery}」。原「请选择使用的英雄 / Choose a hero to pick」→「为以下选手选用英雄 · {位置} · {昵称} / Pick for {position} · {nickname}」。新增「对比双方同位置 / Compare by position」及己方、对方已禁用或已选用提示。LegacyOpeningMobaDraftDetails 按 CurrentTurn.StarterPosition 取实际选手，查看不可用英雄时取消待确认项，防止在对方英雄池误选。待 RunMobaSpectator、RunWorldCup2018 与 ValidateDraftDetailedChoice，简英实点详情 → 禁用槽 → 对比 → 确认，检查长昵称、熟练度及双分辨率换行。

**L003 续 · 20261218-100002 · 逐局 MVP 比较，待验**

原详细表仅「MVP · 昵称」→ 保留标记，新增「第 {n} 局 · MVP / Game {n} · MVP」、击杀 / Kills、助攻 / Assists、死亡 / Deaths、评分 / Rating。原 UICompetitionKDA 的次数 0.0 → 整数，评分保留两位小数。LegacyOpeningMobaResultView.ShowMvpCards 按胜方本局统计展示，缺数据用「仅队伍统计 / Team totals only」禁点。待 RunMobaSpectator、RunWorldCup2018 及简英双分辨率实点战报 → MVP → 点卡 → 详细数据，检查五局长名、日期、提示和返回。

**L003 续 · 20261218-071004 · 赛前战术详情与临场分路，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 局间战术 → 详情 | 战术设置 / Tactics Setting，详情不可用 | 弹窗「战术设置 / Tactics Settings」。主栏第二行「防守 {策略} · {分路模式} / Defense: {stance} · {routing}」，切换时显示常规分路 / Standard lanes 或自定义分路 / Custom lanes |
| 赛前和临场进攻分路 | Common / Customize，Toplane / Midlane / Botlane，Auto-assign unplaced roles: {roles}. | 常规 / Standard、自定义 / Custom，上路 / Top、中路 / Mid、下路 / Bot。{位置列表}未分路，将由系统自动分配。 / Automatic lanes: {roles}。列表用顿号或英文逗号加空格 |
| 防守说明 | 保守「Hold back defense. Do not engage.」，激进「积极主动的寻找攻击机会」 | 保守「收缩防线，不主动参与进攻。 / Fall back and defend. Do not initiate fights.」，激进「积极主动地寻找攻击机会」 |

依据 UIMobaTacticSetting.OnDefenseChanged、LegacyOpeningMobaLiveTacticsView.RefreshRouting 和 LegacyMobaNativeRuntime 的进攻分路分支。未选角色交由系统安排，切常规保留备用选择。待跑 RunMobaSpectator、RunWorldCup2018 的 ValidatePreparationSettings 和经理矩阵 ValidateLiveTacticsLanguages。另验两种语言 720p / 1080p 的五位置提示、标题换行、放弃确认和重开，未实屏。

20261218-052407 待验。局间战术 → 选手 → 能力 → 英雄池 → 更多 → 筛选 → 返回 → 换人。原先没有替补行，现为「替补 / Bench」，个人资料沿用「替补 / Reserve」。只读列表将「选用优先级 / Pick Priority」改作「英雄池 · {昵称} / Hero pool · {nickname}」，「请拖动相应数量英雄到选择框中 / Please drag corresponding number of heroes into the slots」改为「选择英雄查看能力、克制关系和技巧 / Select a hero to view stats, matchups and skills.」，「确定 / OK」改为「返回 / Back」，无结果时显示「没有符合条件的英雄 / No matching heroes」。LegacyOpeningMobaPickSelector.InspectPool 不写选禁偏好，实际 BP 仍可编辑。LegacyOpeningHeroPool 原英文卡片也显示「克里夫、传奇级」等中文，现按 BP 键名及等级显示 Kliffe、Legendary 等，简中不变。LegacyOpeningPlayerDetail 按实际人数把 1 fans 改作 1 fan，其他数量仍为 fans。RunMobaSpectator、RunWorldCup2018 的 ValidateBenchProfile 待跑，单粉丝、长名和双分辨率排版未覆盖。

20261217-230001 回填。Spectator 已走到英文局间替补战报返回，未能找到 801 邮件行。修正日期分组后的行定位，待 RunMobaSpectator 重验两种语言的士气、费用及结算。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 比赛总览 → BO3 第二局 | 第2/3场 / Game No.2/3 | 第2/3局 / Game 2/3 |
| 比赛总览 → 开赛时间 | 中午 PM 0:00，分钟固定 00 | 简英均按实际时间显示，如 PM 12:00 |
| 跨年后战术 → 选手卡 | 按开档年份显示年龄 | 按当前游戏年份减出生年份，简英同值 |
| 完成 BP → 返回俱乐部 → 自由市场 | 俱乐部替补 · 点击换入推荐位置 / Bench · Select to start in the recommended role | 本局阵容已锁定，赛后可换人 / Lineup locked until this game ends. |
| 801 比赛结果 → 费用和信用币 | 胜场奖金 / Win bonus，英文固定 Credit +{数量} | 胜场奖金支出 / Win bonus cost，Credit +1 或 Credits +{数量}。MOBA 胜场另列出场选手 · 胜场奖金 / Participants · Win bonuses，按俱乐部支出显示负数 |

LegacyOpeningMobaOverview 读取 GetNextMobaGameNumber、BestOf 与 fixture.Date，保留原 {0:S} 占位符。LegacyOpeningMobaTacticsRow 向 LegacyRosterCard 传当日日期。LegacyOpeningMobaMatchInput.Starter 校验 BP 与首发 ID，LegacyOpeningFreeMarketView 随 MobaLineupLocked 停止换人。LegacyOpeningMatchMail.MatchSettlement 依据原版逐局追加的参赛记录和合同计费，LegacyOpeningMailbox.Match 将收入、净额与个人明细分行，按显示货币换算。旧邮件不补造明细。

待验。RunMobaSpectator 新增青年杯简中第二局、英文第三局及开赛时间、简中锁定、简英 801 六人账单和三枚信用币断言。待补核中午、跨年年龄、英文锁定、单枚信用币、各货币及 720p / 1080p 满员菜单和邮件滚动。未实屏确认截断。

**L003 续 · 20 时 · 暂存选禁、技巧与局间战报**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 前瞻轮次、日历上局战报 | 第 N 局 / Game N，已完成下局选禁仍显示下一局 / Next game | 第 N 轮 / Round N，已有本局选禁时返回选禁 / Back to draft |
| 战报翻页、决胜局 | 上一局战报、下一局战报 / Previous game、Next game，仅本局胜负 | 上一局战报、下一局战报 / Previous report、Next report，按所看局显示蓝红累计比分，决胜局追加系列赛获胜或失利 / Series won 或 Series lost |
| 选禁操作 | Ban、Pick、跳过 / Skip Ban/Pick，Blue/Red Team Please Ban Hero、Blue/Red Team {0:S} Pick Hero | 禁用、选用、自动完成选禁 / Finish BP automatically，Blue/Red team, ban a hero、Blue/Red team · {0:S}, pick a hero |
| BPDIALOG1、5 | There are some heros that they are really good at. We should ban them.；我和对方的英雄熟练度差不多，看看能不能选择有利的英雄技巧。 / My Hero Proficiency is close to my opponent's. Let's see if I can choose a Hero Skill that counters his. | Let's ban their best heroes first.；咱俩熟练度差不多，可我没适合这个英雄的技巧。看看能不能跟队友换个英雄吧。 / We're evenly matched, but I have no skill for this hero. Maybe I can swap with a teammate. |
| 选禁完成、详情 | 拖动己方英雄头像交换英雄 / Drag a hero portrait to swap heroes on your team.，确认 / Confirm，Available Skill，1 stars | 第 N 局 · 蓝:红 · 拖动头像交换英雄 / Game N · blue:red · Drag portraits to swap heroes，点击切换本局技巧 / Choose a skill for this game，完成 / Done，Available skills 或无适用技巧 / No eligible skills，1 star、2 stars |
| 选禁和偏好英雄熟练度 | 路人、普通职业、职业高手、职业顶级 / Skilled、Common、Professional、Career top | 中文不变，英文 Amateur、Pro、Expert Pro、Elite Pro。按 moba_active_draft.levelLabels 的 0 至 3 星区分业余和职业，4、5 星沿用 Master、Legendary |
| 研发类型与限制 | 近战、突袭、远程消耗、保护 / Melee、Ambush、Poke、Protect，完成当前比赛准备后再研发或学习 / Finish match preparation before … | 近身、爆发、远程、支援 / Melee、Burst、Ranged、Support，本局结束后才能开始研发或学习技巧 / Finish this game before starting research 或 learning a skill |
| 赛前和临场游走 | Gank Any Lanes Whenever Possible，根据场上形势游走 / Gank Based on the Situation，Focus on Farming | Gank a Random Lane，随机选择可游走的路线。 / Gank a random eligible lane.，Focus on farming. Do not gank. |

依据与新增简英。HomeView 按当前对阵与局号恢复选禁，GetMobaScoreThrough 截止所看局。DraftBoard 自动完成剩余选禁，BPDIALOG5 分支没有适用技巧。详情即时生效，新增翻页、重开定位已选项、选中提示及技巧说明四段和图标说明，保留普通系不能克制辅助的限制。研发类型对齐 moba_active_draft，Research 仅在比赛进行中阻止学习和开研，新增本局已选 / Equipped、遗忘确认、自动改选或留空反馈。LegacyMobaEventScheduler.StartEvent 的游走选项 3 随机选路，4 不游走。观战与回放补局号、赛前比分、位置、目标与当局首发昵称。

待验。RunMobaSpectator 覆盖战报返回、选禁切语种、遗忘、替补指令及重开回放，经理矩阵覆盖选禁占位符、六档熟练度顺序、游走和战报用词。另测 RunWorldCup2018、LegacyOpeningMobaResearchValidation.Run 与 RunMobaResearch。尚未实测同英雄五项以上翻页、转会后历史头像、简英 720p / 1080p 选禁、说明、战报及事件栏截断。

12 月 17 日 02 时补充，待验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| MOBA 当日待赛行、当月日历 | 待赛 / Upcoming，首局无战报时不可进入 | 当前可进场显示赛前准备 / Pregame，暂存时返回选禁 / Back to draft，后续场次仍为待赛。快捷按钮按日期设置显示月日或日月、24 小时时间、对手、BO 和第 N/M 局 / Game N/M |
| 同日上场战报、系列赛翻页 | 重开后只有返回 / Back，续赛时缺少单独退出入口 | 返回 / Back 与下一场 / Next match、下一局 / Next game 或返回选禁 / Back to draft 分开。旁列实际待赛对手和时间或局号 |
| 801 赛果信、赛前限制 | 已确定 / Confirmed 后无续赛动作 | 保留确认状态，同日下一场独立操作。未满足条件显示先处理邮件 / Check mail first 或补齐首发 / Fill lineup |

依据 HomeView.EnterMobaFixture、NextMatchFromReceipt、MatchMail.TryAcknowledgeOn。按实际对阵区分局与场，翻看较早一局不改变待赛局号。待测 RunCityCupRegistration 的上海杯同日第二场重开、RunMobaSpectator 的青年杯第二至三局、RunWorldCup2018 的第五局。缺员提示、长队名、日期顺序和 720p / 1080p 简英实屏未验。

12 月 17 日 07 时补充，待验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| MOBA 赛前总览 | 交手记录 / Record，列表始终为空 | 交手记录 / Head-to-head。往季及本季交锋显示设置日期、联赛、胜负、BO 和终场比分。本场第 N 局 / This series · Game N，胜或负 / Win 或 Loss，总比分 / Series，查看战报 / View report |
| 比赛日推进按钮 | 三步均为开始比赛 / Start Game | 调整战术 / Tactics → 选禁设置 / BP settings → 进入选禁 / Start draft |

依据 LegacyOpeningMobaSeries.GetMobaPregameReports、GetMobaScoreThrough 和 LegacyOpeningMobaOverview.AdvanceMatchPreparation。本局胜负与截至本局的系列比分分列，和历史整场胜负区分。手动切页或查看战报不改变推进步骤。待测 RunMobaSpectator 的 ValidateHeadToHead、ValidatePregameReports、ValidateSeriesRotation，另测 RunWorldCup2018 的 ValidateWorldCupRotation。长联赛名、日期顺序、滚动及简英 720p / 1080p 截断待实屏确认。

12 月 17 日 12 时补充，待验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| MOBA 完赛战报 | 无个人士气入口 | 赛后士气 / Match morale ↔ 本局数据 / Game stats。显示整场胜负、基础士气变化与第 N 局 · 队内第 R 名 / Game N · Team rank R，点选手回到首次出场小局 |
| 801 赛果信 | 无士气明细 | 基础士气变化（已结算） · 首次出场 / Base morale changes (applied) · First appearance。按人列实际增减与局号，零变化显示 0 |

依据原版 EMMatch.SimMatch、GetFinalTeam1Player 和 AddBaseMoraleForMatch。LegacyOpeningTeamRelations.RecordMobaMorale 只在整场结束后按首次出场排名判定，LegacyOpeningMobaResultView 与 LegacyOpeningMailbox.Match 共用 MobaMoraleRows。变化为基础士气点数，不含情绪和耐力，确认邮件不再发放。待验 RunMobaSpectator → ValidateRotationReceipt 的简英按钮、第二局跳转与赛果信，另测 RunWorldCup2018 → ValidateWorldCupRotation。败方提示、长昵称、十人列表、邮件滚动和 720p / 1080p 截断待实屏确认。

12 月 17 日 17 时（20261217-170002）补充，待验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| MOBA 战报 → 赛后士气 | 基础士气变化 / Base morale changes | 基础士气变化与赛后情绪 / Base morale changes and post-match mood。局号、排名下方列赛后情绪，有变化时按先后显示，如低落 → 平静 / Low → Calm |
| 801 赛果信 | 基础士气变化（已结算） · 首次出场 / Base morale changes (applied) · First appearance | 在原列后追加赛后情绪 / Post-match mood，确认邮件不再结算 |
| 选手关系 | 仅合并情绪 | 另列比赛影响：兴奋，剩余3天 / Match effect: Excited (3 days left)，剩余1天 / 1 day left。到期隐藏 |

原版 EMMatch.SimMatch 记录原情绪，EMTeamMember.get_emotion 合并来源。LegacyOpeningTeamRelations 按比赛来源单独计时，MobaMoraleRows 用赛时快照，旧战报保留原列。待验 RunMobaSpectator → ValidateRotationReceipt、ValidateMatchMood，另测 RunWorldCup2018 → ValidateWorldCupRotation。长昵称、箭头字形、十人双行列表、邮件滚动及 720p / 1080p 截断未实屏确认。

**L003 续 · 20261217-181143 · 恢复未完成的选禁**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理继续 → 选禁中途恢复 | 丢失已确认选择，无续选提示 | 已恢复第{局号}局 · {当前操作} / Game {game} resumed · {action} |

LegacyOpeningMobaDraft.RestoreCompleted 按确认手数恢复，DraftBoard.Refresh 保留原双方禁用或分路选用提示，仅恢复当手显示前缀，确认后消失。待验 RunMobaSpectator → ValidateSeriesRotation、另测 RunWorldCup2018 → ValidateWorldCupRotation 的 ValidatePartialDraft。简英双方轮次、长分路提示和 720p / 1080p 截断待实屏。

**L003 续 · 20261218-040002 · 经理观战与录像终点**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 观战控制条 | 预制件固定经济、统计、战术暂停、结束比赛 | 经济 / Gold、统计 / Stats、战术暂停 / Tactical pause、结束比赛 / Finish game |
| 录像手动定位到末帧 | 仅返回 / Back，播放无响应 | 保留返回 / Back，新增比赛结果 / Game result、点击播放从头重看 / Press Play to restart |

LegacyOpeningMobaSpectatorView.SetCaption 按实际动作区分结束本局与退出录像。SeekReplay 到末帧才显示重播提示，LegacyOpeningHomeView.RunMobaReplay 自然播放结束直接回所选局战报。待验 RunMobaSpectator → ValidateReserveReplay、RunWorldCup2018 → ValidateDeciderPause，简英 720p / 1080p 核按钮宽度、冷却位置与重播提示。

**L003 续 · 20261218-020959 · 观战暂停后重开**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理继续 → MOBA 观战事件栏 | 已恢复至上次战术操作，点击播放继续。 / Restored to your last tactics break. Press Play to resume. | 已恢复比赛进度，点击播放继续。 / Game restored. Press Play to resume. |

LegacyOpeningMobaSpectatorView.ShowRecovery 对应 LegacyMobaNativeRunner.RunCore 重建到保存时刻，首条指令前或指令间均可暂停，旧档仍按末次指令。播放图标继续，冷却按比赛分秒显示。待验 RunMobaSpectator → ValidateReserveReplay、RunWorldCup2018 → ValidateDeciderPause 以及简英 720p / 1080p 事件栏、播放图标和剩余冷却。下方旧提示已替换。

**L003 续 · 20261217-200609 · 临场战术后重开续赛**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理继续 → MOBA 观战事件栏 | 回到选禁，无临场恢复提示 | 已恢复至上次战术操作，点击播放继续。 / Restored to your last tactics break. Press Play to resume. |

LegacyMobaNativeRunner.RunCore 在最后一次确认或取消后暂停，LegacyOpeningMobaSpectatorView.ShowRecovery 按原时间显示操作与播放提示。取消也触发五比赛分钟冷却，沿用「05:00后可以再次调整 / Available in 05:00」，不将取消显示为变更。待验 RunMobaSpectator → ValidateReserveReplay 的中英提示、替补姓名与分路、冷却和播放动作。真实重启及 720p / 1080p 事件栏换行和截断待实屏。

**L003 续 · 20261217-220006 · 局间备战与首禁前恢复**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理继续 → 比赛日备战主按钮 | 回到主页，无备战进度提示 | 已恢复 · 调整战术 / Resumed · Tactics，已恢复 · 选禁设置 / Resumed · BP settings，已恢复 · 进入选禁 / Resumed · Start draft |
| 进入 BP 后尚未确认首禁 → 继续 | 无首手恢复提示 | 沿用「已恢复第{局号}局 · {当前操作} / Game {game} resumed · {action}」 |

LegacyOpeningMobaOverview.ResumePreparation 依据操作步骤显示下一步，所查页签独立保存。LegacyOpeningMobaDraft.RestoreCompleted 识别首禁等待状态，DraftBoard 显示从 1 开始的实际局号和当前操作，不预填英雄。待验 RunMobaSpectator → ValidateSeriesRotation 和 RunWorldCup2018 → ValidateDeciderPreparation、共用 ValidatePartialDraft。另验仅浏览战术页后重开仍显示「调整战术」、简英切换、720p / 1080p 按钮与提示截断。未运行。

12 月 18 日 00 时补充（20261218-002536），待验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理逐局战报 | 概览只有 K/D/A、补刀、金币 | 详细数据 / Detailed stats ↔ 本局概览 / Overview。新增英雄 / Hero、伤害输出 / Damage dealt、承受伤害 / Damage taken、评分 / Rating |
| 全场最高、胜方 MVP、缺少伤害的旧战报 | 无说明 | 黄色表示本局最高值 · MVP 从胜方选出 / Yellow marks game highs · MVP is chosen from the winning team。缺字段加「— 表示未记录伤害 / — means damage was not recorded」 |

依据 SimUIMobaGameEndResultStat、UICompetitionKDA 和 LegacyOpeningMobaResultView.ShowPerformance。金币及伤害截为整数，评分保留两位，按未取整值标黄。英雄沿用 BP 名称键，双方昵称按该局记录。待测 RunMobaSpectator、RunWorldCup2018 与经理矩阵 ValidateScorecardLanguages 的翻局、切页、缺值及语言切换。长队名、MVP 昵称和日期行需简英 720p / 1080p 实屏。

### L004 · 生涯战棋交战前对比、视角、选招、塔区、清场、参战详情、英雄与选手资料、英雄池、比赛天赋、金币加成、战斗效果、撤退与战果 · 2026-12-26

20261226-131000 修订，待验。天梯参战详情 → 英雄池20261226-113000 修订，待验。天梯战棋选手资料“英雄池 · 选择英雄查看技巧 / Hero pool · Select a hero to view skills”首次点选后 → “再点所选英雄查看资料 / Click the same hero for details”。参战详情“已学技巧 / Learned skills”→“已学技巧 · 点击查看英雄 / Learned skills · Click for hero details”，保留当前页/总页。按 UICareerHeroPool.OnHeroClick、Battle 与 MemberPool 的实际入口打开基础资料，普通比赛仍只显示最高星级技巧。待天梯移动重载 → 点选、翻页、搭配、返回，简英 720p / 1080p 核高亮、行宽与页码。

20261226-095000 新增，待验。原仅“右键拖动旋转 · 滚轮缩放 / Right-drag to rotate · Scroll to zoom”及拉近跟随提示 → 首行增加“右键点击棋子查看资料 / Right-click a unit to inspect”，原两行保留。LegacyCareerChessViewDriver.OnBeginDrag 取消点击，InspectParticipant 直达当前棋子的战斗属性，返回不施放。待测训练赛、晚间天梯 → 手操 → 右键敌我棋子、拖动、切队与返回，简英 720p / 1080p 核三行提示、单位和长名。

20261221-030001 修订，待验。战棋完整资料中的“参战详情 / Combatants”→“选手资料 / Player profile”，T 切回“当前英雄 / Current hero”，战前仍为“对比选手 / Compare players”。按 UICareerTeamMember.Show 和 ChessProfile 区分选手等级、距升级经验 {n} EXP 与英雄等级，天梯匿名者姓名、队名和经验隐藏。英雄池 → 比赛“最高星级技巧 / Top skills by star rating”、天梯“选择英雄查看技巧 / Select a hero to view skills”。比赛天赋 → “选择查看效果 / Select to view effects”。Battle.Preview 按原 ID 标“已装备 / Equipped”“未装备 / Not equipped”“本局无法使用 / Unavailable in this encounter”。手操已装备项按实际精神与 GetLegalTalentTargets 显示“精神不足 / Not enough spirit”“暂无可选目标 / No valid targets”或“返回战棋选择目标 / Resume and select target”，点棋子才施放。待测训练赛、天梯移动重开、战果回看，简英 720p / 1080p 核对长名、换队、49/50 精神、旧 5004、单位和多效果排版。

20261221-010001 修订，待验。天梯练习（原英文沿用中文）→ 天梯练习 / Ladder practice。每一轮天梯练习 消耗行动力{0}/压力增加{1} → 每局行动力 -{0}，压力 +{1} / Per match: -{0} stamina, +{1} stress。积分回执“目标奖励” → 确认后领取目标奖励 / Confirm to claim rewards。LegacyPlayerCareerEveningLadderView.ShowGoal 以已领取标记翻上一档 / Previous goal、下一档 / Next goal。LadderRewardDetail 取实际晨练基础经验、单次行动力、英雄理解、技巧效果和职业理解余额。TryConfirmLadderResult 后才入账。晚间教练 → 天梯 → 2250 预览、六职业目标、战果 → 积分重开 → 确认再翻页。待简英 720p / 1080p 核数字、提示和三行奖励，跳档待验。

20261220-212703 新增，待验。原点卡仅“对比参战选手 / Compare participants”、棋内仅摘要 → “英雄资料 / Hero details”“对比选手 / Compare players”“完整资料 / Full profile”“战斗属性 / Combat stats”“基础属性 / Base stats”。LegacyPlayerCareerHeroCatalogView.Combatants 按已达等级及向下取整的局内金币标档，战前“本次参战 / In this encounter”只指搭配对象在场。LegacyCareerChessView.Roster.ShowBattle 按当前等级基础成长拆出增减，穿透为百分比，移动为格，效果剩余回合区分 1 turn 与 turns，阵亡和旧局关闭加成分别标明。待测比赛双方点卡、撤退、手操及快速结算、战果、天梯移动后读回，简英 720p / 1080p 核长名、负值、效果滚动、按键与返回。

20261219-190002 修订，待验。普攻悬停敌人“目标 1 人 / 1 target” → “克制 +20% / Advantage +20%”“被克制 -10% / Countered -10%”“无克制 / Neutral”。旧天梯未完局显示“旧局倍率 ×{n} / Legacy ×{n}”。HighlightSelection 和 CalculateDamage 共用 MatchupMultiplier，仅指技巧倍率，非最终扣血。友方不造成伤害、天赋人数提示不变。按 MobaCorePlayerChampionNew.BeRestrainCoef，近身克制爆发、爆发克制远程、远程克制近身。配套外出 H 帮助见 L018。待测天梯、比赛手操选敌、旧局重开及简英 720p / 1080p。

20261219-140002 新增，待验。确认后直接回目标页 → “再来一局 / Play again”“返回自由活动 / Back to free time”。原 UICareerLadderResult.OnResultEnd 对应 LegacyPlayerCareerEveningLadderView.ShowContinuation，按本局行动力 -10、压力 +10 显示，下一局压力超限或行动力不足时仅可退出。待测积分确认、升级加点、资源不足与简英 720p／1080p。

20261219-120434 新增，待验。天梯原跳过战果，复用按钮“返回比赛 / Back to match” → 天梯“查看积分 / View points”，常规比赛保留原文。EMMobaWarChessUIResult.OnBackClick → EndBattle 对应 LegacyPlayerCareerEveningLadderView.OpenReceipt，仅打开积分页，确认后才入账。自动、手操撤退 → 点选手 → 返回战果 → 查看积分，核对局内金币、英雄经验与天梯积分分列及双语 720p／1080p 按钮宽度。

20261218-200517 新增，待验。仅消耗与射程 → 查看效果 / View effects、返回天赋 / Back to talents、施法者 / Caster、目标 / Target、基础值 / base。按 PreviewTalentEffects 与 ScaleChessDamage 区分基础伤害和最终扣血，显示行动值增减、概率、回合单复数和目标死亡条件。手操悬停、参战详情 → 比赛天赋 → 查看效果 → 返回，待简英 720p / 1080p 核对长名、百分比、护盾单位及 10010 第二页。

20261218-150627 新增，待验。仅列本局天赋 → 比赛天赋 / Match talents、已装备 / Equipped、本局无法使用 / Unavailable in this encounter。原 UICareerSkillItem.Show 展示持有项，MemberPool 按 TalentCost 和 InspectTalent 显示精神消耗、目标与格数，未装备列英雄条件。天梯旧档 5004、比赛快速推演 → 参战详情 → 空格切页，待简英 720p / 1080p 查长名、范围单复数、空池和返回。

20261218-131522 新增，待验。原 UICareerTeamMember.Show 按星级排序，UICareerHeroAndSkillItem.OpenHeroPool 限制比赛下钻。ChessHeroPool 筛选适配技巧，星数为已学等级，不表示本局装备。待天梯读档与比赛快速推演，简英 720p / 1080p 核对页码、效果单位、长名、无技巧与返回。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 参战详情 → 英雄池 | 仅本局英雄 | 英雄池 / Hero pool，最高星级技巧 / Top skills by star rating，{英雄} {星数} ★ / {hero} {stars} ★，暂无已学技巧 / No learned skills |
| 天梯点行 → 返回 | 无 | 选择英雄查看技巧 / Select a hero to view skills，已学技巧 / Learned skills，返回英雄池 / Back to pool，返回资料 / Back to details |

20261218-120002 新增，待验。原 EMMobaWarChessProgressItem.Init(tower) 按守方显示塔。LegacyCareerChessTower.NextTowerTarget 只预测下次检查，途中可换人，蓄力上限 100。GetTowerExitMove 只保证走出射程，不保证胜利。待天梯抓人、比赛带塔手操，简英 720p / 1080p 查目标位置、换行、撤销和重开。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 行动条 → 预计目标 → 返回 → 移动 | 仅英雄行动条、塔区图例 | 塔 / Tower，我方塔或敌方塔 / Allied tower 或 Enemy tower，{塔} · 蓄力 {n}% / {tower} · {n}% charged，查看预计目标 · {位置} / View likely target · {lane}，移出塔射程 / Leave tower range |

20261218-101334 新增，待验。依据原 UICareerChampionBattleInfo.Show 与 LegacyCareerChessBoard.InspectEffects，护盾读剩余容量，回合读各自计数，等级、金币和被动技巧按实际条件显示来源。待天赋专项及 LegacyCareerChessViewValidation.Run，简英 720p / 1080p 检查单复数、百分比、长文本、翻页换队与返回。

20261217-230001 回填。Career 已读到简中生命、普攻和撤退入口，撤退点击未命中。改为等弹层显示后点击，待 LegacyPlayerCareerValidation.Run 复验。Chess 天赋专项通过不覆盖本次遭遇交互。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 战棋 → 参战详情或当前行动者 → 战斗效果 | 无效果列表 | 战斗效果 / Battle effects，返回资料 / Back to details，暂无战斗效果 / No battle effects，剩余 {n} 回合 / 1 turn left 或 {n} turns left，魔法护盾 {值} / Magic shield {value}，无法移动 / Cannot move，{n} 金币 / {n} gold，被动技巧 / Passive skill，上一页 / Previous、下一页 / Next |
| 生涯比赛 → 遭遇提示 → 双方卡片 | 只有姓名、位置、等级与血量，无对比入口 | 对比参战选手 / Compare participants，上一位 / Previous、下一位 / Next。双方各自显示手动 / Manual 或自动 / Auto、当前与上限、局内金币、普攻、天赋及自动预留 {n} 精神 / Auto reserve {n} spirit。可用精神不足 / Not enough spirit available |
| 遭遇 → 开战或撤退 | 进攻并观战 / Attack and watch，确定 / Confirm，观看战斗 / Watch battle | 自动推演显示进攻并快速结算 / Attack & auto-resolve，防守、团战或对比页显示快速结算 / Auto-resolve。普通战棋保留攻击 / Attack、确定 / Confirm、进入战棋 / Enter battle 或观看战斗 / Watch battle。开战前撤退并返回比赛 / Retreat to match 不发奖励。保留我方有防御塔 / Allied tower、敌方有防御塔 / Enemy tower、返回遭遇 / Back to encounter、防守方不能撤退 / Defenders cannot retreat.、团战不能撤退 / You cannot retreat from a teamfight. |
| 快速推演 → 战果 | 非玩家参与 或 非战术重点(可通过战术设置改变)，无法指挥战斗 | 正在快速结算… / Resolving encounter…，行动次数 {n} / Actions: {n}。按实际原因显示当前阶段不是战术重点 / Outside your tactical focus period 或你未参加本次遭遇战 / Your player was not in this encounter。战果加快速结算 · / Auto-resolved · |
| 战棋 → 参战详情 → 金币加成 | 局内金币和门槛列表，无各档效果 | 金币加成 / Gold bonuses ↔ 关键等级 / Level bonuses。各档标已达 / Met 或未达 / Not reached。生命上限在升级或重置生命时更新 / Max HP updates on level-up or HP reset。旧对局未启用金币加成 / Gold bonuses off in legacy encounter |
| 英雄 1 的 8000 金币档、23 和 29 的 2000 金币档 | 原表摘要 + app 13%、+ adp 7% | 法穿达到上限 100% / Magic pen. capped at 100%，物攻 +0.07 / AD +0.07。战斗数值保留至多两位小数 |
| 参战详情 → 翻人和换队 | 仅点选两侧名单，无组内序号 | 选手 {序号}/{人数} / Player {index}/{count}、切换队伍 / Switch team。英雄页加队名、选手名。单人不显示箭头，T 在英雄资料和战斗数值之间切换 |
| 战果 → 参战详情 | 精神、压力同排仅列起止值，详情「金币 {n} / Gold {n}」四舍五入 | 精神 / Spirit、压力 / Stress 分列，起值 → 终值，非零加带符号净变化，如压力 0 → 20 (+20) / Stress 0 → 20 (+20)。本次金币 +{n} / Gold earned +{n} 沿用战果向下取整 |
| 战棋 → 参战详情 → 英雄资料 | 仅战斗数值和本次遭遇金币 | 英雄资料 / Hero details ↔ 战斗数值 / Combat stats。关键等级 / Level milestones、局内金币 {gold} · 已达 {n}/{total} 档 / Match gold {gold} · Milestones {n}/{total}。同队 / Ally、对阵 / Enemy 均标明对自身的影响，可点查看该英雄 / View hero。未参战 / Absent、阵亡失效 / Inactive after death、旧对局未启用 / Off in legacy encounter 分列 |
| 战棋 → 镜头 | 迁移版无入口，原预制体 BtnChangeView 标为 Overview | 转动 90° / Rotate 90°、视角复位 / Reset view。右键拖动旋转 · 滚轮缩放 / Right-drag to rotate · Scroll to zoom，拉近后跟随行动者 / Zoom in to follow the active unit |
| 生涯地图比赛 → 遭遇结束 | 仅胜负和最后动作 | {胜队} 获胜 · 点击选手查看详情 / {winner} wins · Select a player for details。撤退时附撤退队。英雄经验 +{xp} / Hero XP +{xp}、局内金币 +{gold} / Match gold +{gold}，精神 / Spirit、压力 / Stress 均按入场 → 结算。已撤退 / Retreated 只标存活撤退方，阵亡 / Defeated 优先。遭遇战详情 / Encounter details → 返回战果 / Back to results → 返回比赛 / Back to match |
| 训练赛及正式赛 → 写入失败 | 无法保存训练赛开赛存档。 / Could not save the start of the practice match.；训练赛结果保存失败 / Could not save the practice result | 无法保存赛前进度。 / Could not save pre-match progress.；比赛结果保存失败 / Could not save the match result。保留目录提示与「重试保存 / Retry save」 |
| 战棋 → 单杀、抓人 → 移动与参战详情 | 仅显示地格与塔模型 | 当前位置 / Current tile、落点 / Destination，按攻守显示我方安全区 / Allied safe zone、敌方安全区 / Enemy safe zone。红框标塔射程，橙框标射程外安全区，重叠格文字同时标两者 |
| 攻方清场 → 移动、重开 | 移动后默认普攻，可能只见「无可选目标 / No valid targets」和「当前无法撤退 / Retreat unavailable」 | 「清场后还需 {n} 人移出危险区 / 1 survivor must move out to win 或 {n} survivors must move out to win」。向外移动 / Move toward safety 仅走本步，移出危险区 / Move out of danger 表示本棋子可走出。待机让队友移出 / Wait for allies to move out，详情标需移出 / Must move out |
| 战棋 → 普攻反馈 | 伤害为零统一显示未命中 / Miss | 仅未命中显示未命中 / Miss，命中但无伤害显示伤害为 0 / 0 damage |
| 战棋 → 生命条 | 剩余不足半点可能显示 0 | 简英均向上取整显示当前生命和上限，存活时至少显示 1 |
| 战棋 → 撤退结束 | 只显示胜方，可能残留上次攻击 | 保留胜方并显示「{队名} 已撤退 / {team} retreated」 |
| 晚间天梯 → 主动撤退 → 待确认及重开 | 天梯结算　失败 / Ladder · Defeat | 天梯结算　撤退判负 / Ladder · Defeat (retreat)，普通败局不变 |
| 天梯匹配 → 选择指挥 | 天梯训练进行中…… / Ladder match in progress… | {英雄} · {遭遇}，下一行「请选择指挥方式。 / Choose how to play.」。保留四种遭遇和三种指挥。自动战斗真正开始后才显示进行中 |
| 匹配、战果 → 生涯菜单 → 继续或读档 | 无直接返回，继续选手生涯 / Continue career | 已保存 · 返回生涯菜单 / Saved · Career menu。继续 · {阶段} / Continue · {stage}，天梯待选指挥 / Ladder controls、天梯对战中 / Ladder battle、天梯待结算 / Ladder results。失效时「无法读取刚才的天梯存档。 / Could not read the previous ladder save.」 |
| 天梯写入失败 | 选人和指挥无重试，其他统一「无法保存天梯结算，请重试 / Could not save the ladder result. Try again.」 | 按所选英雄 / hero、指挥方式 / control choice、战棋进度 / battle progress、战果 / ladder result、积分和奖励 / points and rewards 分别说明。重试 / Retry；按步骤可返回选人 / Back to heroes、重新选择 / Choose again、继续战斗 / Resume battle、返回结算 / Back to results。战果未落盘只可重试 |
| 战棋 → 移动后、读回移动后、选天赋 | 仅高亮可点格，无目标时禁用 | 普攻 / Attack、射程 {r} 格 / Range {r} tile(s)、半径 {a} 格 / Radius {a} tile(s)、无可选目标 / No valid targets、目标 {n} 人 / 1 target 或 {n} targets。支援普攻点友方提示「友方目标 · 不造成伤害 / Ally · No damage」 |
| 英文天赋按钮、详情和出招记录 | 17 项回退到中文 | 原中文保留，英文按下列 ID 本地补译，未改资源和存档 |

20261218-072026 待验。按 UICareerTeamMember.UpdateHotKey、EMMobaWarChessUIResult 和 LegacyMobaHeroActor.ApplyCareerEncounter，LegacyCareerChessView.Roster 与 Results 显示本队序号、天赋消耗与上限后的净变动。压力上升和精神降低为不利。原空格图标指天赋池与英雄池切换，金币按钮隐藏该图标。练习赛 → 手操或快速结算 → 详情 → 换队 → 战果返回，另查天梯移动读档。待简英 720p / 1080p 实屏检查长名、键位、净值符号与截断。

20261218-060002 待验。UIMobaSimBattleNew.Show 按主角参战、战术重点、大后期选择 QuickPlay。LegacyCareerPracticeEncounterView 与 LegacyCareerChessView 现按 QuickPass 区分自动推演与逐回合观战，覆盖下方旧说明。LegacyPlayerCareerValidation.Run → CheckEncounterComparison、CheckEncounterResults 补中文入口、英文提示、战果和返回。待验防守、团战、双语双分辨率长名与按钮。

12 月 17 日 22 时补充，待验。LegacyPlayerCareerEveningLadderView.ShowOffer 读取已选英雄和遭遇，StartBoard 才进入战斗。LegacyPlayerCareerView.LadderStage 按已保存的英雄、指挥和结果判断阶段。晚间自由活动 → 赵峰 → 天梯 → 匹配、对战或结算返回 → 继续。LegacyPlayerCareerValidation.Run → CheckLadderMenuResume、LegacyPlayerCareerLadderValidation.Run、LegacyLeaguePreviewValidation.RunPracticeSettlement 已加断言，未执行。待核对简英长英雄名、两行提示、存档名和 720p / 1080p 按钮。

12 月 17 日 19 时补充，待验。LegacyCareerPracticeEncounterView 根据 Encounter.CanRetreat、DefenderHasTower 和 IsManual 区分按钮与塔方。自动战斗仍进棋盘，战前撤退只经 TryRetreatPendingEncounter 返回地图，不套用棋盘撤退代价。InspectTalent 共用 CastRange、Reserve，射程及半径用 tile / tiles。待测 LegacyPlayerCareerValidation.Run → CheckEncounterComparison、LegacyCareerChessTalentValidation.Run → CheckTalentCaptions。首战未必覆盖撤退或带塔，另验团战、长名、五人卡片与简英 720p / 1080p 截断。

12 月 17 日 17 时补充，待验。LegacyCareerChessView.Roster.ShowHero 与 LegacyCareerChessCombatStats.GoldBonus 按 ChampionData._keyECO 的类型 10 和实际目标属性展示。1 号为常数 13，GetChampionAbility 将穿透限制到 1。23、29 号为物攻加百分数字面量 7/100，未改成物穿。按 OnGoldAdd 与 LevelUp / ResetHp 区分跨档和生命更新。待测生涯比赛暂停、战果、天梯重开，见 CheckGoldBonuses、CheckHeroNavigation、LegacyPlayerCareerValidation.Run、ValidatePlayerCareerLadder。五档列表、底部三按钮、简英换行均未实屏。

12 月 17 日 13 时新增，待验。原版 UICareerChampion.Show 与 RefreshCollocation 对应 LegacyCareerChessView.Roster.ShowHero、LegacyCareerChessBoard.LinkBonus。入场金币加本次所得向下取整，当时档位仅作进度，现见上方 17 时补充。穿透按百分比，物攻、魔攻注明「仅面板，普攻用基础值 / Stats only · Attacks use base power」，生命注明「配置值，不改变生命 / Listed only · HP unchanged」。待测比赛暂停、战果回看及晚间天梯移动后重开，见 LegacyPlayerCareerValidation.Run、LegacyCareerChessViewValidation.Run、LegacyPlayerCareerLadderValidation.Run。中英长英雄名、满员与小分辨率换行未实屏。

12 月 17 日 08 时新增，待验。原版 EMMobaWarChessCameraControl.ChangeView 每次转 90°，LegacyCareerChessStage 调整投影，复位为迁移版补充。EMMobaWarChessUIResult 按人向下取整经验和金币，LegacyCareerChessView.Results 使用 EndEncounter 结算后由 ApplyCareerEncounter 接收的精神与压力，含天赋消耗和上限。天梯另结。预选赛和训练赛共用 PracticeChess → LegacyPlayerCareerView.Match，故保存提示去掉训练赛限定。待测 LegacyPlayerCareerValidation.Run 的 CheckCamera、CheckEncounterResults，另测 LegacyPlayerCareerLadderValidation.Run、LegacyCareerChessViewValidation.Run。正式赛保存失败及重试、简英 720p / 1080p 长队名、箭头和满员排版均未覆盖。

- 15001 闪电触击 → Lightning Strike，15301 疾风突刺 → Gale Thrust，15302 疾风触击 → Gale Strike，19001 怒目冲击 → Furious Charge。
- 25201 乱嚎哭碰撞 → Wailing Clash，25202 雨嚎哭碰撞 → Rainstorm Clash，25401 咆哮碰撞 → Roaring Clash，29001 急幽咽碰撞 → Rapid Sobs，29002 乱幽咽碰撞 → Frantic Sobs，29003 灼热烦扰 → Searing Harassment。
- 35301 坚定的声援 → Steadfast Cheer，45301 慌乱刺痛 → Panic Sting，45401 憎恨刺痕 → Mark of Hatred，49001 倾斜刺痛 → Slanting Sting，55301 沉默欢歌 → Silent Song，55401 疾速掣击 → Swift Blow，59001 持续的嘲笑 → Relentless Mockery。

12 月 17 日新增，待验。LegacyCareerChessBoard.CheckForOutcome 要求所有存活攻方离开敌方安全区与塔射程，GetRetreatBlocker 在守方全灭后禁止撤退。LegacyCareerChessView.ShowDangerHint 按实际落点和剩余人数提示，保留普通交战的选招。LegacyPlayerCareerValidation.Run → CheckManualExit 查英文按钮、单复数、参战详情及命令重放。另测 LegacyPlayerCareerLadderValidation.Run → ValidatePlayerCareerLadder 晚间教练抓人简中保存、英文重开。塔区重叠、分步提示与简英 720p / 1080p 截断待实屏。

LegacyPlayerCareerDraftRules.Talent.DisplayName 共用名称。LegacyCareerChessView 依据 CastRange 和 TalentRecipients 区分施法中心与波及人数，人数不代表命中数。401 / 402 的友方伤害按 CalculateDamage 为零。参战详情按 InspectEncounter 显示本次遭遇统计，天赋消耗取 TalentCost，避免用旧名单的零值。仅显示装备效果名称及已支持的模拟期被动说明，不预测触发。

待验。LegacyPlayerCareerValidation.Run 查英文暂停、换人查看、精神消耗与单目标；LegacyCareerChessTalentValidation.Run 查 17 项英文切回原文、40001 范围及 50004 / 50005 全体目标。另测 LegacyPlayerCareerLadderValidation.Run 简中移动后重开，LegacyCareerChessViewValidation.Run 移动接普攻。多人范围、友方支援、旧天赋不可用和长英文名须实屏确认。

原版 EMMobaWarChessUI.ShowOperate、EMMobaWarChessManager.CanEscape 和 EscapeFromBattle 对应手动回合撤退。LegacyCareerChessView 根据 GetRetreatBlocker 显示原因，抓人提示限参战者，我方压力 +20、敌方精神 +20，实际受上限约束。天梯只提示判负扣分。LegacyCareerChessAttack.Hit 区分未命中和护盾等造成的零伤害，生命按 IsAlive 的正值判定显示。LegacyPlayerCareerLadderResultView 读取 pendingRetreat，不推断旧败局原因。

待验。LegacyPlayerCareerValidation.Run 含英文防守禁用、攻方代价、悬停与撤退结果，LegacyCareerChessTalentValidation.Run 含受击后两次行动、精神消耗与攻防变化。另待 LegacyPlayerCareerLadderValidation.Run 简中保存 → 英文撤退 → 简中重开确认。未覆盖零伤害与未命中实屏对照、多人受伤、残血、长队名及 720p / 1080p 截断。

### L005 · 杯赛赞助报价、次数与领奖 · 2026-12-26
**20261229 实屏**　[品牌对照](unity6-sponsor-brands.md)核对 11、18、1 和 22、17、8 六份，签约后名称下方分行区分已签约 / Signed、不可选 / Unavailable。再开原信验证同名合同只能查看被签的那份。原版名次不大于门槛即达标，保留前 2 名 / Top 2。

**20261226-225521 · 纠正名称来源，待运行及实屏**　复核了 12 月 19 日记录的图标与中文品牌不符问题。原版 CfgSponsor 只加载 id、icon、name，UITeamLeagueSponserItem 与 UIEmailContentItemSponsorItem 读取名称键。迁移版原先在经营页读取未使用的 nameCN，邮件读取语言表，同一个品牌会出现两个名称。简中与英文现在按 Build 3483620 的 strings.lua 和 english.po 共 28 对键取名，去除行尾空格，保留发行版品牌拼写。例如 11 号图标的简中报价「谷歌」改为「Online 8」，18 号「联想」改为「海越」，1 号「明基BenQ」改为「basketball fire」。

原 UITeamCupSponserItem 读取每份报价自己的 name 和 icon。105 份中 40 份的键与 sponsorId 不一致。第 22 份的 sponsorId 为 1，名称键和图标都指向 8，简英均为「JIATONG」。同步修正邮件和经营显示，不改合同 ID、真实赞助商角标、次数、奖金或存档。LegacyOpeningSponsorBrandValidation 覆盖全部图标、名称、杯赛和联赛条款，仍需实屏核对长名与语言回切。

**20261226-132001 · 待验**　经营 → 查看条款，通用扣次说明 →「仅剩 1 次。结算后合同用完，其他已选用此合同的杯赛将转为无赞助。 / One use left. Once spent, other cups using this contract will lose their sponsor.」。Compare 对应 Settle 清除旧选择，锁定和无奖金提示优先。待简英 720p / 1080p。

**20261221-092353 · 待验**　报价窗「达标后在杯赛奖励信确认领取奖金。 / Claim any bonus in the results mail.」→「达标后可在杯赛结算或奖励信确认领取奖金。 / Claim any bonus in Cup results or the reward message.」。原来只能跳信，经营 → 杯赛结算现可「核对本届奖励 / Review cup reward」后「确认领取 / Claim reward」或「取消领取 / Cancel」。LegacyOpeningBusinessView.CupStatements 与 HomeView.ClaimCupStatement 走 TryClaimOn，确认前显示领取日、现金合计和积分，翻届撤销核对。失败提示重开奖励信，原信自动确认开关不影响核对。待 ValidateStatementClaims、ValidateSponsorStatementClaim、ValidateFpsCupSponsors 和 RunCupSponsorBusiness，简英 720p / 1080p 核日期、币种、长金额、取消和回执。

**20261221-011749 · 待验**　比赛入口的首签「赞助商 / Sponsors」→「杯赛赞助 / Cup sponsors」，标题「{赛事名} · 赞助 / {cup} · Sponsors」→「{赛事名} / {cup}」。LegacyOpeningBusinessView.Display、Refresh 与 HomeView.RefreshSponsorTab 按场次区分，缩短原 UICenter 标题，普通经营保留原文。备战 → 报价角标 → 比较 → 代言报告返回，核对赛事专名、本届档位、选中品牌及锁定状态。简英 720p / 1080p 待实屏。

**20261220-142514 · 待验**　经营「查看结算 / View results」→「杯赛结算 / Cup results」，待领数保留，范围由有合同届次扩大到全部已发奖届次。无合同的空白 →「赛事总奖池 / Total prize pool」和「本届未选用赞助合同 / No sponsor selected for this cup」，缺同届同名次记录用「本届无赞助记录 / No sponsorship record for this cup」。LegacyOpeningBusinessView.CupStatements 取奖池原值和设置币种，另列本队奖金。已选未达标仍显示合同和零奖金。待 RunCityCupRegistration、RunCupSponsorBusiness 和简英 720p / 1080p 查长赛事名、品牌、积分与待领数。

**20261219-192356 · 待验**　经营原仅「赞助积分 / Sponsor points」→ 有结算时加「查看结算（{n} 笔待领） / View results ({n} unclaimed)」，全领后不报待领数。原卡「剩余次数 / Uses left」→ 回看用「本届消耗次数 / Uses spent」和「本届 / This cup」。LegacyOpeningBusinessView.CupStatements 取 CupSponsors.Receipt，区分未达标、无奖金档、已入账与原信已归档，次数与奖金分列。经营返回赞助总览 / Back to sponsors，赛季财务两类入账返回流水 / Back to transactions。待查多届翻页、零奖金、长品牌和日期金额格式，简英 720p / 1080p 未测。

**20261219-110002 · 待验**　原报价窗需返回再选另一份合同 → 新增「合同 {编号} · 查看 {数量} 份报价 / Contract {slot} · View 1 offer 或 View {count} offers」及「查看合同 {编号} / View contract {slot}」。LegacyOpeningBusinessView.Compare 按另一槽的报价数或已签状态切换，编号从 1 起，切换不签约。主页经营、品牌信及赛前均待简英 720p/1080p 核标题右侧空间和选中层。UI24 核实 1004 仅属自动确认，屏蔽项 1000 为官方赛果。RunOriginalFrontend 补页签归属，未运行。

**20261219-071423 · 待验**　公关、代言首个页签「赞助商 / Sponsors」→ 从杯赛页进入时「杯赛赞助 / Cup sponsors」。HomeView.RefreshSponsorTab 与 ReturnToSponsors 同取来源，赛前保留本届锁定状态。待 FPS、MOBA 赛前跨两个页签返回改选，简英 720p/1080p 查自适应字号与选中条。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 赛前比较报价 | 仅有签约并选用于本届 / Sign and use for this cup | 保留原操作，新增仅签约，本届选择不变 / Sign only · Keep cup selection |
| 一月空位与吸引力 | 每月按吸引力刷新空位报价 / Empty slots get new offers monthly based on appeal；下次报价刷新日期 / Next offer refresh | 空位每月按吸引力刷新报价，1 月合同用完后还会补充报价 / Open slots refresh monthly based on appeal. In January, offers also refresh when a contract runs out. 空位提示改为 1 月合同用完后，推进日期查看新报价 / In January, advance a day to check for new offers. |
| 商业经营 → 杯赛赞助 | 签约 {品牌} · {n} 场杯赛 / Sign {brand} · Cup matches: {n} | 比较 {品牌} · {n} 次 / Compare {brand} · Uses: {n}，确认签约 / Sign |
| 已签合同及赛前选择 | 剩余 {n} 场杯赛 / Cup matches left: {n}，前 1 名 / Top 1，已选 / Selected | 剩余 {n} 次 / Uses left: {n}，冠军 / Champion，取消选用 / Deselect，锁定后为已锁定 / Locked in |
| 设置 → 自动确认邮件 1004 | 杯赛结束 秘书提醒 / Cup closing reminders | 打开邮件时领取杯赛奖励 / Claim cup rewards when mail opens |
| 商业经营 → 赞助商 → 杯赛 | 比较 {品牌} · {n} 次 / Compare {brand} · Uses: {n} | 比较报价 / Compare offers，角标为报价数，进入后各行列可用次数 / Uses、名次要求 / Target、赞助奖金 / Bonus |
| 赛前 → 已签详情 | 查看合同条款 / View terms，只读 | 查看条款 / View terms → 本届选用 · {品牌} / Use for this cup · {brand} 或取消本届选用 · {品牌} / Deselect for this cup · {brand}，锁定后只读 |
| FPS 杯赛 → 合同卡 | 仅杯赛赞助 / Cup sponsors 跳转 | 选用 / Use、取消 / Deselect。锁定后已选用 / Selected、锁定 / Locked。本届赞助已锁定 / Cup sponsor locked 后依次显示品牌、名次要求和金额。无奖金档显示本届无赞助奖金 / No bonus for this cup |
| 邮箱 → 杯赛赞助信 | 选择赞助 / Choose sponsor，英文角标仍为真实赞助商 | 杯赛赞助 / Cup sponsors，真实赞助商 / Real sponsor，{品牌} · 已签约 / {brand} · Signed |
| 信内报价 | 请去赞助界面选择 / Open the sponsorship panel to choose a partner | 点击品牌确认收信并比较报价或查看合同，不会自动签约。灰色品牌不可选。 / Select a logo to acknowledge this mail and review terms without signing. Greyed-out logos are unavailable. 历史信改为查看当前合同与报价 / Open Cup sponsors for current contracts and offers. |

20261219-060002 待验。原 UITeamShowCupSponsers.Confirm 与 UIPerGameCup.SelectSponsor 分开，LegacyOpeningBusinessView.Compare 增加独立签约，TrySignKeepingSelection 保留本届选择。FPS、MOBA 赛前 → 杯赛赞助 → 比较报价，待简英 720p/1080p 查三键、长品牌及返回。ValidateSignOnly 仅准备 FPS 中文断言。

20261218-201308 待验。原月度提示遗漏 EMSponsorManager.Continue 一月补报。LegacyOpeningCupSponsors.ProcessCalendarDay 与 LegacyOpeningBusinessView.Refresh 同步修改，1 月末继续显示次月日期。ValidateFinanceLedger 补提示断言，未运行。待经营 → 杯赛赞助 → 吸引力、空位，简英 720p/1080p 查换行与日期。

20261218-080009 待验。LegacyOpeningMailbox.OpenCupBrand 只确认收信，LegacyOpeningCupSponsors.MailTarget 区分当月可选、已签和不可选。LegacyOpeningBusinessView.CompareMailOffer 失效时提示查看当前合同与报价 / Check current contracts and offers。RunLeagueSponsorMail 已补行为断言，未运行。待邮箱 → 第二行品牌 → 签约 → 关闭经营 → 原信，简英 720p / 1080p 核对长名、角标、灰态、历史提示与返回。

20261218-012649 待验。LegacyOpeningFpsCupView.RefreshSponsors 按 Selected、CanSelect 和 Terms 区分未选用 / None selected 与已选但本档无奖金。ValidateFpsCupSponsors 增补简中切换、取消读回、签约返回与英文锁定。未覆盖双分辨率长品牌及零奖金档实屏。

20261218-011216 待验。LegacyOpeningBusinessView.ShowCard、Confirm 依照 TrySelect、CanSelect 显示本届及锁定状态。赞助吸引力 / Sponsor appeal 提示取 ScoreStart 日期，空槽无报价显示下次月初刷新日。RunCityCupRegistration、RunCupSponsorBusiness 和财务专项已改用原版行节点。未覆盖无报价跨月实屏、英文 Current 换行和两种分辨率。

LegacyOpeningCupSponsors.Settle 按届次消耗，非每场比赛扣次。LegacyOpeningBusinessView 先比较再确认，赛前可「签约并选用于本届 / Sign and use for this cup」。LegacyOpeningMailbox.OpenCupReward 读取 CupSecretaryEnd，启用时打开即领，未启用则点确认。LegacyOpeningSettingsView 仅修订标签。结算区分未达到名次及该档配置奖金为零，后者不显示未达标。

待验。LegacyOpeningFinanceLedgerValidation.Run 检查英中英三份报价、四档名次和货币、自动领取提示。LegacyLeaguePreviewValidation.RunCityCupRegistration 检查 FPS 赛前动作及未达标信中英中，RunCupSponsorBusiness 另查 MOBA 手动领取、达标信与账目。未覆盖设置行、零奖金合同及 720p / 1080p 长品牌、长赛事名实屏。

20261218-000006 回填 L005。Frontend 卡在设置两页的旧标签断言，已按 OpenCupReward 行为核对 CupSecretaryEnd 的两种语言，其他行保留原检查。待 RunOriginalFrontend 复验。

### L006 · FPS 观战技巧、回合安排、采购、撤回、分图备战、成长、换人与胜场奖金 · 2026-12-21

**20261226-214702 · 两名首发互换 · 待验**

选图和 BO3 成长与换人原先只列目标位置五项变化 → 新增「改看{位置} / View {role}」。按钮写另一位置，点后标题和数值切到该位置，按钮改为原位置。替补不显示。原 CSPlayerAbilityData 按每人的实际位置计算，LegacyOpeningFpsMapDraft、LegacyOpeningFpsPresentation 复用 CreateFpsStarter 和 RoleLabel，保留错位 −10% 及当前 → 换人后顺序。RunFpsPresentation、RunCityCupRegistration 已补断言未运行。待简英 720p / 1080p 核 Entry Fragger、反向确认、取消及重载。

**20261226-124000 · 代买 · 待验**

局间上局采购 再次购买 / Buy again → 保留并加 代买 / Buyer、可用 / Available。原 CSUIBuyWeapon 可给队友购非甲装备，RepeatOrder 按新付款人报价。待观战核美元余额、取消、长名和简英实屏。

**20261226-115000 · 上局采购选库存 · 待验**

局间自定义 → 上局采购。原“再次购买 $… / Buy again for $…”或“再次转交 / Transfer again” → 有可用闲置同款时并列“选库存 / Pick spare”，按“原费用 / Order cost”“下局接收人 / Next recipient”核对，再“分配库存 / Use spare”或“返回上局采购 / Back to last round's orders”。ShowReceipt 取本局草稿，TryAssign 不追加订单。“不增加费用，原订单照常计费。 / No extra cost. Existing charges still apply.” 指不加价，保留原付款人和费用。待 RunFpsPresentation 及简英双分辨率核长名、原枪回库、余额、按钮并排和返回。

**20261226-110000 · 枪械互换 · 待验**

库存、核对采购 → 分配 / Assign 原仅单向 → 新增互换主武器 / Swap primary weapons、互换副武器 / Swap sidearms、互换枪械 / Swap guns、取消互换 / Cancel swap。原 CSUIBuyWeapon.EquipGear 和 UnEquipGear 分两次交枪，CSTeam.ApplyCustomECO 对闲置采购仍扣费。ShowSwapChoices 和 TrySwapGuns 仅换接收人。待简英双分辨率核长名、两人所得、取消和开局扣款。

**20261226-101000 · 战术首发卡与换位预览 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| FPS 战术 → 首发卡 → 资料 | 仅可关闭，赛事固定显示国内联赛 | 新增「调整首发 / Edit lineup」，赛事跟随本场，杯赛用实际赛事名，友谊赛 / Friendly Match |
| 首发阵容 → 悬停候选人 | 选手在不擅长的位置上，比赛中的能力值会受到一定的影响（英文也显示中文） | 非擅长位置 {编号} · 比赛能力 −10% / Off role: {slots} · Match abilities −10%。预览显示「调整后非擅长位 {编号} · 能力 −10% / After change: {slots} · Abilities −10%」或「调整后全员位置匹配 / After change: all roles match」 |

LegacyOpeningFpsTacticManagerView.OpenProfile、ShowRoleImpact 依据 CompetitionName、MatchesFpsRole 和 CreateFpsStarter 的 0.9 系数，按首发卡 #1 至 #5 列出调整后所有受影响位置。当前本人也按实际位置标减益。待测联赛、杯赛、友谊赛的首发互换、替补上场、取消及保存重开，简英 720p / 1080p 核五个编号与长昵称。

**20261221-100001 · 携带、投掷与下局补齐 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 回合记录或分图战报 → 投掷记录 | 只列实际投出事件，无逐局携带数 | 新增携带与投掷 / Carried vs. thrown，开局携带 / 实际投出（Carried at start / Thrown），按枚列闪光弹、高爆手雷和烟雾弹。点回合看开局，点高亮数字看首次落点，返回投掷记录 / Back to utility log |
| 我方局间 → 历史回合 | 下局补购 / Restock 仅补一枚 | 保留单枚入口，新增按开局补齐 / Match starting utility → 往局投掷物 / Past loadout。下回合 {阵营} 与第 {回合} 回合开局 · #{位次} {昵称} / Next round {side} 与 Round {round} start · #{slot} {name} 分开标明。清单未变时采用清单 / Use orders → 保留原安排 / Keep current plan |

LegacyFpsMatchSimulation.AdvanceTick 与 SpectatorView.ShowUtilityLoadouts 按开局持有人统计，含上局保留、队友代购，阵亡清空不计投出。CustomBuy.UtilityQuote 按下回合持有量补差，金额为局内美元，确认清单才替代采购预设。RunFpsPresentation 已补断言未运行。待简英 720p / 1080p 核长队名与昵称、无投掷、对手只读、换边阵营、金额和退回原资料页。

**20261221-080001 · 刀局选用首回合战术、按人备货 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 刀局 → 战术对比 → 返回选边 | 只读对比，首回合开始前设置战术和采购 / Set tactics and buys before round 1 | 选用后勾选并显示首回合设置 · {战术} / Round 1 setup · {tactic}。换边清除预选，显示已换边 · 首回合重新选战术 / Side changed · Choose again in round 1。取消勾选恢复原文 |
| 首局或局间战术 → 自定义采购 | 无按战术分配入口 | 按战术备货 / Plan utility，战术投掷物 / Planned utility。已备数按持有人和携带上限计算。超过上限的卡另列指令 ×{次数} / Throws ×{count}，到达投掷点才会使用。采用清单后只执行自定义采购 / Custom orders replace preset buys |
| 战术投掷物 → 补充或批量确认 | 无 | 一键补齐 +${新增花费} / Fill orders +${cost}，库存数、各自新增费用、余额不足者的位次、昵称及缺额分列。加入草稿 / Add to draft，返回备货 / Back to utility。数量用 ×，金额为局内美元，付款人可与持有人不同 |

LegacyOpeningFpsDaggerView、LegacyOpeningFpsRoundTacticsView.CustomBuy 与 LegacyFpsUtilityPlan 按原 MoveTactic 调用 RemoveWeaponItem 的条件和 CSUIBuyWeapon.InitData 的槽位计数，缺款时不部分扣费。新联动沿用战术专名，实际开局执行最终清单。RunFpsPresentation 已补断言未运行。待简英 720p / 1080p 核长战术名、选边勾选、重复烟、零指令、缺额、付款顺序、确认窗及换边返回。

**20261221-052722 · 投掷落点、个人回看和下局补购 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 实况与回放日志 | {选手} 投出了烟雾弹 / {player} threw a smoke grenade | 前置本回合已用时间，如 00:09.5。三类投掷物沿用原名称和英文冠词 |
| 分图战报 → 选手资料、局间或录像 → 回合记录 | 只有查看本图交火，未列投掷 | 查看本图投掷 / View utility on this map、无投掷数据 / No utility data、投掷记录 / Utility log、投掷点 → 落点 / From → To、看落点 / Locate。点姓名最多提前 4 秒暂停。暂无投掷记录 / No throws recorded. 用于可查但无事件的列表 |
| 我方投掷行 → 下局采购 | 无 | 下局补购 / Restock、分配库存 / Use spare、取消补购 / Cancel restock。显示下局阵营、原投掷者、已有数/上限、单价和付款后余额或缺额。优先分配库存，已满不购买。确认清单后改用自定义采购 |

原 CSGameManager.ThrowBombFlash 等在落点播特效，CSUIBuyWeapon 按持有人限制数量。LegacyOpeningFpsSpectatorView 按实际 UtilityLanded 区分半秒和同刻多枚，ShowRestockChoices 依据下局草稿和真实付款人。新联查不承诺致盲、伤害或遮挡。RunFpsPresentation、RunFpsMatchMail 已补断言未运行。待简英 720p / 1080p 核对长昵称、投掷时间、坐标方向、按钮宽度、满额与缺款、换边和返回。

**20261221-040001 · 观战日志、捡枪与交枪、分配保留枪械 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 实况或录像 → 暂停 → 日志 | 只有最近 28 条，捡枪和交枪无时间 | 更早记录 / Older、较新记录 / Newer。捡枪、交枪、代购和转交前显示本回合已用分秒，保留交付方向及枪名 |
| 回合记录 → 捡枪与交枪 / Weapon log | 无 | 捡枪 / Pickup、交枪 / Handoff、代购 / Team buy。交枪人或付款人在左，获得者在右。仅固定选手 / Pinned player only、全部选手 / All players。点姓名回看，最多提前 4 秒暂停 |
| 局间 → 获得者右侧 → 核对采购 | 无 | 分配保留枪械 / Assign carried gun、经济重置 / Economy reset、未保留 / Not carried over。提示采用清单后改为自定义采购。同栏有新购枪械时，请先撤单或改派。 / Cancel or reassign any new gun in that slot first. |

原 CSGameManager.RecordPickUpWeapon、RecordGiveGun 带时间，CSUIBuyWeapon 按原主分配库存。LegacyOpeningFpsSpectatorView.GunMovements 只计实际捡枪、交枪和已交付的跨人枪械订单。按局、队伍和首发位查人，CT/T 随回合变化。ShowGunEvents 与 OpenShop 复核下局库存。已购提示指清单中预订的枪械，仍在开局扣款。RunFpsPresentation 已补简中入口、英文转交和重开断言，未运行。待双语 720p / 1080p 核同名、长枪名、页码、已购禁用、空枪确认及返回。

**20261221-020001 · 自定义采购返回战术 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 首局、预约或局间 → 自定义 → 右下角 | 确认 / Confirm | 有未分配费用显示核对费用 / Review costs，打开核对页。其余显示采用清单 / Use orders，仍保留空枪提醒 |
| 库存或商店 → 左下角 | 无 | 返回战术 / Back to tactics。改动后提示放弃本次采购修改？ / Discard these changes? 说明保留进入本次采购前的战术和采购安排。放弃并返回 / Discard and return、返回编辑 / Back to editing |
| 无法建立编辑副本 | 无提示 | 无法打开采购，原安排未变。 / Cannot open the shop. Your plan is unchanged. |

LegacyOpeningFpsRoundTacticsView.OpenShop 只在采用时更换清单，LegacyOpeningFpsBuyWeaponView.Refresh 与 BtnConfirm 同按 UnassignedSpend 分流，RequestBack 仅放弃本次编辑。重置仍恢复回合初始装备和预算。RunFpsPresentation 补首局、局间与预约断言，未运行。待简英 720p / 1080p 实屏核两键、弹窗与滚动，无法建立副本的提示未覆盖。

**20261220-222143 · FPS 选图换人和刀局 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 选图卡按钮及遮罩 | 中英文均显示「禁用」「选择」，动作和已完成状态相同 | 禁用 / Ban、选择 / Pick，遮罩改为已禁用 / Banned、已选定 / Picked |
| 名单与星级 | 仅主位置，星条隐藏。原 STAR2 为 {0:S}星/{1:S}星、{0:S} Stars / {1:S} Stars | 我方显示首发位，非擅长另标 −10%。能力 / Current、潜力 / Potential 各保留两位小数，英文 1.00 star，其余用 stars，零了解显示 ? |
| 我方首发 → 换人 | 无 | 开局能力 · 当前 → 换人后 / Starting abilities · Before → After，预计胜场奖金支出 / Estimated win bonus cost，确认换人 / Confirm change，返回选图 / Back to map veto。合同到期禁用，屏蔽赛果信沿用不结算提示 |
| 刀局 → 选边 | 英文击杀行以「。」结束。比赛开始后设置手枪局战术 / Set pistol tactics after the match starts | 英文改用句点，简中保留句号。首回合开始前设置战术和采购 / Set tactics and buys before round 1 |

依据 LegacyOpeningFpsMapDraft 的 ShowAssignment、ShowRating 和 OpenLineup。星条取个人总评和潜力，预计五项能力按 CreateFpsStarter 的位置系数，ProjectFpsBonuses 只估算。LegacyOpeningFpsDaggerView 的勾选令 SpectatorView 在首次模拟前打开战术和采购。待从经理档手动禁选、调整首发、重开后进刀局核对。RunFpsPresentation、RunCityCupRegistration 已加断言未运行，单星、零了解、到期与简英双分辨率截断仍待实测。

**20261220-200001 · FPS 自动战术与独立采购 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 首局或下一局 → 战术对比 → 选用 → 自动选战术 | 已选 / Selected 未区分自动候选与指定路线，采购键为自动 / Auto | 自动 · 点击锁定 / Auto · Click to pin，自动选战术 / Use auto tactic，已自动选战术 / Auto tactic on。预览与执行记录按自动战术 / Auto tactic 或指定战术 / Manual tactic 显示实际路线。自动采购 / Auto buy 在首局和局间加本局预设 |
| 局间 → 战术设置或恢复自动 | 恢复自动 / Restore auto，切换预设后仍显示自定义 / Custom | 战术和采购全自动 / Reset both to auto。已有草稿时可取回清单 / Reopen orders。替换已保存清单前提示「保存后将替换自定义清单。 / Saving will replace the custom orders.」 |
| 回合记录 → 战术与采购 / Round plans | 只列实际路线、阵营和装备均值 | 查看装备 / Show gear。预览 · {预设} / Preview · {preset}，沿用第 {回合} 回合采购预设 / Buy preset from round {round}。不能套用自定义清单 / Custom orders cannot be copied. |

CSTeam.ChooseTactic 按战术选择决定路线，经济设置独立。LegacyFpsRoundTactics 以空战术编号表示自动，PlanningPower 取首局使用前强度。ShowHistoryPage 显示同队同回合最后指令，自动采购代表选择方式，预览按目标局显示。待 RunFpsPresentation 的首局、局间清单、历史预设与重开，以及 LegacyOpeningFpsTacticProgressValidation.Run 换边。简英 720p / 1080p 长路线名、金额、选中及点击待实屏。

**20261220-171750 · FPS 代购、转交、再次购买与分图花费 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 观战或回放 → 队员金额 | 自定义只报战术和开局花费，没有交付方向 | 代购 / Team buy、转交 / Transfer，统一「付款人或原主 → 接收人 · 装备」。悬停金额显示「查看采购 / Orders」，点开看「开局装备与采购后余额 / Starting gear and cash after purchases」「实付 / Paid」「开局接收人 / Recipient at start」。未分配的采购已扣款 / Unassigned purchases were charged。空副武器栏补发 {枪名} / Empty pistol slots get a free {pistol} |
| 局间自定义 → 商店或核对采购 | 无沿用入口 | 上局采购 / Last round's orders。下局草稿 / Next round draft 按新阵营报价「再次购买 ${价格} / Buy again for ${price}」「再次转交 / Transfer again」。换边受限提示「下局阵营不可购买 / Unavailable on this side」，差额「付款人还差 ${差额} / Buyer is ${missing} short」，成功显示已加入草稿和付款人余额 |
| 分图战报 → 累计花费 ($) / Spent ($) | 只显示总额 | 有匹配录像时金额加方括号可点。个人花费 / Player spending 显示本回合花费 / Round spend、累计花费 / Total spent、局末余额 / End cash，横线表示该队本回合未用自定义采购。查看采购 / View orders、回看开局 / Watch start、返回战报 / Back to report |

CSTeam.ApplyCustomECO 扣付款人资金，CSPlayerWeapon.CustomGet 在收货者上调用 RecordGiveGun 时传参方向与实际交付相反。按 LegacyFpsEquipmentOrder.from → to 显示，不给未分配订单编造去向。LegacyFpsPurchaseReceipt 取执行价，RepeatOrder 按下局库存与护甲重新计价。ShowSpending 取各回合结束帧，不用局末钱包差额推断支出。待 RunFpsPresentation → ValidateFpsPurchaseReceipts、ValidateFpsInstantReplay、ValidateFpsReportSpending 及 RunCustomEquipment / RunOpeningEquipment。简英长名、同名、换边禁买提示及 720p / 1080p 可读性待实屏。

**20261220-150003 · 局间查选手交火和固定实况视角 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 回合结算 → 回合记录 | 返回 / Back，个人交火仅在赛后录像开放 | 返回回合结算 / Back to round review。新增「选择选手 / Choose player」「尚未固定选手 / No player pinned」「查看交火 · {昵称} / Fights · {nickname}」 |
| 选手名单 → 个人交火 | 无局间选人 | 第 {回合} 回合结束 · 点选手固定到实况，查看本图击杀和阵亡记录 / After round {round} · Pin a player in the live match to see their kills and deaths on this map。切换选手 / Switch player，取消 / Cancel |
| 个人交火 → 回看片段 | 赛后录像的「点昵称可换人 / Click a name to switch」 | 局间明确「点昵称只切换回看视角 / Names change only the replay view」。片段队名旁「固定到实况并查交火 · {昵称} / Pin in live match & view fights · {nickname}」。保留最多提前 4 游戏秒暂停，按播放继续 |

LegacyOpeningFpsSpectatorView.ShowFightRoster 按结算帧显示两队。ShowKills 按队和首发位匹配已结束回合，阵营取各回合，击杀数在阵亡数前。WatchEvent 只传入片段，PinAndShowFights 才改变实况。赛后录像保持原行为。待 RunFpsPresentation → ValidateLivePlayerFights、ValidateLiveFightPages 核简英入口及返回，长昵称、同名和 720p / 1080p 截断待实屏。

**20261220-131553 · 核对采购改付与自购护甲 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 自定义 → 核对采购 | 分配 / Assign、撤单 / Remove。分配只换持有人 | 保留两键，增加「换付款人 / Change buyer」「取消更换 / Cancel change」。五人分别显示「当前付款人 / Current buyer」「还差 ${差额} / ${shortfall} short」或「付款后 ${余额} / ${balance} left」。未分配订单标明仍计费 |
| 装备 → 超预算护甲 | 护甲只能为自己购买 / Armor must be bought by the wearer. | 有合适订单时显示「改付并买甲 / Switch and buy armor」。先列新付款人、原订单价格、余额与不变的持有人，再列穿戴者、护甲实付和余额。无可换订单时「护甲须自购，请核对采购或调整预算。 / Only the wearer can buy armor. Review orders or adjust your budget.」 |

原 CSUIBuyWeapon.Apply 按 fromIndex 分组并保留 ownerIndex，EndDrag 禁止代买护甲。ShowBuyerChoices 仅换付款人，OfferArmorBudget 以 StorePrice 计差价，TryChangeBuyer 同时校验两笔。首局 $800 买 $300 P250 后，还差 $150 才能买 $650 防弹衣。改付后本人余 $150、队友余 $500。待 RunFpsPresentation → ValidateFpsBuyerReview、ValidateFpsPresentation 核简英选择、取消、重开，另查长昵称、分页和 720p / 1080p 字号与截断。

**20261220-111029 · 局间即时回看与沿用战术 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 结算 → 胜因图标或回合记录 | 只有回合记录 / Round history，击杀、C4 仅赛后可回看 | 回看本回合 / Watch round，回看 / Watch，回看交火 / Watch fight。沿用录像的选手跟随与提前最多 4 秒暂停提示 |
| 片段 → 播放与返回 | 无局间片段 | 回看第 {n} 回合 / Replay R{n}，下行 mm:ss 为已用比赛时间。从头回看 / Restart round，返回 / Back。较早回合加载显示进度，核对失败显示「无法还原该回合，比赛进度未变。 / Could not replay this round. Match progress is unchanged.」 |
| 片段 → 沿用我方战术 | 回合列表「沿用战术 / Reuse tactic」 | 列表不变。片段内「第 {n} 回合沿用 / Reuse in round {n}」下列本回合我方战术名。不可用时「第 {n} 回合 · {阵营} / Round {n} · {side}」下列「无法沿用该战术 / Tactic unavailable」。终局隐藏 |

LegacyOpeningFpsSpectatorView.PrepareClip、EventStartTick 和 ReuseTactic 按回合帧与每比赛秒两步定位。播放显示所看回合，沿用键显示下一回合，CanReuseFirstTeamTactic 按下一回合攻守判定，采购不变。待 RunFpsPresentation → ValidateFpsInstantReplay、ValidateFpsReplayBoundaries、ValidateFpsPresentation 核简英换边、重开与返回，另查加载失败提示、长战术名与双分辨率截断。

**20261219-221929 · FPS 附加赛 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 赛前总览 | 升降级附加赛 / Promotion playoff | 晋级附加赛 / Promotion playoff，保级附加赛 / Relegation playoff |
| 附加赛轮次与双方排名 | 空白 | 第 1 轮 / Round 1，第{n}名 / #{n} |
| 终场与历史战报 | 附加赛均用上级联赛名和徽标 | 战报按比赛日的本队联赛显示名称与徽标，赛前仍用赛事名 |

原 UIPerGameOverviewFps 调 UICompetitionScheduleItem.ShowRelegation，原 SimUIGameEndResult 取 Team1 所属联赛。LegacyOpeningFpsPresentation 依 PlayerFixture.PlayoffName 区分保级与晋级，FpsLeague.GetFpsPlayoffRanks 取两级各自的附加赛名次。待 VerifyFpsMatchDaySigning、ValidateFpsPostseason、ValidateFpsSummerPlayoff 及简英 720p / 1080p 实屏核第 2、11 名、长赛名和跨季重开。赞助按钮见 L008。

**20261219-200002 · 分图战报查人和回看交火 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 赛前日期、共用选手资料生日 | yyyy.M.d | 按设置显示日期，和战报比赛日、当前资料日期一致。赛前时间保留 HH:mm |
| 赛后、801、交锋记录 → 两队昵称或 MVP | 纯昵称 | 昵称下划线可点。新增「本图表现 / Map performance」「当前资料 / Current profile」「第 {序号} 图 · {地图} / Map {number} · {map}」「上一位、下一位 / Previous player, Next player」 |
| 当图统计与录像 | 无 | 击杀、阵亡、助攻 / Kills, Deaths, Assists，评分、总伤害 / Rating, Total damage，命中率与 AWP 命中率各列命中数/开火数及百分比，缺项「未记录 / No data」。本图开局能力 / Starting abilities on this map，查看本图交火 / View fights on this map，返回资料 / Back to profile |
| 缺当前名单或录像 | 无 | 当前名单中没有这名选手 / Player unavailable on the current roster，本图无可用录像 / No replay available for this map |

原 UIEmailContentGameEndResultStatItem、UITMPTextSelector 用成员 ID 打开资料。LegacyOpeningFpsPresentation 与 CurrentFpsParticipant 区分历史位置、开局能力和当前名单，LegacyOpeningFpsSpectatorView 仅按本图录像定位击杀与阵亡。LegacyOpeningPlayerDetail 和赛前日期用 FormatDate。待 RunCityCupRegistration、RunFpsPresentation、RunFpsMatchMail 及简英 720p/1080p 核对长名、日期顺序、数字、禁用和回跳。共用资料在其他入口的生日宽度待实屏。

**20261219-180149 · C4 记录 · 待验**　实况和录像日志「炸弹已安放 / Bomb planted」「炸弹已拆除 / Bomb defused」→「{已用时间}  {选手} · 安包成功或拆包成功 · {包点} / {elapsed}  {player} · Bomb planted or Bomb defused · {site}」（按事件二选一）。「炸弹已爆炸 / Bomb exploded」补时间和包点，不署名。依据 CSPlayerEconomic.InstallC4、RecordC4Install、CSMapTileName 与 LegacyOpeningFpsSpectatorView.Record。新增「C4 记录 / C4 events」「暂无 C4 记录 / No C4 events」「开始安包 / Plant started」「开始拆包 / Defuse started」「A 点、B 点 / Site A, Site B」「回看 / Watch」，按回合已用时间列出，未记录的开始动作不推算。录像最多提前 4 个游戏秒暂停，回看爆炸取消固定。待 RunFpsPresentation → ValidateFpsBombHistory 及简英 720p/1080p 核换边、长名、分页、播放与返回。

**20261219-160634 · 待验**　「对手首局战术 / Opponent opening plan」「对手下一局战术 / Opponent next round」→「对手候选战术 · 点击对比 / Opponent tactics · Click to compare」，对比定位新增「对手 · {战术名} / Opponent · {name}」。LegacyOpeningFpsRoundTacticsView 按剩余能力展示候选，避免把三项说成已执行。LegacyOpeningFpsTacticComparison 只许选用己方。待首局、暂停、换边、局间保存简英 720p/1080p 查标题和长名。

**20261219-150002 · 待验**　FPS 战术候选原仅位置 → 非擅长附「−10%」，按 MatchesFpsRole 与 CreateFpsStarter 判定。悬停时「首发阵容 / Starting lineup」→「预计胜场奖金支出变化 {金额} / Est. win bonus cost change {amount}」，LegacyOpeningFpsTacticManagerView.PreviewMember 按 ProjectFpsBonuses 去重，正数为支出增加，沿用 FormatMoney。屏蔽结果邮件显示「不结算胜场奖金 / No win bonuses paid」。替补原可直接点 → 过期显示「合同已到期 / Contract expired」（窄行 Expired），图间提示改选，名单失效显示「阵容未变，请重新选择 / Lineup unchanged. Select again.」。依据 ContractAt，含到期当天。待 ValidateFullFpsBench、ValidateFpsMapBreak 及简英 720p/1080p 核长名、币种、符号与返回。
**20261219-140936 · 待验**　赛前替补资料无操作、奖金行「—」或「已计入 / Included」→「选择首发位 / Choose slot」或「已计入 · 选位 / Included · Choose slot」。保留已出场标识，选人后「换下此人 / Replace」→「将被换下 / Coming off」，替补「将上场 / Coming on」，再「确认换人 / Confirm change」或「取消 / Cancel」。原提示调整后返回查金额 → 按有无替补提示预览或调整位置。LegacyOpeningFpsPresentation.ShowBonusPreview 按 ProjectFpsBonuses 显示预计胜场奖金支出 / Estimated win bonuses（当前 → 换后），屏蔽结果邮件不显示支出，非擅长按 CreateFpsStarter 标五项能力 −10% / all five abilities −10%。待 ValidateFpsMapBreak 和简英 720p / 1080p 核对决胜图选位、金额、长名与取消返回。

**20261219-130002 · 待验**　实况战术暂停中禁用的「自定义 / Custom」→「预约采购 / Queue buy」与「取消预约 / Unqueue」，确认后观战键「战术暂停 / Tactical pause」→「已预约采购 / Buy queued」。原「本回合结束后可自定义清单 / Custom orders open at the end of this round」改为按预约状态提示，注明须确认且还有下一回合才打开。依据 CSGameManager._preMatchSetting、LegacyOpeningFpsSpectatorView.OpenTactics 与 CreateNextRoundEquipmentDraft。首局及回合战报仍直接自定义。待 RunFpsPresentation 和简英 720p/1080p 核换边、末局与取消后返回。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自定义采购 → 空枪提醒 | 返回编辑 / Back to editing、继续 / Continue | 保留原选项，有本人闲置旧枪时增加取回闲置枪械 / Reclaim guns。单把显示已取回 · {姓名} / {枪名}、Reclaimed · {name} / {weapon}，多把显示已取回 {数量} 把枪 / Reclaimed {count} guns。失败显示无法取回，清单未变。 / Cannot reclaim guns. Orders unchanged. |

20261219-110608 待验。原 CSUIBuyWeapon.Close 提醒无枪，EquipGear 支持库存重分配。LegacyOpeningFpsBuyWeaponView.ConfirmDraft 新增快捷操作，仅取回空枪者本人未分配旧枪，未找回者仍按 ResetLoadout 配发默认手枪。RunFpsPresentation → ValidateFpsPurchaseReview 核中文清单，ValidateFpsPresentation 核英文直接确认。多人、长名及简英 720p/1080p 待实屏。

**20261219-090941 · 重叠选手定位 · 待验**

原无叠点提示 → 「再点原位置切换选手 / Click again to cycle players」「再点原位置取消固定 / Click again to unpin」。LegacyOpeningFpsSpectatorView.PickMarker 按存活标记逐个固定，RefreshFocus 在末位改提示。经理实况或战报录像暂停后连续点选，RunFpsPresentation 待验，简英 720p / 1080p 待看长名、地图边缘和安拆包遮挡。


**20261219-060415 · FPS 赛前历史交锋 · 待验**

总览 → 历史战绩 / Head-to-head。原月日和静态比分 → 按设置显示完整年月日，保留系列比分，新增「查看战报 / Report」。LegacyOpeningFpsPresentation.BindHistory 取完赛记录，优先比赛时队名，避免跨年或更名后选错场次。进入决胜图，沿用「观看回放 / Watch replay」和「返回 / Back」，无录像不显示回放。RunFpsPresentation 待验英文读档往返，简英长赛事名、日期顺序及滚动点击待 720p / 1080p 实屏。

**20261219-041156 · FPS 研发领取与容量 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 地图或技巧成果超限 | 领取成果 / Claim 禁用，提示先遗忘一份或一个技巧 | 腾出容量 / Free up space。地图列出需遗忘份数，技巧列出差额点数，1 point / N points。单项超过上限时明确遗忘也无法领取。 |
| 复核与回执 | 放弃成果 / Discard 立即生效，技巧只列星级及名称 | 遗忘并领取 / Forget and claim，取消 / Cancel，放弃成果 / Discard result。确认前说明永久遗忘数量或放弃不退材料，领取后显示已领取 / Claimed，技巧补地图名。 |

依据 UIEmailContentPlayerResearchFinishedFPS.OnClickConfirm、UIFPSSkillForget.Confirm、LegacyOpeningFpsResearch.ClaimBlocker / TryReplaceAndClaim。确认前预览已用 + 新增 − 遗忘 = 领取后用量 / 上限，AK47 爆头加成按 SkillCriticalBonus 合计，以百分点 / percentage points 表示。研发完成信 → 查看研发，或训练 → FPS 研发 → 腾出容量。RunPlayerTraining 补简中地图与英文技巧用例，未跑，数量单复数、不可领取、长名和两分辨率待验。

**20261219-080002 · 指定队友代购 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 商店 → 右键或超预算点击 | 点击红色枪械查看代购 / Click a red gun to check team funds | 右键代购（护甲除外） / Right-click for team purchase (except armor)。队友代购 / Team purchase，切换付款人 / Change buyer。超预算仍显示差额，报价按当前人更新装备名、美元价格、接收人及付款后余额。 |
| 无可用付款人或接收人满载 | 队友余额也不足 / No teammate can afford this gun. | 没有队友能支付这笔费用 / No teammate can afford this purchase. 或 {姓名} 的{装备}已达携带上限（{上限}） / {name} · {item} limit reached ({capacity}) |

LegacyOpeningFpsBuyWeaponView.OfferTeamPurchase 按 Wallets 和 Capacity 过滤。枪可替换，投掷物和拆弹器受容量限制，护甲限本人。待 RunFpsPresentation → ValidateFpsPurchaseReview，另查长昵称、英文按钮、简英 720p/1080p 提示与唯一付款人。

**20261219-030002 · 自定义采购与代购 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 商店 → 超预算枪械 | 付款人余额不足 / The buyer has insufficient funds. | {接收人} 还差 ${差额} / {recipient} is ${shortfall} short。确认代购 / Confirm purchase，返回编辑 / Back to editing。正文依次显示付款人、枪价、接收人、枪名、付款后余额，英语先写枪名再写接收人。原枪移回库存，仍计费 ${原价} / The previous gun returns to inventory and still costs ${price}. |
| 库存 → 悬停 → 右键 | 只显示来源与去向，移回库存未区分已购 | 装备名和持有人常显，悬停显示付款人 / Buyer 与美元费用或原主 / Original owner。已购移回库存提示仍计费 / You still pay for it. |

LegacyOpeningFpsBuyWeaponView.OfferTeamPurchase 按当前草稿差额询问，沿用 TryBuy、Place 和 UnassignedSpend。只有替换已购枪才提示原费用。待 RunFpsPresentation → ValidateFpsPurchaseReview、ValidateFpsEquipmentDrag，另查全队不足、护甲差价、长昵称与简英双分辨率弹窗。

**20261219-010432 · 录像固定选手交火 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 录像 → 回合记录 | 只能逐回合找击杀 | 请先在录像中固定选手 / Pin a player in the replay first → 固定选手的交火 / Pinned player's fights。昵称 · 击杀 {K} · 阵亡 {D} / Name · Kills {K} · Deaths {D}，回合 / 已用时间（Round / Elapsed），回合号 / mm:ss |
| 个人列表 | 无 | 没有该选手的击杀或阵亡记录 / No kills or deaths recorded for this player. 回看交火跟随固定选手 / Watch fight follows the pinned player. 点击昵称改跟随对象，最多提前 4 秒暂停，按播放继续。 |

LegacyOpeningFpsSpectatorView.ShowKills 按队伍和首发位筛选双方事件，阵亡也跟随固定人，普通列表仍跟随击杀者。ValidateFpsPresentation 已补英文统计和回看断言，未运行。待简英 720p / 1080p 查禁用提示、长名、空列表、换边及翻页提示。
**20261218-221545 · 赛后命中统计 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 双方战报表头 | 命中率 / Accuracy，狙击枪命中率 / Sniper accuracy 隐藏 | [命中率] / [Accuracy]、[AWP 命中率] / [AWP accuracy]，点击切换 [命中/开火] / [Hits/shots]、[AWP 命中/开火] / [AWP hits/shots] |
| 缺分项的旧战报 | 隐藏 | 未记录 / No data |

原版 CSPlayerCombat 只计 AWP，LegacyFpsMatchSimulation 按实际开火武器统计。LegacyOpeningFpsPresentation.BindAccuracy 同步切换十人，分子为命中，分母为开火，未开火显示 0.00% 或 0/0。待 RunFpsPresentation、RunFpsMatchMail 与简英 720p / 1080p 实屏查分图、旧报、点击和截断。

**20261218-210009 · 地图选人与交火回看 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 实况、录像 → 地图 | 仅编号 | 昵称原样显示。CT/T · 生命 {生命值}  护甲 {护甲值} / CT/T · HP {health}  Armor {armor}，阵亡后改为已阵亡 / Dead |
| 录像 → 击杀详情 | 回看会固定击杀者，暂停在击杀前最多 4 秒。按播放继续。 / Watch pins the killer and pauses up to 4 game seconds before the kill. Press Play to continue. | 点昵称跟随该选手，点“回看交火”跟随击杀者。最多提前 4 秒暂停，按播放继续。 / Click a name to follow that player or Watch fight to follow the killer. Playback pauses up to 4 game seconds before the kill. Press Play to resume. |

LegacyOpeningFpsSpectatorView.RefreshFocus 取显示帧的阵营与当前点数，ShowKills 按所点队伍和槽位回退最多 8 个比赛刻。RunFpsPresentation 已补简中实况及英文录像断言，未运行。待简英 720p、1080p 核对长昵称、提示换行、暂停及换边。

**20261218-190614 · 战术对比选用 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 对比页两队页签、总评及反向对阵 | 英文残留反恐精英、恐怖分子、战术总评、恐怖分子 VS 反恐精英 | 简中保留，英文 CT、T、Tactic rating、T vs CT，正向 CT vs T |
| 对比页退出 | 确定 / Confirm | 返回 / Back，只关闭对比页 |
| 回合战术 → 我方目标阵营 | 仅战术名 | 选用 · {战术名} / Pick · {name}，已选 · {战术名} / Selected · {name} |

LegacyOpeningFpsTacticComparison.FillRows 仅允许本轮可用项带回草稿，提交仍在回合页。待从赛前、刀局、首局及换边检查英文方向、返回不提交、双语长名与选中底色。ValidateFpsPresentation 补部分英文和简中操作断言，未运行。

**20261218-171728 · 禁选前按图备战 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 赛前总览 → 地图 → 战术 → 总览 | 地图 / Maps，图名小写，无操作 | 点击地图调整战术 / Select a map to edit tactics。返回显示 Train · 战术经验 {余额} / Train · {balance} tactic XP，图名随选择变化 |

LegacyOpeningFpsPresentation.BindMaps 复用 MapName 和 FpsTactics.Experience，显示本图余额，未锁图。RunFpsPresentation 待验中文点击、英文初始标题，LegacyOpeningFpsTacticProgressValidation.Run 待验提升后余额。简英 720p / 1080p 长标题和卡片命中待实屏。

**20261218-140807 · 赛前总览查人和换人 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 双方关键选手 | 说明空白，仅首发按能力均值选人 | 队内身价最高 / Highest value on the team，队内综合能力最强 / Best overall ability on the team |
| 赛前资料 | 姓名无入口，通用资料将外队在役者显示为已转会 / Transferred | 首发 / Starter、替补 / Reserve，仅己方首发显示调整首发 / Edit lineup |

原 UIPerGameOverviewFpsKeyPlayer.Show 与 EMTeam.GetKeyPlayer 按全队选人。LegacyOpeningMatchMail.SelectKeyPlayer 按 CfgKeyPlayer 第 4、5 条用合同身价，其余用综合能力。用规则简述入选原因，姓名在原 Name 单列，无占位符。LegacyOpeningPlayerDetail.SetMatchTeam 只覆盖赛前资料身份。待 ValidateFpsPresentation、ValidateFpsTacticProgress 及经理比赛日 → 总览 → 双方姓名 → 换人 → 返回，简英 720p / 1080p 核对长名、原因、身份与按钮。

**20261218-160002 · 经理观战与录像装备栏 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 名单装备栏 | 无投掷物或悬停说明 | 装备价值 ${金额} / Gear value ${value}，有拆弹器、无拆弹器 / Defuse kit、No defuse kit。闪光弹、高爆手雷、烟雾弹 / Flashbang、HE、Smoke 后各接 ×{数量} |
| 投掷日志 | {选手} 投掷高爆弹 / {player} threw HE grenade、flashbang、smoke grenade | {选手} 投出了高爆手雷、闪光弹或烟雾弹 / {player} threw an HE grenade、a flashbang 或 a smoke grenade，各事件只显示一种 |

LegacyOpeningFpsSpectatorView.RosterRow 读取 CapturePlayer 的当前装备美元价值和库存，区别于当回合花费。Record 补英语冠词，中文统一采购名称。待 RunFpsPresentation 的实况中文、回放英文提示与 Train 投掷库存断言。日志冠词、双闪、换边与简英 720p / 1080p 需实屏。

**20261218-121402 · 经理观战及录像 · 待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 击杀日志 | {甲} 击倒 {乙} / {A} eliminated {B} | [回合] 分:秒 {甲} [武器 · 爆头] → {乙} / [round] mm:ss {A} [weapon · Headshot] → {B}，仅爆头击杀显示标记 |
| 回合记录 | 无逐次击杀入口 | 击杀详情 / Kill feed，已用时间 / Elapsed，击杀者 / Killer，武器 / Weapon，阵亡者 / Victim，回合列表 / Round list。仅录像可回看交火 / Watch fight，固定击杀者并暂停在击杀前最多 4 秒（比赛时间） |

原 CSGameManager.RecordPlayKill 记录武器与爆头。LegacyFpsMatchSimulation 取致死一击，LegacyOpeningFpsSpectatorView 按本回合累计步数换算，安包后仍累计。待 ValidateFpsPresentation 和经理档实况结算、录像简英 720p / 1080p 长名、日志及按钮对照。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 日历 → FPS 当日赛程 | 待赛 / Upcoming，单场无备战入口 | 赛前准备 / Pregame、先处理邮件 / Check mail first、补齐首发 / Fill lineup。BO3 显示第{n}图 / Map {n} |
| 单场悬停，含 MOBA | 无详情，英文升降级沿用中文赛名 | 已完赛交锋 / Completed meetings、暂无交锋记录 / No completed meetings、滚轮翻页 {页}/{总页} / Scroll {page}/{pages}。未完赛 / In progress，胜 / Win、负 / Loss。升级附加赛 / Promotion playoff、保级附加赛 / Relegation playoff，中文沿用 PlayoffName |

20261218-110002 待验。LegacyOpeningHomeView.FixtureEntryRequirement 和 EnterFpsFixture 区分待办与实际入口。LegacyOpeningScheduleView.RefreshMeetings 按整场计，含已完成的当前场，FPS BO1 显示回合比分、BO3 显示分图胜场，MOBA 为局数。日期用 FormatShortDate 与 FormatDate。RunFpsPresentation 和 LegacyOpeningFpsLeagueValidation.Run 待验，另查英文、翻页、跨季、长队名及 720p / 1080p 遮挡。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 队员卡 → 拖动装备 | 无目标提示，拖到屏幕底边才卸下 | 拖给队友，或拖到下方列表移回库存 / Drag to a teammate or to the list below to unassign。目标 · {姓名} / Target · {name}。松开移回库存 / Release to unassign，已购追加「仍计费 / You still pay for this item」 |

20261218-080630 待验。原 CSUIBuyWeapon.EndDrag 区分身上、商店和库存。LegacyOpeningFpsBuyWeaponView.BindItem 按当前落点提示，TryAssign 只换持有人，已购移回库存仍由原付款人承担。RunFpsPresentation → ValidateFpsEquipmentDrag 待验简中首局拖放、取消、复装与付款。英文拖放、换边、长名和简英 720p / 1080p 待实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 观战、回放 → 悬停技巧 | 原配置示例「枪械·M4之王,在使用M4时爆头率提高10%」，迁移观战隐藏图标 | 保留技巧名，{星级} 星 / Tier {tier}。AK47 爆头加成合计 / Total AK47 headshot bonus，生效中 / Active、未生效 / Inactive，+{数值} 个百分点 / +{value} percentage points，1 用单数。旧录像缺明细显示录像仅记录合计 / Replay total only |

20261218-062114 待验。CfgFpsKnowledge 的 55 条条件均为 WithGun_202。按 LegacyFpsMatchSimulation.Fire 和 CSUIPlayerInfo.SkillChange，存活且持 AK47 时点亮。数值取开赛时 Ak47CriticalBonus × 100，指各技巧合计，实际命中后还按闪避、上下限和连射计算。LegacyOpeningFpsSpectatorView.SkillStrip 沿用研发星级。RunFpsPresentation → ValidateFpsSkillRoster 待验中英、翻页、持枪与阵亡，LegacyOpeningFpsReplayValidation.Run → RunSkillCriticalBonus 待验旧录像合计和明细读回。换边、旧录像提示、长英文、简英 720p / 1080p 待实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 核对采购 → 分配 | 已转赠的自有装备从核对页消失，暂无采购 / No purchases | 保留原主与持有人，可移回库存 / Unassign。空表改为暂无采购或装备调动 / No purchases or equipment changes |
| 自定义 → 重置 | 重置 / Reset 立即执行 | 重置采购 / Reset orders → 返回编辑 / Back to editing 或确认重置 / Reset orders，完成提示已恢复原有装备和预算 / Original equipment and budgets restored |
| 调走最后一把枪 → 确认 | 无提示 | 检查武器分配 / Check weapon assignments。提示开局自动配发 {手枪} / Players without an assigned gun will start with a {pistol}，下一行按队内顺序列姓名。返回编辑 / Back to editing 或继续 / Continue |

20261218-030921 待验。LegacyOpeningFpsBuyWeaponView.ShowOrders 依据原主与持有人显示变动，TryAssign 不退款。RequestReset 仅确认后重置草稿。ConfirmDraft 只提示原有枪械被全部移走者，依据 CSTeam 自定义采购末尾 ResetDefaultPistol 和迁移版 ApplyCustomEquipment → ResetLoadout，防守 USP、进攻 Glock18。RunFpsPresentation 待测转赠、未分配费用后的返回、英文重置及开局，另待双阵营、多人长昵称和简英双分辨率。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 库存或商店 → 核对采购 → 返回 | 返回编辑 / Back to shop | 返回库存 / Back to inventory 或返回商店 / Back to store |
| 杯赛 → 本场战绩 | 仅总览中有分图入口 | 本场战绩 · 尚未开赛 / Series · No maps played。已有记录时显示本场战绩 · 点击查看战报 / Series · Select a map to view its report。总分按胜图数，各行按地图名、我方回合数、对方回合数排列，胜方标胜 / WIN |
| 选中队员 | 自定义装备 / Custom loadout | 付款人 · {姓名} / Buyer · {name}；库存显示点击装备分配给 {姓名} / Click an item to give it to {name} |
| 空库存、分配及取消分配 | 空分类仍提示拖给队友，操作后无回执 | 此分类暂无库存，可前往武器商店购买。 / No items in this category. Visit the store to buy equipment.；{姓名} 将获得 {装备} / {name} will receive {item}；{装备} 已移回库存 / {item} returned to inventory |

20261218-000006。LegacyOpeningFpsBuyWeaponView 依据 storeOpen 返回原页，TryBuy 按选中队员付款，TryAssign 只换持有人。夜报 Presentation 到简中未分配费用后在首次分配点击失败，Cups 在第二图后换人失败，均未覆盖后续。待 RunFpsPresentation 验首局库存 → 商店 → 分配 → 撤单 → 返回、英文核对与重置，另待换边、长昵称和简英双分辨率实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自定义装备 → 武器库存 | 购自 {姓名} / Bought by {name}，拖动装备分配给队友 / Drag items to your teammates | 付款人 {姓名} / Bought by {name}，拖给队友 · 右键取消分配，采购仍计费 / Drag to give · Right-click to unassign. Purchases still cost money. |
| 首局、回合间及换边采购 | 确认 / Confirm 直接返回，未提示未分配费用 | 核对采购 / Review orders，分配 / Assign，撤单 / Remove，已有 / Owned，确认含未分配费用 ${金额} / Accept ${amount} in unassigned costs |
| 清单和回合预览 | 全队预计花费 ${总额} / Planned team spend ${total} | 有未分配采购时追加（含未分配 ${金额}） / (includes ${amount} unassigned) |
| 商店装备名 | KevlarVest、KevlarVestHelmet、DefuseKit、Flashbang、HighExplosiveGrenade、SmokeGrenade | 防弹衣 / Kevlar vest、防弹衣和头盔 / Vest and helmet、拆弹器 / Defuse kit、闪光弹 / Flashbang、高爆手雷 / HE grenade、烟雾弹 / Smoke grenade |
| 备战与现场换人 | 无费用预估 | 胜场奖金 / Win bonuses，预计整场净额 / Estimated match net，调整首发 / Edit starter，已计入 / Included，预计奖金支出 {当前} → {候选} / Estimated cost if you win the series {current} → {candidate} |
| 屏蔽 801 | 无提示 | 比赛结果邮件已屏蔽，不结算比赛收入和胜场奖金。 / Result emails are off. No match revenue or win bonuses will be paid. |
| FPS 801 | 仅总额，确定 / OK，已确定 / Confirmed | 查看第 {序号} 图 / View map {number}，确认结算 / Settle，已结算 / Settled |
| 逐图战报 | 无成长入口 | 本图成长 / Player growth，现场局间为成长与换人 / Growth & lineup，确认换人 / Confirm change，返回战报 / Back to report |
| 旧档缺少成长 | 无提示 | 本图未记录成长数据 / No growth data recorded for this map |
| BO1 / BO3 禁选中 | 跳过选图 / Skip veto，无返回入口 | 自动完成剩余禁选 / Auto-complete veto，保留进度并返回备战 / Pause veto and prepare |
| 对方行动 | 对方正在选择比赛地图（选择禁用地图）… 剩余时间 {秒数} | 对方正在选图（禁图）… 剩余 {秒数} 秒 / Opponent is picking (banning) a map… {seconds}s |
| 续选总览 | 地图 / Maps，开始比赛 / Start match | 选图进度 / Map veto，继续选图 · {已完成}/{总手数} / Resume veto · {completed}/{total}，返回确认选图 / Review veto |
| 续选地图 | 仅地图名 | 我方禁用 / Banned by us，对方禁用 / Banned by opponent，第 {序号} 图 · 战术 / Map {number} · Tactics，待定 · 战术 / Undecided · Tactics，未选用 / Unused |
| BO1 选图结束 | 地图选择结束，请开始游戏 / Maps ready. Start the game. | 确认后将锁定地图，可先备战或直接进入刀局。 / Confirm to lock the map, then prepare or start the knife round. |
| BO1 备战总览 | 地图 / Maps，开始比赛 / Start match | 已锁定地图 / Locked map，调整本图战术 / Edit map tactics，进入刀局 · {地图} / Knife round · {map} |
| BO3 选图结束 | 地图选择结束，请开始游戏 / Maps ready. Start the game. | 确认后将锁定图序，可先备战或直接进入刀局。 / Confirm to lock the map order, then prepare or start the knife round. |
| 已确认选图的总览 | 地图 / Maps，开始比赛 / Start match | 系列赛地图 / Series maps，第 {序号} 图 · {地图} 刀局 / Map {number} · {map} knife round |
| 战术页与升级费用 | 地图战术 / Map tactics，{数值}EXP | {地图} 战术 / {map} tactics，{数值} 经验 / {value} XP |
| 局间结算与历史战报 | 下一张图 {比分} / Next map {score}，结束 / Finish | 下一图备战 / Prepare next map，进入刀局 · {地图} / Knife round · {map}，历史页返回 / Back |
| 统计列 AvgDamage | 经济总计 / Total funds | 累计花费 ($) / Spent ($) |
| 刀局后首局设置 | 选择下一局战术 / Next round tactics，选择下一局起枪倾向 / Next round buy plan | 选择首局战术 / Opening tactics，选择首局经济方案 / Opening buy plan |
| 战术页确认 | 开始下一局 / Confirm | 开始首局 / Start round 1，场中安排下一局 / Set next round，结算后开始下一局 / Start next round |
| 从结算打开战术页 | 返回 / Back，自定义 / Custom 选中后禁用 | 保存并返回 / Save and return，放弃修改 / Discard changes，选中后编辑清单 / Edit plan |
| 双方经济与回合评分 | 下一局经济 / Next round funds，本局经济 / Round economy，本局总评 / Round review | 每人起始资金 / Cash per player 或人均资金与装备 / Avg. cash + gear，开局人均装备价值 / Avg. starting gear value，本局总评 / Round rating |
| 结算倒计时 | 点击任意位置可以暂定自动倒计时 / Click anywhere to pause the countdown | 点击空白处暂停倒计时 / Click the background to pause the countdown，暂停后显示倒计时已暂停 / Countdown paused，终局隐藏提示 |
| 回合 MVP 安包 | {姓名}成功引爆了炸药包！ / {name} detonated the bomb! | {姓名}成功安放了炸药包！ / {name} planted the bomb! |

12 月 17 日 21 时（211046），LegacyOpeningLeague.FpsVeto.SkipRemaining 只自动补齐剩余手数，LegacyOpeningFpsMapDraft.UpdateMessage 按秒向上取整。LegacyOpeningFpsPresentation.BindSeriesMaps 按禁选手序标注归属，图序从 1 开始，禁用与未选用行不可点。总览分母为 BO1 四手或 BO3 五手，完成后仍须确认。

待验。RunFpsPresentation 增中文按钮、英文禁用归属和续选分数，RunCityCupRegistration 增 BO3 手动选择与重载。未覆盖双语完成待确认页、倒计时、滚动和 720p / 1080p 实屏截断。

12 月 17 日 19 时（192102），LegacyFpsEquipmentDraft.TryReplace 向 from 扣费，ApplyCustomEquipment 对 to 为 −1 的订单不发装备。LegacyOpeningFpsBuyWeaponView.ShowOrders 分列付款人、已有装备原主与接收人，按实际美元差价显示。补余额不足、护甲限制、容量、分配和撤单反馈。LegacyOpeningFpsRoundTacticsView.CustomPlanCost 的未分配金额已含在总额内。道具显示名不改资源键。

待验。RunFpsPresentation 增首局连买两把 P250 → 确认 → 分配、撤单、取回原枪、再核对及英文回合间右键取消分配 → 保留费用 → 放弃修改。换边、翻页、长昵称和简英 720p / 1080p 截断待实屏。

12 月 17 日 18 时，BO1 三禁一选后，LegacyOpeningFpsMapDraft 提供确认并备战 / Confirm and prepare、确认并进入刀局 / Confirm and start knife round。TrySetFpsSeriesMaps 按赛制锁定一张图，ShowPregame 和 BindSeriesMaps 用单图措辞，刀局按钮按实际地图填名。

待验。RunFpsPresentation 增简中确认按钮与提示、英文锁图标题和战术入口、刀局按钮前缀。两种语言的完整流程、地图名与 720p / 1080p 截断待实屏。

12 月 17 日 15 时，ShowBonusPreview 与 BuildDevelopment 按 ProjectFpsBonuses 合并已出场和下一图首发。FormatMoney 按货币设置转换合同金额，支出预估用正数，净额按胜、负排列。ShowFpsBonuses 显示账单扣款及首次出场图序。SetMatchMailConfirmState 仅在 FPS 比赛结果邮件附带账单时显示结算按钮。屏蔽邮件后仍可查合同。

待验。RunFpsPresentation 增 BO1 指针与英文屏蔽提示，RunCityCupRegistration 增 1–1 重开改选、局间报价与 801 双语跳图。十人长昵称、多币种负净额、滚动与中英 720p / 1080p 截断待实屏。

12 月 17 日 10 时，LegacyOpeningFpsPresentation.BuildDevelopment 从所选图 Development 读取体力 / Stamina、经验 / XP，顺序为赛前 → 赛后，经验保留两位小数。下一图按原首发 → 候选展示同位置五项能力，CreateFpsStarter 已计入非擅长 −10% / Off-role −10%。首发互换分别提示两人位置，替补上场时原首发回到替补 / Bench。LegacyOpeningHomeView.Fps 仅在现场还有下一图时允许确认。

待验。RunCityCupRegistration 增简中成长数值、替补换人、英文候选预览与无记录提示，RunFpsPresentation 增 BO1、801 回看。英文实战确认、长昵称、双向非擅长和 720p / 1080p 页脚与五项能力截断未覆盖，需双语实屏。

12 月 17 日 05 时，LegacyOpeningFpsMapDraft 确认并备战或直接进入刀局均锁图。LegacyOpeningFpsPresentation 按 GetFpsSeriesMaps 顺序标注下一图、预先调整和条件决胜图。分图按钮显示图号、地图、当图回合比分和 ArchivedGame.ScoreAfterGame 截至该图的大比分，均为我方在前。缺统计时明确提示。AvgDamage 绑定 TotalSpend，单位为局内美元。LegacyOpeningFpsTacticManagerView 按所选地图显示经验和升级费用。

待验。LegacyLeaguePreviewValidation.RunCityCupRegistration 增中文 BO3 确认、分图回看和 1–1 重开，以及英文 2–0 战报及金额列断言。英文备战、801 入口、长图名、禁用态、720p / 1080p 两种语言的按钮及费用截断未覆盖，需实屏。

12 月 17 日，LegacyFpsMatchSimulation 从胜队选出安包者时设置 BombPlanted，胜因另取 Reason，安包后也能以全歼获胜。LegacyOpeningFpsRoundReviewView 据此改动，保留姓名顺序。新增「回合记录 / Round history」「沿用战术 / Reuse tactic」与分页、阵营限制、逐回合胜因、核对进度和跳转提示。LegacyOpeningFpsSpectatorView 按双方开赛顺序显示比分和人均装备价值（$），现场沿用仅更换我方战术，录像点行暂停在开局。

待验。12 月 16 日 23 时批次编译中断，未覆盖本条。RunFpsPresentation 新增中文现场操作、英文赛后翻页定位和中文 801 录像断言。另测 LegacyOpeningFpsTacticProgressValidation.Run 换边限制。安包后全歼、加时、核对失败、双语长队名和按钮截断仍需实屏确认。

LegacyOpeningFpsRoundTacticsView 按 openingRound 和 fromReview 区分动作，钢枪、长枪与预估栏统一为钢枪局 / Force buy、长枪局 / Full buy。普通经济比较取资金加装备的人均值，首局和重置时为每人 $800。LegacyOpeningFpsRoundReviewView 读取 FirstStartingEquipment 和 SecondStartingEquipment，均为开局装备总值除以五。清单花费按五个付款人的预算减余额求和。恢复自动 / Restore auto 释放战术与经济两项手动选择，放弃修改只撤回当前编辑。

待验。LegacyLeaguePreviewValidation.RunFpsPresentation 从刀局勾选首局设置至场中暂停、结算、清单重编、赛后读档录像，含简英切换。另测 LegacyOpeningFpsTacticProgressValidation.Run 的换边预算。未覆盖加时保留阵营、终局、失败提示、所有英文标题及 720p / 1080p 长战术名、按钮和评分列实屏。

20261218-012649 待验。LegacyOpeningFpsCupView.BindRecords 读取 GetFpsGames 和 GetFpsSeriesScore。RunCityCupRegistration → ValidateFpsMapBreak 增补读档后 1–1、首图录像入口和返回决胜图。未覆盖英文战报行、长队名及双分辨率滚动。

### L007 · 球探搜寻、自由签约与挂牌选手往返 · 2026-12-26

**20261226-220000 · 考察任务直达资料，待验**

原仅定位进行中选手 → 直开资料，复用「关注 / Follow」「取消关注 / Unfollow」。原需进报价页查费用 → 「挂牌或未挂牌 · 转会费 {金额} + {积分} 杯赛积分 / Listed or Unlisted · Transfer fee {amount} + {points} cup point(s)」。LegacyOpeningScoutingView.InvestigationPrice 按 Direct 二选一，FeeFor 取当日费用，FormatMoney 随币种，CupPointsFor 为 1 时用单数。原「该选手暂无转会报价。 / No transfer offer available.」→ UnavailableReason 按闭窗、退役、其他级别挂牌或无报价说明。待 Transfers 核球探及分析师任务、闭窗、次日重开与简英双分辨率。

**20261226-125000 · 补强后换人，待验**

 当前首发 / Current starters → 首发 · 点击查合同或换位 / Starters · Contracts and positions。无入口 → 合同与阵容 / Contracts and lineup、返回补强 / Back to search。ShowSquadLineup 调 ShowSwaps，换人不改变合同，也不收取费用。 / Lineup changes are free and keep existing contracts. 待 Transfers 与简英双分辨率。

**20261226-120000 · 本队续约排序，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 合同续约 → 名单 | 仅筛选 | 默认 / Default、昵称 / Name、年龄 / Age、主位置 / Main role、到期日 / Expiry、国家/地区 / Nation、风格数 / Styles、能力 / Rating、身价 / Value、关注 / Followed。按列显示对应值，身价用货币，能力保留一位小数。 |
| 当前合同到期 | {日期} 到期 / {date} expiry | {日期} 到期 / Ends {date} |

原 UITransferMarket.SortResult 支持本队成员。续约页用当前合同到期日替代相同的俱乐部列。LegacyOpeningContractMarketView.SquadResults、SquadSortDetail 和 RefreshCandidates 区分主位置和实际阵容、身价和签字费，按 ContractAt 与 FormatDate 显示在履行合同，英文动词在日期前。Transfers → ValidateSquadSorting、ValidateRenewalLineup 待跑，待两项目简英 720p / 1080p 查长名、箭头、日期、金额与返回。

**20261226-111000 · 球探任务行，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 球探 → 对手或自由选手考察 | {n} 天 / {n} days 或仅日期 | 剩余 {n} 天 / 1 day left 或 {n} days left，自由选手保留按设置格式化的预计日期。新增取消考察 / Cancel |
| 球探 → 取消当前考察或逐行取消 | 直接取消，无确认 | 取消考察 · {分析师} / Cancel investigation · {analyst}，正文点名选手并提示损失本次进度。继续考察 / Keep investigating 或取消考察 / Cancel investigation。沿用已取消对 {姓名} 的考察，空出 1 个名额。/ Investigation of {name} cancelled. One slot freed. |

按 UIStaffObserverInvestigateItem.CancelInvestigate 与 LegacyOpeningScouting.Cancel，仅确认才移除本次任务，保留旧报告。Transfers 的 ValidateScoutedTransfer、ValidateDeskCancellation 已补断言，未运行。待两项目简英 720p / 1080p 实屏核长姓名、日期、按钮及并行搜寻提示。

**20261226-102000 · 本队续约，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 本队续约 | 仅翻页，三类市场共享 | 筛选本队（{人数}） / Filter squad ({count})、只看关注 / Followed only、显示全部 / Show all。市场与本队共享条件，本队按当前身价及所选币种。 |
| 合同与空结果 | Contract Is not Free agent，无移除反馈 | Free agent / Not a free agent。无人匹配提示显示全部 / Show all。移除已接受报价者提示续约确认已取消，未扣费 / Renewal confirmation cancelled. No fee charged. |

依据 MatchesSquadFilters、ApplySquadSearch，保留合同键与否定。Transfers → ValidateSquadFilters、ValidateRenewalLineup 和简英双分辨率待验。

**20261221-101526 · 转会条件查自由选手，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 挂牌、未挂牌 → 合同状态 → 自由选手 | 搜索选手 / Search players 只查在约报价，空结果仍提示选择挂牌选手 | 仅自由选手时转到自由市场。混合条件另有「搜索自由选手 / Find free agents」「查已关注的自由选手 / Find followed free agents」。原页说明「筛选已限定为自由选手。请前往自由市场查看，或重置条件后查找在约选手。 / Only free agents match the contract filter. Go to Free agents or reset filters to find players under contract.」 |
| 自由市场 → 筛选、只看关注 | 仅比较页能看关注，球探推荐切回「显示全部 / Show all」 | 筛选 {人数} 人 / Filters ({count})、已关注 {人数} / Followed ({count})、只看关注 / Followed only、退出筛选 / Turn off filters、套用条件 / Apply rules。另有条件或补位限制时改为「不限来源 / All sources」。三类市场共用条件。自由选手不属于任何联赛。 / All three markets share these rules. Free agents have no league. |
| 取消关注、切换条件 | 暂无可签约选手 / No players available。比较页在当前名单也提示返回当前名单 | 没有符合条件的自由选手。请调整条件或退出筛选。 / No free agents match. Edit the rules or turn off filters. 比较页当前名单空时请关闭比较并调整筛选。若已有报价或预选失效，显示「原选手已不在名单中，报价和首发预选已取消，未扣费。 / Player no longer on the list. Offer and lineup plan cleared. No fee charged.」 |

依据 UITransferMarket.ShowSearchResualt、GetLeagueFilter、GetContractStatusFilter 和 LegacyOpeningContractMarket.MatchesFreeAgentFilters、FreeMarketView.RefreshFilteredOffers。身价未完全考察按 0，筛选不改变签字费或杯赛积分。Transfers → ValidateFreeAgentFilters、ValidatePlannedSigning 待跑，覆盖部分按钮、切语言与重开。简英 720p / 1080p 待核按钮宽度、长提示、费用与空名单。

**20261221-060001 · 跨联赛未挂牌选手，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 自由市场 → 第五签 → 筛选 | 本联赛未挂牌 / Unlisted rivals，本联赛未挂牌筛选 / Filter unlisted rivals | 未挂牌转会 / Unlisted players，未挂牌转会筛选 / Filter unlisted players。标题保留截止日，列表附联赛简称。提示可按联赛查首发与替补，基础转会费为身价的 20%，另需杯赛积分。 |
| 筛选条 → 条件或选手能力 | 清空 / Clear，应用 / Apply | 重置条件 / Reset filters，搜索选手 / Search players。接回条件 / Conditions、选手能力 / Player abilities，选联赛时另显完整名称。关窗时球探页仍只定位本联赛关注选手。 |
| 资料、预选 → 原合同与费用 | 俱乐部未达到对方联赛要求。 / League requirements not met. 原称 Division 2、Division 1 | 未达到转会要求，须在{级别}。未扣费。 / Your club must be in the {tier}. No charge. 乙级联赛或以上 / Challenger League or higher、甲级联赛或以上 / Major League or higher、超级联赛 / Super League。未满足仍能考察，补强入口按主位置与联赛要求列人。 |
| 分析师任务 → 旧报告 | 暂无转会报价。可直接洽谈本联赛未挂牌选手。 / No offer available. Direct approaches are limited to your league. | 按现队和当前联赛显示挂牌或未挂牌及日期。无报价区分关窗、退役、其他级别挂牌和暂无报价。例「该选手已在其他级别挂牌，当前无法报价。 / Listed in a different tier. You cannot make an offer.」 |

依据 UITransferMarket.Show、GetLeagueFilter、UIContractTransfer、CfgTeamMemberClaim 10001–10003 与 LegacyMobaEnglish 联赛名。LegacyOpeningContractMarket 按当前注册核级别，ContractMarketView.Filters 存 ID，FreeMarketView 查现队。Transfers → ValidateCrossDivisionApproach、ValidateVisitingBuyerReport 待跑。待简英 720p / 1080p 查下拉项、长队名、日期、金额与拒绝提示，另查关窗及退役提示。

**20261221-041429 · 关注选手的定位与报价，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 球探 → 本联赛选手 | 只能逐队选人 | 沿用「关注 / Follow」「取消关注 / Unfollow」。按当季对手计数显示「本联赛暂无关注 / No followed rivals in this league」「定位关注选手 / Find followed rival」「下一位关注选手（{人数}） / Next followed rival ({count})」。 |
| 挂牌或未挂牌 → 关注 | 只看关注 / Followed only，仅当前页签 | 已关注选手 / Followed players。标题「已关注的在约选手 · {日期} 截止 / Followed players under contract · Closes {date}」。行尾区分「挂牌 / Listed」「未挂牌 / Unlisted」。清除关注筛选 / Clear follow filter 返回选手来源。 |
| 筛选、关窗与失效 | 挂牌转会筛选 / Filter listed players，或本联赛未挂牌筛选 / Filter unlisted rivals。返回列表清空选择，失效仅提示不在挂牌名单 | 筛选已关注的在约选手 / Filter followed players under contract。返回被排除时「当前筛选条件已排除这名选手。请调整筛选后再选择。 / Your filters exclude this player. Adjust the filters to find them.」关窗提示可在球探页定位。挂牌失效「该选手已不在挂牌名单中，未扣费。 / This player is no longer listed. No charge.」 |

原 UITransferMarket.ShowSearchResualt 按 follow 筛选，UITransferMarketResultItem.OnClickTransfer 区分自由签约和带合同交易。ScoutingView.FollowedRivals 只计当前联赛对手。ContractMarketView.MarketOffers 合并当日两类在约报价，沿用 FormatDate、原币种与杯赛积分，窗外不显示截止日期。自由选手仍从自由市场比较页查看。Transfers → ValidateFollowedOffers、ValidateDirectTransfer、ValidateScoutedTransfer、ValidatePromotedScouting 已补断言，未运行。未覆盖同一选手自然变更挂牌状态、失效提示实点及简英 720p / 1080p 长名与日期。

**20261221-020924 · 换季选人与查报告，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 经理 → 球探 → 选队或查看报告 | 仅有联赛俱乐部 / League clubs，报告未注明联赛 | 主窗显示当季联赛名，资料显示 {联赛} · {俱乐部} / {league} · {club}。对手未确定时显示「本赛季对手尚未确定。 / This season's opponents are not yet confirmed.」 |
| 球探 → 查看转会报价 | 窗内空白，窗外「当前处于转会窗外。 / The transfer window is closed.」 | 转会截止 {日期} / Window closes {date}。转会窗口已关闭，仍可考察。 / Window closed. Scouting is still available. |
| 即将退役或任务变化 | 退役者仍可点报价，派单失败无反馈 | 选手即将退役，无法转会。 / Retiring soon. Transfer unavailable. 资料禁用键「暂无转会报价 / No transfer offer available」。考察任务已变化，请重新选择。 / Scouting tasks have changed. Select again. |

原 UITransferMarket.GetLeagueFilter 取当前联赛。LegacyOpeningScoutingView 按 OpponentsOn、LeagueOption.DisplayName 和 IsAiPendingRetirement 刷新，WindowCloses 取包含当日在内的最后一天，FormatDate 沿用日期偏好。考察不收费，关窗只限制交易。Transfers → ValidatePromotedScouting 已加两项目升档、简英切换、关窗派单和重开断言，未运行。降级、待退役、空名单、不同日期顺序与简英 720p / 1080p 待验。

**20261221-000001 · 签约前考察与关系预览，已改待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 球探 → 联赛选手 | 只能选行、直接派单或查报价 | 查看选手资料 / Player profile → 考察资料 / Scouting profile。安排考察 / Investigate、管理考察 / Manage investigation、已完全了解 / Fully scouted。查看转会报价 / Review transfer offer，关窗时为转会窗口已关闭 / Transfer window closed。 |
| 分析师卡 | 仅标当前目标「考察中 / Investigating」 | 当前经办人仍显示考察中 / Investigating，其他满三项者显示名额已满 / Full。 |
| 球探、挂牌、未挂牌、自由选手和报告资料 | 缺原 BtnView | 查看关系需了解 50%（现 {n}%） / Relationships require 50% ({n}% known) → 查看关系 · 了解 {n}% / Relationships · {n}% known。 |
| 签约前关系预览 / Team relationships before signing | 无 | 候选人 / Candidate、本队选手 / Club player。点击头像切换中心，查看其他人对该选手的关系。关闭后返回资料。 / Select a portrait to see how others relate to that player. Close to return to the profile. |

原 EMTeamMember.Knowledge 与 UITeamMemberInvestigate.Show 按能力、潜力平均值判定。LegacyOpeningScouting.Report 用未取整值解锁，显示截至整数。LegacyOpeningTeamRelations.CandidateDistance 沿用队友指向中心的档位，复用 RelationName。不显示未完全了解候选人的双星条。RunListedTransferFilters 的 ValidateScoutedTransfer、ValidateCandidateRelations、ValidateProspectInvestigation 和 ValidatePlannedSigning 待验。另查关窗、满三项、长昵称与简英双分辨率。

20261220-201534 · 待验。球探或分析师报告「查看挂牌报价 / Check listing」→「查看转会报价 / Review transfer offer」。本联赛在约选手「当前未挂牌 / Not listed」→「未挂牌 · 可直接洽谈至 {日期} / Unlisted · Approach by {date}」。无报价与关窗分别提示。考察页补「未挂牌也可直接洽谈。报价可能变化，转入本队后考察结束。 / You can approach this unlisted player. The fee may change. Signing ends scouting.」失效时考察按钮「该选手已不在挂牌名单中 / No longer listed」→「已无法考察 / Unavailable」。LegacyOpeningScoutingView.CheckListing 与 FreeMarketView.OpenTaskPlayer 按 FindOffer 查现俱乐部及选手，ScoutSearchView.RivalNotice 保留跨关窗提示，截止日用 FormatDate。Transfers → ValidateScoutedTransfer、ValidateDirectTransfer、ValidateMarketSearchCancellation 待跑。日期顺序、跨赛季、长名及简英双分辨率待实屏。

20261220-180003 · 待验。挂牌 → 外区选手原「仅可考察本联赛对手 / League rivals only」→「查看资料与考察 / Profile and scouting」，已撤牌显示「该选手已不在挂牌名单中 / No longer listed」。选择分析师新增「考察对象 · 点击选手查看资料 / Investigation target · Click the player to view profile」。报告显示当前俱乐部及「已挂牌 · 窗口截止 {日期} / Listed · Window closes {date}」或「当前未挂牌 / Not listed」。原版 UITeamMemberInvestigate 和 EMStaffObserver 按选手 ID 派单。LegacyOpeningScoutSearchView.RivalNotice 按预计完成日严格晚于 WindowCloses 提示「窗口于 {日期} 截止，报告将在关窗后完成。/ The window closes on {date}, before the report is due.」，否则说明其他俱乐部仍可买入、价格可能变化及签入即结束考察。沿用 FormatDate、无考察费、剩余天数单复数和原合同费用。Transfers → ValidateScoutedTransfer、ValidateVisitingListing 待跑。关窗日边界、五名分析师、长名和返回待简英 720p / 1080p 实屏。

20261220-151239 · 待验。队内关系或合同 → 按要求补强 → 挂牌转会 → 资料 → 核对合同与费用 → 返回。「返回续约 / Back to renewal」→「返回合同 / Back to contract」或「队内关系 / Relationships」。「暂无达标自由选手。可通过球探搜寻更多人选。 / No matching free agents. Scout for more players.」→ 按转会窗提示查看挂牌或派球探搜寻。新增「星级未确认，转会后可能仍未达标。 / Rating unconfirmed. This signing may fall short.」及成交后达标或仍缺人反馈。LegacyOpeningFreeMarketView.ResumeSquadSearch 和 LegacyOpeningContractMarketView.SortedListings 按来路、主位置及球探了解程度显示，未套用普通筛选。Transfers → ValidateSquadListings、ValidateRenewalSearch 待跑，资料、闭窗、选中态、返回与截断待简英 720p / 1080p。

20261220-132636 · 待验。队内关系或续约 → 阵容要求 → 下次再谈。「选手维持不满情绪，继续搁置可能使不满转为愤怒。 / The player is still unhappy. Further delays may lead to anger.」→「选手仍对阵容不满。可在队内关系中再谈，逾期会转为愤怒。 / The player is still unhappy with the squad. Talk again in Team relationships before the deadline to avoid anger.」按原 UITeamRelation 互动行和 LegacyOpeningTeamRelations.ExpireConcerns，延后不重置剩余天数。明细复用 DescribeTeammateClaim 的人数、位置和星级或 CupTarget 的杯赛下限。Transfers → ValidateRenewalConcerns 补 4.5 星和期限，另备 ValidateTeammateRequests。未运行，杯赛层级、长位置、简英 720p / 1080p 待实屏。

20261220-112704 · 待验。挂牌出售警告和续约对话共用 LegacyTitleGameSettings.TeammateRequirement。「队内拥有{人数}名{星级}星{位置}选手 / Required squad members at {position} with {stars} stars: {count}」→「队内至少有{人数}名评级不低于{星级}星的{位置}选手 / At least {count} player(s) at {position} rated {stars} stars or higher」。按 LegacyOpeningContractMarket.ClaimAchieved、Qualifies 的主位置、人数与评级下限，英文按人数切换单复数。ValidateRenewalConcerns 经过阵容对话，未覆盖挂牌警告、长位置和双语双分辨率排版。

20261220-100136 · 待验。300 搜寻信及报告名单「可签约 / Available」→「可报价 / Open to offers」，单列「机会用完 {人数} / No offers left: {count}」。LegacyOpeningMailbox.Social.ScoutReportBody 按仍有效且有机会的人数统计，耗尽者仍可比较，不计入已签或过期。比较资料「套用档位 / Use settings」→ 耗尽时「查看条款 / Review terms」，无法预选首发。Transfers → ValidateScoutOfferRefusal 待跑，邮件四项计数、长日期与按钮待简英双分辨率实屏。

20261219-201756，L007 续，待验。球探指定挂牌 → 原先仅返回市场或转会历史 → 接回自由市场 / Free agents、分析师任务 / Analyst tasks、挂牌转会 / Listed players、转会历史 / Transfer history。按 UITransfer.Awake 页签顺序及 LegacyOpeningContractMarketView 的实际操作，第三签从单人报价回到已保存筛选，关闭回原来源。Transfers → ValidatePlannedTransfer 待跑，双语选中条、返回与长标签待实屏。

20261219-130542，L007 新增待验。300 邮件 → 查看候选，原「已过期 / Expired」→「已过期 · 最后签约日 {日期} / Expired · Last day to sign {date}」，按 Candidate.AvailableOn 排他的 Expires 前一天及当前日期格式显示。原无入口 →「再次搜寻自由选手 / Scout free agents again」，进行中显示分析师及「管理搜寻 · 预计 {日期} / Manage search · Due {date}」，取 Start + SeekDays。无人时「暂无分析师 · 查看详情 / No analyst · Details」→「请先聘用分析师。 / Hire an analyst first.」依据 UITransferObserver.SeekPlayer。LegacyOpeningFreeMarketView，ValidateScoutMailSigning 待跑，双语 720p / 1080p 长名日期、无人提示待实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 分析师任务 → 考察资料 → 选择分析师 | 无入口，弹窗仅写考察挂牌选手 / Investigate listed player | 考察其他俱乐部选手 / Investigate rival player，管理考察 / Manage investigation，再次考察 / Investigate again，已完全了解 / Fully scouted。已安排再次考察 {姓名}，预计 {日期} 完成。/ Investigating {name} again. Due {date}. 已安排考察，但 {姓名} 将在报告出具前离市。/ Investigation started, but {name} will leave before the report is available. |
| 挂牌筛选 → 国籍 → 地区 → 资料与报价 | 只能选国家，原版指定地区仍写不等于 / Is not | 全部地区 / All regions，国籍与地区为 {国家} · {地区} / Nation and region: {nation} · {region}，排除异国同名地区 / Exclude elsewhere，提示只排除其他国家中来自同名地区的选手。/ Excludes only players from a region with the same name in another country. |
| 分析师任务 → 点选手 → 关注或查报价 | 姓名只有文字，无操作 | 考察资料 / Scouting profile，已关注 {姓名}。/ Now following {name}.，已取消关注 {姓名}。/ Unfollowed {name}.，查看合同报价 / Review contract offer，查看挂牌报价 / Check listing。转会窗口已关闭。/ The transfer window is closed.，该选手当前未挂牌。/ This player is not listed. |
| 自由市场 → 分析师任务 → 进行中考察 | 仅预计 {日期} / Due {date} | 预计 {日期} · 剩余 {天数} 天 / Due {date} · 1 day left 或 {n} days left。取消考察 / Cancel → 继续考察 / Keep investigating 或取消考察 / Cancel investigation。已取消对 {姓名} 的考察，空出 1 个名额。/ Investigation of {name} cancelled. One slot freed. |
| 挂牌资料 → 对手 | 仅报价页「前往球探考察」/ Open scouting，外区曾限制为 League rivals only | 安排考察 / Investigate，管理考察 / Manage investigation，考察其他俱乐部选手 / Investigate rival player。外区入口及关窗提示见 20261220-180003。 |
| 自由市场 → 替补 | 无逐人合同入口 | 合同 / Contract |
| 满员报价 | 提交报价 / Make offer 或签字费不足 / Insufficient funds，队伍已达 10 人，仍可查看球员。/ All ten slots are full. You can still browse players. | 队伍已满（10 人）/ Squad full (10/10)，队伍已达 10 人。挂牌不会立即腾出名额，需等选手离队后再签约。/ Squad full. Listing a player does not free a slot until they leave. |
| 自由市场 → 比较选手 → 资料 | 无身价列和资料身价 | 身价 / Value，身价未知 / Unknown，资料显示身价 {金额} / Value {amount} 或身价未知 / Value unknown |
| 挂牌市场表头 | 无排序入口 | 默认 / Default、昵称 / Name、年龄 / Age、位置 / Role、俱乐部 / Club、国家/地区 / Nation、风格数 / Styles、能力 / Ability、身价 / Value、关注 / Followed。身价未知 / Value unknown，能力了解 {百分比} / Ability known: {percent} |
| 自由市场退出 | 返回考察 / Scouting | 返回 / Back |
| 自由市场 → 选分析师 | 无 | 搜寻自由选手 / Scout free agents → 选择分析师 / Choose an analyst。搜寻用时 {天数} 天 · 无搜寻费 · 预计完成 {日期} / {days} days · No search fee · Due {date}，单日用 1 day |
| 球探 → 进行中的搜寻 | 取消搜寻 / Stop search，立即中止 | 管理搜寻 / Manage search → 停止搜寻 / Stop search。确认会丢失本次进度，可选继续搜寻 / Keep searching。市场显示管理搜寻 · {数量} 项 · 最早 {日期} / Manage searches ({count}) · Next due {date} |
| 两项目挂牌及自由候选行 | 无关注操作 | 关注 / Follow、取消关注 / Unfollow。报价失效时提示该选手已不在挂牌名单中。 / This player is no longer listed. 或该选手已不可签约。 / This player is no longer available. |
| 挂牌 → 关注筛选 | 无 | 只看关注 / Followed only → 清除关注筛选 / Clear follow filter。无结果时提示清除关注筛选或调整其他条件 |
| 自由市场 → 排序 | 仅默认顺序 | 按关注排序 / Sort by follow status → 已关注在前 / Followed first → 已关注在后 / Followed last → 默认顺序 |
| 自由市场或 300 邮件 → 比较选手 / Compare players | 无并排报价 | 当前名单 / Current list、只看关注 / Followed only、签字费可付 / Affordable fee。月薪 / Monthly pay 与签字费 / Signing fee 分列，余额不足显示还差 {金额} / Short {amount} |
| 比较名单 → 选择候选 | 无 | 返回合同 / Back to offer 或套用档位 / Use settings。已有预选时提示金额已重算，已取消原首发预选。请核对后报价。 / Amounts recalculated. Starting slot cleared. Review and submit a new offer. |
| 比较名单 → 点击行 | 点击选手查看合同 / Click a player to review terms | 点击选手对比首发 / Click a player to compare with starters。选手资料 / Player profile，报价月薪 / Monthly offer、签字费 / Signing fee、现月薪 / Current monthly pay、报价月薪差额 / Offer difference |
| 资料 → 位置页签 | 无 | 预选此位置并查看合同 / Plan this slot and review offer。已预选首发位置，未扣费。请核对金额并提交报价。 / Starting slot selected. No fee charged. Review the amounts and submit an offer. 缺员显示签约后自动补入首发 / On signing, fills the vacancy at，满员、阵容锁定或已变更提示不可预选 |
| 挂牌名单 → 点选手或报价 → 资料与对比 | 返回报价 / Back to quote | 资料与对比 / View & compare → 预选此位置并查看报价 / Plan this slot and review quote 或查看报价 / View quote。能力待考察 / Rating unknown。月薪、合同到期、转会费和杯赛积分 / Monthly pay, Expires, Transfer fee, 1 cup point 或 {n} cup points |
| 挂牌 → 查看选手 | 无考察入口、无身价提示 | 前往球探考察 / Open scouting，身价完全了解后可见 / Market value: Requires full knowledge |
| 球探 → 选手 → 当期报价 | 只能重新浏览市场 | 查看挂牌报价 / Check listing，球探选定 · 未套用筛选 / Scouted player · Filters not applied |
| 挂牌成交 → 替补 | 仅提示加入替补 | 为 {姓名} 指定首发位置 / Pick a starting slot for {name} |
| 挂牌报价 → 满五名首发 | 仅加入替补 / Joins the bench | 预选首发位置 / Pick starting slot → {新援} → {位置} · {原首发} 转替补 / {signing} → {role} · {starter} to bench。可更改去向 / Change placement 或返回，不更改选择 / Back without changes |
| 已预选 → 确认带合同转会 / Confirm transfer | 成交后才可指定位置 | 确认转会并首发 / Sign and start。阵容或合同已变，未扣费。请重新选择去向。 / Lineup or contract changed. No charge. Choose a placement again. |
| 自由市场、球探邮件 → 满五名首发 | 确认签约 / Sign player，付款后再换人 | 预选首发位置 / Pick starting slot → 首发 · {位置} · {原首发} 转替补 / Starts at {role} · {starter} to bench → 签约并首发 / Sign and start。可更改去向 / Change placement 或加入替补 / Join the bench |
| 自由签约 → 预选失效 | 无 | 阵容已变化，已取消预选，未扣费。请重新选择去向并提交报价。 / Lineup changed. Placement cleared. No fee charged. Check placement and resubmit the offer. |
| 挂牌补签 → 返回 | 返回挂牌，安排递补 · {姓名} / Back to listing · {name} | 返回查看挂牌 · {姓名} / Back to listing · {name} |
| 搜寻完成邮件 300 | 自由市场已加入以下候选人 / New free agents | 搜寻完成于 {日期} / Search completed on {date}，可签约、已签约、已过期 / Available, Signed, Expired 分项计数，查看候选 / View candidates |
| 自由市场 → 搜寻结果 | 全部混排，无期限 | 球探推荐 / Scouted only、显示全部 / Show all、签约截止 {日期} / Sign by {date} |
| 本批名单 → 过往候选 | 无 | 查看合同 / View contract、签约后已离队 / Signed, then left、已过期 / Expired、返回邮箱 / Back to mail |
| 报价禁用 | 选禁中缺少原因 | 选禁已开始，暂时无法签约。 / Signing is unavailable during the draft. |
| 自由市场 → 名单 | 仅列替补 | 看首发 / Starters、看替补 / Bench，无替补时直接显示首发 |
| 缺员时自由签约或挂牌买入 | 补入首发 / Fills a starting slot | 补入首发 · {位置} / Starts at {role}，挂牌补位后可点查看合同与阵容 / Contract and lineup |
| 出售选手 → 四档价格 | 选手挂牌后,有兴趣的俱乐部会主动和你协商转会. / Interested clubs can contact you once the player is listed. | 确定买家次日自动转会，确认成交邮件后收款。 / Automatic transfer the day after a winning bid. Collect via mail. |
| 撤牌确认 | 取消 / Withdraw listing，未提示会取消成交 | 撤销挂牌 / Withdraw listing，已有买家时提示「撤销 {姓名} 的挂牌并取消 {金额} 的交易？」/ Withdraw {name} and cancel the {amount} sale? |
| 合同续约 → 本队挂牌 | 仅已挂牌 / Listed | 待交割 / Sale pending，按当前档显示买家、交割日期、未到账金额、预计首发、缺员、换人及失败原因。去市场补强 / Find cover → 只看擅长位置 / Filter by role → 返回挂牌，安排递补 / Back to listing |
| 补签 → 报价 | 仅签字费与余额 | 拟补位 {位置} · 与待售选手月薪差额 {差额} / Cover at {role} · Monthly pay vs. listed player: {difference} |
| 成交邮件 | Listed players sold，单人也写「他们」，确认 / Confirm | 单人 Listed player sold、祝这名选手在新战队一切顺利，多人保留复数。确认收款 / Collect fee → 已入账 / Credited on，去签约补位 / Find replacements |

20261219-111116，L007 新增待验。OpenTaskPlayer 可打开未挂牌对手，ScoutSearchView 按对象改标题。再次考察占新名额，与取消确认中的继续考察区分。按 Duration 和 Expires 提示预计日期或离市风险。RunListedTransferFilters 补英文任务与重载断言，未运行。待两项目简英 720p / 1080p 核对长名、日期和离市提示。

20261219-100002，L007 新增待验。LegacyOpeningContractMarket.MatchesCondition 沿用 UITransferMarket.GetNationalityFilter 的地区否定分支，保留本国，排除他国同名地区。原意待核，未自行改成地区取反。ContractMarketView.Filters 切国家重置，地名保留原配置专名。RunListedTransferFilters 补两项目条件、资料、报价、跨日换语言恢复与取消断言，未运行。待简英双分辨率查长地名和排除提示。

20261219-060823，L007 新增待验。LegacyOpeningFreeMarketView.OpenTaskPlayer 按 Prospect 区分自由合同和对手挂牌，查看不扣费，窗口关闭、未挂牌与不可签约分别提示。待 RunListedTransferFilters 及简英 720p / 1080p 核对姓名、能力和潜力了解百分比、关注状态、返回和失败反馈。

20261219-030554，L007 新增待验。LegacyOpeningFreeMarketView 按 TasksFor 剩余日计算日期，ConfirmStop 提示仅丢失本次进度，任务变化时提示「任务已变化，请重新选择。/ Tasks have changed. Select again.」。待 Transfers 的 ValidateMarketSearchCancellation、ValidateScoutMailSigning 及双语双分辨率核对三行、长名、最后一天与失效反馈。

20261219-000002，L007 待验。LegacyOpeningContractMarketView.OpenCandidate 允许首次从名单进入资料，CloseListedProfile 显示报价且不付款。RunListedTransferFilters 补英文按钮及简英往返断言，230001 编译中断，未覆盖本次文案或布局。

20261218-210651，L007 新增部分待验。对照 UITeamMemberInvestigate.InvestigatePlayer，LegacyOpeningContractMarketView 和 LegacyOpeningScoutSearchView 直接派分析师，按 OnTransferred 提示入队终止，挂牌考察无费用且不套用自由选手签约截止。待两项目挂牌资料 → 取消确认 → 重派 → 跨日重开，核日期、禁用态和简英双分辨率。

20261218-191211，L007 新增部分待验。LegacyOpeningFreeMarketView.RefreshRoster 按替补本人查合同，Refresh 依据 Recruitment.IsFull 优先提示名额限制，避免回执覆盖原因。待两项目球探或市场 → 替补合同 → 调整阵容 → 返回，以及满员报价、实际离队后重报与简英双分辨率。

20261218-180002，L007 新增部分待验。原 UITransferFreeMarket.ShowSearchResualt、SortResult 按了解度公开身价。LegacyOpeningFreeMarketView.Comparison 的 KnownValue 取完全了解时的 Terms.PlayerValue，沿用当前货币，未公开按零排序，不计入签字费。待两项目自由市场及球探邮件对比、资料、考察重载与简英双分辨率金额实屏。

20261218-160530，L007 新增部分待验。原 UITransferMarket.SortResult 的 potential 经 PotentialCompareAscending 比较当前综合能力，LegacyOpeningContractMarketView.SortedListings 按当前能力了解度区分未知，行内百分比标明了解度。身价沿用 ListedPlayerValue，未完全了解不显示数值。挂牌 → 点表头 → 预选 → 关注重排。ValidatePlannedTransfer 已补，待核双语长名、方向、百分比、货币与积分在 720p / 1080p 的可读性。

20261218-141714，L007 新增部分待验。LegacyOpeningContractMarketView.OpenListedProfile 沿用挂牌合同和球探了解度，预选不扣费，原首发只在确认后转替补。阵容变化提示未更改去向、未扣费。经球探或挂牌报价进入，待 ValidatePlannedTransfer、ValidateVacantMarketSlot 和简英 720p / 1080p 长姓名、属性、日期、积分及返回实屏。

20261218-031517，待验。LegacyOpeningScoutSearchView 按 TrySeek、GenerateSeekResults 和 AdvanceSeek 区分无搜寻费与签字费，当前能力和潜力加成按分析师前两项能力各除以 200，日期沿用 FormatDate。StaysEmployed 判断按现有任期无法完成时提示将中止。停搜依原 UIStaffObserverSeek.CancelSeek 二次确认。Transfers 的 ValidateMarketSearchCancellation、ValidateScoutMailSigning 已补简英时长、费用、按钮和日期一致性断言，未跑。待两项目核无分析师、续约、跨日及双分辨率长名与日期。

20261218-070003 待验。原 UITransferFreeMarket.OnClickMemberItem 打开 TeamMember。LegacyOpeningFreeMarketView.OpenCandidateProfile 分离查看和切换报价。月薪差额为 Quote 月薪减 SalaryOn，原首发转替补仍领薪。搜寻截止日沿用 Expires 前一天，日期按设置，FPS 非擅长沿用 −10%，MOBA 仅提示非主位置。Transfers → ValidateFreeAgentComparison、ValidateVacantMarketSlot、ValidateScoutMailSigning、ValidatePlannedSigning 待跑。简英 720p / 1080p 待查五位置、长名、负差额、缺额、截止日、锁定与返回。

20261218-020002，待验。原 UITransferFreeMarket.SortResult 有昵称、年龄、位置、国家和关注排序。比较页新增同档位费用，LegacyOpeningFreeMarketView.RefreshComparison、AddComparisonRow 按 Recruitment.Quote、CanAfford 与 FormatMoney 展示。档位相同不代表金额相同，可付仅指本次签字费，不保证接受、名额或续约预算。换人清除接受状态和预选，返回原人保留。Transfers 新增 ValidateFreeAgentComparison、ValidateScoutMailSigning，未跑。待简英 720p / 1080p 核对长名、各币种差额、排序箭头和换人提示。

20261218-001537，待验。原版 UITransferMarketResultItem.OnClickFollow、UITransferMarket.ShowSearchResualt 和 UITransferFreeMarket.SortResult 对应两市场的 ToggleListedFollow、RefreshCandidates、ToggleFreeFollow 和 Available。按钮表示下一动作，排序后标题显示当前顺序。关注不扣费、不启动考察；清除关注筛选保留其他条件。Transfers 新增覆盖待跑，旧报告不覆盖本项。另查失效提示、长名与截止日、签约回执并排排序及简英 720p / 1080p 点击和截断。

20261217-200007，待验。自由市场或 300 邮件 → 预选 → 报价 → 签约并首发 → 查看新签合同。LegacyOpeningFreeMarketView.PlanPlacement、Sign 区分替补承诺与实际出场，沿用 RoleWarning、签字费与月薪差额。已换下待售选手时无需再次安排递补，返回按钮统一指向挂牌详情。Transfers 的 ValidatePlannedSigning、ValidateScoutMailSigning、ValidateVacantMarketSlot 已补断言，未运行。另验锁阵、邮件直接签约并首发、待售者转替补返回和简英 720p / 1080p 长名、费用、位置提示及回执。

20261217-180524，待验。挂牌市场 → 预选首发位置 → 确认转会并首发 → 查看合同与阵容。LegacyOpeningContractMarketView.PlanPurchase 沿用 RoleWarning，FPS 非擅长位标 −10%，MOBA 非主位置不附百分比。Confirm 在 TryBuy 前复核原首发，成交回执依次显示新援、位置、转替补者，费用和杯赛积分仍按实扣。Transfers 的 ValidatePlannedTransfer、ValidateVacantMarketSlot 已补断言，未运行。另验两项目长名、非擅长提示、锁定状态与简英 720p / 1080p 布局。

12 月 17 日 16 时，待验。LegacyOpeningOutgoingSales.AdvanceOutgoingSales 在确定买家次日交割，MoveOutgoingSale 由买方签新约，TryClaimOutgoingSales 才入账。LegacyOpeningContractMarketView.Sales 按 RemoveRegisteredPlayer 的顺序预演，仅计算已确定的交易和当前假设出售，不读未来抽选结果。LegacyOpeningFreeMarketView 按实际首发位筛主副位置，月薪差额为报价减 SalaryOn，另列即时签字费。LegacyOpeningMailbox.OutgoingSales 按 paidTicks 显示收款日期、当前余额和首发缺口，区分 1 starter 与复数。

待验 Transfers → ValidateListingCover 的英文假设成交、位置筛选、月薪差额和过期确认，Finance → ValidatePendingSale、ValidateSignedCover、ValidateOutgoingSaleMail 的简中买家、签约补位、撤牌与简英收据、跨档资料。FPS 交割另跑 LegacyOpeningRegularSeasonValidation.ValidateRetirementEndFlows。未覆盖收款后实际补签再返回原信、各币种长金额、多队同日成交及 720p / 1080p 双语布局。

LegacyOpeningMailbox.Social 的原名单仅代表搜寻完成时的结果。LegacyOpeningRecruitment 按签约序号排除已签人选，Candidate.AvailableOn 不含 Expires 当天，LegacyOpeningFreeMarketView 依设置显示前一天作为最后签约日。签约历史优先于过期状态，合同只对在队人员开放。新增空列表和替补换人提示随此项核对。

12 月 17 日待验。Transfers → ValidateScoutMailSigning 已写简中邮件查人、签字费差额、换入首发及英文重开查约、筛选和截止日边界断言，未运行。另查自动确认、停发通知、签后离队、长名与多批名单在 720p / 1080p 下的简英显示。

LegacyOpeningHomeView 的 Continue 和 OpenWinterMarket 可直接开市场，退出不一定回球探。LegacyOpeningScoutingView 按卖方和选手 ID 查 Listings。LegacyOpeningContractMarketView 使用原 FullKnowledge 与 ListedPlayerValue 阈值，身价与转会费分列，直查不改筛选。12 月 17 日，RegisterPlayerRecruit 在缺员时追加至现有首发末尾，故以实际人数预告位置。成交后按队内 ID 查合同，替补仍可直接指定位置。LegacyOpeningFreeMarketView.ResumeMarket 返回同一候选时保留条款，重新核对余额与名额。待验 Transfers → ValidateVacantMarketSlot、ValidateMarketLineup，分别覆盖模拟缺员和报价往返。真实夏窗离队后补位及简英布局未测。

待验。Transfers 的 ValidateScoutedTransfer 覆盖两项目简中派遣、取消、部分了解隐藏身价，英文跨日剩余天数、跳过筛选、积分回执、指定首发、返回后未挂牌提示及重开。另查完全了解、闭窗、分析师满额或空缺、冬窗邮件、长姓名和 720p / 1080p 简英实屏。

**20261218-051238 · 转会中心任务页 · 待验**

原「转会中心 · 自由市场」和散列入口 → 转会中心 / Transfers 下的自由市场 / Free agents、分析师任务 / Analyst tasks、挂牌转会 / Listed players、转会历史 / Transfer history。新增安排搜寻 / Set up search、管理搜寻 · {日期} 到期 / Manage search · Due {date}、考察与近期报告 / Investigations and recent reports、返回自由市场 / Back to free agents。无分析师、无考察、不可搜寻和选手离开分别提示。

原 UITransferTask.Show 分列搜寻和考察。LegacyOpeningFreeMarketView.RefreshTasks 按在任分析师和选手 ID 查 CurrentSeek、TasksFor，日期用 FormatDate，已完成项显示能力与潜力了解百分比。Transfers → ValidateScoutedTransfer、ValidateMarketSearchCancellation、ValidateScoutMailSigning 增目标、到期、停搜与返回断言。未覆盖五名分析师、已完成考察、跨语言和双分辨率实屏。

**20261218-110952 · 自由选手定向考察 · 待验**

合同页「球探了解加成 · 当前 / Scouting bonus · Current」→「能力了解 / Ability known」「潜力了解 / Potential known」和预计完成 / Due {日期}。资料页单列「搜寻时球探了解加成 / Initial scouting bonus」。按 EMStaff 与 LegacyOpeningScouting.ProspectReport 区分搜寻初值和累计值，任务与资料按 Percent 截到整数，避免未满显示 100%。新增安排考察 / Investigate、管理考察 / Manage investigation、无考察费 / No investigation fee、签约截止 / Sign by {日期}、取消确认、满员与提前离职提示。自由市场 → 比较选手 → 球探候选 → 分析师 → 任务回看。Transfers 的 ValidateProspectInvestigation、ValidateScoutMailSigning 已补断言未运行。待简英双分辨率核对长名、五项数值区间及日期。

### L008 · 联赛赞助签约、续季与查账 · 2026-12-26

**20261226-123000 · 待验**　双排报价信原仅能手动滚动 → 未签时「定位所选报价 / Find selection」，回执「定位已签报价 / Find signed offer」。LegacyOpeningMailbox.Sponsors 的 RevealLeagueOffer 只滚到选中框或签章所在排，切分类保留手选，签约仍须原确认键。合同明细和单排不显示定位键。待 Finance → VerifyLeagueOfferMail，经营 → 在原信比较 → 换选、切分类、返回 → 签约 → 本合同明细 → 返回签约信。待简英 720p / 1080p 核滚动、底栏可读性和按钮热区。

**20261226-100000 · 待验**　签前经营页原仅有翻页、确认签约 → 新增「在原信比较 / Compare in mail」。LegacyOpeningLeagueSponsorView.OfferNotice 仅开放手动确认且可见的 900 原信，FocusDraftOffer 按报价键定位。原信仍用「确认签约 / Sign contract」，关信只带回选择，已签则显示回执。待 Finance → VerifyLeagueOfferMail，经营 → 联赛报价 → 第二排 → 原信换选、关闭或签约 → 查账。简英 720p / 1080p 核长品牌、期限、按钮间距和第二排滚动。

**20261221-051526 · 待验**　原「查看合同与收款记录 / View contract and payments」混列各款，合同仅列剩余续季款合计与日期 → 保留原入口，增「续季款明细 / Season payments」「续季款 · 待领 {笔数} 笔 / Season payments · {count} unclaimed」。区分「预计发放 {日期} / Projected for {date}」「发放 {日期} / Issued {date}」「待领取 · 领取后入账 {日期} / Unclaimed · Claim to post on {date}」「已入账 {日期} / Posted {date}」。无可收款时「尚未发放续季款 / No season payments issued yet」，可回「本合同明细 / Contract details」。LegacyOpeningLeagueSponsorView.ShowRenewals 按原 EMTransferManager 窗口剩余超过 30 天的条件用 RenewalDates 预估，原 UIEmailContentLeagueSponsorMoney 按领取日入账，PostingDay、FormatDate、FormatMoney 区分发放日、领取日和货币。已入账、待领、预计分开合计。待 Finance → VerifySeasonPaymentSchedule 和额外 RunLeagueSponsorBusiness，简英 720p / 1080p 核零笔、单笔、多笔、日期顺序、按钮与长金额。

**20261221-031544 · 待验**　签约回执或收款信 → 本合同明细，原「查看待领 > / Open notice >」只跳信 → 保留原链接，另加「核对待领款 / Review payment」「取消 / Cancel」「领取 {金额} / Claim {amount}」。核对时显示「确认后只领取此款，入账日期为 {日期}。 / Claim only this payment. Posting date {date}.」。已领行新增「查看流水 / View transaction」。903 无可用 904 时原「赞助奖金已到账 / Sponsor bonus paid」在可查账时改为「已到账 · 查看流水 / Paid · View transaction」，未匹配沿用「未找到对应流水 / Transaction not found」。LegacyOpeningMailbox.Sponsors、Mailbox.TeamSeasonResults 按 Entry.PostingDay 和 TryCollectPayment 区分原 UIEmailContentSeasonEndSponsorPrizes 的结果日与 UIEmailContentLeagueSponsorMoney 的领取日。金额沿用货币设置。待 Finance 的 VerifySponsorStatementActions、VerifyTeamPrizeFromBusiness、VerifyPrizeLedgerRoutes，简英 720p / 1080p 核日期、长品牌、两处点击区、金额及关闭回原行。

**20261220-130001 · 待验**　在签卡「签约款 / On signing」→「查看签约款 > / View signing payment >」。LegacyOpeningBusinessView 仅在可查本次签约时启用标题和金额。LegacyOpeningLeagueSponsorView 已收款原无查账键 →「查看入账流水 / View transaction」，未匹配显示「未找到对应流水 / Transaction not found」，未领仍为「领取此款 / Claim payment」。赛前不开放查账。待 RunLeagueSponsorBusiness、VerifyTeamPrizeFromBusiness 及简英 720p / 1080p 查签约、奖金、金额命中与返回。

**20261220-110001 · 待验**　经营成绩奖金原仅能查该笔赞助信，904 原仅从战队信进入时显示「返回战队赛季结果 / Back to team results」→ 另从经营或直接打开 904 时，按同季 903 显示「查看待领联赛奖金 / View unclaimed league prize」「打开并领取联赛奖金 / Open & claim league prize」「查看联赛奖金回执 / View league prize receipt」，无奖金时「查看战队赛季结果 / View team results」。原返回键保留。LegacyOpeningLeagueSponsorView、Mailbox.Sponsors 共用 TeamPrizeAction，按 TeamResultForBonus 的可见信和自动确认设置区分。待 VerifyTeamPrizeFromBusiness、VerifyFpsPlayoffBonus 及简英 720p / 1080p 核在签奖金 → 收款页或原信 → 战队结果 → 关闭回原款，查长标签与相邻按键。

**20261219-221929 · 晋级附加赛赞助 · 待验**　原赛前、战报无此快捷操作。新增「查看联赛赞助报价 / View league offers」「赞助合同赛前到期 / Sponsor expires before match」「联赛赞助 · 无晋级奖金 / Sponsor · No promotion bonus」「赞助晋级奖 {金额} / Promotion bonus {amount}」与「晋级附加赛 · 联赛赞助 / Promotion playoff · League sponsors」。终场「领取赞助奖金 / Claim sponsor bonus」→「赞助奖金已到账 / Sponsor bonus paid」，历史未领显示「赞助奖金待领 / Bonus unclaimed」。LegacyOpeningFpsPresentation 取合同截止日和实际 904 原额，俱乐部币种用 FormatMoney，与选手胜场奖金和局内美元分开。LeagueSponsors.RecordPlayoffWin 只认胜场结算时有效的合同，按领取状态刷新。待财务 VerifyFpsMatchDaySigning、退役专项 ValidateFpsSummerPlayoff 及简英 720p / 1080p 查到期日、零奖金、长金额、战报双行按钮和返回备战。

**20261219-220004 · 待验**　经营总览、报价及 904 原「晋级奖金、联赛晋级奖金 / Promotion bonus」→「赛季成绩奖金 / Season bonus」。原版 EMCompetition 在升入上级联赛或超级联赛夺冠时发奖，UIEmailContentSeasonEndSponsorPrizes 取合同原额。选报价补「升入上级联赛或夺得超级联赛冠军后，可另领赛季成绩奖金。 / Earn a separate season bonus for promotion or a top-flight title.」，零额改「本合同无赛季成绩奖金。 / This contract has no season bonus.」。LegacyOpeningLeagueSponsors.PaymentDescription 在收款、原信、明细按赛季级别追加「晋级 / Promotion」或「超级联赛冠军 / Top-flight title」。流水「联赛赞助晋级奖金 / Sponsor promotion bonus」仅显示改「联赛赞助成绩奖金 / League performance bonus」，存档键不变。在签卡新增「查看待领奖金 / View unclaimed bonus」「查看奖金回执 / View bonus receipt」。待财务 VerifyFpsPlayoffBonus、VerifySponsorLanguages、VerifyLeaguePaymentMail 和 RunLeagueSponsorBusiness、RunLeagueSponsorMail，简英 720p / 1080p 核长品牌、金额、卡片和回跳。下方旧表的晋级奖金标题由本条替代。

**20261219-171647 · 待验**　总览按钮后缀「待领 {n} 笔 / {n} unclaimed」→ 独立按钮「查看待领款 · 共 {n} 笔 / View 1 unclaimed payment 或 View unclaimed payments ({n})」。LegacyOpeningBusinessView.ShowLeague 按 Pending(day) 计笔，零笔及备战隐藏。ReviewFirstUnclaimed 打开首笔所属合同，不代领。待 VerifyLeaguePaymentMail、ValidateLeagueSponsorBusiness 及经营 → 赞助总览 → 查看待领款 → 原信或领取 → 总览，简英 720p/1080p 核单复数、双键和金额。

**20261219-160002 · 待验**　总览「到期日 / Expires」→「{n} 个赛季 · 到期日 / 1 season · Expires 或 {n} seasons · Expires」。按 UITeamLeagueSponserItem 和 Offer.TermLabel 显示合同总期数，原到期日期保留。财务回单「可前往商业经营 → 联赛赞助领取。/ Claim under Business > League sponsors.」→「选择下一笔待领款后可在此领取。/ Select the next unclaimed payment to collect it here.」，新增「下一笔待领 / Next unclaimed」「领取此款 / Claim payment」和金额。LegacyOpeningSeasonFinanceView 只对所选未付款调用 TryClaim。待 VerifySponsorLanguages、VerifySponsorReceiptCollection 和经营总览、春季签约回单简英 720p/1080p 核日期、双行金额和返回。

**20261219-140444 · 待验**　联赛报价跨页时「上一页 / Previous、下一页 / Next」→「返回所选 / Back to selection」。原翻页清空选择 → 每张可见卡下显示「与所选报价相比 / Compared with your selection」「签约款 / On signing」「续季款合计 / Season payments total」。LegacyOpeningLeagueSponsorView.ComparePayments 按本卡减所选卡，用 FormatMoney 显示有符号差额，续季只计 RenewalDates 对应的基础款，奖金另列。待 VerifySponsorLanguages 及经营 → 联赛报价 → 翻页 → 改选 → 返回所选，简英 720p/1080p 核长金额、正负号、列对齐和禁用态。

**20261219-120929 · 待验**　已签信「收到了新的联赛赞助 / New league sponsor offers」→「联赛赞助签约回执 / League sponsorship receipt」，未签信不变。原仅显示已确定 → 并列「本合同明细 / Contract details」，明细内「返回签约信 / Back to offer」。LegacyOpeningLeagueSponsors.Notice.Subject 按 Signed 区分，LegacyOpeningMailbox.Sponsors 取实际签约日归集，进入待领行仍按设置显示查看或打开并领取。待 VerifyLeaguePaymentMail、ValidateLeagueSponsorBusiness 及简英 720p/1080p 核跨日签约、金额、按钮间距和返回位置。

**20261219-090408 · 待验**　联赛页「联赛赞助 / League sponsors」「杯赛赞助 / Cup sponsors」两签 → 首签「赞助总览 / All sponsors」，联赛名保留在标题。普通总览经代言或公关返回「杯赛赞助 / Cup sponsors」→「赞助商 / Sponsors」，赛前及杯赛来源信仍标杯赛。依据 UIBusiness.Open、LegacyOpeningLeagueSponsorView.Show 和 HomeView.RefreshSponsorTab。待 VerifySponsorLanguages 核首签，简英 720p/1080p 查三签、选中条和返回目标。

**20261219-071423 · 待验**　联赛报价或收款 → 公关、代言首个页签「赞助商 / Sponsors」→「联赛赞助 / League sponsors」。HomeView.RefreshSponsorTab 对应 LeagueSponsorView.ResumeTab，返回原行，不触发领取。待简英 720p/1080p 核长标签、报价选中与续季待领行。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 20261219-040639 联赛待领信 | 领取后才有本合同明细，下一笔待领 / Next unclaimed 未区分自动领取 | 手动待领时可查本合同明细 / Contract details，返回收款信 / Back to mail。明细转入另一笔可返回明细 / Back to details，下一笔自动确认时显示打开并领取下一笔 / Open & claim next |
| 20261219-021242 经营收款 | 仅领取此款 / Claim payment 和合同回看，金额混排 | 金额单列。新增查看原信 / View original mail、打开并领取 / Open & claim、查看回执 / View receipt、原信不可用 / Mail unavailable |
| 20261219-010921 已到账行 | 已到账 / Paid（只读） | 有其他可见原信时显示查看回执 > / View receipt >，原信底部返回明细 / Back to details。当前行和没有可见信的行仍显示已到账 / Paid |
| 20261218-190002 合同明细、延领回执 | 待领取 / Unclaimed（只读）、仅发信日 | 有信时查看待领 > / Open notice >，自动确认时打开并领取 > / Open & claim >。延领续季款在发信日后补入账 {日期} / Posted {date}，经营及流水按入账日回看 |
| 商业报价 | 签约 {品牌} · {月数} 个月 / Sign {brand} · {months} months，点击即签 | {品牌} · {赛季数} 个赛季 / {brand} · 1 season 或 {n} seasons，选中后点确认签约 / Sign contract |
| 经营报价、签后回看 | 纯文字列签约款、续季款、晋级奖金与赛季数，签后隐藏同批报价 | 原卡分列每赛季基础款 / Season base、联赛晋级奖金 / Promotion bonus、合同时间 / Term，卡下另列签约款和剩余续季款。下一页 / Next、上一页 / Previous，签后标已签约 / Signed 或未选用 / Not selected |
| 经营收款 | 仅逐笔前后翻查、领取此款 / Claim payment | 下一笔待领 / Next unclaimed、查看此款对应合同 / View payment contract、返回当前赞助 / Back to sponsorship。查看与跳转均不领取 |
| 邮件和经营的品牌角标、零奖金 | 真实赞助商（英文仍为中文）、邮件零金额 | 真实赞助商 / Real sponsor，晋级奖金为零时显示无 / None |
| 赞助商 → 联赛合同卡 | 联赛赞助 / League sponsors 单一入口 | 未签显示查看联赛报价 / View league offers，已签显示查看合同与收款记录 / View contract and payments。有待领款时追加待领 {n} 笔 / {n} unclaimed |
| 赞助信 | 每赛季赞助金额 / Per season，附未换算的好感加成；确定 / Confirm | 每赛季基础款 / Season base，选中后另列签约即得 / On signing、续季款 / Future season payments，确认签约 / Sign contract |
| 晋级奖金 | 联赛晋级奖金 / Promotion bonus 乘财政系数 | 保留标题，金额按实际发放的 promotionBonus 显示。无奖金的商业报价标无 / None |
| 跨季款项 | 确认领取 / Claim payment，Renewal payment、League sponsor renewal | 领取此款 / Claim payment，续季赞助款 / New season payment。合同继续履行，无需重新签约 |
| 邮箱 → 赞助 → 904、905 | 品牌、日期、金额及待领取 / Unclaimed 两行摘要 | 财政结算 / Finance report，联赛晋级奖金 / Promotion bonus 或续季赞助款 / New season payment。请领取此款后再继续日程。 / Claim this payment to continue. 领取后显示当前余额 / Current balance、本合同明细 / Contract details、返回收款信 / Back to mail。下一笔待领 / Next unclaimed 只切信 |
| 联赛报价、已签旧信 → 悬停基础款 | 每赛季基础款 / Season base，无好感拆分 | 有加成标 (+)，提示好感加成（仅签约时） / One-time relations bonus、签约报价 / Signing offer。未选报价不写已到账 |
| 经营 → 查看此款对应合同 | 签约款已到账 / Signing payment received，翻页可跨合同 | 本合同已到账 {金额} · 待领取 {金额} / Contract payments · Paid {amount} · Unclaimed {amount}，仅统计所查合同 |
| 经理引导 | 每个新赛季都会收到多份合同 / Each season brings several offers | 到期次日比较新报价 / The day after a league contract expires，选择后再确认 |

20261218-102245 待验。原 UIEmailContentItemSponsorItem.Show 的好感提示只影响首款。BindLeagueCard 用 QuoteSigningAmount 减 RenewalAmount，按当前币种展示，签后沿用原批次回执系数。LegacyOpeningLeagueSponsorView.LoadPayments 按签约日限定回看范围。财务 VerifySponsorLanguages 补双语、好感 100、翻页与签后换档位，RunLeagueSponsorMail、RunLeagueSponsorBusiness 补邮件、领取合计与换约读回。未运行，待简英 720p / 1080p 查长金额、鼠标悬停、点击与滚动。

20261218-041712 待验。原 EMEmail 两类信均须响应，LegacyOpeningLeagueSponsors.HasPendingPayment 只拦启用的未领信。ShowSponsorPayment 按通知日定位合同，日期和金额随设置，合计为截至当前日的已到账与待领取。Finance → VerifyLeaguePaymentMail 补简英、读档、跳转与返回，RunLeagueSponsorMail 补晋级与续季实领。未运行，自动确认、长品牌、多币种及双分辨率待实屏。

20261218-011216 待验。LegacyOpeningBusinessView.ShowLeague 按 ContractOn、SignedAmount 与 PaymentsOn 展示到期日 / Expires、签约款与未领笔数，吸引力取 LeagueSponsorRank 和原配置。待 LegacyOpeningFinanceLedgerValidation.Run 查签约回执简英切换、RunLeagueSponsorBusiness 查跨季两笔待领与返回，未覆盖实屏。

LegacyOpeningLeagueSponsors 的 Amount、RenewalDue、IssueOffer 与 TryClaim 是金额、时点和动作依据。签约款使用好感加成，续季款只按财政系数计算。LegacyOpeningMailbox.Sponsors 在中文选中提示及回执并列同 ID 的邮件名与经营名。LegacyOpeningSeasonFinanceView 沿用原始流水标题核账，仅展示层加明细入口，合同累计数按当前游戏日统计。

20261219-040639 待验。原 UIEmailContentLeagueSponsorMoney.OnClickConfirm 确认时入账。ShowSponsorContent 将查阅与确认分开，ConfirmSponsorMail 保留来源，按下一封的自动确认设置提示。Finance 的 VerifyLeaguePaymentMail 补简英两笔待领、返回、合计和重载断言，未运行。待实屏查自动领取、长金额与底栏。

20261219-021242 待验。经营 → 联赛赞助 → 收款 → 原信 → 关闭。LegacyOpeningLeagueSponsorView.ShowPayment 依 StatementMail、paid 与 IsEmailAutoConfirmed 区分手动、自动和不可用，金额沿用 SetFinanceAmount。VerifySponsorLanguages、ValidateLeagueSponsorFlow 补断言，未运行。待简英双分辨率核对长名、日期、金额与按钮，另验打开后自动领取。

20261219-010921 待验。邮箱 → 赞助 → 已领信 → 本合同明细 → 签约款或另一笔已领款 → 返回明细。LegacyOpeningMailbox.Sponsors.StatementMail 按签约日和合同匹配报价回执，按通知日、款项和赛季匹配收款信。只回看，不触发签约或领取。VerifyLeaguePaymentMail 已补简英、延签、禁信、重载和余额断言，未运行。待实屏核对日期、箭头、选中行、金额与返回位置。

20261218-190002 待验。原 UIEmailContentLeagueSponsorMoney.OnClickConfirm 取 CurrentDate，UIEmailContentSeasonEndSponsorPrizes 取信件时间。LegacyOpeningMailbox.Sponsors 按自动确认设置提示，LegacyOpeningLeagueSponsors.Entry.LedgerDay 区分两者。邮箱 → 已领赞助信 → 本合同明细 → 待领行 → 领取 → 赛季财务。VerifyLeaguePaymentMail 已补断言，未运行，待中英日期顺序、长标题与金额实屏。

20261218-030002 待验。LegacyOpeningMailbox.BindLeagueCard 与 LegacyOpeningLeagueSponsorView 共用原卡，品牌角标按 SponsorId > 100，六个月一个赛季。SignedOffers 按签约日取历史报价，未选项不代表当前可签。经营 → 联赛赞助 → 第二页签约 → 跨季跳到待领 → 旧款对应合同 → 返回新报价。财务专项补六份报价、签章与回看简英，RunLeagueSponsorBusiness 补跨季跳转、到期换约重载。未跑，翻页、金额及长品牌截断待实屏。

待验。商业经营 → 联赛赞助 → 比较、改选、签约 → 跨季领款 → 赛季财务 → 赞助收入。LegacyOpeningFinanceLedgerValidation.Run 已加简英报价、30 / 31 天、FPS 低财政重开及双语流水返回断言。另测 RunLeagueSponsorBusiness、RunLeagueSponsorMail、LegacyManagerTutorialValidation.Run。六份报价、长品牌、不同货币和日期顺序、旧信及 720p / 1080p 截断均待实屏。

### L009 · 设施报价、完工与每月维护费 · 2026-12-17

20261219-050604 新增，待验。伤员行仅治疗 / Treat → 资料 / Profile → 预计还需休息 {天数} 天 / Estimated rest remaining: 1 day 或 {n} days → 返回列表 / Back to list 或治疗。LegacyOpeningHealthView 按 GetHealth 显示训练效率，MOBA 另列伤病后比赛能力系数 / Match ability multiplier with injury，按 LegacyOpeningMobaDraft → LegacyOpeningMobaMatchInput.Starter 的乘数显示百分比，不表示扣减比例。财务专项待验治疗前后及重载，简英双分辨率查长名与换行。

20261217-230001 回填。Finance 走到训练房订单确认与预估维护费，跨日缺赛程判断，未到康复中心计划。已补专项初始化，待 LegacyOpeningFinanceLedgerValidation.Run 复验。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 设施表与完工信 | 基地每月维护费按配置显示，如 1 级 $1,250 | 基地「免收 / Exempt」，基地升级报价与完工信显示维护费 0，保留实际建设费 |
| 建设引导 | 有选手和我反应希望能提升…，日常维护指向基地 | 有选手向我反映…，说明每月 15 日按完工等级计费，指向训练房 / Room upkeep is billed on the 15th based on completed levels. The base is exempt. |
| 建设确认 | 建造或升级、总价、天数，英文界面沿用中文 | 立即扣款 / Pay now、扣后余额 / Balance after payment、预计完工日、完工后月费及下单后预计总维护费 / If ordered · Est. upkeep。取消 / Cancel 只撤销报价 |
| 房间效果 | 低耐力、调解保护、增加士气 | 耐力不高于 3 / Stamina ≤ 3，调解保护分触发和免于生气两次判定，士气加成限定获胜。工期按 day / days，代言按 slot / slots |
| 伤病提示和建设计划 | 需要建造康复中心设施！ / Build a recovery center first.，只能确认 | 查看计划 / View plan、返回 / Back，列休息天数、最早完工日和剩余建设费 / Build costs left，按 day / days 区分，完工前可继续查计划 |
| 治疗确认和查账 | 只显示治疗费与当前资金，已治疗后不能在此查账 | 扣后余额 / Balance after payment 或还差 / Short by，说明同一伤病仅收费一次且不额外加快恢复 / Treatment does not speed up recovery。已支付 / Paid 按历史金额，当前余额 / Balance now 单列，前一笔 / Older、最新一笔 / Latest 只翻阅 |
| 101 账单 | 通用升级说明，确认 / Confirm、已确认 / Confirmed | 出票 / Issued、确认支付 / Pay now、已支付 / Paid 和支付日。建设页区分查看待付 / Bill due、打开即付 / Open & pay、已付回执 / Paid bill |

20261217-222052 补充，待验。LegacyOpeningConstruction.RehabPlan 按原基地前置和在建工程计算，尚需建设费含本次待确认项目，排除已付在建费用、月费及治疗费。LegacyOpeningInjuries.TryTreat 沿用 RecoverIfReady，治疗不增加恢复值。日期、币种走 FormatDate / FormatMoney。经理 → 选手状态 → 治疗 → 查看计划 → 逐项完工 → 治疗 → 重载查账。LegacyOpeningFacilityMaintenanceValidation.Run 增英文建设计划，LegacyOpeningHealthTreatmentValidation.Run 增提示、余额和两次治疗翻阅，均未执行。三行报价、伤病提示、长昵称、付款明细及简英截断待实屏。

依据见[设施维护费](modules/facility.md#月度维护费)。LegacyOpeningFacilityMaintenance.BuildStatement 排除基地并按出票日取等级，TryPay 按确认日扣款。Forecast 仅估下次账单，停发时提示不出票。LegacyOpeningTraining.RecoverEndurance、LegacyOpeningTeamRelations.State 和设施赛果士气决定效果条件。日期、金额沿用玩家格式。流水仍用原始「每月维护费」核账。

待验。经理 → 俱乐部建设 → 选单与取消 → 完工信 → 俱乐部建设 → 101 → 财务 → 赛季财务 → 设施建设 → 每月维护费。LegacyOpeningFacilityMaintenanceValidation.Run 已增断言，未执行。长前置条件、两行效果、币种、日期顺序、回执及 720p / 1080p 截断需简英实屏确认。

### L010 · 投资代言、期款与合并入账 · 2026-12-26

**20261226-105000 · 待验**　方案成本图标 → 悬停说明「开始时扣除俱乐部资金 {金额}，解锁只消耗信用币。 / Starting costs the club {amount}. Unlocking only uses credits.」，按项显示粉丝 / fans、耐力 / stamina、基础士气 / base morale。「低落{n}天 / Low mood · {n} days」→「可能低落{n}天 / Possible low mood · {n} days」，依据 ApplyEndorsementCost 条件，单日用 1 day。执行卡「回报期数 / Payments」及数字 →「共 {n} 期 / 1 payment 或 {n} payments」「查看期款 / View payments」「查看待领 / View unclaimed」。LegacyOpeningEndorsementView.CostHint、InspectPlan 按 TryStart、Schedule 显示，定位不领取。Finance → VerifyBusinessPayments、VerifyEndorserActions 及简英双分辨率待验。

**20261221-081453 · 待验**　投资代言 → 本人资料 → 解约。原缺失停付提示 →「停发代言款 {金额}，已出报告的待领款保留。 / Lose {amount} in endorsements. Unclaimed reports stay payable.」。LegacyOpeningContractMarketView.Sales 按解约日调用 UnissuedFrom，不并入违约金。CfgPeripheralProduct 的 30 项选手代言均为单期，Advance 生成 204 时已结束，EndForPlayer 只处理仍在进行的方案。Finance → VerifyEndorsementDeparture 待验，含到期日出报告前后解约。简英双分辨率待实屏。

**20261221-071345 · 待验**　杯赛赞助或经营 → 投资代言 → 选择方案 → 选手资料 → 返回。「不续约将失去期款 / Renew or lose payment」→「不续约将失去期款，点头像协商 / Renew to keep payment. Click the portrait to negotiate.」。已确定交割时「明日交割将失去期款 / Sale tomorrow cancels payment」→「明日交割将失去期款，续约不会撤牌 / Sale tomorrow cancels payment even if renewed」，不再同时提示续约保款。依据 LegacyOpeningEndorsementView.Quote、NeedsEndorserRenewal、ActiveListing 和 AdvanceManagementDay，离队在报告前处理。待 VerifyEndorserProfile 和 ValidateEndorserRenewal。已定买家、简英双分辨率断行与实点未覆盖。

**20261221-011749 · 待验**　原 204 只有「定位期款 / Find payments」返回明细 → 来自杯赛备战时另加「返回杯赛赞助 / Back to cup sponsors」。LegacyOpeningMailbox.Endorsements 复用原信底栏，HomeView 还原本场来源，不触发签约、收款或重投。查看流水、取消再次安排后直返，点关闭仍回期款。ValidateMatchSponsorReport 已编写，简中 MOBA、英文 FPS 均未运行，四键并排、可点击范围及简英双分辨率待实屏。

**20261220-220009 · 待验**　设置自动确认 204「投资代言结果 / Investment and endorsement results」→「打开邮件时领取投资代言款 / Collect plan payments when mail opens」。依据 game_setting 的 automatic.entries 和 OpenEndorsementResult，只有开信且启用自动确认才自动领取。赛季财务「周边收入 / Merchandise」→「投资与代言 / Investments & endorsements」，ProductRevenue 来源为 Endorsements.Pay，保留交易键「代言产品」。同日等额流水按报告「期款到期日 / Due date」加设置格式日期区分，入账列仍用领取日。

已领 204 的禁用「已入账 / Paid」→「查看流水 / View transaction」，摘要保留入账日期和本封合计。原卡无操作 → 按产品显示「再次安排 / Plan again」「同款进行中 / Plan active」「无空位 / No free slots」。依据 RepeatProduct、FreeSlot、TryStart，点选只预填，代言仍需重新选人。待 VerifyBusinessPayments、VerifyBusinessLedger、VerifyBusinessReceiptIdentity 和 RunOriginalFrontend 核开信、回单与原信返回、等额重开及设置切换，简英 720p / 1080p 核长标签、图标和金额换行。

20261218-120742 待验。204 原仅领取或显示已入账 → 定位期款 / Find payments，已入账后可选下一封待领 / Next unclaimed，自动领取时改为打开并领取下一封 / Collect next report。依据 OpenEndorsementResult、NextEndorsement 和 TryClaim，定位不收款，打开按设置结算一封。VerifyBusinessPayments 未跑，待简英双分辨率核对 204 底栏、同封跨页高亮与返回。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 信用币解锁 | 总计按现金汇率显示，详情只写解锁商业方案 | 确认支出信用币 / Confirm credit cost，列方案名与原始信用币数，如 −2 |
| 方案与报价 | 选手粉丝数大于 40000，耐力条无具体数值，回报周期、回报、确认 | 至少 40000 名粉丝 / 40000+ fans，5 点耐力 / 5 stamina，回报期数 / Payments、总回报 / Total return，确认代言 / Start endorsement、确认投资 / Invest now |
| 204 | 投资已完成 / Investment complete，代言按经过周数报期号，确认 | 第 1/2 期 / Payment 1/2、本期金额 / This payment、本封合计 / Report total、领取款项 / Collect、已入账 / Paid 和日期 |
| 商业与流水 | 无期款入口，媒体宣传、花费资金、代言产品 / Endorsed products | 期款明细 / Payments、再次安排 / Plan again、需先续约 / Renewal needed、打开即领取 / Open & collect。宣传与投资 / Publicity & investment、投资成本 / Investment cost、投资与代言收入 / Investment and endorsement income |
| 代言人留队 | 需先续约 / Renewal needed 旁无操作，已确定买家仍显示未到期 / Upcoming，到期日离队显示未出报告 / No report | 协商续约 / Negotiate、返回期款 / Payments、撤销挂牌 / Withdraw listing、交割后无法领取 / Sale cancels payment、离队终止 / Player left。挂牌确认区分可能损失的上限和明日交割损失，沿用现金单位 |

依据见[投资代言](modules/finance-business.md#投资代言)。LegacyOpeningEndorsements.StartBlock 仅在粉丝少于门槛时拒绝，TryUnlock 使用信用币。CfgPeripheralProduct 的 paybackTimes 决定期数，204 读 ReceiptLine.installment。AdvanceManagementDay 先处理合同离队再生成报告，已投递仍可领。日期、现金沿用玩家设置，流水键不变。

待验。双项目经理 → 商业经营 → 投资代言 → 解锁、选人、确认或取消 → 期款明细 → 204 → 赛季财务 → 投资与代言。LegacyOpeningFinanceLedgerValidation.Run 已接入，未执行。待核对双语长昵称、两期日期、换币、信用币弹窗、分页及 720p / 1080p 截断。

20261217-172300 待验。AdvanceOutgoingSales 在买家确定次日交割，早于 Endorsements.Advance。UnissuedFrom 只计交割当日及以后仍在途的期款，未确定买家时最早按后天估算，关窗当日不预测新买家。新记录用 endedByDeparture 区分同日离队与屏蔽报告。商业 → 期款明细 → 协商续约或撤销挂牌 → 原页 → 到期报告。财务专项 VerifyEndorserActions、VerifyEndorsementDeparture 未执行。待核实双语弹窗换币、长名、同时挂牌和临期、分页返回及实屏截断。

### L011 · 专项训练、近期结果与结业信 · 2026-12-18

20261218-220852 新增，待验。原名单仅切换训练对象 → 选手资料 / Profiles、上一位 / Previous、下一位 / Next、取消 / Cancel、选定并返回 / Select and return。未选课显示「尚未选择训练计划 / No training plan selected」，在训显示「训练中 · 预计结业 {日期} / In training · Finishes {date}」。LegacyOpeningTrainingView.CreatePlayers 用 EndsOn、FormatDate 和 StartBlockWithCoach，体力 / Stamina、经验 / XP 和开始后余额与主窗一致。待双项目专项训练 → 选课 → 资料 → 能力 → 换人 → 取消或选定，MOBA 更多 → 英雄池 → 返回。经理矩阵和训练专项未跑，长名、费用、日期及原因换行待简英 720p / 1080p。

20261218-171111 待验。原「首项名称 / First plan name」默认选中 → 「请选择训练计划 / Select a training plan」。列表「天数 · 经验 / Days · XP」→「天数 · 体力 · 经验 / Days · stamina · XP」，沿用 1 day 和复数 days。新增不足提示、教练比较未选课提示及「定位计划 · {页码} / Find plan · {page}」。依据 UITrainingPlan.Open、RefreshTraningPlan 与 LegacyOpeningTrainingView.Refresh，选择后才可开始，体力和经验分别低于消耗才标叹号。待双项目专项训练 → 点页码、选课、翻页定位、比较教练及开课。经理矩阵未运行，长名称与警示待简英 720p / 1080p。

20261218-081214 新增，待验。原 UITrainingPlan.OnCoachClick、SummaryModify 展示指导影响。LegacyOpeningTraining.CalculateCoachBonus 以同教练其他学员数计算，比较时模拟增加一人，TryStartWithCoach 成功才扣费。待经理两项目专项训练 → 比较教练 → 点卡、再点取消选中、选定返回、开课及跨日重载。Manager 矩阵只查语言和入口，另待简英双分辨率。

20261217-230001 回填。Manager 仍期待「选择教练指导 / Choose a coach」。按 LegacyOpeningTrainingView 的自主训练初态，有教练时核对「自主训练 · 选择教练 / Solo training · Choose coach」，否则核对「自主训练 · 暂无教练 / Solo training · No coaches available」。待 LegacyOpeningManagerStartMatrixValidation.Run 复验，保留名称、费用和开始操作断言。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 原版训练引导与入口 | 「您也可以在这里看到最近训练的结果. / You can also review recent results here.」指向只跳邮箱的「训练报告 / Reports」 | 「在这里可以按选手查看近期训练结果。结业报告可在队务邮箱查看。 / Review each player's recent results here. Find completion reports in Team mail.」分为「近期结果 / Recent results」和「队务邮箱 / Team mail」 |
| 比较教练 | 仅「自主训练 · 选择教练 / Solo training · Choose coach」轮换，看不到队友影响 | 增加「比较教练 / Compare coaches」「队友指导加成（当前 → 开始后） / Teammate bonuses (now → after start)」「选定并返回 / Select and return」。开课扣费按体力、经验顺序显示，另列无法开课原因，选定本身不扣费 |
| 开课和中止 | 「选择教练指导 / Choose a coach」未说明默认状态，「停止训练 / Stop training」直接执行 | 「自主训练 · 选择教练 / Solo training · Choose coach」列预计指导加成、训练房概率和扣后体力、经验。停止前提示「停止后保留已有成长，不退还体力和经验，也不结算训练房加成。 / Keep gains so far. No stamina or XP refund and no training room bonus.」可「继续训练 / Keep training」 |
| 404 与重选 | 仅能确认或翻看同日成员 | 「查看训练 / View training」和「原信待确认 / Pending report」「查看原信 / View report」按人往返。「选用此计划 / Select this plan」只回填方案，默认自主训练。15 日注明「净变化截至当日年龄衰退前 / Net change before that day's aging」 |

依据见[经理训练引导](modules/manager-tutorial.md)和[训练房](modules/facility.md)。LegacyOpeningTraining.CoachBonus 按同教练的其他在训人数计算，ExpectedTrainingRoomLevel 计入结业日已完工的订单。AdvanceThrough 在 Aging.AdvanceOn 前保存结业值，净变化为 After − Before，训练房与衰退明细不再相加。日期沿用 FormatDate，训练时长区分 day / days。TryStop 只移除在训计划。

待验。MOBA / FPS 经理 → 专项训练 → 开课、取消停止、结业 → 近期结果 → 原信 → 查看训练 → 选用此计划。LegacyOpeningFinanceLedgerValidation.Run 仅接入训练房数据专项，另测 LegacyLeaguePreviewValidation.RunPlayerTraining、LegacyManagerTutorialValidation.Run、LegacyOpeningAgingValidation.Run。未运行，待双语实屏核对长姓名、五项变化、负值、日期、较早 / 较新、720p 与 1080p 截断。

20261218-140002 · L011 续，待验。原 UITrainingChange 的 LASTWEEK / LASTMONTH / LASTYEAR → 周（周五起）/ 月 / 年，Week (Fri) / Month / Year。TrainingData.RecordData 重置基准，非上个完整周期。新增能力变化 / Ability changes、基准能力 / Baseline、净变化（含训练外影响）/ Net change (all sources)、当前能力 / Current、返回计划 / Back to plans。LegacyOpeningTrainingView.RefreshChanges 按项目显示五项能力点，日期 yyyy-MM-dd，净变化带符号、两位小数。待经理专项训练 → 能力变化 → 换人、换周期、返回，简英 720p / 1080p 查长名、负数、日期与行宽。

### L012 · 公关投放报价、好感变化、原信与账目 · 2026-12-20

**20261220-191809 · 在投平台、赞助报价和支出回单，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 在投记录与回单 | 「投放中，结算后可查看四项好感度变化。 / Campaign in progress. Reputation changes will appear on settlement.」 | 四项分别列投放前数值和「预计增加 / Possible gain」。周期后原单个百分比改为「力度 / Intensity」「连投系数 / Repeat multiplier」，保留 1 week、复数 weeks 和支出负号 |
| 赞助与再投 | 未区分本次好感影响和现有报价，旧记录的按钮同样写「投放中 / In progress」 | 「预计每批报价上限 / Projected offer limit」结算后改为「按好感度计算的每批报价上限 / Offer limit by reputation」，注明「不改变已发报价和已签合同。 / Existing offers and contracts stay unchanged.」。旧记录锁定时为「其他计划投放中 / Another campaign is active」 |
| 支出与原信 | 「再次投放请前往商业经营 → 公关推广 → 投放记录。 / To plan again, go to Business > Publicity > Campaign history.」 | 记录加「查看流水 / View transaction」「联赛赞助 / League sponsors」，回单加「再次投放 / Plan again」，明确确认新费用才扣款。赛前保留比赛，提示从主页经营查账、看信与联赛赞助 |

LegacyOpeningPublicity.Campaign.Forecast 和 Calculate 使用同一份投放前好感与连投系数。OfferLimit 读发报价时使用的 sponsorConut，展示不生成报价。LocateCampaign 按投放日查账，结果信走原 202。待 LegacyOpeningFinanceLedgerValidation.Run 内 VerifySponsorLanguages、LegacyOpeningPublicityValidation.Run 和简英 720p / 1080p 实屏核对在投卡、长平台名、币种、预估与实际、旧信返回和回单再投。

**此前条目**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 计划与支出 | 两次「确认 / Confirm」，未说明无增益仍收费 | 「核对费用 / Review cost」→「确认投放 / Pay & start」。四项上限均为零时显示「本次四项好感度均不会增加，仍会扣费。 / No reputation gain for any group. You will still be charged.」否则显示「可能增加 / Possible gains」。余额不足注明「须大于零 / must be positive」 |
| 进度与好感 | 首日 7天 / 7 days，封顶后箭头仍按原始增量。低好感提示「粉丝会以飞快的速度流失 / You are losing fans very quickly.」 | 一周首日距结算 6天 / 6 days，末次推进前 1天 / 1 day。按净变化绘箭头。最低两档改为「获胜时新增的粉丝会明显减少 / Wins attract far fewer new fans.」和「获胜时新增的粉丝会减少 / Wins attract fewer new fans.」 |
| 平台与态度 | 英文 young Esports news media、interset、No players is、amont、concessoin、Attacting | an esports newspaper、little interest、Players demand very high salaries、very low salaries、a small discount、Wins attract…，保留平台专名、创刊年和好感档次 |
| 查账与再投 | 只能从已送达的 202 查图 | 「投放记录 / Campaign history」「查看邮件 / View email」「打开并确认 / Open & confirm」「无邮件 / No email」「再次投放 / Plan again」。已扣费金额保留流水负号，点击季报宣传支出可看同一笔详情 |

依据见[公关推广](modules/finance-business.md#公关推广)。LegacyOpeningPublicity.SettlementDay 按周数 × 7 − 1 推进，GainRange 沿用 LegacyStarterRoster.Next 的上界排除规则、CfgProfitDebuf、整数截断与好感上下限。LegacyOpeningMatchFollowers 仅在获胜分支应用观众系数。LegacyOpeningPublicityView 复用 FormatDate、FormatMoney 和 week / weeks。投放记录与重填是迁移版新增操作，仍由 TryStart 判断资格并扣费。

待验。MOBA / FPS 商业经营 → 公关推广 → 计划 → 投放记录 → 202 或再次投放，季报 → 宣传与投资 → 宣传。LegacyOpeningFinanceLedgerValidation.Run 内 VerifySponsorLanguages 和 LegacyOpeningPublicityValidation.Run 已加断言，尚未执行。待实屏查英文字长、三行估算、四列图、币种与日期顺序、自动确认、封顶和 720p / 1080p 截断。

### L013 · 生涯手动禁选、交换英雄、赛前天赋、熟练度与英雄理解 · 2026-12-26

**20261226-104000 · 英雄悬浮资料，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 手动禁选 → 禁选详情 → 红蓝池及选手英雄头像 | 迁移未显示原提示窗。原预制体占位为生存能力、输出能力，移动栏也写输出能力 | 伤害类型 / Damage（魔法 / Magic、物理 / Physical），攻击范围 / Range、移动范围 / Movement（{n} 格 / 1 tile 或 {n} tiles），强势期 / Power spike、英雄职业 / Roles |

原 UICareerChampionDetail.Show 取伤害标签、射程、移动、强势期及职业分数。LegacyPlayerCareerHeroCatalogView.DrawProfile 共用详情取值，不将占位文字当作实机原译。Career → CheckManualDraftTurn 补英文悬停、离开、禁用后简中重开，无写档和误锁。未运行，待简英双分辨率对照长英雄名、职业、范围和浮窗遮挡。

**20261221-091109 · 禁选中换模式与回车完成，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 非教学比赛 → 禁选中 | 模式仅在偏好页可选，原选项显示占位 Toggle 且隐藏 | 沿用偏好页的全自动 / Full auto、自定义自动 / Custom auto、手动 / Manual |
| 禁选中 → 回车 | 开始后隐藏，预制体静态字为返回 | 自动完成禁选 / Auto-finish draft。开局前仍为开始禁选 / Start draft，教学仍为跳过 / Skip |
| 自动出手写盘失败 | 重试 / Retry | 重试本轮 / Retry turn。切换或完成失败沿用未能保存禁选，请重试 / Draft not saved. Try again. |

原 UICareerStartMatchBP.OnStepButtonClick 关闭手动等待，自定义优先级继续生效。LegacyPlayerCareerDraftView.Skip 以 FinishPracticeDraft 完成余下轮次，单轮重试只走 AdvancePracticeDraft。待测晚间训练赛手动禁用 → 全自动 → 重开切回手动 → 选用 → 失败重试 → 自动完成 → 职责。CheckManualDraftTurn 及额外 LegacyPlayerCareerDraftModeValidation.Run 未运行，待简英 720p / 1080p 核选中态、回车图标、底栏长字和热区。

**20261221-070003 · 手动禁选中的双方英雄池，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 蓝方回合 → 空格 | 全部英雄 / All heroes | 禁选详情 / Draft details。全部英雄保留独立入口，选好后也能打开详情。 |
| 详情 → 点任一队英雄 | 进行中无双池预选 | 尚未选用 / Not picked，预选 / Preview，左键预选英雄，右键查看资料。 / Left-click to preview a hero. Right-click for details. 已禁用 / Already banned、已选用 / Already picked 分开提示，若已有预选则显示仍预选 {英雄}。 / Preview unchanged: {hero}. |
| 预选 → 确认或重试 | 仅单池确认禁用 / Ban hero、确认选用 / Pick hero | 双池沿用相应确认键。待禁用：{英雄}。按空格确认。 / Ban {hero}? Press Space to confirm. 蓝方{位置}待选用：{英雄}。按空格确认。 / Pick {hero} for Blue {position}? Press Space to confirm. 两处写入失败均显示未能保存禁选，请重试 / Draft not saved. Try again. |

依据 UICareerBanPickDetail.OnChooseHero、OnConfirmClick 和 LegacyPlayerCareerDraftDetail.RefreshPreview、Confirm。位置始终取本轮蓝方，切换浏览选手不改目标。待测晚间训练赛 → 手动 → 双池预选、查资料翻页、换人、返回、保存失败重试、跨语言重开。Career 的 CheckManualDraftTurn 和额外 LegacyPlayerCareerDraftModeValidation.Run 未运行。待简英 720p / 1080p 核长名、位置、技巧、鼠标与空格图标、底栏换行及遮挡。

**20261221-050001 · 禁选完成后复查与装备，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 备战 → BP → 空格 | 仅手动轮次有全部英雄 / All heroes，完成后隐藏 | 手动轮次沿用。完成后显示禁选详情 / Draft details、熟练度 / Mastery、职业 / Class、英雄资料 / Hero details、蓝方技巧 / Blue skills。只读页提示本页仅供查看，不能更换技巧。 / View only. Skills cannot be changed here. |
| 详情 → 蓝方技巧 → 选中、装备、返回 | 选择技巧 / Select skill、装备 / Equip，未区分选手与已装备 | 蓝方{位置} · {昵称} / Blue {position} · {name}，没有适用于{英雄}的技巧。 / No skills are compatible with {champion}. 仅有一项且已装备时说明原因，已装备 / Equipped 禁用重复提交。成功显示蓝方{位置}已装备 {技巧}（{等级} 级） / Blue {position} equipped {skill} (Lv. {level}). 技巧有附加效果时并列效果名。 |

依据 UICareerBanPickDetail.Open(Finish)、LegacyPlayerCareerDraftDetail.RefreshSkills、ReturnFromSkills、ResearchView.RefreshManagement 及 TryEquipDraftSkill。以蓝方锁定英雄为准，红方和浏览目标不参与装备。待测教程、晚间手动及自定义自动 BP、角色筛选空态、红方浏览后换蓝方技巧、失败重试、重开与开赛。简英 720p / 1080p 核长昵称、附加效果、键图和底栏。详见 LegacyPlayerCareerDraftModeValidation.CheckFinishedDraft，未运行。

**20261226-122000 · 晚间研发与赛前选招，待验**

| 入口 | 原文 | 修订简英 |
| --- | --- | --- |
| 研发类型、技巧管理与赛前技巧 | 近身物防、近身魔防 / Melee physical defense、Melee magic defense | 近身物攻、近身魔攻 / Physical melee、Magic melee |
| 研发 → 效果 → 悬停、预览 | 仅选中后显示说明，灰色项无提示 | 适用类型 {类型} / Compatible with {type}，类型不符，需 {类型} / Incompatible. Requires {type}。近身、爆发、远程、支援 / Melee、Burst、Ranged、Support。无限制项保留原说明 |

LegacyCareerChessCombat.cs 中的 LegacyCareerChessBoard.CalculateDamage 按 kind 301、302 分别取物攻、魔攻，LegacyPlayerCareer.AttackName 只改显示。对照原 UICareerResearchEffectPanel.ShowDetail 与 LegacyPlayerCareerResearchView.EffectOrder，条件取效果 types，按当前技巧类型标绿或红。待测晚间教练 → 研发 → 比较关系奖励的受限效果、切换类型 → 总览、研发、重开与装备。简英 720p / 1080p 待查换行、遮挡及色标。

**20261221-010001 · 天梯奖励与技巧研发，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 已领取 → 去研发 / Research | 仅名称，英雄选择，详情键原“确定”隐藏 | 研究对象 / Research target、查看详情 / View details。等级、类型、效果、预览按实际动作显示简英。尚未解锁 / Locked → 有对应友谊赛时显示友谊赛首次战胜 {队名} 解锁 / First friendly win vs. {team}，保留数据中的 Lttle M |
| 研发回执 | 选择要研发的技巧等级，通用技巧也提示英雄理解不足 | 职业理解 -{费用}，剩余 {余额} / Class knowledge spent: {cost} · Remaining: {balance}，专属用英雄理解 / Hero knowledge。通用不足改为职业理解不足 / Not enough class knowledge。新增保存失败未扣费、已习得但确认保存失败、遗忘失败仍保留三种反馈 |

依据 LegacyPlayerCareer.Research 的 ResearchBlock、ResearchUnderstanding、TryStartResearch 和 ResearchView.LockedLevelHint，领取理解不解锁等级。待测晚间天梯已领 4500 → 职业、4250 → 战意高昂 / Fighting Spirit → 看英雄 → 研发 → 重开、遗忘重试。简英 720p / 1080p 查按钮、长队名、余额和错误提示。

**20261220-190008 · 手动 BP 教练建议与本局技巧，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 手动禁选 → 教练建议 / Coach's advice | 原 Ban 模板按钮 Pick，迁移版底栏禁用 / Ban 或选用 / Pick 只打开列表 | 推荐卡禁用 / Ban、选用 / Pick，提示点击禁用，立即锁定 / Ban to lock in immediately、选用即锁定 / Pick to lock in。底栏全部英雄 / All heroes，保留空格图标和二次确认。未能保存禁选，请重试 / Draft not saved. Try again. |
| 推荐理由 | 说明占位符，未区分熟练度归属 | 对方最高熟练度 {等级} / Opponent's best mastery: {level}、本位置熟练度 {等级} / Starter's mastery: {level}。搭配标明同场存活时获得加成的已选英雄及数值，沿用生命不变、仅面板说明 |
| 完成 BP → 蓝方选手 → 本局技巧 / Match skills | 原技巧栏沿用选择以下英雄及 Button，个人弹窗确定 / Confirm，管理和选择副标题残留英雄技巧研发成功 | 装备 / Equip、已装备 / Equipped、全部技巧 / All skills。只能装备适用于{英雄}的技巧。 / Only skills compatible with {hero} can be equipped. 遗忘页改为选中技巧后可选择遗忘。 / Select a skill, then choose Forget. |

UICareerStartMatchBPSuggestion.BanHero、PickHero、SelectSkill 直接采用建议。LegacyPlayerCareerDraftSuggestions 和 DraftView 分开绑定直接锁定与浏览，ResearchView.RefreshManagement 按用途更新副标题。技能星级按当前技巧，选手熟练度按最高星级。LegacyPlayerCareerDraftModeValidation.Run、LegacyPlayerCareerValidation.Run、LegacyPlayerCareerResearchValidation.Run 待运行，未覆盖实际保存失败、空格键输入及简英 720p / 1080p 截断、滚动与鼠标命中。

20261220-161431 待验。晨练和天梯共用选人窗。隐藏详情键 →「查看详情 / View details」，复用英雄资料、金币加成 / Gold bonuses、返回 / Back。原「确定 / Confirm」按动作分为「开始训练 / Start training」与「确认英雄 / Confirm hero」。依据 UICareerHeroSelect.UpdateHotKey、LegacyPlayerCareerTrainingHeroes 和 EveningLadderView.SaveHero，资料翻页只浏览当前筛选结果，点槽位可清空，天梯确认后才保存遭遇。LegacyPlayerCareerCalendarValidation.Run → VerifyTrainingShops 和 LegacyPlayerCareerLadderValidation.Run → ValidatePlayerCareerLadder 已补断言，未运行。待简英 720p / 1080p 实屏核职业筛选、长名、右键、方向键、移除和返回。手动 BP 选人窗另核。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 赛前天赋 → 悬停或切换 | 仅名称、精神消耗和职业限制 | 天赋预览 / Talent preview、切换天赋 / Next talent、切换英雄 / Next hero、没有匹配的英雄 / No compatible hero。英雄等级与效果口径同 L018 |
| 装备或交换 | 不符职业时只能回 BP 另换 | 装备天赋 / Equip talent、已装备 / Equipped、确认交换英雄并装备 / Confirm swap and equip。双方自动重选技巧 · 队友天赋：{天赋} / Auto-select both skills · Teammate talent: {talent}，逐行列位置 → 英雄 · 技巧 {星数} ★，无技巧 / No skill、无天赋 / No talent。失败提示未保存并核对阵容 |

20261220-121754 待验。原 UICareerStartMatchSkill 仅玩家能编辑，UICareerSkillItem 经 UICareerSkillHint 查看说明。PreparationView.RenderPair 区分查看、仅装备和换英雄，AutomaticPracticeSkill 与 DefaultPracticeTalent 按交换后的角色计算。TryEquipPracticePair 成功才同步换人和装备。LegacyPlayerCareerCalendarValidation.Run → VerifyTalentPairing 补中文换装与重开断言，未运行。待测英文长名、无匹配、保存失败、简英 720p / 1080p 的星号、换行与禁用态。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 首场及晚间 BP → 蓝方技巧 | 选择技巧 / Select skill，首场或无适用项隐藏 | 查看技巧 / View skill，无技巧 / No skill，已装备 / Equipped，装备 / Equip，交换英雄 / Swap heroes，技巧未保存，请重试 / Skill not saved. Try again. |
| 生涯 BP → 英雄搭配 | 切换按钮隐藏，搭配、空列表与返回无文字 | 英雄搭配 / Hero synergy，返回禁选 / Back to draft。蓝方暂无搭配 / Blue team: no synergy yet，红方同理。与{搭档}同场 → 自身{效果} / With {partner} → Self: {effect}。生命不变 / HP unchanged，仅面板 / stats only |
| 完成禁选 → BP → 蓝方交换 | 隐藏 Exchange，只有禁选完成提示 | 交换英雄 · 双方自动选择技巧 / Swap heroes · Skills auto-selected for both。位置 → 英雄 · 技巧 Lv. {等级}，无适用技巧 / No compatible skill，将重置天赋 / Talent will reset，取消 / Cancel。交换后提示双方技巧已重新匹配，保存失败提示重试 |
| 手动 BP 选人窗 | 两种语言均为「英雄选择」「锁定」「返回」 | 英雄选择 / Hero selection，确认禁用 / Ban hero，确认选用 / Pick hero，返回 / Back。选用标题另列位置和昵称 |
| 卡片与双方首发 | 隐藏等级及筛选，只预览所点英雄 | 可选英雄 / Available，熟练度降序 / Mastery ↓，匹配天赋 / Talent match，技巧和天赋 / Skill + talent。禁用显示对方首发最高熟练度，选用显示当前选手熟练度。无适用技巧 / No compatible skill。没有匹配的天赋，仍可选用。 / No matching talent. You can still pick this hero. 多项用 Compatible talents，单项用 Compatible talent |
| 训练后资料 | {英雄} mastery {理解点数} | {英雄} · Hero knowledge {理解点数}，中文沿用「{英雄}理解 {理解点数}」。Mastery 仅表示技巧熟练度 |

20261219-151437 待验。LegacyPlayerCareerDraftView.OpenSkillPicker 按英雄显示实际技巧、星数和效果，首场仅自动装备，空态说明可换英雄或保留阵容。LegacyPlayerCareerResearchView.ShowSelect 恢复选中。LegacyPlayerCareerValidation.Run 与 LegacyPlayerCareerDraftModeValidation.Run 已补断言未执行，待职责 → BP → 蓝方技巧 → 交换、取消、重开，核简英长效果、空态、保存失败及两分辨率。

20261219-101307 待验。原 GenerateCollocationData 按同队有向关系显示。LegacyPlayerCareerDraftView.ToggleLinks 复用战棋 LinkBonus、Bonus 的属性与穿透百分比，提示两名英雄须同场存活，避免把生命配置或面板攻击误作实际收益。切换语言刷新英雄名。LegacyPlayerCareerValidation.Run 和 LegacyPlayerCareerDraftModeValidation.Run 补 CheckSynergy，未执行。待手动禁选空列表、职责 → BP → 搭配 → 交换 → 重开核两语长英雄名、技能等级、数值及 720p / 1080p 换行。

依据见[生涯禁选与研发](modules/player-career.md)。LegacyPlayerCareerDraftHeroPicker 的双方对比和组合筛选为迁移版新增操作。PracticeDraftPool 与 PlayCore 共用 HeroPool，按实际阵容与已学技巧取默认项。PracticeTalentEligible 沿用赛前职业限制，不能匹配仍可锁定。PlayerHeroMastery 与天梯 CreateLadderInput 同看适用技巧最高等级，具体普攻仍由棋盘原规则选择。LegacyPlayerCareerView 资料读取可用于研发的 HeroUnderstanding。

待验。自由时间 → 赵峰 → 战队训练赛 → 手动禁选 → 重开继续 → 赛前技巧，另查训练和天梯选人。LegacyPlayerCareerValidation.Run、LegacyPlayerCareerDraftModeValidation.Run、LegacyPlayerCareerResearchValidation.Run、LegacyPlayerCareerLadderValidation.Run 已增断言，尚未执行。待两语实屏核对 720p / 1080p 下拉项、长昵称、技巧效果、天赋换行及卡片点击。

20261218-170002 交换待验。原 OnExchangeItemClick 为换英雄，选手与职责留在原位。LegacyPlayerCareerDraftView.OpenExchange、PlayCore 按接收者显示最高适用技巧，ExchangeResetsTalent 仅对不兼容的自选天赋预警。首场职责 → BP 与晚间自定义 BP 分别在 LegacyPlayerCareerValidation.Run 和 LegacyPlayerCareerDraftModeValidation.Run 增简英标题及取消断言，未执行。待 720p / 1080p 长技巧、无技巧、天赋警告、失败提示和返回实屏。

### L014 · 杯赛选报、奖励与回执 · 2026-12-21

**20261221-092353 · 待验**　赛程奖金页「确认奖励信后入账 / Confirm the reward mail to collect」→「可在杯赛结算或奖励信领取 / Claim in Cup results or the reward message」。LegacyOpeningCupView 按 L005 同步两个入口。1004「杯赛积分  +{分值} / Cup points  +{points}」→ 原版 title_points 标题「杯赛积分 / Cup points」，CupPoints/Value 单列「+{分值}」，沿用积分图标。LegacyOpeningMailbox.CupRewards 不改变到账值。待 RunCityCupRegistration 及额外 LegacyOpeningCupRewardValidation.Run，简英 720p / 1080p 核无赞助、未达标、往届回看、底栏和长品牌。

**20261220-142514 · 待验**　赛程原信过期后无按钮 →「归档回执 / Archived receipt」「返回杯赛 / Back to cup」。回执日期 →「结算日 / Settlement date」，与「已入账 / Credited」分列，名次奖励跨日另显领取日。LegacyOpeningCupView.Settlement 按届查 1004，原信超过 30 天且已领只查回执。LegacyOpeningMailbox.CupRewards 已领金额查账见 L017。待 ValidateCupSettlementLink、ValidateClaimDate 及简英双分辨率核赛程返回、自动领取、长日期和过期。

**20261219-200002 · FPS 赛后赛事详情 · 待验**　原 GameEndResult「战队、杯赛等级、奖金」在迁移战报简英均缺失 →「参赛队伍 / Teams、杯赛级别 / Cup tier、总奖池 / Prize pool」。原 UICupIcon、UICompetitionIcon 取参赛总数及赛事总奖金。ShowCompetition 沿用报价卡四档译名与设置币种，杯赛按首阶段计队数，联赛不显示杯赛级别，友谊赛只列两队。待 RunCityCupRegistration 核 1004 的 8 队、地区杯、60000 基准金额与图标，RunFpsMatchMail 核友谊赛和联赛，简英双分辨率核长名及币种。

**20261219-192356 · 待验**　经营 → 结算 → 1004，新增「查看奖励信 / View reward mail」「打开原信并领取 / Open message & claim」「查看回执 / View receipt」，依自动确认和已领状态选择。原「赞助奖金 / Sponsor bonus」→「赞助奖金 · {品牌} / Sponsor bonus · {brand}」，加「奖金明细 / Prize breakdown」。跨日「奖励已入账 / Reward credited」→ 追加实际领取日期，遵循日期设置。依据 UIEmailContentCupPersonalEnd、LegacyOpeningMailbox.CupRewards 和 TryClaimOn。待核简英 720p / 1080p 金额、品牌、分区、读档日期与回跳。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 1004 杯赛结算 | 杯赛奖金、赞助 / Prize, Sponsorship 同行，仅确认领取 | 杯赛奖金 / Cup prize、赞助奖金 / Sponsor bonus、现金合计 / Total cash 分行。上次参赛 / Last entry 标年份、名次、奖金合计、积分。查看下一封待领 / Next unclaimed 或打开并领取下一封 / Open & claim next |
| 1004 往届 | 仅上次参赛 / Last entry 摘要 | 查看上次参赛明细 / Previous entry details、往届记录（只读） / Past entry (read-only)、返回原信 / Back to message。标题日期取该届结算日 |
| 月初报名 | 跳过本月 / Skip month | 跳过此信 / Skip letter。提示清空选择，截止前仍可从日历报名。已选 {n} 项 / 1 cup selected 或 {n} cups selected |
| 赛事冲突 | 报名开放 / Registration open，或报名当前不可更改 / Registration cannot be changed right now | 详情 / Details 区分已报名冲突 Dates overlap with {name} (registered). 与暂选冲突 Dates overlap. Deselect {name} first.。选择 / Select、取消选择 / Deselect 仅改暂选，返回邮件确认报名 / Register |
| 奖金与积分 | 仅在结算信显示本队奖励 | 名次奖励 / Prizes，单档 Rank、区间 Ranks，1 cup point 或 {n} cup points。结算日、奖金和赞助分列。查看奖励信 / Reward mail、打开即领取 / Open & claim、查看回执 / Receipt |
| FPS 杯赛 → 赛事详情 / Cup details | 仅赛前总览的比赛时间 | 本届首日 – 末日，冠军 / 1st、亚军 / 2nd、季军 / 3rd 或 3–4 名 / 3rd–4th，金额为每队所得 |
| 普通杯赛详情 | 赛程 / Fixtures，分组只列积分榜，比分未标单位 | 总览 / Overview、赛程 / Schedule、待定 / TBD、每队奖金 / Prize per team、本队 / Your team、全部赛程 / All fixtures、小组赛程 / Group fixtures、淘汰赛 / Knockout、查看战报 / Report。FPS 回合 / Rounds、地图 / Maps |

20261219-010002 待验。旧信超出 30 天后摘要不能核对赞助分账。LegacyOpeningMailbox.CupRewards.UpdateCupRewardPanel 按同杯前次记录切换，保留原信领取状态，历史页不提供领取或下一封。邮箱 → 比赛 → 结算 → 上次参赛 → 返回，ValidateRewardSequence 未跑，简英双分辨率待查日期、长品牌、奖金和按钮。

20261218-151439 待验。原 UIEmailContentCupPersonalEnd 对照近期名次并分列款项，PreviousResult 取同杯更早的最近记录，未参赛不补排名。现金合计含赞助，积分单列。LegacyOpeningMailbox.CupRewards 按 CupSecretaryEnd 区分手动与自动，下一封为迁移扩展。邮箱 → 比赛 → 结算，RunCityCupRegistration、RunCupSponsorBusiness 已补断言，未跑。跨年、日期与币种、简英双分辨率截断待实屏。

20261218-050002 待验。UICupOverView 与 OpeningCup.Draw 对照，暂选不抽签。RefreshOverview 使用本届 FormatDate、FormatMoney 和实际 BO 赛制。BindRecord 按左右队顺序显示，本队 FPS BO1 为回合，系列赛及 AI 胜图数为地图。RunCityCupRegistration 补中英名单、待定、单图与 1–1 分图往返，另查 LegacyOpeningShanghaiCupValidation.Run 多组翻页。未覆盖淘汰阶段切换、长队名、币种、各日期顺序及简英双分辨率。

20261218-012649 待验。GetCupPreview 取本届赛程日期，BindEdition 复用 FormatDate、FormatMoney、Catalog.Cup.Prize，淘汰赛三四名按实际分摊值显示，零金额行隐藏。ValidateFpsCupSponsors、ValidateFpsWorldCups 补普通杯赛和世界赛详情往返，未覆盖全部日期顺序、币种及双分辨率。

依据 CfgCompetition 的 CfgCup、CfgCupScore 与 LegacyOpeningCupRewards.Catalog.Cup。按 Prize 和 Points 合并相同名次档，沿用 FormatMoney、FormatDate 及原赛事译名。LegacyOpeningCupRegistration.Confirm 才创建赛程，跳过不关闭日历报名。LegacyOpeningMailbox.OpenCupReward 依 CupSecretaryEnd 自动确认设置领取。详情与奖励信直达为迁移版新增入口。

待验。RunCityCupRegistration 的 ValidateRegistration、ValidateFps、ValidateCupSettlementLink 已增断言，尚未执行。另查同日多信、冲突赛事名、跨年回执、不同币种和日期顺序，简英 720p / 1080p 长行及按钮截断待实屏确认。

### L015 · 生涯餐厅和训练计划商店、背包使用、选人和晨练结算 · 2026-12-20

20261220-161431 待验。神秘人购买 → 次日晨练 → 计划排序、选人 → 重开训练回执 → 领奖。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 计划列表 | 固定降序，确定 / Confirm | 等级降序 / Level (high to low)、等级升序 / Level (low to high)，选择英雄 / Select hero |
| 单次训练 | {职业}理解 / {role} knowledge，品格点数 / Trait points，数值栏混排 -12 Integrity | {职业}英雄理解 / Hero knowledge ({role})，{品格}（本级可用 {n}）/ {trait} ({n} available at this level)，粉丝（现有 {n}）/ Fans ({n} available)。扣除数量单列负值 |
| 训练回执 | 返回 / Back，只显示奖励 | 领取奖励 / Claim rewards。计划名下列行动力 -{n}（剩余 {m}）/ Stamina -{n} ({m} left)，有额外费用再列粉丝 / Fans 或 {品格} -{n}（本级剩余 {m}）/ {trait} -{n} ({m} left at this level)。写盘失败显示「奖励未保存，请重新领取。 / Rewards not saved. Try claiming again.」 |

依据 UICareerTrainPlanSelect.OnSortChanged、UICareerTrainResult.Open 和 Close、StatusTrait、ChargeCalendarTraining、SettleTraining。职业限定可选英雄，理解只发给所选英雄。开回执时已扣费，领取时发经验和理解。LegacyPlayerCareerCalendarValidation.Run → VerifyTrainingShops、LegacyPlayerCareerValidation.Run → ValidateStandalonePlayerCareer 已补排序、扣费、重载及失败重试断言，未运行。待核简英 720p / 1080p 末卡长名、下拉、日期、费用与失败提示。

20261220-141412 待验。原背包仅改按钮「确认使用 / Confirm use」→ 选人显示「预计 / Preview」及压力、精神前后值，封顶或触底无收益时显示「无变化，仍消耗 1 份 / No change. Uses 1 serving.」。自用「自己食用「{食品}」×1？ / Eat this yourself?    {food} ×1」，队友「将「{食品}」×1 给 {昵称} 食用？ / Give this to {nickname}?    {food} ×1」。确认使用 / Confirm use 或取消 / Cancel。原「自己已食用{食品}。 / You ate Deluxe lunch box.」→「你已食用「{食品}」。 / You ate a deluxe lunch box.」。队友用 {nickname} ate {serving}.，面条和鸡翅用复数，不加 a。失效时「无法使用该食品。 / This food is unavailable.」。

依据原 UICareerBagPanel.OnConfirm_Use 每次扣一份，LegacyPlayerCareer.PreviewFoodUse 与 TryGiftFood 共用 FoodTradeCheckpoint，结果按 FoodRecipientStats 实值。LegacyPlayerCareerCalendarValidation.Run、VerifyFoodWeekend、VerifyTrainingShops 已补餐厅选人、本队和本人使用、书店返回断言，未运行。待简英 720p / 1080p 核对长昵称、无变化提示、失败重试和结果字幕。

20261219-070859 新增，待验。原「确认购买 / Confirm purchase」「确认出售 / Confirm sale」「支付 / Pay」再次点击 → 独立问句「支付 {total}G 购买「{name}」×{n}？ / Buy {name} ×{n} for {total}G?」「出售「{name}」×{n}，获得 {total}G？ / Sell {name} ×{n} for {total}G?」「支付 {price} 解锁「{plan}」？ / Spend {price} to unlock {plan}?」。确认支付 / Pay、确认出售 / Sell、取消 / Cancel。按 UICareerStore.OnConfirm 与 LegacyPlayerCareerFoodView.ShowTransaction 区分半价回收、金币及粉丝（1 fan / fans），写入失败时同屏提示重试。LegacyPlayerCareerCalendarValidation.Run 待验餐厅、书店与酒吧，简英双分辨率待实屏。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 商店买空或钱不足 | 售罄仍列 ×0，购买变灰 | 本店商品已售罄。 / Sold out. 或购买后须至少剩余 1G。 / You must have at least 1G left after buying. 数量 / 库存、数量 / 持有分别对应 Quantity / Stock、Quantity / Owned |
| 背包与选人 | 背包里没有商品。 / Your bag is empty.，确认赠送 / Confirm gift | 食品 / Food、道具 / Tools 分别显示没有食品。 / No food.、没有道具。 / No tools.。使用 / Use → 自己食用 / Use on yourself 或赠送给 {昵称} / Give to {nickname} → 确认使用 / Confirm use |
| 使用结果 | 已赠送给 {姓名}。 / Given to {name}. | {昵称}已食用{食品}。 / {nickname} ate {food}.，本人用 You ate {food}.。压力 / Stress、精神 / Spirit 均按使用前 → 使用后列实际值 |
| 神秘人对话 | 再来找我把、恩，你的、方案你想要吗、好处哦,呵；Trade me some of those fans… | 再来找我吧、嗯，你的、方案，你想要吗、好处哦，呵。保留 {ability:0} 等原键与等级。英文拒绝保留 Ha ha!，酒吧恢复调侃和笑声 Even a huge following won't do you much good. Trade me some fans for something useful. Heh heh… |
| 解锁计划 | 购买 / Buy、余额不足 / Too few fans、已购 / Owned | 现金购买 / Buy，酒吧兑换 / Exchange，支付 {费用} / Pay {cost}，兑换后须至少剩余 1 名粉丝。 / You must have at least 1 fan left after the exchange. 已解锁{计划}。 / Unlocked {plan}. 售罄提示与商人道别按当月显示 |
| 训练消耗与切页 | 经验、理解、体力和负数品格混排，未区分解锁与训练 | 解锁费用 / Unlock cost，剩余计划 / Plans left。按每次一名英雄列经验 / XP、英雄理解 / hero knowledge、体力 / stamina 和本级可用品格进度或粉丝。解锁后余量按 1 fan / {n} fans。出售 / Sell、背包 / Bag、训练计划 / Plans 可往返 |

依据 UICareerStorePanel.ShowGood、UICareerBagPanel.OnClickConfirm 和 UICareerTeamMemberSelectItem.Show。LegacyPlayerCareerFoodView 沿用 BuyableFoodCount 的严格余额限制、半价出售和一次消耗一份。说明列配置增减，FoodRecipientStats 读实际开赛状态，区分上限截断。待验。LegacyPlayerCareerCalendarValidation.Run 已加周五购买、页签、取消返回和周日两人使用读档断言，未运行。另查余额提示、英文自用、长昵称、双语 720p / 1080p 截断。

20261218-021949。依据 TrainingShop.DialogueLine、CanBuyTraining 的严格余额限制、TrainingUseCost、TraitProgress、PurchasedBeforeTraining。商店准入品格与训练时扣的德行进度分开，酒吧卖食品仍收 G。LegacyPlayerCareerCalendarValidation.Run → VerifyTrainingShops 已补书店拒绝、英文购买及重试、中文酒吧和次日训练，未运行。待实屏核两个时段的长句、临界余额、售罄再访、快捷键及简英双分辨率。状态待验。

20261218-220009 待验。本队资料无入口 → 使用食品 / Use food。FoodView.ShowForMember 预选当前成员，沿用自己食用 / Use on yourself 或赠送给 {昵称} / Give to {nickname}、×1、确认使用和压力、精神前后值。普通背包仍需选人。VerifyFoodWeekend 补中文取消、重选、确认和读回，未跑。待英文长名、空包和整档重启。

### L016 · 生涯社交手机与外出动态 · 2026-12-19

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 日程 → 社交 | 关闭 / Close，社交工资 / Social pay，满级省略下一级 | 返回 / Back，工资加成 / Salary bonus +{n}G，粉丝 / Fans 与下一级 / Next level 分列，满级显示 — |
| 自由活动 → 地点或地图 | 只显示粉丝数，无法主动查看动态 | 社交 / Social，下一行显示当前称号，徽章内为等级。返回 / Back 或 Esc 保留原地点或地图层级 |
| 外出、NPC 动态 | 单条正文或三条合并，英文固定 {n} fans | 按 MM/dd HH:mm 显示发帖时间，正文与带正负号的粉丝变化分行，±1 fan，其余 {n} fans，零变动留空。升级到 / Promoted to、降级到 / Demoted to 后接当时等级和称号。暂无动态 / No posts yet. |

20261219-090002。依据 UICareerMain.OpenSNS、OnFansChange 和 LegacyPlayerCareerFreeTimeView.RefreshProfile，复用 SocialTitle，区分称号、等级和粉丝。待验。LegacyPlayerCareerCalendarValidation.Run 增补采访后读档的 Social、Newcomer 和等级 2，待简英实屏核长地点名与 Established creator。

20261218-040830。依据 UICareerSNSInfo、UICareerSNSNotice、EMCareerRole.SNS_LEVEL_SALARY 与 LegacyPlayerCareerSocialView.BindNotice。工资仅列等级附加额，动态按存档展示，剧情沿用原继续或选项。待验。LegacyPlayerCareerCalendarValidation.Run 已补书店、采访升级和推广后历史断言，未运行。待查英文长帖、单复数、满级、降级、NPC 手机和双分辨率截断。

### L017 · 赛季收支、比赛净额与回单返回 · 2026-12-20

**20261220-170003 · 当前财务与工资回单 · 待验**

| 入口 | 原文 | 新文 |
| --- | --- | --- |
| 主页资金 → 当前财务 | 资金可支撑 / Payroll coverage，{n} 个月 | 按当前月薪可支付 {n} 个月 · 不含设施维护费和奖金 / 1 month of payroll covered 或 {n} months of payroll covered · Excludes upkeep and bonuses。月薪为零时显示暂无固定工资支出 / No payroll |
| 支出明细 | 每月合同工资 / Monthly salaries、替补工资小计 / Reserve salaries、每月合计 / Monthly total | 每月工资（含替补） / Monthly salaries (incl. … for reserves)，设施维护费 / Monthly upkeep，每月支出估算（工资与维护费） / Estimated monthly salaries and upkeep。负数逐人、逐室列示，基地免维护费 / Exempt |
| 工资及维护费 → 财政邮件 | 原无直达 | 工资账单 / Payroll，含冠军奖时为工资及冠军奖 / Pay & title bonus，维护费账单 / Upkeep。出票日、支出金额后显示待付 · 查看账单 / Unpaid · Review bill，打开并支付 / Open & pay，已付 · 查看回单 / Paid · View receipt。无可见信按设置区分暂无账单 / No recent bill 与邮件已关闭 / Mail disabled |
| 赛季财务 → 选手与职员工资 → 月末工资账单 | 月末工资账单 / Monthly payroll 仅列总额 | 工资回单 · 入账 / Payroll receipt · Posted 后接日期和页码，本月已付合计 / Total paid for the month。工资和冠军奖分行，合计覆盖所有页 |

原 UIGameMain.UpdateFinanceStatus、UICurrentFinance.UpdateCost 用工资计算可支付月数。LegacyOpeningFinanceView.UpdateFunds 另按 FacilityMaintenance.EstimateOn 计已完工房间月费，估算不含一次性冠军奖。按钮按原票面与自动确认设置显示，沿用 FormatDate、FormatMoney。工资按 Payroll.PostStatement 记月末，维护费按 TryPay 记支付日，均不改原流水标题。待财务专项 VerifyCurrentFinanceBills、VerifyLeagueTitlePayroll、VerifyFinanceView 及简英双分辨率实屏核对单月、长姓名、多币种、自动付款提示和回跳。

**20261220-142514 · 待验**　经营结算、1004 奖金行和归档回执原仅显示金额 → 已入账正额追加「查看流水 / View transaction」。无法唯一定位时提示「无法唯一匹配这笔流水，请在赛季财务中核对。/ No unique transaction found. Check season finances.」。LegacyOpeningSeasonFinanceView.LocateCupPayment 按领取日分赛事奖金与赞助收入，RecordedAward 和 CupAt 双向查重，零额和合计无链接。待 VerifyFinanceView、ValidateIndistinguishablePrizes、ValidateCupSponsorBusiness 和简英 720p / 1080p 查选中行、币种与金额点击。

**20261220-130001 · 待验**　合同回单「选择下一笔待领款后可在此领取。/ Select the next unclaimed payment to collect it here.」→「点选款项查看详情，待领款需单独领取。/ Select a payment for details. Claim each unpaid item separately.」。原单一日期 →「入账 / Posted」「通知 / Notified」，按 Entry.LedgerDay 与 dayTicks 区分续季款延迟领取。联赛奖金原无回单 → 在信期内查 903，过期显示「联赛奖金回执 / League prize receipt」、名次、场次、胜场、到账日，按同季 904 提供「查看赞助明细 / View sponsorship」。LegacyOpeningSeasonFinanceView 沿用原账键和货币换算。待 VerifySponsorReceiptCollection、VerifyPrizeLedgerRoutes 及简英 720p / 1080p 查长品牌、双日期、多笔明细、选中行和大额。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 资金 → 赛季财务 | 上赛季 / Previous、下赛季 / Next 逐季切换 | 保留翻季并提供 {年} 春季 / Spring 或夏季 / Summer · {联赛简称} 下拉选择。选择收支科目查看流水 / Select a category to view transactions，查看全部流水 / All transactions |
| 比赛款 | 比赛收入 / Match income，负数也标收入 | 总览按符号分列比赛净收入 / Net match income、比赛净支出 / Net match costs，合并分类为比赛收支 / Match finances，流水事项为比赛净额 / Net match result |
| 赞助等回单 | 返回流水 / Back to report | 返回流水 / Back to transactions，流水页另设返回赛季总览 / Back to season overview |

20261218-061202 待验。UISeasonFinanceReport.Open 按赛季选报表。LegacyOpeningMatchMail 按 revenue − bonus 入账，LegacyOpeningFinanceLedger.Valid 允许正负比赛净额。LegacyOpeningSeasonFinanceView 仅改展示，保留旧账键名和货币换算。资金 → 赛季财务 → 跨季查赞助回单、正负比赛款 → 返回。LegacyOpeningFinanceLedgerValidation.Run → VerifyFinanceView 已补断言，未运行。待简英双分辨率核对长联赛名、符号、大额、下拉与回单按钮截断。

### L018 · 生涯外出地图、状态、本队、对手、全部英雄和人物关系 · 2026-12-26

**20261226-104000 · 英雄悬浮资料，待验**

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 全部英雄 → 职业筛选 → 悬停 → 右键详情 | 迁移未显示原提示窗。原预制体占位为生存能力、输出能力，移动栏也写输出能力 | 伤害类型 / Damage（魔法 / Magic、物理 / Physical），攻击范围 / Range、移动范围 / Movement（{n} 格 / 1 tile 或 {n} tiles），强势期 / Power spike、英雄职业 / Roles |

原 UICareerChampionDetail.Show 取伤害标签、射程、移动、强势期及职业分数。LegacyPlayerCareerHeroCatalogView.DrawProfile 共用详情取值，不将占位文字当作实机原译。LegacyPlayerCareerCalendarValidation.Run → VerifyNextOpponent 补简中双职业、范围、收窗和返回。未运行，待简英双分辨率对照长英雄名、职业、范围和浮窗遮挡。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 关系 → 选人 | 原版激发感悟 / Stimulate feelings、下一级 / Next level，迁移入口隐藏 | 关系 / Relationships、关系奖励 / Relationship rewards、好感 {n} / Affinity {n}、最高级 / Max。无关系时提示先外出交谈 |
| 关系 → 地点 → 人物 | 无快捷入口 | 前往{地点} / Go to {location}、当前时段无法拜访 / Unavailable at this time。到场后点人交谈 |
| 关系列表 → 天赋 → 适用英雄 | 查看适用英雄 / View compatible heroes，只有职业、消耗及范围 | 查看适用英雄与效果 / View compatible heroes and effects，升级回执提示外出时点关系奖励。手操 / Manual 区分施法范围，消耗 {n} 精神 / Spirit cost {n}。查看金币加成 / Show gold bonuses 与查看天赋效果 / Show talent effects 可切换 |
| 适用英雄或赛前天赋 → 切换预览等级 | 无 | 预览等级 {n} · 切换 / Preview Lv. {n} · Change，英雄 {n} 级 · 不含金币和技巧加成 / Hero Lv. {n} · No gold or skill bonuses。沿用 L004 施法者、目标、基础伤害、触发率、目标死亡条件及回合单复数。暂无战棋效果预览 / No chess preview available |
| 关系升级 → 读档继续 | 新的关系建立 / New relationship building、获得新的天赋操作 / Get new talent operations，原隐藏按钮继续研发 | 建立了新的关系 / New relationship、关系等级提升 / Relationship leveled up、等级 {n} / Lv. {n}、获得新天赋 / New talent、解锁新技巧效果 / Skill effect unlocked、继续 / Continue |

20261220-121754 待验。按原 UICareerNavRelationTalentItem → EMCareerUtility.GetTalentDescription，LegacyCareerTalentWindow 使用 PreviewHeroTalent、DescribeTalent 和战棋 EffectLine。预览取英雄 1、6、12、18 级的自身属性，伤害为减免前基础值，旧编号无公式时不代换。VerifyRelationshipCatalog 补英文震荡突刺、翻页、等级与金币切换，LegacyCareerChessTalentValidation.Run → CheckRelationshipTalents 补 25 项一级效果一致性，均未运行。待简英 720p / 1080p 核多效果、百分号、长句与搭配返回。

20261220-102840 待验。原 UICareerNavRelation 只列已结识人物与已获奖励。LegacyPlayerCareer.NpcStories 的 RaiseLevel 已提交等级，回执按 PendingRelationshipLevel 原值显示。RelationView 用本名和昵称区分人物，按 RelationshipLocation 决定能否前往，ManualTalentReach 按手操施法距离区分全体效果与全场施放。奖励名与属性增量沿用 NpcAwardName。LegacyPlayerCareerCalendarValidation.Run 中 VerifyCoachRelationship、VerifyRelationshipCatalog、VerifyHighRankRewards 已补断言未运行。待实测简英 720p / 1080p 的昵称、英文长效果、禁用态、选中条、空格继续与回执重开。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 查看地图 → 城市 → 返回原地点 | 三个按钮均附文字 [Q]，仅列表显示地点 | 原 Q 图标配查看地图 / View map、城市地图 / City map、返回原地点 / Return to location。15 个点位沿用列表双语地名 |
| 晚间训练室 → 已有预约 | 拜访教练 / Visit coach | 查看教练预约 / Coach appointment，无预约保留原文 |
| 教练 → 赛前准备 | 下一场比赛的对手是IGG / We're playing IGG next.　只有赢得这场比赛我们才有资格参加地区赛预选赛 / We need to win to enter the regional qualifiers. | 今天咱们研究一下{nextmatch:team}。 / Let's study {nextmatch:team} today.　这队不好对付，咱们得提前做准备。 / They're tough. We need to be ready. |
| 教练 → 战队训练赛 | 大伙过来一下，我们准安排训练赛了。 / Gather round, everyone. We're setting up a scrim. | 大伙过来一下，咱们准备打训练赛了。 / Gather round, everyone. We're getting ready for a scrim. |

20261219-211741 待验。FreeTimeView 与 MapSite 共用 DisplayName，Btn_exit 自带 Q。CoachAppointmentAvailable 决定先开短信还是直接交谈。CoachCopy 更正漏字和固定队名，Substitute 按 CareerUpcomingFixture 取备战队名，早期对应 CrazyPink，日历卡 TryNextFreeTimeMatch 另含 FFG 资格赛。保留原剧情键与名单规则。CalendarValidation.Validate、CheckMapSite、VerifyMapCoach 已补断言，未运行。待测有预约分支、后续赛程队名、简英 720p / 1080p 地点长名与对白换行。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 全部英雄 → 职业筛选 | 无全表，仅队员英雄池 | 全部英雄 / All heroes，英雄理解 / Hero knowledge，最高星级适用技巧 / Best compatible skill，暂无适用技巧 / No compatible skill |
| 查看详情 → 翻页、搭配头像、返回 | 无 | 英雄资料 / Hero details，基础属性与成长 / Base stats and growth，{n} 格 / {n} tiles，+{n}/级 与 +{n}/Lv，{n} 金币 / {n} gold，友方 / Ally，敌方 / Enemy |
| 全部英雄 → H 或技巧克制 | 无 | 技巧克制 / Skill matchups，近身 / Melee，爆发 / Burst，远程 / Poke，辅助 / Support，普通技巧 / Basic skill |
| 外出 → 状态 → 本人 | 仅累计属性，无状态入口 | 状态 / Status，社会属性 · 本级可用进度 / Traits · Available points this level，查看详情 / View details，返回 / Back |
| 状态 → 赛程、社交 | 无 | 下一场比赛 / Next match，暂无比赛 / No upcoming match，1 day left 或 {n} days left，工资加成 / Salary bonus，+{n}G |

20261219-190002 新增，待验。LegacyPlayerCareerHeroCatalogView 按 UICareerNavHero 筛职业，英雄名沿用 CareerHero，职业沿用研发表。最高星级为可用技巧，不代表已装备。资料读基础成长、关键等级、角色评分、金币和搭配，非本场加成。帮助说明辅助不参与克制，普通技巧出手不计算克制、受三类攻击伤害增加 20%，见 L004。VerifyNextOpponent 补中文筛选与英文帮助、返回，未运行。待简英 720p / 1080p 核对长名、星级、百分比、帮助箭头和换行。

20261219-170655 待验。LegacyPlayerCareer.Outings.StatusTrait 与训练支付共用 TraitProgress，按原 EMCareerPlayer.GetCurrentMaxCharacterAbility 显示各级分母 30、60、90、120。CoachRosterView.ShowStatus 使用当前值 / 上限、升级所剩 EXP 和下一档粉丝总数。VerifyNextOpponent 补英文赛日及属性，Validate 补中文用餐返回，未运行。待简英 720p / 1080p 看长称号、数值、按钮和空赛程。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 地点 → 区域 → 城市 | 上一级 / Back，城市无返回原地点入口 | 查看地图 [Q] / View map [Q]、城市地图 [Q] / City map [Q]、返回原地点 [Q] / Return to location [Q]。顶层标题为城市地图 / City map |

20261219-051108 待验。原 UICareerMain.OnExit 按层返回，LegacyPlayerCareerFreeTimeView.NavigateMap 依据所在层标明下一步。午间快餐店跨区返回与英文顶层提示已加断言，未运行。待查晚间、长地名和资金栏、简英双分辨率及弹层按键。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 赛程卡 | 无入口，原节点拼接“与对手…比赛” | 查看对手 / Scout 后接队名。{n} 天后 / 1 day left 或 {n} days left，日期 M月d日 / MMM d |
| 对手资料 → 比赛天赋 | 仅名称 | 消耗 {n} 精神 / Cost {n} spirit，有英雄条件时另列需要…英雄 / Requires … |

20261218-181606 待验。UICareerMain.OnDateChanged 从次日找比赛，OpenOpTeam 只查阵容。LegacyPlayerCareer.Calendar 按实际赛日倒计时，FreeTimeView 绑定日期和队名。CoachRosterView 取 ReleasedTalentId 对应的 TalentCost 和 TalentRequirement，不改存档。LegacyPlayerCareerCalendarValidation.Run → VerifyNextOpponent 已补 FFG、LG 简英日期、单复数及 FFG 中文消耗断言，未运行。待核英文天赋条件、翻人和双分辨率截断。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 本队 | 无入口 | 我的战队 / My team。队员按剧情译名，如王豪成 / Wang Haocheng，保留昵称和自建名 |
| 资料 → 经验 | 英文仍显示“下一级”，套用整级所需值会忽略本队已获经验 | 下一级 / Next level，{n}EXP。本队按 UICareerTeamMember 向上取整升级还差的经验 |

20261218-220009 待验。CoachRosterView.ShowTeam、RefreshCondition 使用 ActorName 和 LadderMemberProgress。VerifyNextOpponent 补英文入口后翻遍全员、半身像、译名、下一级和不写档检查，未跑。待简英两档分辨率核对长名、经验和消耗。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 外出 → 我的战队 → 队员卡 | 直接打开主角资料 | 查看详情 / View details、返回 / Back。沿用 Lv.{n} 和位置译名，姓名与资料页一致 |

20261219-020616 待验。原 UICareerNavTeam 默认选首人，CoachRosterView.ShowList 按 TeamMembers 排列，选中卡再次点击或按空格进入资料。VerifyNextOpponent、VerifyFoodWeekend 已补简英按钮、选中、食品及返回断言，未运行。待简英 720p / 1080p 核长名、位置、底栏和滚动后热区。

### L019 · 生涯宿舍电脑保存、返回与放松 · 2026-12-19

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 中午 → 宿舍 → 电脑 | WORD_1101 准备用电脑做什么？WORD_1103 什么都不做 | 准备用电脑做什么？ / What would you like to do on the computer?　保存游戏 / Save game，返回宿舍 / Back to dorm |
| 日历中午 → 电脑 → 放松 | 午休最多可减轻 20 点压力 / A nap relieves up to 20 stress. 原 WORD_1102 简单放松一下 | 在宿舍午睡或用电脑放松，最多可减轻 20 点压力 / Nap or unwind at the dorm PC to relieve up to 20 stress. 按钮为简单放松一下（到晚上） / Unwind until evening |
| 放松 → 回执 | WORD_1104–1108 未接电脑路径 | 沿用玩游戏、浏览新闻、看电影、稍微放松、时间过去五句。英文依次为 You played games for a while… / You caught up on the news… / You watched a few movies… / You feel a little more relaxed. / Time flew by. |
| 选槽 → 确认 → 返回 | 仅有读档，无操作反馈 | 新建存档 / New save，当前 / Current，覆盖第 {n} 个存档？原进度将丢失。 / Overwrite save {n}? Its progress will be lost. 成功提示自动保存仍用当前槽，失败提示检查目录并重试。读档增加宿舍 / Dorm 和本机保存时间 MM/dd HH:mm:ss，游戏日期另列。 |

20261219-001442 待验。原 DT_PlayerComputer 的节点 17 第三项通往 95 OpenUISave，EMCareerActionManager 打开 Save 模式，按实际动作修订，另设无副作用返回。LegacyPlayerCareerRoomView 和 LegacyPlayerCareerTitleSaves 按选中卡号提示。RunPracticeSettlement 已加简英按钮及副本断言，未运行。待实屏核对简英双分辨率长昵称、覆盖警告、读档日期与返回。

20261219-040002 待验。DT_PlayerComputer 的 NextTime 消耗中午，LegacyPlayerCareerView.NoonSummary 保留当前压力、上限和 BedroomStressRelief，回执用实际扣减。RunPracticeSettlement 补两种语言按钮，LegacyPlayerCareerInterviewValidation.Run 补英文日历操作和重开。原图属性量取未赋值的 myInteger_A，未显示随机属性 +0，待核发行版表现。未运行，待简英双分辨率查选项、压力提示和宿舍读档行。

### L020 · 联赛轮次、胜率与系列赛入口 · 2026-12-26

**20261226-114000 · 待验**　经营 → 成绩奖金 → 战队赛季结果 903。已到账行「联赛奖金 / League prize」→「联赛奖金 · 查看流水 > / League prize · View transaction >」，点标题或金额按实际领取日定位。未能唯一匹配时显示「联赛奖金 · 无法定位流水 / League prize · Transaction unavailable」。LegacyOpeningMailbox.TeamSeasonResults、LegacyOpeningSeasonFinanceView.LocateTeamPrize 复用 RecordedTeamPrize，不改变金额、日期格式或确认键。未领、零奖金和财务来源保留原标签。待 Finance 的 VerifyTeamPrizeFromBusiness、VerifyPrizeLedgerRoutes 和简英 720p / 1080p 核热区、长金额及回原信。

**20261220-130001 · 待验**　战队结果 903 中关闭 904 邮件时，灰色「前往经营领取 / Claim in Business」→「领取赞助奖金 / Claim sponsor bonus」，到账后「已到账 / Paid」→「赞助奖金已到账 / Sponsor bonus paid」。LegacyOpeningMailbox.TeamSeasonResults 仅手动调用本季赞助款 TryClaim，独立于联赛奖金确认。待 VerifyPrizeLedgerRoutes、简英 720p / 1080p 检查双行金额、两笔状态和返回原流水。

**20261220-110001 · 待验**　战队赛季信状态「已确认 / Confirmed」→ 有奖金时「联赛奖金已到账 · {日期} / League prize paid · {date}」。无奖金未确认「待领取 / Unclaimed」→「待确认 / Awaiting confirmation」，确认后仍为「已确认 / Confirmed」。LegacyOpeningMailbox.TeamSeasonResults 取 TeamSeason.Data.claimedTicks，按 FormatDate 显示 903 的入账日，不沿用 904 通知日。待 ValidateLeagueSeasonMail、VerifyTeamPrizeFromBusiness 及简英 720p / 1080p 核跨日领取、读档、零奖金、日期顺序与行距。

**20261219-220004 · 待验**　战队赛季结果 903「确认领取 / Claim prize」→ 有奖金「领取联赛奖金 / Claim league prize」、无奖金「确认 / Confirm」、已领「已确认 / Confirmed」。LegacyOpeningMailbox.TeamSeasonResults 按本队赛季号查 904，另列「赞助奖金 · {品牌} / Sponsor bonus · {brand}」。按状态显示「查看待领赞助奖金 / View unclaimed bonus」「打开并领取赞助奖金 / Open & claim sponsor bonus」「查看赞助回执 / View sponsor receipt」，无原信时标已到账或「前往经营领取 / Claim in Business」。新增「返回战队赛季结果 / Back to team results」。联赛奖金按实际领取日，赞助奖金按通知日。待 VerifyFpsPlayoffBonus、ValidateLeagueSeasonMail，简英 720p / 1080p 核奖杯、前三名队徽及奖金、胜率、两笔领款与返回选中。

| 场景 | 修订前 | 修订后 |
| --- | --- | --- |
| 日历 → 积分榜 | 仅排名与积分 | 胜率 / Win %，第 {n} 轮 / Round {n}，未完赛 / In progress，本队战报 / Match report，第 {n} 局战报 / Game {n} report，备战沿用当日动作并标第 {n} 局 / Game {n} 或第 {n} 图 / Map {n} |
| AI 对局及逐轮比分 | 一律 1-0 或 0-1 | MOBA 按左右队实际胜局；FPS 单图沿用，只有胜方的多图显示胜 - 负 / W - L 或负 - 胜 / L - W |

20261219-031031 待验。LegacyOpeningStandingsView 沿用 UICompetitionTeamRankItem 的胜场除以胜负场、百分比取整，零场 0%，平局按实际 Draws。按日期设置显示月日，未赛显示 24 小时制。LegacyOpeningAiResultsView.Score 读 WinnerSide、LosingWins。本队战报指最近已打局，备战指下一局。ValidateCupLanguages、ValidateRoundEntry、CheckView 已加断言未运行，待简英双分辨率核对长队名、动作、日期与局号。

## 待核实

- 2026-12-19 · L003 · BP → 悬停普通系或辅助 II、IV。当前 LostCreeps 要求克制，Common 没有非空克制行。ConsumeBonusHits 只累计友方增攻，原 MobaCorePlayerChampion.GetSkillDamage 也遍历本队，而减攻效果查对侧。提示仅说明当前对线不会触发扣兵收益或敌方减攻，英文对应 cannot deny minion rewards in lane / Enemy attack reduction does not trigger in lane。12 月 29 日发行版实测确认，见文末 L003 补验。

- 2026-12-19 · L005 · Preview-20261219-174956 经理模式 → 商业经营 → 比较第一份杯赛报价。同一测试档简中、英文 720p 和 1080p 三行分别显示「谷歌 / Online 8」「联想 / hai yue」「明基BenQ / basketball fire」，对应图标未随语言切换。LegacyOpeningLeagueSponsors.SponsorLabel 的英文按 ID 11、18、1 映射，简中取原配置。保留现有名称，待对照原版同档的品牌设置和邮件，确认应否统一显示名。见[实屏证据](unity6-ui-restoration.md)。

## 已验证

20261220-230001 夜间回填，限改动前已执行的断言。未覆盖本批新增路径、桌面布局与截断。

- L001、L002、L007 · Transfers 已走过简英简 1 / 2 赛季格式和首个项目的筛选、ValidateMarketLineup，停在 ValidateScoutedTransfer 挂牌资料派单。后续成交、续约与另一项目不计入本次通过。
- L003、L011 · Spectator 通过，含 ValidateSeriesRotation、战报和即时战术恢复。Manager 已走过两项目开档、首赛读回与训练语言分支，停在 ValidateLiveTacticsLanguages 调用 Open，未验证该处切语言。
- L005、L008、L010、L012、L014 · Finance 走过简英简切换中的杯赛比较、公关和产品名称，签约后联赛总览首轮通过，后续组合断言失败，付款次数与视图分开待验。Cups 已走过 ValidateCupLanguages、ValidateRewardSequence，未到后段 FPS 赞助。
- L006 · Replay 通过。Presentation 走到选图首发星条与悬停，下一位未命中。Cups 停在分图无统计提示路径，成长、换人与后续刀局待验。
- L004、L018 · Chess 通过天赋专项。Career 已过训练研究效果数值检查，教练备战改用 {nextmatch:team} 的占位断言待复验，未由此验收后续生涯 UI。
- Frontend、Saves、Staff 分别通过标题和资料加载、本地槽位、职员合同与生命周期专项，不外推至选手合同或整页双语。

20261217-230001 的 Transfers 通过，以下仅回填已覆盖范围，早期段落中的待运行状态以此为准。未验简英 720p / 1080p 实屏。

- L001 的 FormatContractSeasons 简英简往返及 1、2 赛季单复数，ValidateMarketLineup 的报价期限与日期。未覆盖所有续约控件布局。
- L002 的双项目 ValidateMarketLineup、ValidateRenewalLineup 和 MOBA ValidateTransfer、ValidateRenewal 覆盖签约、换人、费用与续约分支。临界余额、单积分及全部币种待验。
- L007 的双项目球探邮件签约、挂牌往返、预选补位、空位和续约补强断言通过，含 ValidateScoutedTransfer、ValidateScoutMailSigning、ValidateListingCover。Finance 的待售交割不在此结论内。

## 新增语言覆盖

- 2026-12-17 · 公关推广报价、连投系数、无增益提示、投放记录、结果信定位与财务回执，见 L012，待验。

- 2026-12-17 · 专项训练的重点、预计结业与资源、指导和训练房加成、停止确认、个人记录、翻页、原信定位及再选计划，见 L011，待验。

- 2026-12-17 · 投资代言报价、屏蔽与续约风险、期款明细、再次安排、204 领取及流水回查，见 L010，待验。

- 2026-12-17 · 设施表、房间效果、施工剩余天数、预估、完工信返回、维护账单与逐房间回执，见 L009，待验。

- 2026-12-17 · FPS 回合记录、沿用战术、查阅与定位、BO3 确认、分图备战、战报切换、逐图成长和局间换人，见 L006，待验。

- 2026-12-16 · 联赛赞助剩余次数与预计日期、无续季款、待领笔数、合同收支明细和返回流水 / Back to report，见 L008，待验。

- 2026-12-16 · 生涯战棋右键及「参战详情 / Combatants」→「遭遇战已暂停 / Encounter paused」→「返回战棋 / Resume encounter」，含双方英雄、行动条、遭遇统计、装备及天赋、精神不足与选招提示。见 L004，待验。

- 2026-12-16 · 挂牌积分差额、费用回执、球探考察范围及禁用原因、按人查价、入队选位与名单变化反馈，见 L002、L007，待验。

- 2026-12-16 · FPS 下局预览、已安排与实际执行日志、清单支出、恢复自动、换边及加时每人资金，见 L006，待验。

- 2026-12-16 · 杯赛赞助三列报价、查阅条款、当前杯赛档位、两项目锁定时点及奖励信的品牌、目标与次数，见 L005，待验。

- 2026-12-16 · 生涯战棋「撤退 / Retreat」及禁用原因、无伤行动进度、抓人与天梯后果。当前行动者与悬停棋子显示位置、等级、生命、精神、压力、物攻 / AD、魔攻 / AP、护甲 / Armor、魔抗 / Magic resist、物穿 / Armor pen.、法穿 / Magic pen.。两项穿透按减伤公式中的比例显示百分比。见 L004，待验。

- 2026-12-16 · MOBA 战术换人显示「替补 · {位置} / Bench · {role}」或「合同已到期 / Contract expired」。BP 新增替补行，沿用「替补 / Bench」。见 L003，待验。

- 2026-12-16 · 球探 → 自由市场 → 指定位置 / Pick slot。两项目共用换人提示、主位置、推荐、取消和变更失败反馈。挂牌及续约补费用、余额与确认失败提示。待 Transfers 及实屏核对。

### L021 · 外交、集训和队内关系 · 2026-12-26

- 商谈原先只列资源，无法切换获得经验或英雄理解的选手。对照原版 UIEmailContentTradeRequestItem.OnLineupSelected，明确“我方给出 / We give”和“从对方获得 / We receive from …”的方向。接收人列表按资源显示经验或理解，已结算请求不可修改。
- 集训区分“集训重点 / Training focus”和“集训目标 / Training targets”。前者为邀请方经验和定位加成，后者为每名参与者可选的最多三个英雄或定位。保留截止日、耐力、取消、改选及结业收益。
- 队内关系图显示其他选手对中心选手的关系，团建卡片保留发起人、参与者、剩余天数和效果。待核原版中英文本、两种分辨率、长昵称、英雄筛选、回切语言与重新加载。脚本编译通过，未将其计为实屏通过。

### L022 · 分析师任务与旧档提示 · 2026-12-26

搜寻与考察分栏，使用「自由选手搜寻 / Free agent searches」「考察与近期报告 / Investigations and recent reports」。进行中显示到期日与剩余天数，已完成显示能力与潜力了解程度。关注选手后保留报价入口，考察取消时提示释放一个名额。待双语查最后一天、重开和过期。

原版存档仅操作 OriginalCopies 下的副本。区分预览、可导入开场、暂不支持的日期与时段、源文件变化等情况。点击确认后再次核对，避免将可预览写成可继续。待标题页与实存重开核对。

### L023 · 球队、职员和邮件选项 · 2026-12-27

- Review-2351 实屏暴露排名标题错列。按 UITeamHome 的 word.team、abb.w、abb.l、abb.pts、abb.wpct 顺序显示战队、胜、负、积分、胜率。未赛时胜率显示横线。
- 原版 UIGameSetting 的两个选项数组依次为 10、12 项。保留新增的战队赛季结果及球探搜寻结果，放在原选项之后。删除重复的 1200、1201，避免后一次确认覆盖前一行。统一“职员席位解锁”，改正“俱乐部施建房间升级完成”。
- 待查选手籍贯的中文城市、职员薪资行换行、英文长队名、编辑提示和语言回切。

### L024 · 地区名与原始存档值 · 2026-12-28

- Review-28-0955 的 RosterPlayer 中文画面显示“中国, Chongqing”。新增 [地区显示表](../Program/ESCUnity6/Assets/Resources/Configuration/LegacyCreateClub/region-labels.txt)，按配置代码、原文、简中显示名、可选英文纠正名分列。1,503 条配置中 RUS 的 Kursk Oblast 重复一次，开档下拉框仅保留一项。开档沿用 58 组、1,479 个可选键，另外 23 个值用于兼容旧记录。保留原始存档字段。
- 英文显示改动 22 处，包括 Bacelona → Barcelona、Santa Curz de Tenerife → Santa Cruz de Tenerife、Iloscos → Ilocos。Río Negro 在 ARG 和 URU 分别使用里奥内格罗和内格罗河。按原始数据翻译，保留原版赛区。少用地名的译法仍需人工复核。
- 开档、选手资料、退役表、自由市场与比较、挂牌筛选和旧档预览共用此表。更改国籍后遇到原国籍独有的地名，资料仅展示新国籍。未知地名仍可见，筛选匹配原始字符串。
- 3e067f81f232e64f 的 TeamEdits 逐项检查两种语言，70a89a2727ba4dad 的 OriginalFrontend 校验开档顺序及继续游戏。Review-28-1009 及 Review-28-1017 已看到“中国 · 重庆”。还需检查长地名、退役与跨日筛选。

### L025 · 友谊赛日历重复文案 · 2026-12-28

- 经理主页 → 队徽 → 赛程。旧版日期格标题与时间行均显示 Friendly 或友谊赛，重复赛事类型，也没说明赛制。
- 标题改为 BO1，时间行保留当地语言赛事名称。联赛仍显示赛区、轮次和当日 AI 完成数。
- Review-28-1026 复跑简英 1280×720 和 1920×1080。当月 1 月 22 日、26 日是友谊赛，2 月 3 日、5 日、17 日、19 日是联赛。

### L026 · 续约时的赛事要求 · 2026-12-28

- 转会中心 → 续约。原来只显示“俱乐部未满足选手的战队要求。”或 “Squad requirements not met.”。现在说明第一个未满足的杯赛、联赛、教练、阵容或国籍条件。补齐条件后再谈，拒绝时不扣签约费。
- 原始配置 100002 的说明写“城市级杯赛前 2”，参数实际为等级 1、任一城市杯、最高第 1 名、最近 12 个月。按判定参数显示“最近 12 个月内需赢得城市杯冠军。”及 “Win a city cup in the last 12 months.”。不改比赛结果或原配置。
- 原版 `EMSeason` 将榜首记为 0，`LeagueRank` 用小于等于原参数比较。配置 101001、102001 分别写“前 6”“前 3”，实际含第 7、4 名。此处按原版生效范围显示一基名次。杯赛名次从 1 开始计算，不做同样的偏移。
- 隔离快照 `e80ebbb13ca084a7` 的 `LegacyOpeningCupValidation.RunCompetitionClaims` 通过，中英切换、未夺冠时拒签、夺冠后报价、奖金防重和恢复待生效合同均有断言。联赛、教练和多国籍提示还需按窗口宽度检查换行。

### L027 · 原版经理存档中的联赛名称 · 2026-12-28

- 原档的赛事字段可能存放语言键。两份 MOBA 副本分别为 `STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME27` 和 `NAME17` 对应的完整键，一份早期 FPS 副本为 `word.cpname9`。原先直接拼接该字段，切换语言也会露出内部名称。
- 以 `CfgCompetition` 的编号、图标和原文交叉核对。231 配 moba6，对应中国区乙级联赛 MOBA。211 配 moba4，对应中国区超级联赛 MOBA。31 配 fps12，对应亚洲乙级联赛 FPS。旧前缀与现用键共用同一编号。按配置读中文，按现有联赛词条读英文，已翻译好的字面名称仍保留。未识别的联赛键给出双语说明。
- 快照 `40e8810d9f99963b` 通过 CareerMenu。实际菜单切换简体中文和英文，检查中国区 MOBA 乙级与欧洲 FPS 乙级的两个前缀，以及当前地区和创办地。不会改写原档。早期 FPS 存档没有信用、杯赛积分与财务状态时，预览只显示已保存的资金和预算。

### L028 · 经理档接续与历史战绩 · 2026-12-28

- 区分“接续经理副本”和“导入故事副本”。经理档提供中文与英文的独立槽确认，明示其他俱乐部和未支持的记录会重建。保留不支持状态的只读预览。
- 早期 FPS 比分缺少地图标识时显示“原档未记录地图”或“Map not recorded”。MOBA 缺失结束原因时显示“原版战绩”或“Original result”，总计只列存档能证明的击杀数。
- 53e6128064c422bc 验证两种经理档经列表动作转换、继续比赛和重载。双语实屏与布局另验。

### L029 · 杯赛报名、秘书与官方信件 · 2026-12-28

- 赛果公告和奖金结算原先同名为“results”。现在分别使用“final standings”和“prize statement”。单日赛事只出现一次日期。修正原版地区杯赛中英文结赛信把结束日期填入赛事名称的问题。
- 修正原版“表现出了在赛场上”、英文“influenctial”“donimated”和“every 1 years”等问题。统一媒体互动、赛事报道和秘书提醒的用语。每年举办的比赛写作“every year”。秘书行显示姓名，完整职务和姓名保留在正文上方。
- 提取工具 `Migration/Validation/extract_cup_mail.py` 读取原版 english.po、CfgCompetition、CfgSponsor 和 CfgMediaPublicity，在导出时按原文编号修订。检查 72 行文案的参数集合、所需原键和四档媒体参数，保留原版源文件。
- 1f1289bceed644bc 用独木桥杯走通中英文收信、查看详情、回信、读档与榜单。其他赛事的所有随机评论、超长自定义名称和旧版同帧比对仍待复验。

### L030 · FPS 换人候选的士气 · 2026-12-28

开局五项能力会受士气修正。原换人候选只列体力，很难解释本职位置的数值变化。现在赛前换人和系列赛换人均同时显示体力与士气，档位名称与队内关系页共用。英文从低到高采用 Very low、Low、Normal、Good、High。情绪 Mood 与士气 Morale 分别呈现。

简中赛前换人实点确认姓名和士气字段，以及按上场位置计算的五项能力。队内关系页操作通过。英文长名称和系列赛所有布局仍需逐页复核。

### L031 · 商务标题与英文截字 · 2026-12-28

原版商务、赞助商、投资代言和公关推广分别对应 Business、Sponsors、Endorsements 和 Publicity。原版英文吸引力标题和洲际杯名称在格内显示不全，改用 Cup sponsor appeal、League sponsor appeal 和 Continental cup。品牌表中的 fei qiu 等拉丁拼写来自原数据，继续按原品牌标识匹配图标，不擅自翻译商标。见[对照样本](unity6-club-reference.md)。

原版开局已有分析师时提示空闲分析师，保持 Staff advice 与 Club advice 分组。简英两档分辨率均可打开派遣框。自定义长队名、签约后的回款与奖励说明仍待验。

### L032 · 邮件自动确认标题截断 · 2026-12-28

旧预览英文在 1280×720 只显示了部分杯赛领取条件和招聘解锁说明。沿用原版四列，标签统一按 14 至 20 号字适配。杯赛和代言分别写作 Claim cup rewards on open 与 Claim plan payouts on open，明确领取时点。职员招募方式解锁写作 Hiring methods unlocked。保留迁移版的战队赛季结果和球探结果选项。

同源码 5187f0a949074800 通过简英 720、1080 实点及两页逐项可见字符数检查。缩短后的英文文本已复看。[双语对照与路径](unity6-club-reference.md)。

### L033 · 选手详情及潜力挑战 · 2026-12-28

英文实屏仍出现“比赛、较简单、杯赛、较难、时尚达人”。这些是运行时从简中预制体直接写回的动态文字。改为按语言显示 7 个类别、6 档难度、未知状态与 13 项特性。80 单位的窄列中将三档高难度写作 Hard、Very hard、Extreme。原版“泡面王子”的英文谈到披萨，按原文和 INSTANT_NOODLE_FAN 改为 Instant Noodle Fan。

选择前明确挑战目标、两种收益和停止后续挑战的代价。接受后还原资料中的目标行，进度和目标分开显示。复看英文 720 画面已为 Match / Easy、Cup / Hard、Fashion Insider。简英两档分辨率通过目标和混语检查，未逐一截图 13 项特性。[实屏与检验范围](unity6-potential.md)。

### L034 · 基地与房间 · 2026-12-28

原版媒体室效果框在简中显示 WORD.MEDIAROOMEFFECT，旧迁移页又写成“本级无额外数值加成”。实际公关功能读取 CfgMediaPublicity 的 lockLevel。改为按房间等级统计可用推广渠道，单、复数分别显示 1 publicity channel available 或相应数量的 channels。一级可用 3 个渠道。未解锁时按下一级预览，当前效果留空。

保留项目既有 Rest room、Games room、Rehab center 等名称，导航短列中将 Merchandise room 缩为 Merch room，详情使用全名。可建时显示 Build level 1，区分首次建造与升级费用。康复计划和扣款确认分行列出独立施工与连续施工的完工时间，消除图标遮盖。简英 720、1080 九个房间均点击复查，见[实屏证据](unity6-facility-rooms.md)。

### L035 · 经理训练与克制说明 · 2026-12-28

基础训练、训练效果、费用、适用年龄、位置、指导、折叠和撤销均接入简英。首次开训前显示剩余经验和体力，不把年龄或位置不匹配误写成禁止训练。英文「Cup points」和「Status」在 1080p 会截字或空白，改为按标签尺寸适配。克制说明中图片曾盖住上一行，调整为说明后独立列出三个原图标。辅助与普通互不克制，辅助与爆发、远程、近身三系也互不克制。保留玩家输入的名字和真实地名。见[训练实屏](unity6-training-native.md)。

### L036 · 经理 MOBA 技巧研发 · 2026-12-28

首页建议、选手和英雄定位、等级、研发摘要、联赛对比、遗忘和容量提示区分简中和英文。锁定态显示所需星级，未选类型或缺少教练分别给出原因。原选择页中靠脚本赋色的等级筛选在迁移后出现白底白字，已按六个等级恢复颜色。研发选择器打开时收起侧栏，避免英文英雄详情与合同文字重叠。见[研发实屏](unity6-moba-research-native.md)。

### L037 · FPS 地图与技巧研发 · 2026-12-28

简中与英文原包直接打开研发预制体时，标题、图例、页签、提示和底部按钮都会留有 WORD、DEVELOPFPS、UIFPSSKILLFORGET 等内部键名。迁移版按对应功能补齐中英文本，用「地图理解」「技巧理解」「已学技巧」区分材料与成品。英文库存标题缩短为 Techniques，避免与计数连读。遗忘前按实际份数显示总消耗，不把整组理解写成单份。原技能表中若干武器的说明仍引用 M4，界面沿用各自名称和真实扣料，未增写与运行逻辑不一致的效果。见[研发与原版差异](unity6-fps-research-native.md)。

### L038 · 天梯撤退和午间对白 · 2026-12-28

敌方先手进攻后撤走时，旧界面会统一写成撤退判负。现按胜负回执区分「胜利（对方撤退）」与「撤退判负」，英文分别显示 Victory (enemy retreated) 和 Defeat (retreat)。沿用原有压力、精神和天梯分结算。4 月 10 日午间对白校验同时核对原始行、人物名替换以及英文台词，完成后复原输入语言。见[生涯战棋](unity6-career-chess-duty.md)。

### L039 · 选手外出及状态 · 2026-12-28

原版英文时钟的星期一被截成 Monda，网吧仍用中文，倒计时写作 5 After days。改用三字母星期、Training room、Internet café、Late-night bar 等本地化地点，区分 1 day left 和多日 days left。修正切换选手提示和状态资料中的位置、等级、英雄名及技能等级显示，检查倒计时和日期不重叠。见[外出实屏](unity6-career-exploration.md)。

### L040 · 经理旧档与 FPS 战报 · 2026-12-28

真实旧档中九位数积分会占到英文 Cup points 的位置。现在标题和数值各自分配宽度，按可用空间缩放。WorldEntry 逐项核对三组标题和值是否一行完整显示。跨季账簿注明导入交易已结算，历史期初由流水倒推。无法提供外部图片时，在旧档入口说明队徽、选手和职员的回退。

英文 FPS 分图战报的两组“选手名”仍是中文，改为 Player。缩窄各自的表头边界，防止 Deaths 和 Assists 连成一串。限制刀局按钮换行，增强浅色奖牌背景上的文字对比，遮住战报下的旧内容。两个分图逐队检查英文表头无汉字、无截断、单行显示。见[简英两档实屏](unity6-dec28-club.md)。

### L041 · FPS 退役表与位置 · 2026-12-29

退役表沿用 MOBA 的位置映射时，FPS 角色栏为空。改用人员资料的职位名称。英文 Potential 自动适配列宽，位置与俱乐部之间显示实际风格数，列名使用“风格数”和 Styles。原版关闭了行内风格格子，保留的表头会压到队徽，现将标题和数字放在同一列。简中及英文各复核 720p 和 1080p 的名单、位置与国旗，详见 [UI56](unity6-home-history.md)。

### L042　比赛日与经理杯赛结算

原版英文比赛日窄标题被截断，部分杯赛标签仍是中文。加宽 Match day 标题，保留清晰的奖金、战报标签和关闭按钮。秘书信的首行改为对名次的评语，赞助按信中品牌和实收显示。玩家起名保留原文，查不到品牌时不杜撰。详见[简英实屏对照](unity6-cup-mail-decider.md)。

### L043　第一章手机消息

原版切英文后仍有中文。聊天中的称呼保留玩家昵称。按图中目的地将 IceSword 的“电玩城”改为“网吧”，韩珂的“咖啡厅”改为“闲适书馆”。“肠胃不适很舒服”“我今天又别的事情”“去找他把”随显示修正，资源和存档键保留。气泡按换行扩展，英文最后一个词已在 Win64 复核。详见[手机邀约](unity6-story-appointments.md)。

### L044　导师与训练方案

12 月 31 日，导师条件与进度分行，英文不再重复星级和 Pro。四组实屏见 [MentorVisitOfferRequirements](unity6-city-activities.md)。

12 月 30 日补验。英文版导师将“如果你能开发”和 CommonFighter 混用。改成分职业和数量说明。22:54 版同一个要求在上下行分别写 Pro 与 1-star，`09cb984` 对齐研发页的 Pro，下一行改为“当前进度”或 “Progress”，显示角色数量和品格等级。原版与 22:54 版的[条件和领取实屏](unity6-city-activities.md)已归档。新版英文 720p 已查 Review-30-2313 的 MentorVisitOfferRequirements，其他组合另验。
原版电影院五月第二段练习检查了另一场馆的战士方案 20104。按同场馆的授予顺序改查刺客方案 20404，保留成对奖励、星级和技能类别。现在领取前会同时列出要求和已有数量，晨训界面显示实际消耗的品格和压力。参见[导师与城市](unity6-city-activities.md)。

### L045　票选与酒保

12 月 31 日，零压力时显示目前没有压力，英文用自然提示。见 [BarExactRelief](unity6-city-activities.md)。

12 月 30 日补验。发行版英文在四月仍写“要报名参加吗？”、“Lost -1 4月参加登记”，酒保只显示 “THE PRESSURE IS”。新版显示 “Register now? This takes your lunch break.”、实际当月结果和 “Stress reduced by 25.” 等带实际值的反馈。见[四组实屏](unity6-city-activities.md)。零压力时再将“压力减少0。”、 “Stress reduced by 0.” 改为“目前没有压力。”和 “You're already stress-free.”，浮层改报当前压力 0。
酒保报价和扣款均为 250G，原版却只检查余额 100G。现按 250G 判断，结算显示实际压力减免和品格增长。五月 28 日起可查当月结果，英文明确报名要花掉当次午间。原版六月领取的报名物品指向了四月，按月份登记并兼容旧物品编号，不把旧四月凭证当成六月凭证。第一章六月 24 日已收尾，六月月底无自然查榜路径。

### L046　赵峰的 100 道判断题

以发行版 Languages/PO/english.po 的题号和两种语言的答案标记为准。复核 100 对答案，54 题选“是”，46 题选“否”。答题界面去掉答案标记。英文用游戏内的 Spirit、Melee、Burst、Ranged、Support 和 Normal。第 5、6 题明确问最后报名日，第 9 题补足“无论哪种方案”的条件。第 34 至 36 题的精力沿用实际食物面板的精神，第 45 至 58 题的支援系和界面的辅助系统一。所有判断结果保持原值。

### L047　宿舍电脑与人物姓名条

简英都从电脑进入论坛。原版五月 20 日的电脑菜单有逛论坛、放松和离开三项。为兼容现有手动存档，另保留“保存游戏 / Save game”，离开仍在末项。英文 Unwind until evening 明示占用午间。人物对话取当前语言的昵称，旁白和不具名选项不显示虚构姓名。

### L048　餐厅和书店

12 月 31 日，英语环境原版部分选项仍为中文，英文快照只采到智力奖励的部分数字，未据此判为原版错误。新版按活动区分报名、讨论和书单，核对讨论实际增加 10。[同场简英图](unity6-city-shops.md)。

原版英文界面在部分餐厅沿用中文选项。补上 Special dishes、Special lunch boxes、Takeout 和 Cancel。面馆保留吃面提示，读书会在选择时继续显示提问。修正“这辣刺激的你食欲大开”和“非常的和你的口味”两处病句，只改显示，保留导入键和脚本编号。

### L049　转会名单范围和身价单位

原版英文 “Add player to favorite” 实际是切换收藏名单，按钮改用“收藏选手 / Favourites”，每行的眼睛负责关注或取消。挂牌和未挂牌合并后仍不含自由选手，标题写为“所有在约选手 / All contracted players”。“Nation”与“Negotiate”在 720p 不再像原版长标题那样出现省略号。行内身价条件显示该条规则的币种，沿用已保存的币种，新规则使用当前设置。简英桌面已实点调序与返回，未穷举所有币种组合。

### L050　自由选手意向与考察信息

尚未收到过选手反馈时显示“未表态 / No feedback yet”。中性表情及 Indifferent 只在选手已评价相同条款时出现。身价未知时显示“身价 待考察 / Value Unknown”。拒价提示说明尚未扣费，避免玩家把签字费预览当成支出。两种语言均复核了拒价、关闭、重开和成交，未改薪资、奖励、意向和耐心计算。

### L051　战棋反馈和无法进入遭遇

原版技能名称用当前语言。飘字标出未命中或护盾吸收，避免把零伤害一律说明为护盾。“参战详情 / Combatants”进入原版英雄战斗页，自建的两队对照入口标为“战场总览 / Overview”。原先所有读取错误都提示“棋盘规则尚未迁移”，现区分战斗数据和规则，明确返回生涯，保留赛前存档。编辑器复核两类错误与按钮状态，实机检查中英文目标提示没有压住撤销。

### L052　续约要求与首发约定

续约和自由签约共用原合同页。英文要求在旧三列网格中会压住下一条的表情，按两列留出换行空间，侧栏的到期提示也不再覆盖空按钮。将当前阵容、现行合同的队内定位、新合同队内定位分开。接受报价时只预览签字费，签字后明确提示费用及阵容没有改变。保留七项条款和拒价意见。详见[续约实点](unity6-transfer-screens.md)。

### L053　考察与合同地区

英文 United Arab Emirates · Dubai 在签后侧栏碰到俱乐部图标。地区文字改为在国旗和队徽之间换行，必要时缩小，底下保留年龄和出生日期。复看英文 720p 签后画面与对手地区，简英 720p、1080p 均走过市场、签约和续约。相关画面见[14:11 证据](unity6-dec29-1411.sha256)。

### L054　交流与合作集训

外交 / Club relations 仅用于列表，进入单项后分为合作集训 / Joint training、商谈详情 / Trade details。沿用上次方案 / Use last plan 只复用目标，不改变所选天数。表明跳过忙碌和耐力不足的球员，剩余 1 天使用单数。商谈分开显示双方付出，接收人列表改回实际位置。复查简英双尺寸筛选、练习卡片、资源接收人、接受及拒绝回执，见[交流专项](unity6-club-communication.md)。

### L055　队内情绪与薪资再谈

简体中文和英文的左侧状态摘要只留士气及待处理项目，情绪放回右侧独立表情栏。暂缓时显示剩余天数，允许点开再谈。原先英文 720p 的摘要会裁掉最后一项，合并后复核 FpsTeamWaiting。见[队内专项](unity6-team-building.md)。

### L056　赛事阶段、成绩与资格

赛前的 In contention / At risk 表示晋级区和淘汰区。赛毕才显示 Qualified / Eliminated。分开翻译 Qualifiers（资格赛）、Round robin（循环赛）、Group stage（小组赛）与 Knockout（淘汰赛）。待定位置用 TBD。中英文双尺寸覆盖，见[杯赛实测](unity6-cup-schedule.md)。

### L057　赛前裁字与世界赛资格

英文 Match Preparation 在原始标题框换行，第二行被下方选项卡遮挡，改为 Pregame。战术页的 ADC and Support 在窄栏仅显示前半句，改用 ADC & Support 并启用字号适配。检查渲染行数及可见字符，复看 720p 英文战术页。世界赛分别说明每赛区名额、外卡、单循环或双循环和晋级数。见[赛程专项](unity6-cup-schedule.md)。

## L058　MOBA 观战位置和交锋切换（12 月 29 日）

原版位置栏的固定宽度让英文 Jungler、Support 断成两行，交锋开关即使自动调字号也会把 Manual 挤出控制条，战报标题还保留中文。按实际字体测量两队位置和控制文字，保留完整词，标题改为 Match log。[简英 720p、1080p 实点](unity6-moba-hud.sha256)要求十个位置、五个常驻按钮、手动模式和标题各一行且无丢字。

## L059　MOBA 战报中的昵称、国名和表头（12 月 29 日）

左侧 MVP 姓名改绑原版可见控件，国名复用中英文配置，中文世界赛截图由 TUN 改为突尼斯。英文同原版使用 MVP 和 CS，保留 Kills、Deaths、Assists，缩窄三个表头的文字范围，避免紧挨。联赛与杯赛名称分别取对应配置。[两种语言与两档分辨率](unity6-moba-series.md)已实点杯赛和世界赛。

## L060　生涯商店的提示与效果（12 月 29 日）

英文提问缩为 What will you buy?，两侧留出菱形标题框的斜边。使用前同时列出压力和精神变化，效果为零也能看到预测。简英与两档尺寸的确认和结果均可点击，见[餐厅实测](unity6-city-shops.md)。

## L061　区分商品、计划和扣费（12 月 29 日）

原版五月网吧的标题和列表写“经验强化战士训练2”，说明、付款结果和商品 12002 指向训练计划 20106，即“经验强化战士训练6”。简英均以实际解锁的计划为准，详情沿用原有字段顺序，明确支付解锁与晨练每次消耗的差别。商店底栏按昼夜显示，余额不足的提示在深色背景上调亮。[实机与对照](unity6-training-merchant.md)。

## L062　选手状态名单（12 月 29 日）

原版隐藏的伤员列表有表头直接显示 WORD 和 STRINGS 键名。迁移时按实际数据改为选手、年龄、位置、生理、心理、训练效率、伤病与恢复时间。简英分别按项目既有称呼显示，健康时不显示治疗按钮。见[原版与两种游戏模式的记录](unity6-health-center.md)。

## L063　联赛积分规则和个人榜（12 月 29 日）

原版关于页把负场写成 1 分。对照 EMSeason 的计算规则和迁移后的积分表，简英同改为胜 3、平 1、负 0。英文统计页签由 Total 改为 Statistics，积分表用 W、L、Pts、Win %，区分赛程和返回日历。四个榜名按实际降序指标显示，缺少旧个人数据时明示。见[联赛详情](unity6-league-competition.md)。

## L064　生涯备战与遭遇（12 月 29 日）

英文控制模式改为 Self only 和 Full team，下路双人组改用 Duo lane，保留策略说明。720p 实屏曾把 Support 拆成两行，Attack & auto-resolve 和 Back to career 越出按钮。按原按钮内框适配字号，保留自动结算含义。见[备战实测](unity6-career-swap.md)。

## L065　生涯社交手机（12 月 29 日）

核对简英商业区的主动进入、返回及读书会剧情发帖。手机滑入期间保留底层对话，抢点不会跳过剧情。长帖和超长称号单列待验，见[手机实测](unity6-career-social.md)。

## L066　生涯战术暂停与分路（12 月 29 日）

英文原版的常规分路说明误写为随局势自动购买武器和装备，原设置实际控制的是位置分配。赛前和赛中统一解释为选手根据比赛进展自动换线。原文截短的 Mid/Lat… 和 Focus o… 沿用 L064 的短标签，放弃确认改用 Discard 和 Keep editing，明确保留编辑与撤销的区别。见[比赛底栏](unity6-career-live.md)。

## L067　FPS 赛前准备与选手资料（12 月 29 日）

原控件宽度不足以显示“提升”和 Upgrade，恢复原版 +1。英文换人窗的潜力、当前评分、未来潜力、状态及特性误留中文，改由共用资料组件按当前语言显示。团建关系范围在连续覆盖至最好或最差时使用 or better 或 or worse，不连续时保留逐项名称。实测见[赛前准备](unity6-fps-match-day.md)。

## L068　英雄理解、研发与遗忘（12 月 29 日）

五档熟练度用原版路人、普通职业等名称与对应英文。等级卡保留费用数字，分行说明余额、选手等级和友谊赛条件。英文管理提示缩为 Select a skill to forget.，避免盖住右侧容量。说明窗按语言显示攻击、加成和类型约束。详见[研发与管理](unity6-career-research-pool.md)。

## L069　生涯时段和队员资料（12 月 29 日）

“结束自由时间 / End free time”推进到晚间，“休息 / Rest”过夜，“返回日程 / Schedule”保留当前时段。英文资料页恢复 Match abilities 和 Use food，简英 1080p 也显示精神和压力的当前值及上限。见[自由活动实屏](unity6-career-exploration.md)。

## L003 补验　普通系和辅助的实际对线效果（12 月 29 日）

保留“普通系无法形成技巧克制，对线时不会触发扣减小兵收益的效果”和“削弱敌方攻击的效果在当前对线中不会触发”。对应英文仍为 cannot deny minion rewards in lane 和 Enemy attack reduction does not trigger in lane。该结论只适用经理模式的对线结算，不能外推到选手战棋。

- 在隔离发行版副本的既有函数上放置同格、存活、补刀属性 100 的可控对手。随机种子 17729，早期、满级。以无技巧、普通 I–V、104、204、304 分别对五类技巧，己方熟练 1–5，对方 1、3、5。共 675 组，每组连续 96 波，每波 4 兵各 10 金和 10 经验。直接调用 AddGoldHaveCreep 和 AddExprienceCreep。
- 无技巧和普通系的 450 组都保留 384 个补刀、3840 金、3840 经验。104、204、304 各有 36 组产生扣减。三种技巧分别扣掉 2772、1698、2757 兵的金币和 2781、1774、2816 兵的经验。Unity 6 复跑相同组合，逐技巧核对累计扣兵数和发生组数。
- 辅助 I–IV 各五档，逐档调用 GetSkillDamage 120 次。辅助 II、IV 的对手实扣均为零。单独给正确敌人调用效果本身却得到 17、20、24、30、40 和 15、17、20、24、30，由此排除配置未加载。辅助 I、III 给队友的增益分别等于这两组数，自己均为零。Unity 6 按档复验三方结果一致。
- [四项证据](unity6-lane-skills.sha256)相对 Session-20261226。原版第一次未接入经验阶段，第二次退出报错，两次都排除。正式采样在输出完整标记后由工具停止隔离副本，未验原版退出。新版 MobaLane 编辑器测试通过。这里验证效果，尚未用全部技能逐一悬停做简英实屏对照。

## L070　选手生涯的入口说明（12 月 29 日）

原文把解锁条件限于 MOBA，实际 FPS 经理档也可解锁。中英文统一说明已有经理档或完成经理比赛。沿用标题读档页的时段、等级和空槽文案。[桌面核对](unity6-chapter-slots.md)。

## L071　邀请分支与首夜减压（12 月 29 日）

原版英文下这段剧情仍使用中文。补齐拒绝、重开、最近存档、退出和首夜中英文。原版首夜写死减压 30，而当晚压力初始为 0。保留原效果数值，提示改成最多减少 30 点，实际不低于 0。姓名来自存档时遇尖括号不启用富文本。详见 [开场实测](unity6-chapter-opening.md)。

## L072　队员资料、标题与经营窗口（12 月 29 日）

- 纠正标题的“游戏组模”为“游戏模组”。模组和联机保留原位禁用，显示“本版本未开放”或 Unavailable in this build。原来的副标题在 720p 会被裁掉，此处没有开放相关服务。
- 英雄池装备需求改用 Item needs，避免较长的 Gold Requirement 换行压到下一栏。长英雄名与经验值分离，教练薪资与到期日分别占一行。
- [实测范围和已知问题](unity6-manager-roster.md)。游戏标题实测中文返回，经营界面中英各两档，未宣称所有界面通过。

## L073　首次训练赛、战棋操作（12 月 29 日）

- 校对教练复盘、次晨说明和首次训练对手提示，中文用“一支战队”。英文按实际步骤引导，不沿用旧版英文中残留的中文。Free time 与日期分别按实宽排列。
- Bans、Picks 标题适配 1080p 的英文行高。英雄熟练度按实际选手显示，Amateur、Pro 等用已有等级名称。待机和撤销改为图标悬停提示，保留无可撤销移动的说明。
- [第一章赛前实测](unity6-career-first-scrim.md)。开局与后续正式禁选分开统计。

## L074　禁选后的分路标签（12 月 29 日）

英文 1080p 时原字号超过固定位置栏的高度。对禁选双方、职责左右两栏和天赋页选手使用自适应字号。简英两档分辨率已跑至战棋，分路标签未再出现空字。[范围和记录](unity6-career-first-scrim.md)

## L075　历史赛果和回放（12 月 29 日）

分两行列对手及本局结果，英文不再把冒号和两队数字拆到不同的行。详情用 Kills 标识 MOBA 击杀，用 Rounds won 标识 FPS 回合数，另列本局结束时的系列赛比分。空筛选说明和仅有赛果状态双语可见。见[历史比赛](unity6-match-archive.md)。

## L076　FPS 下一回合预约（12 月 29 日）

把按钮状态与具体回合分开显示。例如 Round 2 · CT · Half buy，另行说明预约商店。短经济条的浅色数字置于深色区域，避免尾数或首位落在背景外。[实机证据](unity6-fps-match-day.md)。

## L077　日历交锋（12 月 29 日）

“已完赛交锋 / Completed meetings”和“暂无交锋记录 / No completed meetings”区分尚无对阵、已完成比赛和当前尚未决出胜负的系列赛。保留真实队名，日期和 BO 与赛事同列。[中英文实机记录](unity6-calendar-meeting.md)。

## L078　历史比赛的赛事类型和账本分类（12 月 29 日）

历史页此前只在详情里显示完整赛事名。列表补回友谊赛 Friendly、杯赛 Cup、联赛 League、附加赛 Playoff。两种语言在两个尺寸核对。财务专项中“其他收入”测试输入为负数，改为正数后保留账本校验，并增加 Other income、Other expenses、Contracts & releases 在分类和流水中的一致性及切回中文检查。[补测证据](unity6-dec29-archive-fix.sha256)。

## L079　天梯目标（12 月 29 日）

原标题在简英两个分辨率上均出现有文本但不绘制的问题，已修正标题行字高。返回键恢复 Esc，开始键保留 Enter。奖励说明改为移入显示、移开收起。[天梯画面及回归](unity6-ladder-goals.md)。

## L080　工资月数与维护费（12 月 29 日）

原版英文提示声称可同时支付工资和维护费。原版月数只用工资，月度明细又列设施费用。恢复 Good、Fair、Tight 三档资金判断，月数明确排除维护费和奖金。保留额外的工资和维护费合计并标为月度估算。英文 1 month 单独处理。[原例及简英画面](unity6-dec29-finance.md)。

## L081　语言预览与放弃修改（12 月 30 日）

设置内即时预览，保留其他下拉选项，确认后写入偏好。旧版放弃询问容易被理解为清除已保存数据，现明确只放弃本次修改。Run in background 改为完整两行。日期用四位年份示例。[标题与重启](unity6-title-settings.md)。

## L082　转会市场的范围与交互（12 月 30 日）

旧标题“所有在约选手”和“已关注的在约选手”会排除自由选手。对照原版集合，改为“所有选手 / All players”“收藏选手 / Favourites”，筛选页同步改名。本队按钮注明身份，禁用买入。窗外在约按钮显示“转会窗关闭 / Window closed”，自由选手仍为“协商合同 / Negotiate”。避免沿用原版误写“协商转会”或英文截成“Transfe...”。[操作与原始样本口径](unity6-world-market.md)。

## L083　商务页的单位、项目名和余额（12 月 30 日）

积分确认单把扣除额显示为积分，去掉货币符号，区分当前余额和积分。英文产品类型缩短为 Investment 和 Endorsement，周数补空格并区分单复数。个人代言显示选手名、粉丝数及耐力分段和实际点数。[原版和 Win64 证据](unity6-business-actions.md)。

## L084　招聘结果邮件和扣款（12 月 30 日）

补回招聘页下方的邮件说明。若屏蔽结果邮件，明确提示仍会收费。若自动确认，提示将无法谈判。简英均检查提示的可见字符数。明细和合计共用控件在 720p 出现空白，修正后连同治疗费复测。[两项目、两种语言与两种尺寸](unity6-staff-roster.md)。

## L085　职员续约和谈判（12 月 30 日）

原职员面板沿用了选手要求和固定偏好。现按赛区级别、职员合同和三种条款偏好分别显示，含偏好短约的情况。受限时写明原因，避免将教练显示为要求上场的选手。英文合同标题和技能名称按原窗宽度适配。

## L086　招聘邮件、回复和签约结果（12 月 30 日）

邮件明确头像查看、招聘谈判和结束委托的区别。待处理时恢复“必须回复 / Must respond”。初版简中只显示了名字的一部分，英文拒绝句缺最后一个词。框内使用完整名字与结果，背景的表情和答复随决定更新。两项目、两种语言及两档分辨率逐句核可见字符数。另修正职员详情 1080p 分栏标题不能容纳一行的问题。[实机记录](unity6-staff-profiles.md)。

## L087　研发报告正文和实际材料（12 月 30 日）

原版 FPS 信会显示 WORD.PLAYER、EMAIL.GETNEWMAPSKILLFPS 等字段名。英文报告的等级和消耗说明也有裁字。恢复两套原版信纸，标题、选手、星级、历时、变化、材料份数和按钮分别按当前语言显示。FPS 技巧按扣款代码写明一份同图同星理解、星级数份 M4 理解、2 的星级次方份探身理解。正文明确区分待学、已学、已领取和已放弃。[实屏与操作](unity6-research-mail.md)。

## L088　周日和更早邮件的范围（12 月 30 日）

原版和早期迁移版都把周日当作下一周的起点偏移，导致周日当天的信进入“上周”。以周一零点为分界，周日仍是“本周”。第三组还会收进上个月甚至更早的信，将“本月 / This Month”改为“更早 / Earlier”。MailboxTimeline 覆盖周日、下一周周一、跨月及历史三组。

## L089　通用技巧、容量读数与过场（12 月 30 日）

普通通用卡未指定英雄时，原版会给出按星级计算的基础效果。迁移版补回具体效果，保留禁选时对英雄熟练度和士气的说明。英文概率改成完整的奖励扣减句，隐藏次数和双效果共存时自动增高。用量数字避开可见的进度格。补上比赛过场在新字体下消失的 VS。[实机记录](unity6-equipped-skills.md)。

## L090　战棋属性与技能说明（12 月 30 日）

- 原版中文对照图中压力显示为 90/0，原因是上限排在斜线前。英文还把压力译成了 “Letting player”，两种物理属性同名。两张卡统一按当前值/上限显示，使用 Stress、Armor、Magic resist 和两种不同的穿透标签。熟练度沿用英雄池等级和配色。
- 原版的英文操作按钮混有中文，当前使用 Move、Attack、Retreat。移除自身目标和自身范围的重复提示。技能预制体两行效果内容在镜头外，现按卡面深度定位。取英文样例大声声援，可见自身护甲 +20 持续 2 回合。赛前 Tutorial 子节点的巨大深度与父层抵消，未改动。
- [实机样本、原版参考条件及范围](unity6-chess-feedback.md)。另有大量对局组合尚未逐条检查。

## L091　首战教学（12 月 30 日）

- 原版英文把行动双方都称为敌方，且第一段难以判断谁先行动。改为两队共用顶部行动条，头像到最右即行动。保留判断影响行动速度的规则。
- 原版插图含中文小字。保留四张原图，在简英正文明确写出移动、撤销、普攻、天赋、目标高亮及悬停说明。避免承诺每次都默认移动，实际选项跟随可行动状态。
- [原版和 Win64 实机记录](unity6-chess-feedback.md)。按键说明跟随原版 Enter 标识，键盘路径仍待操作核对。

## L092　基础伤害与未装备天赋（12 月 30 日）

- 发行版英文的普通技巧标题仍为中文，旧版可编辑资源和发行版 901 系数也不同。两种语言沿用已翻译技能名，分别标出基础物理或魔法伤害、属性来源和乘数，避免把基础值当作最终扣血。
- 无天赋时显示“无”或 “None”，悬停写明未装备。零消耗留空，精神不足仍显示红色费用。[对照和实测条件](unity6-chess-feedback.md)。

## L093　FPS 战术和交枪日志（12 月 30 日）

- 简中和英文都补回双方实际采用的自动战术，手动下令仍单列经济安排。避免把玩家选择的自动模式当成实际路线名。
- 根据当时攻守方着色。英文与中文保留各自的动词和交接顺序。枪械以[原版日志图标](unity6-fps-observer.md)展示，未知武器保留转义后的名称。队名和队员昵称不能改写富文本。

## L094　联赛赞助好感加成（12 月 30 日）

原版每赛季金额后另加括号显示好感奖励。迁移版只标记加号，容易误以为每个赛季都有加成。中英文卡面均恢复[具体金额](unity6-league-quotes.md)，按实际币种显示。悬停保留只发一次的说明，续季款和成绩奖金继续各自列出。

## L095　队员编辑（12 月 30 日）

原版将昵称字段显示为 ID，内部的选手编号不能在这里更改。简中改为“昵称”，英文改为 Nickname，提交按钮用 Confirm。姓与名分栏保留，头像和选手分别标记。简英两档共八次[桌面流程](unity6-player-editor.md)已重测。

## L096　存档地区与联赛名（12 月 30 日）

原版简中卡片直接显示 Zhejiang . CHN。沿用已校对的地区表，简中显示“中国 · 浙江”，英文显示 CHN · Zhejiang。旧档中未知的联赛、资金显示“—”，避免显示错误的零或开局值。英文 China Challenger League MOBA 在初版换成两行且偏低，已对齐队徽并适配一行，[双项目两档实测](unity6-manager-save-card.md)。

## L097　生涯删除确认（12 月 30 日）

原版英文把反斜杠连同引号一起显示，还会把玩家名字转成全大写。改成“确定删除第 2 个存档（River · 2017/04/08）吗？”和“Delete save 2 (River · 2017/04/08)?”。保留昵称原样，日期用年、月、日，后两段顺序与卡片固定的 MM/dd 一致。存档修改时间遵循游戏设置。确认与返回均用生涯字幕按钮，[原版及桌面记录](unity6-story-save-prompts.md)。

## L098　自由选手考察入口（12 月 30 日）

原来“待考察”只描述身价未知，点不到考察。可操作时使用“考察 / Scout”，已有任务时禁用并改为“考察中 / Scouting”。分配任务页说明改放在返回键左侧，英文可换行，避免被按钮遮挡。见[自由选手考察](unity6-free-agent-scout.md)。

## L099　经理比赛载入提示（12 月 30 日）

[比赛加载页](unity6-manager-match-loading.md)恢复双语。原文 `FPS_TIP.TIPS10` 说集中训练一个战术可以保证赢下手枪局，实际还受对手和交火影响。简中改为“有助于开局”，英文改为“Specializing can help in the opener.”。装备和换边提示避免套用单一价格与固定轮次。MOBA 复用本地化提示库。

## L100　经理日期条（12 月 30 日）

保留“今天 / Today”“暂停 / Pause”“友谊赛 / Friendly Match”和完整星期名。英文日期用固定英文星期，简中用“星期一”至“星期日”，避免跟随 Windows 区域设置。汇总新邮件时区分“1 new message”和复数。见[日期条原版对照](unity6-manager-calendar-advance.md)。

## L101　经理禁选定位和技巧（12 月 30 日）

旧详情借用主禁选页的少量翻译，定位筛选不能覆盖全部名称。详情接回英雄池的定位和熟练度词表。简中“英雄技巧选择”与英文“Hero skills”显示当前选手和分路，区分“已装备”和仅可查看的对手技巧。见[四种组合和原版对照](unity6-manager-draft-detail.md)。

## L102　对手体力与离队后姓名（12 月 30 日）

- 体力在了解度达到 30% 后解锁，未满足时用“体力未知”和“Stamina unknown”。其他信息仍分别按条件显示，避免把未知显示为零。
- 解约后资料标题指向离队选手，后续改名只更新当前显示。财务流水保留发生当时的姓名，防止简英切换或重载时用新名字回填旧交易。见[双项目简英两档实测](unity6-rival-and-release.md)。

## L103　FPS 商店与代购（12 月 30 日）

- 投掷物栏还含拆弹器等工具，改作“投掷物与工具”和“Grenades & kit”。区分点选自购、拖给队友和右键代购。库存移回保留花费，明确说明未分配并非退款。
- 同级或更好满甲用对应原因，避免笼统报成钱不够。回合实况按真实扣款人和接收人显示[收据](unity6-fps-shop.md)。

## L104　本队情绪和士气（12 月 30 日）

- [战队名单](unity6-team-mood.md)按球员实际状态展示“愤怒”“不满”、原因和士气值。英文区分 Angry、Unhappy、Reason 与 Current value，无对应原因时不保留上名球员的文字。

## L105　宿舍电脑选项（12 月 30 日）

原版英文 720p 的 EnglishDormLate30D 中，经营入口已显示 Business，电脑问题和放松过程仍为中文。新版用当前语言呈现问题、看论坛、放松、另存和返回。论坛随日期出现，早期没有选项属于原版日程。保留存档扩展并写清另存与覆盖，避免玩家误改当前档。[宿舍对照](unity6-dorm-pc.md)

## L106　素质增长和压力（12 月 30 日）

原版简中显示社会属性及单字名。英文 Attribute 画面会在英文句子里夹入中文“德”。新版徽章用短名，正文用完整的德行、智力、体质、审美、劳动及对应英文。正文只高亮系统定义的属性名。素质和压力分开显示，达到上限时使用独立提示。中英双分辨率均查实际进度和独立减压条。

## L107　两类加载提示（12 月 30 日）

经理加载提示逐项核对 33 对中英文，处理原版 differenty、Favoribility 等拼写以及休息室、训练室名称。重新核对第一章 5 条选手加载提示。原提示把天梯说成“消耗压力”，与当前每局扣 10 行动力、增 10 压力矛盾。中英文均明确方向与数值，避免给玩家错误预期。加载页的简中、英文各有两种分辨率的[实屏记录](unity6-profile-load.md)，随机提示未声称每条都显示过。

## L108　锁定的章节卡（12 月 30 日）

原版离线章节页仍显示第二、三章简介，旧迁移版只有锁和名称。补齐两张简介。英语第三章原文把“黑马”直译成了马，改用“Defy the odds”描述挑战强队并打入全国决赛。章节标题统一用 1、2、3，保留锁定和敬请期待。09:03 同源 Win64 已核对四组卡片。

## L109　赛后对白、人物与俱乐部名（12 月 30 日）

[正式赛对照](unity6-career-interview-final.md)显示原版结局会用蓝色标记角色和俱乐部，败退最后两句在黑幕上呈现。英文旧版 Ending 选项仍可能显示中文。改用当前语言，保留工资的金色数值。自定义名字出现标记字符时保持纯文本，避免用户输入控制字号或颜色。检查胜负与回退后显示。

## L110　采访问题、压力上限与日历（12 月 30 日）

原文有“你们任务什么样的战队”“很对用户”“一只成立时间还不久的战队”，分别改为“认为”“很多用户”“一支”，同步英语查找。英文采访实屏保留采访媒体、对手和各题回答的含义。压力卡按剧情显示名义增量，字幕同时说明上限。对照原版 UICareerNext、TIME0 至 TIME2 和 GameConst.CurrentTimeFormatCareer，恢复白天、自由时间、晚上及 Daytime、Free time、At night。英文生涯日期由 17/04 改为 April 17，不修改经理日期设置。

## L111　财政邮件按钮（12 月 30 日）

工资确认后保留不可点击的「已支付 / Paid」，待支付时为「确认支付 / Pay now」。同一天两封待办之间切换时，当前信使用选中色。见[账单](unity6-monthly-finance.md)。

## L112　季报科目与空行（12 月 30 日）

建设和维护同走设施科目，分类包含两者。恢复其他收入、合同赔偿与其他支出为零时的原有行序。零金额不再因无流水而消失，不开放空的详情页。

## L113　公关周期及币种（12 月 30 日）

两周活动的首日显示「14天 / 14 days」。原版界面包含当日，实际结算在开始日加 13 天。核对基础扣款后确认欧元和美元的显示数值差异来自币种设置，保留原有折算。见[公关实测](unity6-campaign-ledger.md)。

## L114　经理选禁和战报里的长名（12 月 30 日）

[选禁双方阵容](unity6-manager-draft-detail.md)按原版姓名栏宽度缩字。逐局战报、详细个人卡禁用富文本解析，避免昵称里的尖括号被当成标签。简英样本均测了 MidnightChampion 与「挑战者联盟首发选手」，只替换显示标签，未改选手资料或存档。

## L115　代言人昵称与挂牌限制（12 月 30 日）

代言款项已有选手自定义名称，明细禁止解析富文本，按两行缩放。用带尖括号的昵称重开后核对原文、款项和选中标记。球员资料上的挂牌限制使用原提示框。英文补明天数指签约时长，关窗指转会窗口。见[经营和代言对照](unity6-endorsement-return.md)。

## L116　挂牌价格和撤牌确认（12 月 30 日）

隔离原版直接打开价格页时，简英样本都显示过 WORD.SELLPLAYER 等键名。迁移版沿用可读的“出售选手 / Sell player”和“设置选手挂牌价 / Set asking price”。原版撤牌标题“取消 / Cancel”和取消按钮同文，改用“撤销挂牌 / Withdraw listing”，确认正文保留选手和可能取消的交易金额。原版样本采用直接打开弹窗的方式，不能据此断言正常流程必然出现键名。

## L117　赞助信领取状态与入口（12 月 30 日）

原版 904、905 领取后仍保留灰色确认键。移植版曾将已领键直接替换为合同明细。现在右下显示禁用的“已领取 / Claimed”，明细入口移到相邻位置，同时保留下一笔与战队赛季结果入口。联赛奖和赞助奖分别到账。两种语言各测 720p、1080p。

## L118　球探信的了解程度和合同状态（12 月 30 日）

原版列头写“了解程度”，实际按风格条目数排序。新信纸按行内显示的了解比例排序，身价还没查到时显示“待考察 / Unknown”。机会用完、已过期、已签约和签约后已离队分别显示，避免误把不能报价理解为身价为零。中英文的获知比例和最后签约日使用游戏内统一格式。见[球探信和市场](unity6-scout-letter.md)。

## L119　集训邀请、商谈与逐人奖励（12 月 30 日）

原标题“Trade Request”容易与选手转会混淆，改为“Club trade request”。原文“Respond Later”与“Viewed”混用了已读和已暂缓的含义，按实际操作改成“Decide later”和“Deferred”。联合集训同时增加经验和英雄理解，使用“Joint training”，避免将“Scrimmage”误读为训练赛。详情见[集训和商谈信](unity6-club-letters.md)。

## L120　团建结果和情绪调解（12 月 30 日）

调解信之前只列名字，补回实际结果。区分心结解除、激怒、薪资要求降低、仍愿等待的天数和未解决。关系距离减小代表更亲近，按结算前后的真实差值换算，防止达到上限或下限时误报。英文区分一组与多组、一日与多日。见[团建结果](unity6-activity-letters.md)。

## L121　生涯设置（12 月 30 日）

外出齿轮曾直通全局设置。接回原“载入存档”“返回主界面”“退出游戏”和相应英文。将全局入口单列为“系统设置”与“System Settings”，避免误认离开当前生涯。恢复 Esc 旁的“返回”和“Back”。简英双分辨率见[生涯设置](unity6-career-settings.md)。

## L122　餐厅商品和使用回执（12 月 30 日）

原版英文商店有些商品仍为中文，食用回执可见“周建THE PRESSURE IS RED”一类混语和截断。按实际食用对象和变化量显示，如“Stress 75 → 15”，不把数值已到下限的情形写成有效减压。写入失败后保留所选份数，显示“重试”和“Retry”，不显示成功回执。见[商店对照](unity6-city-shops.md)。

## L123　手机动态和日期（12 月 30 日）

原版英文保留中文的书店分享、工作餐等正文。保留发帖语气，补英文并区分粉丝增减、晋级与降级。迁移版时间原先固定月在前，改按游戏短日期格式显示，保留时分。关闭零值工资提示，避免将未获得的加成当作奖励。见[手机实屏](unity6-career-social.md)。

## L124　选手英雄池和技巧管理（12 月 30 日）

迁移版曾无法从英雄行进入个人英雄池。译文区分“Hero-specific skills”和“Shared role skills”，按游戏中的熟练度档位筛选，理解值用“Hero knowledge”。只有本人显示“Manage skills”。选中技巧后，确认遗忘与取消分开。简中、英文 720p 和 1080p 见[选手英雄池](unity6-career-member-heroes.md)。

## L125　关系篇名与英雄属性（12 月 30 日）

原版英文在关系列表和升级回执保留了中文篇名。对照原版运行时的 11 条关系标签，恢复篇名和人物对应的展示。头像边保留姓名或昵称。关系满级显示“最高级 / Max”。[四组实屏](unity6-career-catalog.md)。

| 篇名 | 英文 |
| --- | --- |
| 繁忙的工作 | A Busy Schedule |
| 伯乐与马 | Mentor and Protégé |
| 压力堆积 | Mounting Pressure |
| 未圆的赛场 | An Unfinished Dream |
| 初生牛犊 | Fearless Rookie |
| 少年轻狂 | Young and Reckless |
| 平庸循环 | Stuck in a Rut |
| 疲惫旅程 | A Grueling Journey |
| 成长梳理 | Taking Stock |
| 只身北漂 | Alone in Beijing |
| 一人频道 | Solo Channel |

此前按旧工程判断 1 号 8000 金币档达到法穿上限。实际发行包用百分比公式，改为“法穿 +13% / Magic pen. +13%”。旧局继续保留原有数值和上限提示。射程和强势期同样按[生涯发行配置](unity6-career-hero-balance.md)校正。

## L126　生涯邀约手机与到场地点（12 月 30 日）

原版切到英文后部分通知、聊天和应答仍显示中文。沿用现有译文，核对 Luo Han、Lu Ming、IceSword 等联系人，英文应答显示 Accept 和 Decline。去向按人物的有效地点校正，避免答应罗涵后在训练室找不到人。两档分辨率逐组检查头像与消息，覆盖五条长消息。见[实屏对照](unity6-career-invitations.md)。

## L127　经理存档变化及读写错误（12 月 30 日）

英文界面原有“无法读取该存档。”和“自动存档写入失败。”等固定中文，现按当前语言显示 “Could not read this save.” 和 “Could not update the autosave.”。外部变更时旧列表仍保留选中项，现清空选择并在原预览区显示“存档已更改或移除。列表已刷新，请重新选择。”及 “The save changed or was removed. The list has been refreshed. Select a save again.”。经理双项目、双语言、两种分辨率的时间戳变更路径见[实屏](unity6-manager-save-card.md)。其他文件系统异常仅核过代码和构建。

## L128　伤病邮件和调整训练（12 月 31 日）

原版简中与英文同场均显示 `WORD.CHANGETRAINING`，中文样本正文可见未替换的伤病词条，且跳转到首名选手。现显示“调整训练”或“Change training”，正文用当前语言的伤病名称，进入训练聚焦当事人。查看状态保持信件未确认，确认仅处理这一封。原版正文和个别提示有差异，保留新版针对当前伤病及训练影响的短说明。[实屏和检查范围](unity6-health-center.md)。

## L129　突破任务与领取（12 月 31 日）

原英文“Task Complete”在可操作按钮上容易被理解为已经结算。改为“Complete task”对应“完成任务”。领取前后按当事人的实际状态更新。原提示“Win 16 following matches”改成“Win 16 games.”，不暗示连胜要求，另显示当前进度。双语及分辨率结果见[突破任务](unity6-potential.md)。

## L130　战队要求和实际达标条件（12 月 31 日）

恢复到资料页的要求复用合同条件。原“城市级级杯赛前1名”和“Got top 1 in City level Cup”对应“最近 12 个月内需赢得城市杯冠军。”与“Win a city cup in the last 12 months.”。排名按原版零起点比较的实际门槛在两种语言显示，原配置 6 对应包含第 7 名。没有按原文反过来改玩法。见[原版与实机对照](unity6-player-claims.md)。

## L131　考察资料中未知的能力（12 月 31 日）

原版零了解度的总评出现 WORD 占位符。自由市场及外队能力改为“未知”或“Unknown”。有估计时继续显示区间，已有确切信息时只显示真实数值。已在两项目简英两档的自由市场与转会资料实测，见[能力对照](unity6-market-player-profile.md)。

## L132　战队要求标题和市场编辑入口（12 月 31 日）

1080p 下市场侧栏“战队要求”或“Team requirements”可能只见折叠箭头。使用和资料页一致的字号适配，增加实际可见字符与绘制顶点检查。编辑沿用“编辑”或“Edit”。简中 720p、英文 1080p 通过，见[市场资料](unity6-market-player-profile.md)。

## L133　考察潜力和位置（12 月 31 日）

原版零了解时的 WORD 占位文本改为“未知”或“Unknown”。移除替代星级的“已了解”百分比，了解进度仍在资料上部。沿用“当前评分”“未来潜力”“无潜力”及 “Current rating”, “Potential rating”, “No further growth”。联赛短码如 ASL2 改用完整的本地化联赛名。原版三位置时两个标签互相遮挡，保留用词并错开展开。L132 也完成了两种语言两档分辨率复验，见[市场资料](unity6-market-player-profile.md)。

## L134　禁选确认和生涯次日（12 月 31 日）

原版 Enter Next 接回“下一步”与“Next”，主动重访禁选才用“返回”与“Back”。保留原版白天时段的“Daytime”，移除旧检查只接受“Morning”的限制，增加具体日期检查。首场训练赛和自动、手动模式见[禁选确认](unity6-career-bp-rows.md)。

## L135　训练报告、共享教练与潜力上限（12 月 31 日）

- 原版 FPS 意识介绍仍提示选手技巧未加入。现有 AK47 技巧已进入爆头计算，意识计入选手综合评分与回合实力。改为说明其实际作用，避免承诺单独加成。战术能力通过综合评分影响初始战术强度。依据为 LegacyStarterRoster.GetOverallAbility、LegacyFpsMatchSimulation.GetRoundOverall、Fire 和 LegacyOpeningFpsTactics.FpsOpeningRating。
- MOBA 意识说明写明游走首波伤害及撤退成功率，判断说明写明出手顺序和辅助支援。两项目共用的英文 Awareness 仍按项目分别显示，能力名沿用资料页 Aim、Solo kills 等现有译名。
- 旧版满潜力写作“无法获得经验”，会被理解成无法获得比赛经验。现改为指明新训练计划受限，并按突破状态说明后续操作。教练总结显示每位队友当前及开训后加成，取消弹窗写明资源和训练房加成，避免用模糊的“确定”表达停止动作。见[训练对照](unity6-training-native.md)。

## L136　训练中的位置与计划（12 月 31 日）

- 原版 POSITION_FPS.ENTRYFRAGGERDES 中的英文 ship 与位置职责无关。现说明突破手率先进入目标区、为队友创造机会。补枪、突袭、指挥和狙击说明采用相同的职责口吻，省去“数英里”等无法在游戏内核对的距离。MOBA 使用原版对应位置名。
- 原版训练悬停卡有 WORD.POSITION、WORD.TRAINEFFECT 等未替换的字段。迁移版共用选计划时的双语字段，按实际计划填充位置、适龄区间、时长、消耗和效果。[实屏及原版对照](unity6-training-native.md)。

## L137　建议卡剩余时间与事件提示（12 月 31 日）

- 原版英文在 1 天时显示 `1 days`，迁移版沿用单数 `1 day`，其余为 `N days`。在 `EnglishAdviceC31/Concerns` 与 Win64 的 `AdvicePriorityAfterReply` 对照第四张卡，简中仍用“1天”。
- 首页观望提示按实际倒计时对应的诉求显示加薪、出场或补强。双诉求样本覆盖薪资与出场的卡片、天数和回复，未逐项拍摄悬停文案。详见[首页建议](unity6-club-reference.md)。

## L138　生涯共用底栏的返回按钮（12 月 31 日）

- 英文英雄池的说明已是 View details，Esc 旁仍显示“返回”。共用底栏绑定时写死了中文。现在创建和重新显示时都从当前语言取“返回”或 Back，防止设置切换后沿用旧文案。
- Review-31-0325 与 Review-31-0330 的 LadderAutoMemberPool 对比可见修正。简英两档检查主角、匿名对手及完整可见字符，PResearch 通过。共用该底栏的其他页面未逐个切换语言复核。见[天梯英雄池](unity6-chess-feedback.md)。

## L139　康复条件和建设目标（12 月 31 日）

原版英文满级康复中心写 below 3，实际 `EMTeam` 中低耐力额外恢复条件是 `member.enduranceCurrent <= 3`。新版训练结算同样包含 3。保留“耐力不高于 3”和 At 3 stamina or below。施工标题此前只有“施工中”，现在区分首次建造和升级，并写出目标等级。两种语言、两档分辨率的训练室与康复中心见[满级对照](unity6-facility-rooms.md)。

## L140　FPS 采购同前缀长昵称（12 月 31 日）

原采购卡会截掉长昵称后缀，导致可能认错买家或接收人。采购与收据统一按文本元素保留首尾，悬停看全名，简英各三档对照通过。固定测试的五人末位均不同，完全重名的席位号分支未另取图。见[采购及闲置枪](unity6-fps-shop.md)。

## L141　FPS 战报的首发身份（12 月 31 日）

原版英文把单人 MVP 卡写成 Starters。迁移恢复此标签时改用单数 Starter，仍用“首发”对应。队伍首发名单标题保留复数。地区沿用统一的国籍和地区译名，位置取出场时的擅长位置。见[原版卡与两图战报](unity6-fps-match-day.md)。

## L142　搜寻与考察的任务状态（12 月 31 日）

旧版英文把两种业务都叫 Mission，空列只说 No Mission，容易和职业剧情任务混淆。转会中心用 Analyst tasks，左列 Player searches 表示找新选手，右列 Player investigations 表示考察具体人。空列用 No active tasks，与未雇分析师的 No analysts employed 分开。取消弹窗继续区分 Stop search 和 Cancel investigation。见[原版与双项目实机](unity6-analyst-desk.md)。

## L143　生涯战术暂停的放弃提示（12 月 31 日）

原版英文问句有 “WAN TO” 拼写错误，回答 “Confirm / Cancel” 时也很难判断取消的是战术草稿还是放弃操作。改成 “Discard your changes and resume the match with the previous tactics?”，并使用 “Discard changes / Keep editing”。中文说明放弃后沿用原战术，按钮用“放弃调整 / 继续编辑”。[简英双档实测](unity6-career-live.md)核对两种选择的落点和保存结果。

## L144　生涯开场短信与对白（12 月 31 日）

原版英文菜单下的第一条来信提示仍是“滴滴滴，你有新信息”。英文沿用迁移版 “Beep, beep! You have a new message.”，简中保留原句。逐字呈现时整段先排版，单独处理控制标记，姓名颜色不计入显示字符。中英文均可点一次读完整句，下一次才向下推进。

[开场对照与证据](unity6-chapter-opening.md)含原版与迁移版双语画面、保存和次日续读。只覆盖开场抽样及所列分支，未全量校订其他章节。

## L145　首次训练赛赛前教学（12 月 31 日）

- 第五步把指天赋的“他”改成“它”。提示说明所选天赋影响本场战斗结果，避免把天赋误解成额外操作。
- 第八步简英均直接引用屏幕上的“专注自身／指挥全队”和 “Self only / Full team”。分别说明控制自己的选手和己方全体。简中分两行，避免标签与释义混在一起。
- 第九步将旧文案的“下一步”改为当前按钮“开始比赛 / Start Game”。四个聚焦步骤区分按高亮按钮继续和点击提示框关闭，两种操作结果不同。首轮只读建议标明教练代选，后续手动禁用仍提示立即锁定。
- [原版与迁移版实屏核对](unity6-career-guide.md)覆盖简英两档，额外比对英文控制设置和简中字号。

## L146　商谈与研发邮件的英雄理解（12 月 31 日）

- 原英文商谈卡留有中文“英雄理解”，正文和部分属性以省略号截断。标题统一为 Hero Knowledge，数量标签用 Knowledge，完整列出 Power spike、Gear needs 和 Early Game 等值。说明分成两句 “Play this hero to gain knowledge. Spend it to research this hero's skills.”
- 技巧提示中的 Base effect 指本次研发星级对应的基础效果。发信时没有选定出场阵容，不展示实战士气惩罚。通用技巧另说明选择匹配英雄以后熟练度和士气会影响效果。
- [两种语言、两档分辨率和原版对照](unity6-hero-understanding.md)。简中说明固定 20 号，英文 18 号，检查全文和悬浮窗实际大小。

## L147　商谈资源不足（12 月 31 日）

原版的“条件不满足”没有指出原因。英文在行末只能看到 “Requireme…” 等残句。迁移版原先只有红底和底部总说明。现在每行标出资金、经验、英雄理解、信用币、杯赛积分中的具体缺口。选手已不在队则显示“选手已离队 / Player left”。保留接受按钮禁用和底部提醒。

[原版与迁移版](unity6-club-communication.md)简中、英文两档实屏核实“理解不足 / Not enough knowledge”和“杯赛积分不足 / Not enough cup points”，以及 12 位宽昵称在改人列表中保持一行。其余不足说明走同一组件，未逐项造缺额实屏。

## L148　生涯研发的目标、范围与效果（12 月 31 日）

取原版 9 种攻击与 38 项附加效果的动态说明，对照 PlayerCareer/Research/catalog、原版预览函数和迁移版战棋公式。改动限显示和检查，未修改旧存档、技能表或战斗判定。

| 样本 | 原问题 | 简中与英文处理 |
| --- | --- | --- |
| 301、302、401 和 402 | 英文原版把物攻译成 Material attack，迁移版此前仅显示名称 | 攻击列明物攻或魔攻与熟练度的关系。支援另列友方免伤。Physical attack、Magic attack、Allies take no damage. |
| 40409014 | 原英文将双防 +10% 写成解锁等级 | 目标为自身，战斗中物防和魔防 +10%。In battle, physical and magic defense +10%. |
| 40401015、40402011 | 只写范围内人数，未区分阵营 | 区分 1.5 内至少三名友方与至多两名敌方。复位的是下回合初始行动值，不能写成额外增加 50。 |
| 40402017、40401017、40403017 | 只说类型匹配 | 分别指明目标为远程、爆发、近身系。Ranged、Burst、Melee。 |
| 40404012、40404013 | 两条能力转移的译文完全相同 | 分开写单杀和团战，Solo Kill 和 Teamfight。 |

范围限制。文字说明按已发行配置展示。部分即时修正不登记持续增益。能力转移的早期判断已由 L184 更正，实测有一回合标记，实际能力不变。界面检查不代表 38 项均已实战触发。[实屏与验证范围](unity6-career-research-pool.md)。

## L149　天梯对白和指挥方式（12 月 31 日）

原版英语选择页第一项仍是“指挥全队”，另两项为 “handle it seriously” 和 “Perfunctory”，玩家很难从字面判断自己能控制谁。保留中文版的三个原有选项。英语继续使用 “Control the team”、“Control my player” 和 “Play automatically”，与实际三条操作路径一一对应。两句训练提示按英文句式显示，局部战斗与团战分别用 skirmish 和 teamfight。未改选项顺序、战斗类型和奖励。

原版简英双尺寸及新版三条模式均有[实屏记录](unity6-ladder-goals.md)。新版这批手动实测固定为团战，另外三种事件的组句还需各自的实屏覆盖。

## L150　杯赛日期格和同日多场（12 月 31 日）

英文青年杯在受限宽度下曾只显示 China Youth，扩大后仍缺 Competition。无 AI 按钮时按需分两行显示全称。AI 占右侧时用杯赛类别与赛制，完整赛事名保留在详情。同日多场按实际赛制去重并列，避免把第一场 BO1 当作当日唯一赛制。分列显示“查看战报 / Match report”“赛前准备 / Pregame”和“待赛 / Upcoming”。见[日历实屏](unity6-calendar-meeting.md)。

## L151　影院和健身馆导师（12 月 31 日）

原版英文电影院的问候、门槛和奖励里仍有中文。新版按具体角色显示 Mage、Assassin，区分 class skill 和 hero-specific skill。回执采用实际方案名，如 Assassin XP training 5，并列出使用时的体力和属性成本。社会属性达标条件与具体方案消耗可能不同，按各自配置呈现。原版五月影院第二阶段错查网吧方案的行为未照搬，两个顺序均已实测。见[六处导师](unity6-city-activities.md)。

## L152　出场承诺的期限与目标（12 月 31 日）

经理答应增加出场后，原英文提示要求完成过去月份的目标，中文只说下月多给比赛。统一为本合同要求的月度末局首发比例、每月 1 日核算上个月及实际截止日。英文对话同时简化了出场请求、感谢和稍后答复。对话末尾仍显示另一项未处理诉求。比例和日期来自该成员的合同与承诺状态，示例 40% 和 06/05/2017 均非写死。见[两项目答复与调解实测](unity6-team-mood.md)。

## L153　比赛历史（12 月 31 日）

- 原版调试录像列表在默认中文和英文中标题截为 WORD.MOBA…，关闭和载入显示 WORD.CANCEL、WORD.LOAD。新版按存档浏览语义显示“比赛历史 / Match history”和“返回赛程 / Schedule”，分别标注赛果和回放入口，无录像不提供可点的观看动作。
- [原版及新版对照](unity6-match-archive.md)含双项目简英 720p、1080p。调试入口不随此项开放。

## L154　出场率与轮换（12 月 31 日）

- 原版无比赛时本月 0%、上月 100%，英文把本月实绩也写成需要达到的要求。100% 是免于触发低出场诉求的默认值，不能作为实际出场记录。
- 选手资料把合同要求、当月实绩、上月实绩拆成三行，增加比例所对应的首发次数与已完赛系列赛数，按原版向下取整。没有完赛显示“无比赛 / No matches”，缺失名单显示“记录不全 / Incomplete records”。双项目[简英实屏及边界验证](unity6-team-mood.md)。

## L155　技巧容量与确认遗忘（12 月 31 日）

- 研发入口因容量已满而转入管理时，显示“技巧已满，请先遗忘一项。”或“Full. Forget a skill to continue.”。原版提示区域横跨计数标签，现给数字预留固定宽度，满额和腾出一格后均检查实际文字范围。
- 确认时显示列表中的序号、技巧名、效果，并提示理解不会返还。第 6 项和第 4 项同为近身物攻及钢铁之肤，序号用显示行，存档操作仍按技巧标识。[简英双档及真实扩容](unity6-career-research-pool.md)。

## L156　区分参赛资格、赛后结果和回合分（12 月 31 日）

赛前取得附加赛资格不能当作已经晋级。赛后按本队结果显示「晋级成功／Promoted」「未能晋级／Missed promotion」「保级成功／Avoided relegation」或「降级／Relegated」。概览括号中本队在前，查看赛程时按照原版上级队在左。FPS 的积分榜只列地图胜场，单图日历详情保留回合数。已核[简中与英文双分辨率](unity6-league-competition.md)，含长队名、成功和失利两种读档结果。

## L157　联赛赛制和转会时间（12 月 31 日）

- 旧版介绍中负场分值与 EMSeason.RankData.points 矛盾，保留胜 3 分、平 1 分、负 0 分，英文同步为 Win 3 pts、Draw 1 pt、Loss 0 pts。
- 升降级按所在联赛拆开。低级只写晋级，顶级只写保级，中级并列。直升、直降和附加赛分别写出名次、对阵和比赛日期。两期转会窗口写出起止日，日期和奖金跟随本地设置。
- [原版及两项目实屏](unity6-league-competition.md)覆盖简英、720p 和 1080p。概览改用联赛缩写，赛季标题移回左栏，不占用页签区域。

## L158　研发成果与容量不足（12 月 31 日）

原版隔离实屏发现两处风险。FPS 英文地图和技巧容量不足时，弹窗正文为空，只见 Cancel 和 Confirm。中文把取消与放弃成果绑定，玩家可能误丢研发结果。可查[原版图索引](unity6-research-overflow-original.sha256)中 EnglishFpsLabOverflow31 与 ChineseFpsLabOverflow31 的 Overflow0、Overflow1 及 1080p 对应图。

两个项目都把“取消”保留为安全返回，另设放弃确认。简中与英文分别说明所缺地图或技巧容量、下一步的遗忘选择、放弃的对象与实际损失。MOBA 的英雄理解消耗与规则取值一致。两种语言在 720p 和 1080p 检查了取消、替换、放弃和重新读信。[复核结果与范围](unity6-research-mail.md)

## L159　生涯日程与初级用户工资加成（12 月 31 日）

初级用户的“工资加成”原来没有值，容易被误解为尚未加载。对照原版 RosterA30 的 Status，零加成显示“无 / None”，实际薪资不变。日程左上角由 Esc 改为“主菜单 / Menu”，右下角标明“外出 / Go out”，避免同一按键指向两个去处。午间宿舍与晚间备战分别显示“选手宿舍 / Dorm”和“教练与备战 / Match prep”。[两档简英对照与操作](unity6-career-schedule.md)。

## L160　下一图换人费用（12 月 31 日）

FPS 的“胜场奖金 / Win bonuses”保留各自的合同金额。选替补后，原先五个相同的“换下此人 / Replace”改为“奖金差额 / 操作”和“Bonus change / Action”列下的带符号金额或“不变 / No change”。支出减少用绿色，增加用浅红。底栏“胜后净额 / Net if won”表示获胜后的净收入，可能为负。关闭比赛结果信时不报差额，继续显示换人操作。[杯赛决胜图前换人](unity6-fps-match-day.md)简英两档复核。

## L161　生涯导师拒绝与领取（12 月 31 日）

仅说不合格时，玩家还得重开对话核对。现在简英都写出缺少的职业、技能级别和份数，区分通用与英雄专用技巧。任一职业满足即可时用“或”与 or。必须同时达标时只列缺少的部分。领取多份计划时逐份显示经验、理解及训练时才会产生的消耗。保留原导师剧情和语气。[简英双尺寸实测和限制](unity6-city-activities.md)。

## L162　购买后余额与晨训条件（12 月 31 日）

同一项 Stamina 在晨训主面板使用“行动力”，导师回执曾写成“体力”，现统一为“行动力”。确认和回执都写明解锁后实际余额，以及每次训练消耗或仍缺的资源。英文单数使用 1 fan，不把解锁费列进每次消耗。[四至六月的简英实机样本](unity6-training-merchant.md)。

## L163　生涯禁选已装备项（12 月 31 日）

有多个候选时，以“已装备 第 5/5 项”和“Equipped 5/5”表示当前项的位置。滚动到该项后按钮仍显示“已装备”或“Equipped”，避免误认成另一条待装备动作。简英及长昵称路径见[生涯禁选记录](unity6-career-bp-rows.md)。

## L164　交锋英雄熟练度（12 月 31 日）

交锋头像沿用禁选六档熟练度。英文依次为 Amateur、Pro、Expert Pro、Elite Pro、Master、Legendary，避免同一熟练度在两个页面使用不同称呼。中文沿用原等级名。局内等级另标 Lv.，战果不再用局内等级覆盖熟练度。见[交锋同场对照](unity6-moba-series.md)。

## L165　签约前关系与心情（12 月 31 日）

关系入口按实际了解度注明 50% 门槛。沿用原版 Team Building 和 Relationship Map，中心身份用 Candidate 或 Club player，区分候选人和队员。首轮关系色框内有文本值但画面没字，补回文字区域与字号缩放，检查每个标签能在一行画完。情绪随名单的中心选手切换，只有查阅头像时保留原中心。见[签约前的队内关系预览](unity6-scout-desk.md)。

## L166　赛果邮件（12 月 31 日）

- 原缩窄按钮中的英文在低分辨率裁字。改用 Replay、Stats 对应录像和数据，Win64-Test 在 720p 和 1080p 检查单行及可见字符。
- 旧局只保存部分成长信息，理解区增加“已记录 1/5 局”或“1 of 5 games recorded”。单人无流水显示“未记录”或“Not recorded”，避免与实际增长 0 混淆。
- 分开说明已生效的基础士气、赛后情绪和待确认收支。简中与英文的折叠、地图与结算见[赛后邮件](unity6-match-result-mail.md)。

## L167　个人理解和历史记录（12 月 31 日）

原版 FPS 的字段与 MOBA 共用。FPS 采用“个人理解增长”与 Individual knowledge gained，六名选手逐一显示“无”与 None。MOBA 无历史流水时继续用“未记录”与 Not recorded，实际没有增长才显示“无”。[双语实机对照](unity6-match-result-mail.md)包含点名、换人和收折后的返回位置。

## L168　赛前分析和对手资料（12 月 31 日）

赛前分析信恢复关键选手的姓名、来源、位置和首发状态。原来白字在浅蓝标签上对比度低且被裁切，改用原版深色字并校验实际渲染长度。对手资料沿用转会页的了解度、关系预测和派球探文案。[原版与 Win64 双语对照](unity6-mail-players.md)。

## L169　夺冠奖励的单位和确认结果（12 月 31 日）

原版区域杯把 2.5 作为显示基数，实际发放前却截断为 2。按原逻辑增加 10 点，复用选手面板的倍率，简中“潜力上限 +0.135 星”和英文“Potential limit +0.135 stars”均与实际增量相符。其余选手标明“基础士气”和 Base morale。选中、确认、放弃分开表述，明确确认后不可再改。参见[原版与 Win64](unity6-champion.md)。

## L170　训练报告的两种变化（12 月 31 日）

明确“净变化”已包含年龄衰减。英文使用 Net change includes aging loss. 并区分 In training 和 No training。保留原版的训练计划入口，另用“查看明细”和 Details 进入所选结训者的完整数据。参见[全队训练报告](unity6-training-table.md)。

## L171　职员解锁信的岗位和费用（12 月 31 日）

人员解锁 → 打开席位或招聘方式信。原版 Can Recruit More Coach 改为 Coach slot unlocked，分析师方式用 Analyst recruitment method unlocked，区分空位与可用招募渠道。原版招聘卡可见 WORD.TIME、WORD.COST，改为“用时、费用”及 Duration、Cost。发布后改为剩余天数，英文区分 day 和 days。[实屏与范围](unity6-staff-unlock.md)包含双项目的分析师席位和两种岗位的地区招聘卡，未单测剩余 1 天。

## L172　完工信的等级和维护费（12 月 31 日）

邮件 → 建设。原版英文标题栏中的 Level1 改用房间名和等级，如 Training room · Lv. 2。Monthly fee 显示实际每月维护费，下方 Construction cost 单列一次性建设费用及完工日期。原版英文邮箱抬头仍出现“邮件”，迁移版使用 Mail。媒体渠道说明按语言显示，参见[设施实屏](unity6-facility-rooms.md)。

## L173　训练商人商品名与单位（2027 年 1 月 1 日）

生涯 → 酒吧 → 训练商人。原版英文货架仍含“角落的卡座”和“粉丝驱动战士训练2”，价格为 4000 follower，说明为 privateFighter hero understanding 和 Action force。新版实屏为 Corner booth、Fighter fan training 2、4000 fans、Fighter knowledge 和 Stamina。Per session 另列每次训练扣除的 50 fans，避免误以为解锁当场扣两次。简中同步区分两笔成本。[原版与迁移版对照](unity6-training-merchant.md)

## L174　导师重访与书店技巧格（2027 年 1 月 1 日）

自由活动 → 训练室或城里导师。原版部分英文对白缺翻译，统一显示职业、所需技巧和奖励。赵峰的“想要更快的成长”改为“想要更快地成长”。原文“下个月再来找我”只用于四、五月。六月领完最后一课时改为“本月的方案都给你了。”和 You have all my plans for this month. 五月书店第二课的坦克、辅助通用技巧各 3 个，在起始 5 格时补“技巧上限升到 6（关系奖励）”及对应英文，避免让玩家反复替换而无法同时达标。[六处导师实屏和读档](unity6-city-activities.md)

## L175　英雄熟练度和训练门槛（2027 年 1 月 1 日）

晨练与天梯英雄卡、双队候选和手动禁选筛选。本作英文统一按从低到高使用 Amateur、Pro、Expert Pro、Elite Pro、Master、Legendary。简中为路人、普通职业、职业高手、职业顶级、王者级、传奇级。技巧数值和英雄理解分开显示。导师计划 20105 的原版英文误把压力写成团建改善关系，迁移版一度在压力为零时也报中文“当前压力过大，无法选择”。现在为 Stress +5，仅到达或超出上限时显示“训练后压力须低于上限”或 Stress must stay below the limit。已验 89、90、91 三种结果，英文训练路径另查可见中文残留。[对照与失败记录](unity6-training-merchant.md)

## L176　团建选人与标题（2027 年 1 月 1 日）

- 英文页签原来只写 Team building，标题背景未随长度扩展。恢复 Team Building Activities，确认键由 OK 细化为 Confirm。选择活动发起者和参与者改为 Select Organizer 和 Select Participants。发起人自己在参与区显示 Organizer，其余受限人员为 Unavailable。关系与不可选标签可缩字。
- 沿用已缩短的活动条件和正确单复数，避免照抄原版的截断字段与 1 days。[原版及实屏](unity6-team-building.md)中英文、两个项目和两个分辨率已复查。

## L177　考察中退役（2027 年 1 月 1 日）

在关窗与退役同时发生时，优先提示退役。任务行用“即将退役”和 Retiring，资料页说明不可转会，选分析师时提示考察将于退役时终止并空出名额。没有把预计报告日写成退役日。已核两项目双语两档，[记录及限制](unity6-scout-desk.md)。

## L178　选手潜力和考察资料（2027 年 1 月 1 日）

原文“无潜力”与原迁移英文 No further growth 在这个位置只对应提升潜力的目标列表为空。选手仍可能通过训练继续提升能力。将两处统一为“暂无潜力目标”和 No potential goals，考察了解度为零单独显示“未知”和 Unknown，当时隐藏目标条数的判断已被原版实屏推翻，按 L237 修正。已核[派单资料和签约](unity6-scout-desk.md)的简英两档，未将未解锁的目标显示为已完成。

## L179　考察历史（2027 年 1 月 1 日）

历史页标题改为“考察与历史报告”与 “Investigations and past reports”。姓名下方单列“已完成”与 “Completed”，逐份显示报告日，避免与在办的剩余天数混淆。简中和英文在两档分辨率均可滚到最早一批并打开资料，见[考察报告](unity6-scout-desk.md)。

## L180　转会筛选的联赛和国籍（2027 年 1 月 1 日）

- 原版两项目的联赛选项来自本项目的完整赛事表。菜单与已选项显示全名，英文高级筛选的窄摘要保留简称。FPS 11、12、13 的简中名称补“区”，与原版语言表及同页非洲及中东区对应。两种语言均按实测的编号显示，未登记和跨项目的联赛不混入。
- 58 个国籍改按当前可见名称排序，读档用代码重找选项。英文保留原版常用的 North Korea 和 South Korea。对照原版英文，Columbia、Danmark、Unites States 分别采用 Colombia、Denmark、United States of America，Czech 用国家全名 Czech Republic。简中名称不改。仅调整可见文本和顺序，原有国籍、地区和联赛标识不变。
- 隔离 Win64 输入 `918382fe6a8a2fac`，对照原版 `NativeUI/Test/*League01A*` 与 `Review-01-0257/Standalone` 的 PlayerMarket、FpsMarket。简中及英文 720p、1080p 的 MOBA 20 项、FPS 16 项联赛逐项比对名称和编号相同。简中 58 项与原版一致，英文只有上述四项差异。普通版见[02:57 体验包](unity6-jan01-preview.md)。

## L181　FPS 录像返回目标（2027 年 1 月 1 日）

四个入口按返回目标区分。投掷记录用 Back to utility log，携带与投掷用 Back to loadouts，枪械记录用 Back to weapons，C4 记录用 Back to C4 events。均在原返回按钮上追加回合号。原版没有这四个细分记录页。此前录像定位后会丢失返回处或沿用上一个入口，现由实际回看操作决定，不改变原版常规回放文案。简中、英文 720p/1080p 实测见[录像返回](unity6-fps-observer.md)。

## L182　查看耐力、情绪和士气（2027 年 1 月 1 日）

耐力格沿用原版“耐力(当前/上限)”与“Endurance(current/max)”的表达。不可查看的资料统一为“耐力未知 / Endurance unknown”，不显示数值浮窗。MOBA 战术页复用队伍页已有的情绪和士气翻译。简英两档分辨率已核对[实际显示和返回](unity6-manager-tactics.md)。

## L183　经理禁选提示和克制指南（2027 年 1 月 1 日）

原画面的换人提示在英文 720p 会将末词 heroes 挤到下一行。现在在原有区域按实际宽度调整字号，保留局数、比分、点击与拖动两种操作。禁用阶段用“Ban · Enemy {role} · Click a blank slot to switch”提示切换对手位置。指南标题沿用 Skill counters。简英两档画面及操作见[禁选复核](unity6-manager-tactics.md)。

## L184　战棋转移标记和出招提示（2027 年 1 月 1 日）

| 位置 | 观察 | 处理 |
| --- | --- | --- |
| 技巧 40404012 / 40404013 | 研发写成能力直接转给队友。原版界面出现两枚图标，但单杀或团战数值不变。 | 研发、装备与施放前提示均说明只显示一回合转移标记。统一用单杀 / Solo Kill、团战 / Teamfight。 |
| 棋子上方与右键战斗资料 | 迁移版少了红绿标记。原版详情默认分支可能直接显示枚举名。 | 复用原图标和边框，补全正负数值、剩余时间和实际属性不变的说明。 |
| 攻击按钮悬停 | 原版配置的攻击后技巧中，临时攻防和转移等条目仅出现名字。 | 实战卡片统一显示攻击后技巧的条件和效果。悬停不执行技巧。 |

[实屏和规则范围](unity6-chess-feedback.md)记录两组转移。其他临时攻防效果仍需各自的实战依据。

## L185　技巧研发教学（2027 年 1 月 1 日）

- 原文将研发消耗写成“英雄技巧”，实际消耗英雄理解。改为“开发英雄技巧需要消耗英雄理解”，英文使用 hero knowledge。补充等级区分，修正“英雄技巧由等级的区别”。
- 正式研发会消耗理解，教学只演示选择与预览。两种语言都注明演示边界。分开显示阅读提示和高亮操作，下一步文案与实际按钮一致。
- [原版对照、跨语言重启与演示余额](unity6-research-lesson.md)通过。适用范围是已有训练教学进度的旧开局。

## L186　世界冠军通关页（2027 年 1 月 1 日）

原版英文继续按钮截断，结束按钮在两种语言下都容易让玩家以为会退出程序。实际先新建存档，再返回标题。改为「存档并回标题 / Save and return to title」与「继续经营 / Keep managing」。正文沿用起始联赛、天数和队名，英文区分 day 和 days，队名不得注入富文本。简中 FPS 及英文 MOBA 各在 720p 和 1080p 验证，见[通关实机记录](unity6-world-ending.md)。

## L187　管理生涯保存提示（2027 年 1 月 1 日）

统一顶部提示为「正在保存游戏… / Saving game…」，去掉原版省略号前的空格。写入失败时明确说明可以重试。通关页额外提示仍能继续经营。已核快速保存、另存、覆盖及通关保存，失败分支用返回失败模拟。见[保存实机记录](unity6-world-ending.md)。

## L188　FPS 杯赛赞助快捷按钮（2027 年 1 月 1 日）

简中 1080p 有译文但画面中按钮无字。复用同页标题的字号适配，保留既有中英文案。简中、英文各 720p 和 1080p 实点并检查字形和报价页，见[前后证据](unity6-youth-cup-intro.md)。

## L189　旧教学训练室教练名、返回和赛事（2027 年 1 月 1 日）

原先 1080p 两种语言的姓名板都空白，现跟随生涯字体适配。右下显示战队基地或 Team base，右上读当日日历，使用本地化月日和倒计时。核对第八句前后跨语言重启，[8 段与两张旧图](unity6-research-lesson.md)。

## L190　友谊赛对手位置和等级（2027 年 1 月 1 日）

翻译和等级值在 1080p 已有输入却没有字形。按原版恢复金色等级，调整小卡位置和等级的字号。旧阵容与 3483620 的数值各按原档读取，双语两档共八段。原英文版的英雄池仍有中文名，移植沿用英文目录。见[原版和当前对照](unity6-friendly-scout.md)。

## L191　MOBA 击杀提示与团建头像姓名（2027 年 1 月 1 日）

旧英文词表的大小写、连写、完整句与短标签混用。选手行沿用 Double Kill、Quadra Kill、Rampage 的短写法，简中使用原词义，保留比赛记录内的选手名。团建卡五人姓名各自排版，最长的第五人可换行，完整姓名见资料。见[当前实机证据](unity6-manager-detail-actions.md)。

## L192　首场双方选手的精神与压力上限（2027 年 1 月 1 日）

[对手和己方资料](unity6-friendly-scout.md)都有完整字段名，却在早期阵容显示 0/0。缺失的是实际比赛上限，保留两种语言的标签，接回同一版本对应的比赛属性。简英首场及新旧友谊赛合计 13 段。

## L193　安拆包百分比在英文小窗口为空（2027 年 1 月 1 日）

[FPS 进度条](unity6-fps-round-end.md)旧文字框高 24，18 号字单行约需 26。改用 184×36、字号 18–20，检查激活状态、完整单行与满条 100%。简英 720p 和 1080p 复验通过。

## L194　FPS 跟看与固定（2027 年 1 月 1 日）

名单提示用“移开继续跟看 · 点击固定”和“Hover to follow · Click to pin”，区分移出后仍跟看与点击锁定。双语 720p、1080p 各查实况和第 16 回合回看，见[操作与取证](unity6-fps-round-end.md)。

## L195　生涯左右复活数字（2027 年 1 月 1 日）

左方数字被画面截掉，切换语言也会缺失。两侧统一改在卡片靠地图的一边显示，简英和两档尺寸均核到三位数。见[修复与实测](unity6-career-live.md)。

## L196　自动行动时的当前角色和血量（2027 年 1 月 1 日）

资料复用双方角色的原版卡片与本地化名称。自动回合也能查看。血量、状态和数值按屏幕位置分开。双语两尺寸和低画质共五段，[检查全盘、旋转和暂停](unity6-chess-feedback.md)。

## L197　结局页由操作决定按钮名（2027 年 1 月 1 日）

七场比赛结局首项用“回到比赛日早晨”与 Restart Match Day。拒绝邀请保留“载入最近存档”。八个结局第三项“返回标题画面”与 Return to Title，点击后到主标题。[实测去向](unity6-career-interview-final.md)。

## L198　冠军之路英文标题截断（2027 年 1 月 1 日）

Championship Journey 在 720p 只见首词。按标题宽度扩展原底图，给洲际选项腾出间距。双项目 78 个英文赛事名中 9 个在原字号下超过卡片，改为卡内适配，逐行检查可见字符。[原图、初测和复查](unity6-cup-schedule.md)。

## L199　未入围和未选中分开表达（2027 年 1 月 1 日）

“未入围”与 Not qualified 说明资格条件，保留满员锁和查看分组、赛程的说明。只需确认时不引导玩家报名。[简中 MOBA、英文 FPS](unity6-cup-mail-decider.md)。

## L200　直播开场及收场的台词误用姓名（2027 年 1 月 1 日）

原三次直播的准备化妆与致谢正文分别参照 WORD_1009、WORD_1025，署名单列。四月逗逗鱼、五月糊糊牙。六月开场数据曾误引四月署名，按同场邀请与 WORD_1026 收场署名统一为痘痘音。英文字段按同场拼写，六月实图为 Doudouyin staff。已校正九字姓名底板，并对真实语言及文字边缘加检查。[原问题与修复后四组图片](unity6-career-interview-final.md)。

## L201　禁选与实战中的英雄评语（2027 年 1 月 1 日）

按同一英雄和定位取得中英文说明，强势期、装备需求和职责评分分开显示。英文描述的语义及显示范围对照 [禁选、观战与回放](unity6-moba-series.md) 四种组合共八段。

## L202　实拍语言与运行参数保持一致（2027 年 1 月 1 日）

专项改为逐张校验实际语言，避免沿用上一个测试目录的偏好。设置应用和重读仍专测偏好持久化，先英后中。已保留受上一段语言影响的首次失败记录，见 [设置复核](unity6-title-settings.md)。

## L203　英文直播推荐等级不再截断（2027 年 1 月 1 日）

英文选项收短，保留活动类型、对应能力、等级和推荐含义。推荐等级不够仍可尝试。实测[三轮各六项](unity6-career-interview-final.md)单行、文字可见和边距。

## L204　选手注册和经理模式（2027 年 1 月 1 日）

Player Register 改为 Player Registration，增加与同屏其他未开放服务一致的提示。Career Mode 改为 Manager Mode，故事解锁条件及原档预览同步。见[标题设置](unity6-title-settings.md)。

## L205　状态页对手及工资加成的归属（2027 年 1 月 1 日）

“城市冠军”来自对方头衔，保留头衔及原值，在前方明确对手。Salary bonus 与 Fans 同栏右对齐，金额另起一列，给紫色底板的斜边留空。[实测](unity6-career-exploration.md)。

## L206　战棋开局强弱（2027 年 1 月 1 日）

原英文字段使用拼音 Xiaoyou 或把大优写成 Big game。按真实部署档位区分 Slight、普通、Major 三档优劣，均势用 Evenly matched。保留中文及原色。[团战开场](unity6-chess-feedback.md)。

## L207　关系天赋数值说明（2027 年 1 月 1 日）

恢复中文和英文的技能目标、伤害公式、护盾量和回合数，沿用各处真实战斗计算。原等级名称与人物名保留。[效果核对](unity6-career-exploration.md)。

## L208　续约期间的金额口径（2027 年 1 月 1 日）

旧档没有报价当天能力时，跨日回看只能重算今日估值。两语注明估值时间，避免把今日数值当作已经支付的金额。[续约流程](unity6-transfer-screens.md)。

## L209　六月的报名表物品编号（2027 年 1 月 1 日）

原 DT_MMP_03 第 71 行给 90001，第 39 行开奖扣 90003，四月物品名会误导已登记六月的选手。新报名按当月显示 90003 对应的六月登记表。已导入的历史月份保持原值，不将旧档的四月票批量替换成六月票。[道具页与查榜](unity6-city-activities.md)。

## L210　爆发效果与战棋倍率（2027 年 1 月 1 日）

二象性状的说明区分比赛模拟与战棋。简中与英文均说明模拟进入爆发状态，战棋出现图标，攻击倍率不变。卸下后移除标识和说明。两种分辨率逐字检查并与有实际伤害的同一攻击对照。[战棋提示](unity6-chess-feedback.md)。

## L211　杯赛签表中的球队日期（2027 年 1 月 1 日）

查看往届签表时，入口为「查看战队 / View team」，队伍页注明「当前战队 / Current team」及查看日期，避免误当作历史阵容。未定名额不提供链接，当前未注册时给出双语提示。两项目均核过简英双尺寸。[签表实测](unity6-cup-schedule.md)。

## L212　训练结果与净变化（2027 年 1 月 1 日）

训练前、净变化、训练后和已计入的影响分列。英文对应 Before、Net change、After、Included effects。检查为净变化 −0.15 的记录同时注明训练房 +0.03 和年龄衰退 −0.15，不能按分项把净变化再加减一次。英文区分未确认的 Pending report、已确认的 View report 和无对应信件的 Team mail。[两项目实测](unity6-ui-secondary-pages.md)。

## L213　原版研发页的未翻译键名（2027 年 1 月 1 日）

原版隔离副本 FpsLabCoach01 的四组画面已校验语言，仍可见 UIFPSSKILLRESEARCH 和 WORD 开头的键名。该现象限于这组参照。迁移版显示技巧研发、选择教练、取消及对应英文。对照教练资料打开和关闭，不复制该异常。[实屏依据](unity6-secondary-ui-reference.sha256)。

## L214　到队、离队和退役来信（2027 年 1 月 1 日）

新选手加入对应 New Player Joined，Transfer 类别，发件人及正文按同一选手姓名。触发于正式入队，不用待签约或转会申请的口气。原版英文 Joined 左上仍显示中文的「邮件」「邮件类型」，迁移版使用 Mail、Mail type。此前已有必回邮件时，底栏可能显示 Must respond，与本封是否必回分开判断。[简英对照和重开](unity6-transfer-screens.md)。

## L215　查阅已签条款（2027 年 1 月 1 日）

原报价第五项是签字费。历史合同无该字段，改为生效日（Start date）。队内定位旁写合同约定（Agreed role），避免将下期的首发承诺误读为已经调整的现阵容。现合同与新合同分开列明，生效日和薪资开始结算日期也分开。只读表的发送改为合同管理（Manage contracts），取消改为返回（Back）。[简英实屏](unity6-transfer-screens.md)。

## L216　历史比赛与当前阵容（2027 年 1 月 1 日）

赛季信、对阵和转会历史里的队名打开的是“当前战队 / Current team”，带当前日期。原比分与转会时的金额保留。找不到注册队伍时，转会页提示“该战队当前未注册。 / This team is not currently registered.”。不把今天的选手写成当年出场者，见[简英实屏](unity6-club-links.md)。

## L217　经济局和半强起（2027 年 1 月 1 日）

旧 strings.lua 3334 对半强起承诺不影响下一局，CSPlayerEconomic.GetCanUseMoney 仅对经济局预留资金，CSPlayerWeapon 和 LegacyFpsRoundPurchases 对半强起按条件购入手枪、半甲、投掷物。简中改写为“酌情购买手枪、半甲和投掷物。”，英文为“Consider pistols, Kevlar vests and grenades.”。保留经济局的留钱说明，长枪局也不承诺无条件买齐。此处只调提示，未修改执行策略或金额。[实屏](unity6-fps-shop.md)。

## L218　FPS 研发材料和领取对象（2027 年 1 月 1 日）

研发对比允许正在查看的地图与待领成果不同。现按对象区分「现有材料 / Materials on hand」「另有成果待领 / Another result ready」，独立显示历史成果、领取对象和完成日期。地图理解与技巧容量分开，明确材料现有数和所需数、学习占用容量，二次遗忘说明具体目标。原版扣款规则仍按同图同星、M4 理解和探身理解处理。见[实机对比](unity6-ui-secondary-pages.md)。

## L219　交易日期与候选地图名（2027 年 1 月 1 日）

在英文界面，交易历史的日期栏曾把 19/01/2017 截为 19/01/201。调整列宽和适配，保持用户选择的日期顺序。选图卡的 Ban / Pick 与地图名重叠，简中对应的禁用和选择也会挡住图名。给原名独立一行，保留 dust2、cache、mirage、train、inferno，不将地图内部名另译。两处均在简中、英文与 720p、1080p 复核，见[转会](unity6-transfer-current-club.sha256)及[选图](unity6-fps-veto-names.sha256)。

## L220　生涯状态的五项属性（2027 年 1 月 1 日）

原版 strings.lua 和 english.po 的短名依赖六角图宽度，迁移后的 Intelligence 等五个英文全称在这里太长。保留全称和中文短名，英文改在进度条上方显示，数值靠右。简英 720p 和 1080p 的午间、晚间均已验，见[生涯状态页](unity6-career-exploration.md)。

## L221　队员雷达和精神、压力说明（2027 年 1 月 1 日）

原队员面板有七处 UIHintCustom，迁移版丢失鼠标说明。补齐简英文本后，首次英文画面中精神说明挡住了右边压力数字。两项状态提示改到标题上方，同时保留精神、压力和上限。见[双方队员资料](unity6-career-member-heroes.md)。

## L222　禁选中查看已锁定的英雄（2027 年 1 月 1 日）

原提示无论有无待选对象都要求另选。现在仅在尚未选择时提示另选，有待选对象则在下行标出“待禁用”或“待选用”，英文用 Pending ban 或 Pending pick，并附英雄名。[经理 BP](unity6-manager-draft-detail.md)已实测禁用轮简英双尺寸。

## L223　分配装备时的拖放说明（2027 年 1 月 1 日）

旧提示只写拖回列表。按原版允许的区域，中文说明可拖到画面下半部，英文用 drop in the lower half。队员接收区优先，已付装备解除分配仍保留费用。[采购实测](unity6-fps-shop.md)覆盖中英文和小窗口。

## L224　战棋视角和缩放提示（2027 年 1 月 2 日）

区分右键点击、拖动与滚轮。悬停视角按钮时同时提示拉近跟随行动者，以及旋转 90° 和查看全盘会重置缩放。简中按分句换行，英文分开写两种操作和共同结果，避免小窗孤字。[战棋实测](unity6-chess-feedback.md)包含简英双尺寸。

## L225　研发替换时的容量说明（2027 年 1 月 2 日）

[腾出容量](unity6-fps-research-native.md)分别显示已选项数、领取后用量、还需腾出的点数或剩余容量。英文用 Selected、Usage after claim、Free after claim。选中一项技巧可释放多点，分别计数。

## L226　没有商品时的商店标题（2027 年 1 月 2 日）

卖出页用“没有可出售的食品。”和 No food to sell.，计划商人用“本月计划已全部解锁。”和 All plans unlocked this month.，普通店铺用“本店商品已售罄。”和 Sold out.。不再询问要买卖什么。见[商店验收](unity6-city-shops.md)。

## L227　天梯写入失败后的去向（2027 年 1 月 2 日）

控制方式没有保存时用“重新选择”与 Choose again，尚未发奖时用“返回结算”与 Back to results。两者都有“重试”与 Retry。“已保存 · 返回生涯菜单”只在已落盘时出现。见[原版对话框实测](unity6-ladder-goals.md)。

## L228　交手记录与未结束系列赛（2027 年 1 月 2 日）

英文赛事名和赛制分栏，避免联赛名挤占查看战报入口。未结束系列赛的胜负属于本局，比分用“总比分”与 Series 标明累计到该局。历史联赛在比分旁保留 BO1 等赛制。[双语截图与复测](unity6-club-links.md)。

## L229　冬季转会信的时限（2027 年 1 月 2 日）

删掉“转会期期间”的重复表达。正文用“冬季转会期内”，并单列挂牌日期。过期按钮显示“本期已结束”或 Window closed，即便另一期正在开放也不把玩家带入新窗口。见[冬季通知四组实屏](unity6-transfer-screens.md)。

## L230　MOBA 小地图的位置缩写（2027 年 1 月 2 日）

35 像素圆点只把英文打野、辅助缩作 JGL、SUP。名单仍显示 Jungler 和 Support，简中保持原文。检查双方十处均为单行可见，另在[普通版同一存档](unity6-jan02-preview.md)重启后对照 en04 和 en09。

## L231　晨训行动值跟随计划（2027 年 1 月 2 日）

原日历训练没有在原版对白和数值提示里完整展示实际消耗。按当前计划共用行动值参数，普通计划显示“行动值减少40” / “Stamina -40”，商店和导师计划显示“行动值减少90” / “Stamina -90”。常规训练弹条用“行动值减少” / “Stamina spent”和负数。依据 UICareerTrainResult 和实际结算数额。[双语实点和校验](unity6-career-schedule.md)。

## L232　赞助吸引力和选择时间（2027 年 1 月 2 日）

原版 strings.lua 第 3552–3553 行及 english.po 第 18354–18364 行的时间表述与当前积分计算需要一起看。ScoreStart 从当月一日回退三个月，故直接显示起算日，不写固定天数。联赛用上赛季级别及排名。调整中文换行，避免一月条件拆开和标点孤行。去掉英文字体不能稳定显示的弯引号。赛前提醒在第一场开赛前选择，开赛后锁定。详见[双语四处说明](unity6-sponsor-payments.md)。

## L233　分析师的赛区知识和类型（2027 年 1 月 2 日）

原 strings.lua 3612–3615、3648 和 english.po 18652 起的类型说明有 “Analysts and find” 语病，原英文平衡型在窄标签截成 “Balanc…” 。类型改为 Practical、Balanced、Potential。保留“了解程度”标题，解释赛区决定搜寻的区域，类型影响候选倾向，避免把潜力当成保证。简中缩短说明，消除句尾单字换行。[实屏与原件](unity6-staff-profiles.md)。

## L234　协商限制与分析师席位条件（2027 年 1 月 2 日）

原英文 “Team is Full” 同时用于灰色动作和合同，容易误以为不能点。列表保留悬停原因“队伍已满员” / “Your squad is full.”，合同提交处标明满员。关窗提示列出当年实际转会窗口。本队选手单独解释。四个锁定席位沿用职员中心简英条件，直接写在锁下。见[原版和双语实测](unity6-transfer-screens.md)。

## L235　4 月 10 日教练的午间提醒和晚间天梯目标（2027 年 1 月 2 日）

原版隔离副本选择英语后，四次截图前查到商务为 Business，生涯电脑提示、赵峰姓名和两段对白仍是中文。[原版复查](unity6-career-april-locale.sha256)保留环境检查和画面校验。Unity 6 沿用项目已有的赵峰、卢明译名 Zhao Feng、Lu Ming，午间四句保留网吧线索。晚间两句说的是当月目标。核过简英两档六句，英文无中文残留、未替换变量或截断。没有改写剧情文本或另发奖励。

## L236　球探转会报价和补强条件（2027 年 1 月 2 日）

挂牌报价、未挂牌报价和转会回单分别对应 Transfer quote、Direct offer 和 Transfer receipt。月薪、赢球奖金、联赛冠军奖沿用正式合同的用语。球探摘要区分当前能力了解和潜力了解，进度条和数值来自同一份报告。星级待核对应 Unconfirmed，不能用未公开数值筛掉未知的候选人。原版缺少常驻报价的独立表头，沿用原版表格并保留移植版去向和费用说明。简英两档见[转会实屏](unity6-transfer-screens.md)。

## L237　未知潜力与没有目标（2027 年 1 月 2 日）

更正 L178 中“不了解就不显示条数”的处理。原版总览对每个目标都创建一行。资料中“未知 / Unknown”可用于当前星级、目标星级或目标条件。原版的“无潜力”仅指列表为空，沿用“暂无潜力目标 / No potential goals”。以两个潜力目标为例，0% 仍显示两行未知，9% 能看当前星级，10% 能看两条目标的星级，50% 才能看第一条条件，100% 能看两条条件和难度。[原版对照及简英 720p、1080p 操作](unity6-scout-desk.md)。

## L238　位置和交换英雄的取消提示（2027 年 1 月 2 日）

首发选择里的 Entry Fragger 在 MOBA 短标签内被拆成两行，后半压到体力条。保留完整角色名，放宽标签、移开星级，单行自适应。FPS 主位置以外仍擅长的职责不提示 −10%。BP 交换原先只提示点自己取消，现为“点击空白处或当前英雄取消 / Click outside or select the current hero to cancel”。[签约首发](unity6-transfer-screens.md)、[交换与返回](unity6-career-swap.md)均核过简英双尺寸。

## L239　撤退失败与报价日期（2027 年 1 月 2 日）

[撤退提醒](unity6-moba-series.md)区分选择前的假设和执行后的结果。失败后明确写“撤退失败，正常交战。 / Escape failed. Fighting normally.”，同时显示发令时概率，避免玩家以为已经重新判定。[签约](unity6-transfer-screens.md)的合同期限菜单用当前日期格式，修复更换日月顺序后旧缓存与签署日期显示不同。

## L240　约训练赛后选择对手（2027 年 1 月 2 日）

原版 PRACTICE.DIALOG.START01 的“一只战队”改为“一支战队”，英文保留“Choose a team as a training opponent.”。这是[约赛成功后的独立旁白](unity6-career-schedule.md)，不显示教练名或头像。

## L241　回看和录像核对（2027 年 1 月 2 日）

[回看较早回合](unity6-fps-observer.md)时显示回合号与实际百分比。核对整场录像时只报整体进度。取消动作写作“取消载入并返回 / Cancel and return”，避免误以为要退出整场比赛。

## L242　先看位置再签约，签约后再换人（2027 年 1 月 2 日）

两种操作都要让人看清谁将替下谁。预选时用主位置、推荐、非主位置，提醒签约后才会换人。已在队内时分两行列出双方去向，替补也写明位置。简中保留 ADC 等项目内惯用简称，英文用 Starter 和 Bench 区分身份。见 [UI141](unity6-transfer-screens.md)。

## L243　已签现约与挂牌费（2027 年 1 月 2 日）

现合同详情用 Current contract。已确认的零金额仍显示 0，缺少可信记录用“未记录 / Not recorded”。同一人的历史签字费、尚未生效的续约和挂牌标价分开处理。核对 [UI143](unity6-market-player-profile.md) 两项目双语实屏。

## L244　位置筛选和单局加时标题（2027 年 1 月 2 日）

位置查找包含次要位置。条件摘要按“擅长位置包含 / Roles include”表达，条件框仍保留原比较符。英文年龄和身价改成完整短句，区间用 between 与 and。只有一回合的半场从“76–76”改为“第 76 回合 / Round 76”，避免被误认作比分。[筛选](unity6-transfer-screens.md)与 [回合选择](unity6-fps-observer.md)分开验证，单回合实机图为简中。

## L245　区分点队徽和选择考察目标（2027 年 1 月 2 日）

“联赛俱乐部”原来没说明点队名会改变选择，队徽能进资料后增加“点队徽查看 / Click a badge”。[双项目实屏](unity6-scout-desk.md)含两种语言和两个分辨率，队名、队徽和关注按钮各自独立。

## L246　分清再练一局和结束今天（2027 年 1 月 2 日）

天梯结算用“再来一局 / Play again”和“结束今天的训练 / End the day”。第二项会过夜。原来只显示继续的地方现在先提示行动值与压力。晨练区分行动值与德，英文显示 Stamina、Integrity。[天梯](unity6-ladder-goals.md)与[晨练](unity6-training-merchant.md)均有简英证据。

## L247　分开训练消耗和解锁费（2027 年 1 月 2 日）

原文只说“粉丝减少了”。现在按当次训练的实际消耗和结算后余额显示，例如“本次训练消耗了 50 名粉丝，还剩 150 名。”和“This session cost 50 fans. You have 150 left.”。原版飘字仍按确认顺序出现。[双语与读档](unity6-training-merchant.md)。

## L248　联赛赛季总结的名次、场均和赛季评分（2027 年 1 月 2 日）

中文原混有 1st、Kills/场、Assists/场，改用“第 1 名”“场均击杀”“场均助攻”。英语使用 Kills per match、Assists per match，按出场数选择 match 或 matches。MVP 分值按赛季总击杀加 0.3 倍总助攻、除以至少为一的总死亡数计算，改称“赛季评分”，不再写作逐场平均。只修显示和文字适配，原赛果与计算保留。[双语实屏与名次](unity6-league-competition.md)。

## L255　当面拜访教练的问候（2027 年 1 月 2 日）

4 月 10 日晚从宿舍去训练室。[中文](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1605/Standalone/Screens/Night5Greeting-zh-1280x720.png)的“哦?有什么事吗？”改为“哦？有什么事吗？”，英文保留 [What's on your mind?](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1605/Standalone/Screens/Night5Greeting-en-1920x1080.png)。点击先补完文字，再进入选项。[两种语言与按键路径](unity6-jan02-pregame-listing.sha256)及[日程、原档与动态切换](unity6-jan02-coach-calendar.sha256)通过。日历回归对手机传入空背景，点击等待控件在下一帧可以命中。

## L254　伤病状态、训练效率与能力提示（2027 年 1 月 2 日）

简中和英文的伤病通知移除“比赛能力受到影响”及 match performance will suffer，提示训练效率降低。康复中心不再显示比赛能力减半，赛前资料的 50% 改为读取相应伤病的训练效率，含义改为 Training。来源和[身体、精神两种伤病对照](unity6-health-center.md)已核，治疗费和康复时间保持原规则。

## L253　赵峰短信收信人和午间邀约（2027 年 1 月 2 日）

“喝酒吗，{npc:16:name}？”会让赵峰叫自己，简英改为玩家昵称。“{player:nickname}要吃饭了，一起吗？”改为“{player:nickname}，一起去吃饭吗？”。午间也触发同一条邀请，英文把 dinner 改为 grab a bite，提示里用 a meal。手动与自动邀约统一。[手机收信、两时段到场和拒绝](unity6-career-invitations.md)通过。生涯用例校验 203 段对话 4,004 行的动态字段，含更正后收信人，未逐句人工审校。

## L252　研发说明中的受益方与基础穿透（2027 年 1 月 2 日）

研发 → 英雄技巧。嗜血奇术把“目标物防和魔防”改为“自身物防和魔防”，英文 target 改为 gain。物穿和法穿加成两处简英补“基础”及 base。发行版计算和[50%／51% 分界、升级加成](unity6-chess-feedback.md)均已核对，Editor 校验说明文本，待普通包复看长行换行。

## L251　MOBA 观战与录像的五项能力（2027 年 1 月 2 日）

原 MobaUIPlayerInfo.PlayerSeleted 经 ShowAblility 打开 UITeamMemberItemAttribute，标题按发行资源 strings.lua 与 english.po。把“对线、补刀”改回“单杀、发育”，团战、意识、判断保留。英文为 Solo Kill、Teamfight、Farm、Awareness、Judgement。原 Laning 与 Last hitting 缩窄或改变了指标含义。悬停解释沿用训练页，切英雄及开启遮罩时收起，数值与评分未改。[实赛红方](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1435/Standalone/Screens/MobaCupLiveRedAbility5-zh-1280x720.png) · [录像蓝方](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1435/Standalone/Screens/MobaCupNextReplayBlueAbility1-en-1920x1080.png) · [四段 Win64 与 Editor](unity6-jan02-ability-hints.sha256)。

## L250　日历同日赛程与完赛数（2027 年 1 月 2 日）

旧标题“AI 对局 / AI matches”、格内“AI 5/5”只说明后台模拟方式。实际入口可查当日其他俱乐部，分子是已结算场数。修订为“同日赛程 / Other matches”和“其他 5/5 / Other 5/5”。待赛不显示猜测比分。路径为经理日历 → 日期内右侧计数 → 对手 → 返回。[简中](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/MobaTableOtherMatches-zh-1280x720.png)、[英文](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/FpsTableCalendarBack-en-1920x1080.png)，4f41f11a 已过两项目两语言，详见[日历](unity6-calendar-meeting.md)。

## L249　赞助星级按显示值区分英文单复数（2027 年 1 月 2 日）

`8b21cd3a`。原[1.00 stars](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0812/Standalone/Screens/SponsorBrandsCupAppealStars-en-1280x720.png)在显示值恰为 1.00 时改用 [1.00 star](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/SponsorBrandsCupAppealStars-en-1280x720.png)。核对 [2.00 stars](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/SponsorBrandsLeagueAppealStars-en-1280x720.png)与 [1.80 stars](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/BusinessDetailsLeagueContractStars-en-1920x1080.png)，保留两位小数。简中仍显示“星”，不改星数、报价或收益。[普通程序双语](unity6-sponsor-brands.md)。
