# 赛季战队信与联赛赞助款

## 1 月 2 日　点击每笔期款的实际代言人

UI151。06:04 普通版里，“投资与代言 → 期款明细”仍有一行纯文字、无效占位按钮和 1/1 翻页。`17e1c834` 引入原版商业方案 Item 的底图、产品图、头像、可点名称和操作按钮。期款列表是迁移新增的查询入口，保留多期、按日期合并、付款金额和领取状态。报告未出且不需续约时隐藏对应按钮，单页收起翻页。现金投资没有代言人。

- [原版产品卡](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseSponsorLabDetailsChoosePerson/Started.png) · [普通版改前](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0604/screens/s07.jpg) · [06:41 同档改后](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/m07.jpg) · [点头像](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/m08.jpg) · [点姓名再返回定位行](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0641/screens/m15.jpg)。普通档检查日期、2,200 美元未到期与 350,000 美元余额，退出文件一致。
- Review-02-0631，Staff 和 Cups 输入 `1a7002d420a3792a`。Endorsements 和 Win64 16 段通过，635 次指针、368 图。两项目点开[待领](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0631/Standalone/Screens/MobaEndorsementResultDueProfileBack-zh-1280x720.png)、[已付](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0631/Standalone/Screens/FpsEndorsementResultPaidProfileBack-en-1920x1080.png)或未到期项目，核对同名标签、尖括号姓名、组内高亮、扣费以及跨页恢复逻辑中的同一项目。无实际跨页样本。[397 项校验](unity6-endorsement-row-return.sha256)含 4 张原版图。
- `178cf169`。用合同里的选手 ID 查人。离队复用邮件只读侧栏，不允许续约、转会等在队操作。找不到人时只保留签约时的名字。统一邮件、流水和代言页的停用操作文字颜色。Review-02-0640，Finance 输入 `b4aafad9815cbb35`，12 段通过，574 次指针、326 图。隔离副本选同一产品和同一位置签另一人，跨月解约原主，然后[查原期款](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0640/Standalone/Screens/MobaEndorsementResultFormerPayment-zh-1280x720.png) → [只读原主](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0640/Standalone/Screens/MobaEndorsementResultFormerPaymentOwner-zh-1280x720.png) → [回到原行](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0640/Standalone/Screens/MobaEndorsementResultFormerPaymentBack-en-1920x1080.png)。新代言人、原支付时间和余额均保持。[345 项校验](unity6-former-plan-owners.sha256)。

## 1 月 2 日　直接从已入账的产品回单再次安排

`2f8d3906`。进入赛季财务 → 投资与代言或从代言结算信定位 → 查看流水中的已付期款。此前回单仅有产品名、原主与金额。新增从回单每行进入原版方案页的捷径，取自投资代言报告的 ProductItem/Active/Buy/BtnBuy。未改原账目、结算周期或收费规则。按原期款和产品确定目标，不能借同日入账金额猜测哪一条。处在合同期或没有空位时按钮不可用。

[原版方案](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseSponsorLabDetailsChoosePerson/Assign.png) · [MOBA 两笔合并](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0556/Standalone/Screens/MobaEndorsementResultLedgerReceipt-zh-1280x720.png) · [取消后](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0556/Standalone/Screens/MobaEndorsementResultReceiptCancel-zh-1280x720.png) · [FPS 重新选人](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0556/Standalone/Screens/FpsEndorsementResultReceiptChoice-en-1920x1080.png) · [同款禁用](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0556/Standalone/Screens/FpsEndorsementResultReceiptStarted-en-1920x1080.png)。

Finance 与 Cups 输入 `e88529a8eac8ef4a`。Endorsements 和 Win64 12 段通过，448 次指针、232 图，另 4 组原版共 80 图。[333 项校验](unity6-endorsement-ledger-repeat.sha256)相对 Builds/Session-20261226。两项目分别测试同日合并、两日到期同日领取。取消、退出返回原信。单独从季报进入另一项，确认新代言人后仍选中原账目，历史主角、付款日和总计 3,200 美元未变，读档核实实际扣除一次体力。

## 1 月 2 日　从正在代言的方案和历史回执查看本人

`7d02cb50`。源 UIBusiness 和 Content_EndorsementResult 的 Active/head/name 都保留姓名选取。按 UITeamMemberHead.Show 和 UITMPTextSelector 恢复点击。活动方案检查当下归属，报告使用当期的槽位和人员，不能因后来更换代言人而跟到新合同。现役资料沿用原侧栏，离队时复用只读资料，不关闭邮件。没有代言人时不绑定点击。

[原版代言页](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseSponsorLabDetailsChoosePerson/Active.png)、[在约](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0537/Standalone/Screens/BusinessEndorserActiveOwner-zh-1280x720.png)、[原期收款后](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0537/Standalone/Screens/FpsEndorsementResultPaidOwner-en-1920x1080.png)、[跨月换人及原主离队](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0537/Standalone/Screens/MobaEndorsementResultFormerOwner-zh-1280x720.png)。

BusinessEndorser 显示和关闭本人资料，体力、方案与余额不变。两项目回单检查长昵称、滚动位置、待领与已领。MOBA 用独立读回副本在同一位次重签、推进到下月并解约原主，点旧报告的 204，核对原主和当月原账。Cups `c97488b65704ff53` 通过 12 段、400 次指针、236 图。[335 项校验](unity6-endorsement-owner-link.sha256)相对 Builds/Session-20261226，含原版 4 组 80 项。05:31 普通版不含此改动。

## 1 月 2 日　商业与杯赛的四处原版说明

`f25ae5a1`。从原 UITips 转换标题、图标、边框和内容区。用 `convert_club_panels.py --club-tips --write` 可重建。商业页原 UITeamSponser/Cup 和 League 的问号分别说明积分区间、报价刷新和上季排名。赛前原 UIPerGame 的赞助说明继续支持点击查合同，首局后锁定仍能看说明和查合同。签表原 UICup 的信息图标显示本届赛制。悬停按原按钮图标区分 tip 与 tip2，移出或切页收起，浮层不阻挡点击。

[原版 16 图、迁移版和 Finance](unity6-club-appeal-tips.sha256)，输入 `abe4b18c6f70c6ee`。原版隔离副本用 Chinese / English 两组 Appeal02、CupAdvice02，普通后缀为 720p，1080 后缀为 1080p。Unity 6 以相同语言和分辨率跑 SponsorTabs、FpsYouth、MobaSponsorNext、MobaCupReports，另验世界赛、首次选择和联赛报价，共 19 段 644 次指针和 385 张图。检查首个命中控件、标题、图标、浮层边界、离开后隐藏、点进合同再回到该局。全部静音。原版隔离副本仅用于比较界面。原版已停用的旧 FPS 战术菜单不恢复。

## 1 月 2 日　湖秀科技单笔回单与续约对照

原图是 2017 年 1 月 23 日到账 50,000，截止 7 月 23 日。用 CfgSponsor 第 8 层第 3 项和 SponsorNames 第 20 项定位。原版季报只汇总，迁移版保留逐笔入口，在 UIFinance 内显示原 Content_LeagueSponsorGet 的合同卡。扩展明细不能当作原版有完全相同的一页。

`d6554885` 仅扩展编辑器样本。SponsorSamples 输入 `2fe3b7aa7155bd14` 从未改写的报价池找 8003。MobaOpeningOffer 交给普通版从原信签约。MobaOpeningSigning 独立签同一份报价、拒绝重签后导出，检查普通版的赞助条目与账簿相等。[样本校验](unity6-opening-league-sponsor.sha256)。保留两种续季与两种 FPS 档案导出。

[02:01 实测与截图](unity6-jan02-preview.md)包括 s08、s20 和跨季不同合同的 zh11、zh12。原版合同金额、标志、期限和条款与财务回单一致。测试使用独立档，本地样本不入库。

## 1 月 1 日　从流水回查原合同和账单

`47b35d27`。资金 → 赛季财务 → 流水，在同一原版财务框架内查看单笔签约、续季、已过期的 903 奖金、工资、房间维护、宣传和产品代言。原季报只作汇总，新增逐笔回单对照相邻原版控件。两种语言两档尺寸的入口、金额及退回证据见[二级页面复核](unity6-ui-secondary-pages.md)和[533 项校验](unity6-finance-original-frame.sha256)。

12 月 30 日，UI03、UI43。原版取自隔离的 3483620，调用原发信方法生成晋级、续季及战队结果信。原俱乐部、货币及赛程有别，对照控件、操作路径和付款状态。金额以各自合同和战队结算为准。

| 玩家操作 | 实屏及结算 |
| --- | --- |
| 联赛报价 | [六份报价及好感](unity6-league-quotes.md)增加原数据中的长名 basketball fire。第二排第六份在经营和原信中显示完整，选中、返回、签字和重开同一封信后仍指向原合同。长名固定用于隔离样本，普通档仍按规则抽取。 |
| 战队成绩 903 | 原版秘书头像、领奖纸张、前三名奖杯和队徽，确认键回到右下角。实点金额或标题查账。财务进入时不能再开一层相同流水，关闭后依次回到原信、原款。 |
| 赞助成绩 904 | 从经营成绩款、原信与财务分别进入，签约款没有战队奖金入口。赞助款和联赛奖金分别领取，预览不会代领。已领赞助款与旧档双待领均核对重载余额。 |
| 续季 905 | 年合同的夏季款先从邮件领取。另关闭通知，跨两季后同日领取两笔各 58,000 的同合同款项，先领后一笔再领前一笔。每笔按对应发款日与入账日查回单，返回各自原行。重载确认两笔各一条。 |

原版已付信右下仍有灰色确认键。11:54 版由“本合同明细”替代该位置。修订 `1bd6599` 把明细移至左侧，右下显示“已领取 / Claimed”，已领不可再领。下笔待领、跨信查账和逐笔定位是迁移版增加的操作。

## 验证记录

简中、英文均跑 1280×720 和 1920×1080。原版 4 组 24 张对照图。隔离 Win64 `Review-30-1154s` 为 20 段、376 次指针、224 张图。修订后 `Review-30-1206s` 在 `62a2853f660c8103` 重跑四条收款路径，共 16 段、300 次指针、176 张图。Finance 和 LeagueSponsorBusiness 专项在修订后同清单通过。

[校验清单](unity6-sponsor-payments.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。原版在 NativeUI/Test，独立产品在对应 Review 目录的 Standalone/Screens。原始日志和测试存档留在本机。
