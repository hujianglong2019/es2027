# 从玩家截图复核二级页面

2027 年 1 月 1 日。16:26 普通试玩包仍可见旧面板。以下为分批冻结输入的 Win64 验证版，尚未据此判定普通包桌面验收或发布。图、构建记录和日志的校验路径均相对 `Program/ESCUnity6/Builds/Session-20261226`。下文 Win64 的编号对应 `Review-01-编号/Standalone/Screens`，截图名后接语言及分辨率。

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
| FPS 技巧研发选教练，`ffc05072` | [1817，53 项](unity6-fps-research-coach-profile.sha256)。`6f6b42d2c1093eb6`，一次建档加四组合，共 183 次指针记录、44 图。FpsResearchCoach、CoachClosed、CoachReturn、Active 核对资料、关闭、重新选择、在研项目 | 原 UIFpsMapSkillResearch 同次点击先 ShowStaffDetail 再 OnClickCoach。原版四组主窗在[研发对照](unity6-fps-research-native.md)。既有原版图未录到选定教练后的资料，保留待补 |
| 分图战报 → 成长、换人和历史回看，`72e09953` | [1825，300 项](unity6-fps-result-growth-cards.sha256)。`2b9a34c1aeb081b3`，FpsCupDecider 四组合、572 次指针记录、292 图。FpsReportReadOnly、FpsIntermissionGrowth、Select、Other、Changed、Played 核对记录与当前首发分开、换人及返回 | 原 GameEndResult、Statistics、MVP、Endurance、Exp。旧记录缺上限时保留实录值。原版战报主窗可查，局间扩展信息区仍需和相邻原画面逐项比对 |
| 天梯战果 → 参战者，`42e643e3` | [1822，226 项](unity6-chess-participant-result-cards.sha256)。`9f123a2dda1eb4ca`，LadderPlayer、LadderTeam 英文 720p 和简中 1080p，另跑 LadderAuto 及 ChessFX，共 6 段、365 次指针记录、216 图。实点对手及己方、英雄池、返回 | 原 BattleResult 红蓝镜像、选手卡、头像、等级、位置和选框，仍缺反向两组合的参战详情 |

## 核验方法

先沿玩家路径核对构建源、普通入口与实际打开的子窗口，再核对原工程挂载、模板、字号、语言、前后状态和点击区域。复用单个素材、只有顶层截图、仅编译通过、脚本可调用均不替代子页实屏。新增页面须标明扩展范围。未齐部分留在[界面逐项清单](unity6-offline-checklist.md)。
