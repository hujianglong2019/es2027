# 转会中心与自由市场还原

## 1 月 2 日　赛前解除合同后补位

`5b91f346` 恢复原球员资料的解约操作。取消时仍停在球员资料，余额和名单不变。确认只扣一笔、写一次进度、收起原队员资料。余下五人由替补补上空位并回到比赛准备，名单只剩四人时先转入自由市场补签。

[FPS 解约](../Program/ESCUnity6/Builds/Session-20261226/Review-01-021614B/Standalone/Screens/FpsMatchPregameRelease-zh-1280x720.png) · [补签](../Program/ESCUnity6/Builds/Session-20261226/Review-01-021614B/Standalone/Screens/FpsMatchPregameVacancy-zh-1280x720.png) · [MOBA 解约](../Program/ESCUnity6/Builds/Session-20261226/Review-01-021614B/Standalone/Screens/MobaCupPregameRelease-en-1920x1080.png) · [补签](../Program/ESCUnity6/Builds/Session-20261226/Review-01-021614B/Standalone/Screens/MobaCupPregameVacancy-en-1920x1080.png)。[两项目简英四段](unity6-jan02-pregame-release.sha256)共 658 次指针操作、348 张画面，含各自赛前与合同回归。

## 1 月 2 日　比赛准备页挂牌和撤销

`7e6efa61`。发行版的 UITeamMemberItemContractSelf.Show 会核对转会窗口与解锁时间，并重绑 btnSell。两项目赛前都用同一资料行接回原版 team_member_listing 和撤回确认框。在 4 月查看近期签约的替补时不可挂牌。续约生效后选下一个转会窗口，FPS 没有下一场时从[战术页首发](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1605/Standalone/Screens/FpsMatchPregameListing-zh-1280x720.png)开价，MOBA 从[战术页替补](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1605/Standalone/Screens/MobaCupPregameListing-en-1920x1080.png)开价。选四档中的第三档，挂牌，回资料后[撤销](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1605/Standalone/Screens/MobaCupPregameWithdrawal-zh-1280x720.png)。每步各存一次，不扣费，保留续约协议、阵容与 BP。对手资料无挂牌按钮。

[FpsMatch、MobaCup 和生涯问候](unity6-jan02-pregame-listing.sha256)简英两种分辨率共 6 段、652 次操作、360 张图。这里统计的是整组流程。

## 1 月 2 日　续约中查看当前俱乐部

`6e1d76be` 从原 UIContractPlayerNew.Open 使用的侧栏 contractSelf/clubicon/Name 进入当日名单，点队员查看本人资料再返回，保留报价、滚动位置与剩余耐心。确认层打开后入口不可穿透。只给侧栏队名加原链接。

`13077386` 查明自由市场从球探页打开时，原转会按钮会保留在不可见的 CanvasGroup 下。复验要求只能是原按钮，透明、不可交互且不拦截指针，同时核对前景球员姓名、返回、费用和最终签署。[八组 Win64](unity6-jan02-renewal-club.sha256)，PlayerRenew、FpsRenew、MobaRelationRenew、FpsRelationRenew 各简中 720p 与英文 1080p，344 次指针操作、166 图。[关系页续约查本队](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1451/Standalone/Screens/MobaRelationRenewRenewalClub-zh-1280x720.png) · [FPS 队员](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1451/Standalone/Screens/FpsRenewRenewalClubPlayer-en-1920x1080.png) · [回到原报价](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1451/Standalone/Screens/FpsRenewRenewalClubReturn-en-1920x1080.png)。

## 1 月 2 日　自由签约前核费及取消后再谈

原 UIContractPlayerNew.Transfer、SignPlayer 调出 UIFinanceExpense。EMDataFunction 与 EMTeamMemberContract 的再谈判断以第 15 日为界。现在直接接触、球探信入口都先核实签字费和为零的转会费。取消不扣钱、不扣耐心，原操作编号 0–4 不变，5 记录放弃本次签约。第 14 日仍不可谈，第 15 日再按实际资格开放。原选手如已签走，仍会拒绝。

- 8f76a03a 在输入 `0a57ae1857698cfd` 通过 MOBA、FPS 两条报价和两条球探信，简中 720p、英文 1080p。8 段共 504 次输入、286 图。[核对 2,769](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1342/Standalone/Screens/PlayerTermsPayment-zh-1280x720.png) · [1 月 24 日取消](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1342/Standalone/Screens/PlayerTermsPausedSigning-zh-1280x720.png) · [球探推荐签入](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1342/Standalone/Screens/MobaScoutMailSigned-en-1920x1080.png) · [301 项校验](unity6-jan02-free-sign.sha256)。
- 同一确认层另过球员续约及关系触发的续约，见[禁选与续约清单](unity6-jan02-bp-morale-renew.sha256)。普通版未逐个复走上述报价。

## 1 月 2 日　自由签约和续约的报价反馈

`01a207f0` 按 UIContractPlayerNew.ShowSmilePosition 还原七项条款历史反馈。悬停说明图标查看[中文说明](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1149/Standalone/Screens/PlayerTermsContractHelp-zh-1280x720.png)或[英文说明](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1149/Standalone/Screens/FpsRenewContractHelp-en-1920x1080.png)。拒绝后[当前报价](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1149/Standalone/Screens/PlayerTermsOpinions-zh-1280x720.png)和[下拉列表](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1149/Standalone/Screens/FpsRenewField1Option3-en-1920x1080.png)仅为已报过的选项显示表情，换到未尝试的选项不借用原评价。结算逻辑沿用原流程。

`d2313f0c9c8aaecc`，Win64 PlayerTerms、PlayerRenew、FpsTerms、FpsRenew 各跑简中 720p 和英文 1080p，8 段共 410 次点击、190 图。[与手机专项共 293 项](unity6-jan02-contract-career.sha256)。同一档重开后复核工资、跨季和球探回报仍在 A12。

## 1 月 2 日　自由市场的位置标签与查看对手后返回

`ce4edbae`。原 UITeamMemberItemBaseinfo 第 209–227 行用 UIMultilayerTag 展开擅长位置。原来只显示第一项并关闭其余标签。现在列表和报告共用位置绑定，FPS 悬停可查看职责，点击进资料，移出关闭。源配置的常规球员是单位置，本组没有把合成的多位置列表当作自然样本。

进入「查看对手」后返回，只有同队、同日、同一轮从自由市场打开的对手页复用列表。保留筛选、排序和选中项，报价和余额按最新状态刷新。打开邮件、切档或直接从球探另进时不会套用旧的往返标记。

- 实屏 [FPS 位置提示](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0526/Standalone/Screens/FpsFreeScoutPartialRole-zh-1280x720.png)和 [回到按年龄筛选的名单](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0526/Standalone/Screens/PlayerMarketFromRivals-en-1920x1080.png)。Teams `e39a96c750ca5262`，两项目双语双分辨率，16 段、1,916 次指针、1,028 图，原版 5 组 45 项。[1,097 项校验](unity6-market-role-return.sha256)相对 Builds/Session-20261226。
- 05:31 普通版沿用 05:04 的换人后副本。从 4 名自由选手中筛选上单得 0，修改原条件为打野后只剩 shroud。按 ID 排序，进入对手名单，返回时仍是 [一名打野](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/r19.jpg)。[点位置打开本人资料](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/r20.jpg)后逐层关窗。

## 1 月 2 日　高级筛选的条件列表和编辑区

`3adee59b`。[原版条件入口](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseMarketA/Condition.png)在 UITransfers 内嵌列表。高级页是迁移版扩展，原件没有第二张一模一样的独立页。原先扩展页仍用 [通用按钮及色块输入](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0450/Standalone/Screens/PlayerMarketEditor-zh-1280x720.png)，改从原 player_market 的 Filter/Scroll View 提取复选框、移动、删除、下拉和数字输入，复用 market_filter_conditions 操作按钮。保持原内嵌页，两处共用实际筛选结果。

以已生效的年龄至少 20 为起点。改成 0 并尝试取消勾选，显示错误且条件仍在。改成 21 后停用该条，另加一条位置条件，[上移后停用状态跟随年龄](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0512/Standalone/Screens/PlayerMarketEditorReordered-zh-1280x720.png)。删掉位置条件并取消，仍然按原来启用的 20 搜索。两项目挂牌、续约，简英各 720p、1080p。

[902 项对照](unity6-transfer-advanced-controls.sha256)，相对 Builds/Session-20261226。原件 5 组 45 项，Career `b5ac01d88e99da2c`，Review-02-0512 共 16 段、1,752 次指针、832 图。包括 05:04 的自由选手页改动前对照。

## 1 月 2 日　转会预选与续约换人

`db48e13d`。旧 [04:37 m25](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0437/screens/m25.jpg) 的通用按钮列表改用 team_init 的球员卡、moba_tactics 的阵容行。区分签前选择、现役互换和替补转正，选手头像、国旗、位置、状态、对调去向和比较入口随实际名单刷新。签前取消不改变名单。合同期与月薪不随位置改变。

- [05:04 普通版](unity6-jan02-preview.md)用湖秀科技签约后的俱乐部，从自由市场给 NiKo 报月薪 $778，选打野，ZEDKO 退到替补。续约里打开 [调整当前阵容](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0504/screens/m25.jpg) → [比较](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0504/screens/m26.jpg) → [确认 ZEDKO 回到打野](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0504/screens/m27.jpg)。关窗后重进，[合同与阵容](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0504/screens/r09.jpg)仍是 $778、NiKo 替补。两次退出均为 0，两份存档和设置逐字节一致。
- [884 项校验](unity6-transfer-contract-lineup.sha256)相对 `Builds/Session-20261226`。原版战术 4 组 59 项，Cups `1a282bd90798cd61` 在 Review-02-0500 通过 22 段、1,610 次指针、791 图，默认 D3D11、音量 0。两个项目的 RelationFull、Terms 均验简英、720p、1080p。十人满员时显示其他四名首发与五名替补，第九行比较后取消，名单、余额及杯赛积分未变。挂牌签前预选及改回替补的 Win64 实例是 FPS 两组。MOBA 对应样本受联赛资格限制，没有拿该操作作证。
- Teams 同输入 TransferScreens 通过。Visual 的 RenewalContracts 对应 `8efb3b1ae7ab0302`，仅早于独立测试变量重命名，本项运行代码已对照。另附 [较早的 Ledger 两项](unity6-transfer-filters-0422.sha256)，`71f974ad87e5eb65` 的 ListedTransferFilters 在两项目均通过，不覆盖本次之后调整的高级筛选。

## 1 月 2 日　自由市场签前阵容与合同

`519c9123`。打开自由选手侧栏的「阵容与合同」，同屏显示原版 player_contract 头像、队员和国旗、player_contract_role 合同菜单与月薪等五个可选项。下拉和相邻箭头用同一组报价，日期格式、币种或月薪系数变化会刷新菜单。了解度为零时按 UITeamMemberItemBaseinfo 隐去具体评分，比较和排序一并处理。此组合页为移植版入口，原版只作组件和规则对照。原预制件为 UIContractPlayer，谈判脚本为 UIContractPlayerNew。

[435 项校验](unity6-transfer-squad-options.sha256)相对 `Builds/Session-20261226`。原版 PlayerTerms01C、TacticsB30 共 107 图。改前见 Review-02-0405/FpsTermsSquad 和中间版 Review-02-0414/PlayerTermsPlanned，图片均在 Standalone/Screens 下。修正英文头像超界、条款缓存和首项在屏幕外的检查问题。最终 Win64 Review-02-0422，输入 `71f974ad87e5eb65`。14 段、628 次指针、303 图，含两项目简中、英文 720p、1080p 的签约流程和比较、续约、满员复验。改薪与恢复、预选第二位首发和改回替补均不扣款，不提前改变队伍。编辑器 TransferScreens 复验通过。此处未证明市场自然抽到了解度为零的人选。

## 1 月 2 日　签约后指定首发

`25fdc6b9`。签约后点安排首发，从五条临时色块改为原版 `team_init` 选手卡、`moba_tactics` 位置行和原筛选按钮。显示姓名、职责、心情、体力、星级和本队士气。本人主位置橙色推荐。FPS 只在不擅长时显示 −10%，MOBA 只说明非主位置。点击队员或比较可核双方与胜场奖金，再决定换人。原版没有一模一样的提前预选弹窗，移植版沿用这些原控件。签前不展示合同后才可用的比较。

[254 项校验](unity6-transfer-lineup-rows.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。原版 `*TacticsB30*` 四组含 TeamSetup、Tactics 和 Swap 共 59 图。Win64 `Review-02-0401` 输入 `ae8ee1fab32dc39b`，FpsTerms、PlayerTerms 简中和英文 720p、1080p 共 8 段、364 次指针，176 图，进程音量均为 0。看 ChooseSlot、Compare、Started，含关窗不另扣费、返回比较和成交后换人。另附 01-1939 和 02-0352 两张旧图。编辑器 TransferScreens 对照较早输入 `04d9fd9c5e4e9588`，实际双语标签以最终 Win64 为准。签约前由侧栏进入的阵容与合同仍有临时布局，另项处理。

## 1 月 2 日　转会报价、球探报告和补强条件

`fcd95169`。从挂牌或未挂牌选手的合同核对、比较页返回，左边继续显示原版转会名单，右边保留同一人的头像、八条原合同和本次费用。预选首发后换排序、关注筛选、查看卖方或取消，未确认前不扣费。成交后显示回单，收藏里的原选手显示为本队，付款按钮消失。

- 对照原版 ListingSide01C，使用 `player_market`、`player_side` 和 `contract_transfer` 的 Member、Contract。原版完整核对表与返回时的侧栏共用同一套取值。常驻报价和回单属于移植扩展。签字费显示本次费用，不能把缺失的历史签字费当成本次支出。
- 从报告直达，名单顶部复用 `observer_search` 的目标卡、`analyst_tasks` 的进度条。严格按实际能力和潜力了解程度显示。分析师原控件预览横向缩放为 0.55，与运行时锚点相乘，使满格只显示 55%。共用绘制先恢复单位缩放再写宽度。补强入口改用相同的原版名单，显示提出要求的队员、主位置、星级、进度、续约签字费和候选人评级状态。两种限定入口不套用上次市场筛选。
- [1,098 项校验](unity6-transfer-quote-side.sha256)相对 `Builds/Session-20261226`。原版 8 组 56 张含开档。Review-02-0318 输入 `5b41583ae5379141`，18 段覆盖简中、英文 720p 与 1080p 的 PlayerMarket、FpsMarket、MobaScoutMove、FpsScoutMove，以及两段满员。它的进度条仍有缩放问题。Review-02-0322 输入 `4c7d365caa959fac`，12 段中 8 段复跑球探转会，检查进度条实际宽度和百分数，另跑两段转会、两段生涯。合计 1,970 次指针、995 张图，测试进程音量均回读为 0。
- `TransferScreens` 和 `RenewalContracts` 在 `8c3178c2a9c646e6` 通过。覆盖签约预选、名单换页、替补换人、续约时从球队关系按条件补强以及取消返回。显示的名字、资金、杯赛积分和原有首发按操作阶段验证。

## 1 月 2 日　队伍满员仍可看合同，锁定席位可看解锁条件

`da08cb7d`。原 UITransfers 两处 Item/signbtn 同接 UITransferMarketResultItem.OnClickTransfer。原 Show 第 73–96 行的满员状态使用灰色并允许点击，UIContractPlayerNew 580–584 和 UIContractTransfer 179–183 在合同页禁掉提交。已恢复自由市场、所有选手里的自由选手及带约选手三条预览。返回原名单后，复核选手、余额、杯赛积分、阵容和剩余谈判机会不变。窗口关闭的带约选手和本队选手仅提示原因，仍可查资料、查看关系。满员又是本队时优先拦下自买，避免进入无效交易。

独立原版副本用 10 人名单查原件。UITransferObserverItem.Show 已写文本，原版实屏只能看见锁。迁移版用同一组职员中心规则，把条件显示到原 Locked/Text。初始自由市场依次为打 3 场、胜 5 场、进入甲级和进入超级联赛。招聘中的解锁位置仍能看剩余时间。旧 UITransfersSeekInvestigate 没有正式绑定，不另造入口。

[原版 20 图和 Win64 清单](unity6-market-capacity.sha256)，输入 `cf49f49b933e22bc`。原版 CapacityC02、FpsLabCapacityC021080 的简中、英文副本在内存用有合同的真实选手补齐人数，依次点灰色自由签约和转会，确认只能查看，取消后返回。用途为验证按钮与文案，未用作原版正常十人签约的证据。Win64 在两种语言和两种分辨率分别跑 MobaRelationFull、FpsRelationFull、MobaStaffUnlock、FpsStaffUnlock、PlayerMarket、FpsMarket、MobaClosed 和 FpsClosed，共 32 段、2,368 次指针、1,140 张图。可查 FullFree、FullTransfer、FullAgent 的 Hint、Terms、Return 以及 MarketVacancy、MarketRecruiting、ClosedHint 和 OwnHint。测试进程音量回读均为 0。

## 1 月 2 日　选手好感对月薪的影响

`438dd9e6`。对照 UIContractPlayerNew.Salary 第 366–385、809–826 行。自由签约和续约时，月薪档位及当前值显示选手好感带来的金额差。悬停说明来源。差额取实际报价减去同档未调薪的取整值，避免再次取整。好感中性或条款已锁定时保持短标签。报价和结算规则未改。

[双语实点](unity6-player-salary-approval.sha256)，输入 `ddf0b9a84425c9b3`。MobaScoutMail、FpsScoutMail 各四组，另有 PlayerRenew 简中 720p 和 FpsRenew 英文 1080p，10 段 530 次指针和 305 张图。实际好感 11 的样本得到 5% 优惠。SalaryApproval 中简中 MOBA 为 $789（-$42），英文 FPS 为 $658（-$35）。

## 1 月 2 日　冬季转会通知

`160a241b`。对照 SendTransferWindowOpen 的 Content_OnlyText，回到秘书抬头、头像、日期、正文和确认栏。信内保留前往转会中心。市场入口要和写信的那期相符，后续窗口重读旧信不能误开市场。

用实际处于 2019 年 1 月 1 日的测试俱乐部回到主页收信，检查确认、防重复、重读、进入候选名单。推进到 7 月再展示旧信，检查按钮禁用，直接触发回调也不会开市场。替代先前借 2017 年球探主页展示 2019 信件的样本。

Win64 TransferHistory 输入 `905935367ed95ea1`，简中和英文 720p、1080p，4 段 116 次指针操作、44 张图。实际冬窗买入另由同输入 Spring2019 验证，Finance 同过。[56 项校验](unity6-winter-transfer-letter.sha256)。

## 1 月 1 日　关系预测中的队员英雄池

72f73ae3。原 UITeamRelationPlayer.OnClick 打开队员能力，UITeamMemberHeroPool.OpenHeroPool 挂在 UITeamMember 的更多按钮。候选人原本能查已公开部分，点本队头像后原按钮却没有响应。现在从关系图打开本队队员的完整英雄池，显示当前选中者的熟练度、定位及克制。保留候选人的侦察限制。弹窗阻挡底层点击，关闭后回到同一队员和能力滚动位置，不重置关系图中心与缩放。

[2251 Staff](unity6-market-relation-pool.sha256) 输入 cccbbe923ecdee0f。MobaRelationFull 简英四档，100 次指针、40 图。对照 FullReservePool、FullMemberPool 切换末位替补和另一名队员，检查标题、知识与返回。

## 1 月 1 日　历史转会和已售选手

58534929。原 UITransfer 用 UICenter，UITransferHistoryItem 与 UITMPTextSelector 按 ID 选中选手。恢复转会中心页签。交易日期、金额和当时的队伍保留在原行。已售且当前可查的选手打开现队的选手侧栏，受经理已有侦察范围约束。当前队伍不可查时不再误开本队资料。在队选手保留原入口。

[2204 Teams](unity6-transfer-current-club.sha256) 输入 13ed3285ba1b0055，TransferHistory 简英两档，共 4 段、96 次指针、32 图。核对转入、转出、已售选手资料和能力图，历史、挂牌和自由市场可切换。修复英文日期缺末位，见 TransferHistoryOutgoing、SoldProfile 和 SoldAbility。

## 从关系页查下期和本期合同

`96fd391c`，1939 输入 `acb5ffbb74332507`。FPS 和 MOBA 均从人员关系页找原替补，续签下期首发，点选手的新合同、合同管理、查看现合同，再点头像查旧条款。返回后再次切至新合同，最后回到同一人的资料。逐项核七个只读值及起薪日，核签字费只扣一次、替补身份未提前变更和重读后一致。两项目各简英 720p、1080p，另跑两段到队信。10 段 383 次指针 196 图。[210 项校验](unity6-signed-terms-switch.sha256)。查 `FpsRelationRenew` 或 `MobaRelationRenew` 加后缀 NextDeal、CurrentRow、CurrentDeal、NextAgain、Reviewed。

原版续约表、管理名单素材和新增的本期／下期切换分开记录。UI91 只指上述查看和返回路径。

## 1 月 1 日　从在队资料查看合同

- 对照原版队员到队通知、UITeamMemberItemContractSelf 和 UIContractPlayer。在隔离队伍以原 EMEmail.SendMemberJoined 生成通知，打开对应队员的续约按钮。原版按钮直入续约。迁移版保留续约窗口和查阅限制，窗口外允许只读查合同。
- `c50ad045` 在原表显示队内定位、月薪、时长、违约金、生效日、胜场奖和联赛冠军奖。未记下来的签字费不按今日行情重算。1913 输入 `b5a07e0cc8da07c6`，两项目签约简英双档，另验提醒和关系页续约，10 段、383 次指针、195 图，另有 40 张原版参照。[251 项校验](unity6-contract-readonly.sha256)。
- `fb1b606d` 将管理名单接到原自由市场条目，选中头像可查对应合同，返回后仍在管理页。这层保留迁移版管理功能。1927 输入 `44eff0e7a6a8ddbb`，验 FpsTerms 四组和签约、续约、代言人分支等 14 段、465 次指针、240 图。其前 1922 误填的无效阶段不计。另计较早输入 `99e33947fe8e641d` 的 TransferScreens。[260 项校验](unity6-contract-squad-review.sha256)。
- 到队信初版输入 `67635405efa53a18` 的挂牌筛选、续约合同检查已完成。[三项校验](unity6-arrival-transfer-regression.sha256)。该项不覆盖后续界面修改。

## 1 月 1 日　转会和自由签入后的 405 信

`c4a7d1aa` 接 EMEmail.SendMemberJoined 的非必回转会来信。签约和交割完成触发，重复签约、关闭通知或加载没有该字段的旧档不回补。按现有 30 天时限展示。第一次阅读只减一条未读，保留同时存在的必回任务。对照 UIEmailContentPlayerEmail.ShowContentCustom 和两类签入脚本。NativeUI/Test 的 Arrive01 八组以原版现有队员调用原发送方法，只用作界面参照。真实签约由迁移版验证。

- [1849 的 277 项](unity6-player-arrival-mail.sha256)。Win64 `c7acd64b77bf05d4`，10 段、420 次指针、219 图。两项目 PlayerTerms / FpsTerms 各四组和两组球探签人。Editor TransferScreens 输入 `67635405efa53a18`。校验先开最新信、筛转会、点同一封、切信、重载、首发和余额。该版未显示本队合同操作。
- [1905 的 369 项](unity6-player-arrival-profile.sha256)。`98335379`，输入 `99e33947fe8e641d`，12 段、664 次指针、353 图，含 MobaWorldDecider 简中 720p 和 FpsCupDecider 英文 1080p。当前归本队才使用到队卡，编辑取消、关闭侧栏、再打开和现合同入口实点。离队及退役按当前归属显示，未从来信实际发起挂牌交易或解约。此处 ArrivalContract 仍是旧合同管理页。

## 1 月 1 日　离队和退役的选手来信

`68827fbb`。参考 EMEmail.SendContractOver、SendMemberRetired 和 UIEmailContentPlayerEmail，单人 405 信恢复资料侧栏。可关闭、从原信重开，换信按身份重新绑定。已回收的资料不虚构，年度退役汇总独立保留。[隔离实测](unity6-former-player-mail.sha256)输入 `a3fcdd6f2b101d37`，MobaWorldDecider / FpsCupDecider 简英 720p、1080p，8 段、880 次指针、472 图。新增签入选手的 SendMemberJoined 通知待独立核对。

## 1 月 1 日　从转会资料或报价查看卖方战队

`d7113009`。原 UITeamMemberItemContract.cs:66 写入 ai_club，预制体 _teamNamePro 与启用的 UITMPTextSelector 绑定同一对象，UITMPTextSelector.cs:127 打开队伍。现从挂牌、未挂牌和复核报价页点队名进入原战队页，沿用本赛季注册名单、联赛、积分榜和赛程。可以选队员查看资料、考察、关注，能报价时再报价。返回时保留原选手、列表和报价，改变关注后按筛选重建。转会入口禁用战队编辑，外区只显示实际已有的结果，不为查看页面补算比赛。

[Review-01-1543](unity6-market-seller.sha256)，输入 `ed4e1877e6d550bd`。PlayerMarket、FpsMarket、MobaClosed、FpsClosed 各简中 720p 和英文 1080p，MobaIdentity 英文 720p 和 FpsIdentity 简中 1080p。10 段，898 次指针、484 图。实查第二页、外区注册、队员、复核时关闭后仍为原报价、闭窗操作与原战队入口。英文图 PlayerMarketSeller 为 Fresh Gaming，FpsClosedSeller 为 Green Rats。查看未扣余额或杯赛积分。

## 1 月 1 日　付款保留原合同与返回来源

`46331b29`。UIContractPlayerNew.cs:722–778、UITeamMemberItemContractSelf.cs:238–241、UIEmailContentPlayerRenewalItem.cs:31–34。付款时保留原资料、合同七项、谈判意见，取消后冷却期间仍可切能力。签成或关闭直返原选手或原信。原信可谈时可进入续约管理，市场保留管理列表。旧档没有报价当日能力快照时，跨日显示今日估值。

[两项目续约、关系、代言及队伍](unity6-renewal-sheet-return.sha256) Review-01-1439 `3e0e6a794c57d5fd`。PlayerRenew、FpsRenew、MobaRelationRenew、FpsRelationRenew 简英双尺寸，EndorserRenewal、EndorserListing、MobaTeam、FpsTeam 各两段，共 24 段、1,000 次指针、456 图。核对 Payment、Cancelled、Paused、PausedAbility 和 Signed。Editor 首轮 ValidateEndorserRenewal 在返回资料后仍查旧管理按钮，修正验证并重放旧回调检查防重付款。`dde224be835eecd1` 的 RenewalContracts 和 Endorsements 均过。

## 1 月 1 日　续约签字前核费和取消后的等待

`762b81a7`。UIContractPlayerNew.cs:714–775、UIFinanceExpense.OnCancel、EMTeamMemberContract.cs:182、238、274 和 EMDataFunction.cs:731。签字进入原费用页，确认时重核选手、日期、条款、金额和资格。关闭谈判页不罚，取消付款不扣款、不耗耐心，15 天后可以再次谈判。沿用合同记录，末尾追加 CancelRenewal = 4，原编号不换。

Ledger RenewalContracts 通过。Review-01-1424，`4307af1b647667b2`。PlayerRenew、FpsRenew、MobaRelationRenew 和 FpsRelationRenew 简英 720p、1080p，16 段、532 次指针、224 图。检查 Payment、Signed、Cancelled、Paused、Return 与重读，确认只扣一次，保留当季阵容。[清单](unity6-renewal-payment.sha256)。此版付款时已离开合同表，取消后退回简化列表，原版应保留当前合同和资料，另行修复。

## 1 月 1 日　两项目交易及重读补测

[五轮长测及三份输入](unity6-market-long.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。编辑器 `ProbeQA 44f24468c5cedd7e`、`Ledger 29126c6c2dfe0623` 各通过 TransferScreens 和 ListedTransferFilters。包含市场界面、球探派单、挂牌筛选、购买和读档。比较页返回合同修复后的 `Visual 301a7ceb54049656` 另通过 ListedTransferFilters。前两组早于比较页改动，比较和签约的桌面证据见下节。

## 1 月 1 日　比较页与自由签约的返回路径

`2fc233ee`。原版 `UIContractPlayer` 的七项条款、要求、回复、按钮和右侧选手资料见 [PlayerTerms01C 与 MarketRenewal01C](unity6-market-menu.sha256)。比较表属于迁移扩展。此前从自由市场行内会谈能见到该合同，从比较表签约却落到简化报价，套用昵称排序也会保留旧年龄箭头。

现在从自由市场经比较表、候选人资料套用档位时，进入同一份合同，保留候选与已比较的条款。只取消时不扣资金、不消耗次数。次数用尽仍能查阅，不能再次出价。带回排序时仅对应列表列显示箭头，没有对应列的排名清除箭头。阵容管理中的选槽、补位和高级补强入口保留。

Win64-Test 简中、英文各 1280×720、1920×1080。[校验清单](unity6-free-compare.sha256)按证据根的相对路径记录。Review-01-0313 保留原失败，0316 初修 8 段，0319 输入 `72d0a78db150c033`，MobaCompare、FpsCompare、PlayerTerms、FpsTerms 共 16 段、368 次指针操作、176 图。可按 CompareNames、CompareApplied、CompareTerms、CompareFromProfile、CompareExhausted 检查。跨季自由流动、旧档兼容另计。下方旧记录中的简化报价待办以本节和原版谈判实测为准。

## 2027 年 1 月 1 日　联赛筛选、报价及解约

- 代码 `9e5ef17b`，输入 `918382fe6a8a2fac`。原版副本在 `Builds/Session-20261226/NativeUI/Test` 下，分别用 Chinese、English，加 FPS 的 FpsLab 和 1080p 的 1080 后缀。League01A 记录联赛与国籍首、中、末选项及筛后列表。ListingSide01C 记录挂牌侧栏和报价。PlayerTerms01C、MarketRenewal01C 记录自由签约和续约的条款与回复。共 32 组 232 图，含开档过程。参考合同由原程序打开指定谈判类型，未把原版探针当作人工操作。
- 同目录层级的 `Review-01-0257/Standalone/Screens`，Win64 简中、英文各 1280×720、1920×1080。PlayerMarket 和 FpsMarket 查看 LeagueOptions、Filtered、Last、Updated 与对应 Nation 图片。先在行内选第二项并搜索，重开高级筛选校验选值和完整选项，滚至末项点选、更新搜索，再重置。MOBA 20 个联赛、FPS 16 个按编号和名称逐项对照相符。58 个国籍中文一致，英文四处文字修订见 [L180](unity6-localization-review.md)。
- 还覆盖已挂牌及未挂牌的排序、侧栏、报价、对比与考察。长名单、地区及成交后的其他画面见[全员市场](unity6-world-market.md)、[长地区与赛区考察](unity6-scout-desk.md)、[资料与能力](unity6-market-player-profile.md)。PlayerTerms、FpsTerms、PlayerRenew、FpsRenew 验证合同选项、议价、签约或续约与返回。MobaDeparture、FpsDeparture 覆盖解约取消、费用与离队，补[离队后的原版对照](unity6-rival-and-release.md)。本版共 32 段、1,792 次指针、892 张图。自由市场比较页带回排序及合同的路径另外验收。
- 首次 `Review-01-0249` 遇到 Viewport 拦截选项，已保留失败日志与首图。修复原选项的禁用底图后，`Review-01-0252` 和 `0255` 另通过 8 段、1,168 次指针、608 图，期间补齐菜单行高、英文全称和末行点击。终版图以 `0257` 为准。另附同输入 OriginalFrontend、早期两次转会长测与两次前序 TransferScreens，不能替代当前输入长测。
- [1,835 项 SHA-256](unity6-market-menu.sha256) 相对 `Program/ESCUnity6/Builds/Session-20261226`。所有记录重新核过摘要，1,733 张图片逐张核过解码。本条更新 UI04 的界面操作结论，A12 仍独立跟踪交易和合同边界。

12 月 30 日补正见[全员名单与签约路径](unity6-world-market.md)。下文 2,139 人是此前记录，已经补回跨级挂牌、本队和自由选手。

2026-12-29 12:22 版，程序提交 `271e7c5`，测试与常规构建输入 `1cd7e2cdb3ffbc74`。对应 A12、A17、UI04、UI05、UI06、UI55。[包和验证边界](unity6-dec29-preview.md) · [证据校验清单](unity6-transfer-screens.sha256)。

## 玩家能看到的变更

- 原版 `UIGameMain` 的球探图标打开 `UITransfer`，默认 `OnFreeMarket`。主页现在直达自由市场。选“查看对手”进入对手俱乐部，仍可从那里进入市场。队伍缺首发、邮箱里收到报告和从战队进入的路径各自保留补位或返回位置。
- 还原 `UITransfers` 的 FreeMarket 与 PlayerMarket。原预制体按 `ArtAssetIndex.csv` 核对来源，再由 `Migration/Validation/convert_club_panels.py <原项目 Assets> --markets --write` 转换。自由市场显示已聘分析师、锁定位、五名开局自由选手、关注、排序、国旗和报价入口。挂牌市场恢复评价、位置、所属俱乐部和身价列，区分合同状态、派单和协商。
- 原条件行支持启停、换序、删除、与或、比较和范围。输入会保留到发起搜索，数值不合规时留在编辑页。保留高级编辑器、未挂牌页签、预算和比较操作。详情返回保留排序和页码。转会历史打开期间顶部前进和后退不可用。
- “所有在约选手”按本作当前可联系的挂牌和未挂牌名单去重。自由选手使用独立入口。本次未将不可联系对象或本队成员补成可交易选手。原版同场景“All players”显示 2,400，当前 MOBA 测试场景显示 2,139，集合范围和开局随机数据都有差异，不能据此认定选手总数已对齐。

## 对照与实测

原版与迁移版均在独立目录、独立产品名下采集。清单中的相对路径从 `Program/ESCUnity6/Builds/Session-20261226` 起算。原图、日志和本地测试包留在该目录或 Builds 下，只提交校验清单。

| 检查 | 原版参考 | Win64 验证 |
| --- | --- | --- |
| 自由市场及球探入口 | NativeUI/Test 下 ChineseMarketRules 和 EnglishMarketRules 的 Free、Market | Review-29-1220 的 PlayerMarket、FpsMarket，两种语言及 1280×720、1920×1080 |
| 条件、属性、排序、分页 | 同上及原版 Rule、Attribute、All。另有简英 1080 和 FPS 样本 | 输入两条条件、调序、高级筛选取消、重置、收藏、合并去重、年龄排序、第二页资料及报价，返回后核对原页同一选手 |
| 界面返回 | 原版主页和转会菜单 | ClubHistory 四组，连点同一入口，打开转会历史时禁止主导航，关闭后退回、前进、关闭。市场另核对查看对手后往返，时间与余额不变 |

Win64 隔离版启动 13 次，426 次实际指针操作，164 张截图。单独核对 720p 英文第二页与原版表格、简中入口及行内条件。本次统计指已采集并执行断言的画面，未逐张做像素级判定。

## 仍需处理

原版 `UIContractPlayer` 有七项条款、谈判要求、表情、报价结果和右侧 `UITeamMember`。12:22 普通包里的自由市场“协商合同”仍打开简化表单。转会资料、对手俱乐部、空缺阵容、报告签约、续约和任务详情仍需逐项检查。历史 B6、F2 和上一版教程结果未计入本版最终桌面验收。

## 同源检查

`Visual`、`Teams` 和 `Release` 的 3,932 项输入清单逐字节一致。Teams 的 `TransferScreens` 对 MOBA 和 FPS 运行自由市场筛选、签约前后阵容安排、带合同转会与球探邮件签约检查，执行成功。完整转会长测单独记录。UI 台账静态核查 8 已验、53 局部，资源及说明定位异常 0。

## 12:49 自由选手合同与侧栏

提交 `60bc8eb`，隔离包 `Review-29-1249` 输入 `5c9fe75329594b0e`。[复查索引](unity6-player-contract.sha256) 包含四次原版运行记录及十张原版对照图。原版 `UIContractPlayerNew`、`UITeamMember`、`UICenterSide` 对应转换入口为 `convert_club_panels.py --negotiation`。报价、耐心、资金及签约计算沿用迁移版模型。

- 绿按钮开原协商页。可折叠要求，逐项调整队内定位、月薪、合同长度、违约金、签字费以及两项奖金。初始默认首发，原有替补意向照旧。拒价后可关闭再打开，保留同一选手的报价及已知反馈。
- 点击名字展开右侧选手资料，可切换信息与能力、查询队内关系、派人考察或收起。沿用原版分层头像，补回缺失眼眉。了解程度取当前考察数据，不显示预制件中的示例值。
- 两个游戏的市场列表和合同页各跑简中、英文 1280×720 和 1920×1080。共 16 次隔离启动、492 次点击、260 张截图。另抽查 720p 中文要求和英文拒价的渲染。较早的 `e04f6b0ecb8794fe` 已过编辑器 TransferScreens，末次间距和头像修改由本轮实机覆盖。
- MOBA 等待考察结果，首次拒价无扣款。重开核对七项，调价再签，核对合同、首发和仅扣签字费 2,769。FPS 的 ZS 只有一次机会，拒价后不可再发。改签 NAF，只扣 1,038。两条路径均在隔离目录。

12:22 常规包尚不含此改动。报告直签、签后阵容安排、续约、比较及部分潜力详情仍需对照原版，UI05、UI06 保持局部。

## 12:22 版转会长测补记

`Teams/20261229-123256-ListedTransferFilters.log` 已完成。对输入 `1cd7e2cdb3ffbc74` 执行 FPS、MOBA 挂牌与筛选、收购与重载、阵容与考察、跨级接洽、自由及计划签约、宣传、空缺补位和续约。两类均通过。[校验记录](unity6-chess-feedback.sha256)中的 Teams 项只覆盖 12:22 源码。

## 13:59 续约、转会侧栏和签约后的阵容

源码 `89b8315`、`4116824`。本轮同时验证到第二个提交。输入 `e186ae654efeae0a`，共 4,017 项，常规版 13:16 尚未包含。每项文件以 `Builds/Session-20261226/` 为起点，见[原版对照与隔离测试摘要](unity6-player-renewals.sha256)。不上传原存档或原始日志。

- 参照原版 `UIEmailContentPlayerRenewalItem` 和 `UIContractPlayerNew`。球员满足条件时，从提醒或队员资料进入续约谈判。若有未处理的诉求、未到期或已签新合同，保留合同管理和原因。报价、拒价、改价、同意和确认分开。拒绝仅用一次谈判机会，确认只收一次签字费，约定定位和当前上场位置分别显示。
- 对照 `UITransferMarket.OnClickMemberItem`、`UITeamMember` 和 `UIContractTransfer`。挂牌及未挂牌选手点姓名后保留原名单，侧栏显示原俱乐部、资料、考察、关系和阵容比较。确认转会前同时查看原合同、转会费、积分缺口和新阵容计划。关闭返回原筛选页。
- 自由选手签约后回到市场并打开新队员资料。回执显示实际扣款、余额及当前阵容。查看新签合同后可回到同一人，预览替换，放弃后换另一个位置。原版 `EMEmail.SendRecentTransfers` 和 `SendHistoryTransfers` 在源码及本地发行版中均直接返回，不据闲置模板新增推送。转会历史页、搜寻报告与冬窗通知仍可用。

`RunRenewalContracts` 在 Play Mode 复用完整续约检查。隔离 Win64 `Review-29-1359` 实测 1280×720 共 6 次进程、208 次指针操作、105 张截图。MOBA 英文通过 90 天邮件，FPS 中文通过市场进入。补充签约的替补 tabu 在两种模式里分别扣 1,654 和 1,650，下一份合同承诺首发，重读仍是替补。样例由测试俱乐部签下真实候选人后结清跨日竞价并跳到窗口，用于测试谈判，不代表跨季自然推进。MOBA 中文 lord 签字费 2,769，FPS 英文拒价耗尽后改签 NAF，签字费 1,038，先预览第 3 位，再确认第 2 位并从恢复档核对双方。另在两个项目的第二页复查选中、能力、对比、带合同报价和无扣款原位返回。

首次英文版两条谈判要求重叠，已移除旧三列网格对布局的控制。中文原版续约参考图已捕获，采集器等待测试进程退出时超时，该次仅作静态参考。FPS 英文新签长地区文字碰到图标，继续修正。尚需补查双分辨率、对手列表、旧档和赛季中途的阵容入口。

## 14:11 版　对手资料、续约和签后阵容

从球探页的对手俱乐部进入原版选手资料侧栏。显示队徽、地区、位置、队内身份、合同到期日和报价。能力、潜力尚不明确时继续按考察进度隐藏。侧栏能派单、切到能力页、关闭、换人并查看挂牌或未挂牌报价。球探中心列表和任务布局沿用迁移版。球探、从邮件打开的续约页采用基地虚化。长国名和地区可换行，已复看阿联酋及哈萨克斯坦英文画面。签约窗关闭后解绑同意和签字事件，防旧窗口延迟回调。

[14:11 常规包](unity6-dec29-preview.md)与 `Review-29-1411` 输入相同。[归档校验](unity6-dec29-1411.sha256)含 24 个隔离实机日志、452 张截图、三份构建输入、两份构建日志和此前的专项日志。MOBA、FPS 各走一次市场、续约、新签，覆盖简英和 1280×720、1920×1080 共四种组合合计 880 次指针操作。两项目都从球探侧栏派单，核对恢复档任务后关闭并切到第二名选手。续约检查重新报价和当前替补位置，新签检查拒价记忆、确认费用、选择第二位首发和原主力进入替补。此矩阵不能代替整季日历、原生旧档、普通用户配置及最终包验收。

`Teams/20261229-140743-RenewalContracts.log` 是此前 `0f0d485ae1d58a12` 的续约专项。已改为经实际下拉框调整条款，并区分从阵容直接对比和从挂牌资料页再点对比两条路线。14:11 的编辑器挂牌与筛选长测首跑在地区断言停止，选择器同时命中了被遮盖的球探页和挂牌侧栏。已将查找范围收窄至正在检查的挂牌选手资料，保留地区后缀断言。该次不算通过。

## 14:17–15:00　挂牌与筛选完整复跑

`75de389` 的选择器更正后，隔离工程 ProbeQA 的 ListedTransferFilters 退出码 0，并产出正常结束标记。逐条比对 `a6a4d07de2f6d42a` 与 14:11 的 `b256cbceac868992`，4,019 项中仅 Editor 内挂牌验证脚本不同。两项目均走完挂牌报价、阵容、球探、跨赛区接触、自由市场、计划签约、宣传、空缺和续约。保留首跑失败记录，详见[本次验证输入和日志校验](unity6-transfer-filters.sha256)，相对 Program/ESCUnity6/Builds/Session-20261226。
