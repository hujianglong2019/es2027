# 赛季财务、冠军奖与回单返回

## 1 月 2 日　从月薪来信查到赛季流水

`2bfffb89` 按原 UIEmailContentMonthFinance 的行高和行距恢复整封信连续滚动，仍可切信，支付返回保留位置。[月薪尾行](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1256/Standalone/Screens/MobaBillsPayrollBottom-zh-1280x720.png)，同批简中 720p、英文 1080p 覆盖两项目的标题重开、来信及支付，6 段 132 次指针输入、78 图。[清单](unity6-jan02-payroll-letter.sha256)

[旧回单](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1256/Standalone/Screens/MobaBillsPayrollReceipt2-zh-1280x720.png)每页只见两人。`58faf2dd` 复用 season_finance/Scroll ViewPay 与 mail_content_finance_risk 行，短单隐藏滚动条，长单启用原滑轨和拖柄，屏内放 7 整行，合计固定。原赛季页仅含汇总，明细回查为迁移扩展。临时日历、邮件、名单等在编辑器中关闭时同步释放，游戏内沿用原有释放时机。

MobaBills 简英各 720p、1080p 在独立副本检查 9 行（含球探与长名）共 $17,146，维护费分列。滚轮、拖动、[尾部](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1310/Standalone/Screens/MobaBillsPayrollReceiptBottom-zh-1280x720.png)、回原行和重载均通过。编辑器 Finance 通过。[普通版桌面另查五人实账](unity6-jan02-preview.md)，未在普通版植入长单。

## 1 月 1 日　从流水回查原合同和账单

`47b35d27`。资金 → 赛季财务 → 流水，在同一原版财务框架内查看单笔签约、续季、已过期的 903 奖金、工资、房间维护、宣传和产品代言。原季报只作汇总，新增逐笔回单对照相邻原版控件。两种语言两档尺寸的入口、金额及退回证据见[二级页面复核](unity6-ui-secondary-pages.md)和[533 项校验](unity6-finance-original-frame.sha256)。

12 月 30 日，UI20、UI41。接续[原版月账与季报](unity6-monthly-finance.md)、[工资单和已付回单](unity6-dec29-finance.md)、[联赛合同及战队奖金](unity6-sponsor-payments.md)、[公关支出](unity6-campaign-ledger.md)及[代言来信](unity6-endorsement-return.md)。原版 UI 对照涵盖当前财务、季报、邮件列表与财务信。流水分页、逐笔回单和来源标记属于扩展。

## 验证与修订

两个隔离样本都在新赛季前签下带冠军奖的替补，使用受控赛果结算联赛，经过季后赛关账、冠军确认、月底出账和重载。进入 Win64 后从资金栏检查本月工资，支付前核对独立奖项行，支付、重开已付信、点赛季工资流水、查看回单，再读档核余额。没有在工资单里直接填入奖金。

| 项目 | 工资 | 冠军奖 | 本月实扣 |
| --- | ---: | ---: | ---: |
| MOBA | 8,267 | 6,228 | 14,495 |
| FPS | 8,297 | 6,228 | 14,525 |

同一球员的工资和冠军奖分行列示，回单中的人名和奖金金额均完整，工资单合计包含所有页。再次打开不能重复扣款。原版对照使用普通工资信，冠军奖专项数值由隔离档实际合同及财务记录验证。

从赛季流水直接点开第二张回单时，先前返回只会隐藏详情，当前行没有选中标记。修订后关闭回单刷新当前页，根据账单、收款或合同记录标记来源。工资、维护费、投资代言和联赛款项连续切换时清除旧标记。代言覆盖同日两笔合并以及两份不同到期日同日入账，还核对了商品图标、姓名、金额、期号和日期。代言显示名保留尖括号原文。

## 证据

`1bd6599`，隔离 Win64 `Review-30-1206`，清单 `62a2853f660c8103`。简中、英文各 1280×720 和 1920×1080。五条路径、20 段，464 次指针、272 张图。Finance 专项同清单通过。11:54 普通包尚未包含本次回单定位修正。

[校验清单](unity6-title-payroll.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。既有原版证据由上方各项记录链接。原始日志和数据均留在本机。
