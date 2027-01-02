# 杯赛赞助品牌与同名合同

## 1 月 2 日　08:23 普通版双语复查

[中文杯赛吸引力 1.00 星](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m12.jpg)、[已签湖秀科技 2.00 星](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m13.jpg)，英文 [1.00 star](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/h08.jpg)、[2.00 stars](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/h09.jpg)。核过[候选卡](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/SponsorBrandsOfferStars-en-1920x1080.png)和合同的英文读数，见 [L249](unity6-localization-review.md) 和 [08:22 专项](unity6-sponsor-star-language.sha256)。

1 月 23 日档沿原财务窗口的流水进入[联赛签约款明细](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m08.jpg)，该明细为迁移版扩展。原赞助页 → [查看合同和收款记录](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m14.jpg) → [第二页](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m15.jpg) → [定位本笔合同](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m16.jpg) → [回到入账流水](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/m17.jpg)。基础款 50,000，成绩奖金 18,000 单列，流水只有一笔 50,000。

## 1 月 2 日　吸引力、候选和合同的星级读数

UI162，`6994f54f`。原 UIBusiness、UITeamShowCupSponsers 上的 UIOverallStar 启用了悬停提示，UIOverallStar.Show 用 UIHintCustom 给出两位小数。把提示接回杯赛、联赛吸引力、候选样卡和已签合同。移出、切标签和关闭页面时收起，点击星条仍选中候选，保留原签约交易逻辑。

[08:12 校验](unity6-business-precise-stars.sha256)含 10 段、240 次指针、177 图。两页四组组合及报价、公关。对照[杯赛吸引力](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0812/Standalone/Screens/SponsorBrandsCupAppealStars-zh-1280x720.png)、[点击候选](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0812/Standalone/Screens/SponsorBrandsOfferStars-zh-1920x1080.png)、[已签杯赛](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0812/Standalone/Screens/SponsorBrandsCupContractStars-en-1280x720.png)与[联赛合同](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0812/Standalone/Screens/BusinessDetailsLeagueContractStars-en-1920x1080.png)。英文一星目前写作 1.00 Stars，单复数待修。

原版隔离副本在简中 1280×720、英文 1920×1080 打开 UIBusiness 及 UITeamShowCupSponsers。两版都指定相同的两组报价，未依赖随机抽取次序。旧版开局日直接展示，Unity 6 从次日的报价信进入。

| 槽位 | 报价 ID | 简中 | 英文 | 图标序号 |
| --- | --- | --- | --- | --- |
| 1 | 11、18、1 | Online 8、海越、basketball fire | Online 8、hai yue、basketball fire | 11、18、1 |
| 2 | 22、17、8 | JIATONG、YUNTI、JIATONG | JIATONG、YUNTI、JIATONG | 8、17、8 |

- 旧版 UITeamCupSponserItem 按报价自己的 name 和 icon 显示。105 份中有 40 份的展示品牌和赞助商编号不同。22 号和 8 号显示同一品牌，前者两星，城市杯冠军 3,000，后者一星，城市杯冠军 7,000。不能按图标合并。
- 原版 EMSponsorManager.GetCupPrize 按最终名次不大于要求结算。迁移版把第 2 名要求写为前 2 名或 Top 2，避免暗示冠军不能领取。沿用原版三行、四级赛事、星级、次数和奖金，新增合同切换和扣次说明。
- 修正已签约邮件中仍像可点的竞争报价。名称保持原样，在独立行显示已签约或不可选，重开邮件会按最新合同恢复颜色和状态。提示改为说明确认收信和查看条款。

## 实机

Review-29-2015，输入 `353b27a7772bb8e6`，简中及英文分别运行 1280×720 与 1920×1080。4 组通过，48 次指针操作、36 张截图。先点 8 号、切换合同再切回仍高亮第 3 份，返回原信改点 22 号签约。实测签下的是第 2 槽的 22 号合同，图标 8，赞助商 1，剩余 1 次，现金不变。再入原信时 8 号不可选，22 号只读。此前复测只有变暗的图标，状态不够明显，以上记录均为加上状态文字后的画面。

输入 `d775b8344cc66784` 的品牌表、杯赛经营、联赛赞助信 Play Mode 已通过，覆盖 28 个简英品牌、105 份杯赛报价和联赛条款。表检查早于状态文字修订。此次没有穷举所有品牌长度、跨月变化与运行中回切。

[原版六张参考、校验和实机摘要](unity6-sponsor-brands.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。
