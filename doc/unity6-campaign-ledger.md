# 12 月 30 日 公关推广、联赛签约与再次投放

## 1 月 2 日　赛季财务的科目、续季回单与正负收支

aabde6b3 沿用原 UISeasonFinanceReport、UIFinance 里的 Scroll ViewIncome、Scroll ViewPay 和 30 像素行高、2 像素间隔。旧流水页把所有科目缩在一块，合并同科目的正负流水时还会抵消。这里保留收支顺序、零额项和原滑块，将比赛净收入与净支出分开筛选。总额及原始入账数据未改。治疗和比赛净支出为扩展科目。回单仍是用原财务框架、赞助卡和流水列表组合的明细页。

- 输入 `7ca4dbc7805caf81`。Finance 编辑器专项通过，含同额正负分筛和末行。Win64 简中 720p、英文 1080p 各跑 MobaRenewalMail 和 MobaRenewalPair，4 段共 80 次输入、46 图。[续季明细](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1417/Standalone/Screens/MobaRenewalMailReceipt0-zh-1280x720.png) · [第一笔](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1417/Standalone/Screens/MobaRenewalPairReceipt0-en-1920x1080.png) · [返回第二笔及末行](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1417/Standalone/Screens/MobaRenewalPairExpenseCategories1-zh-1280x720.png) · [58 项校验](unity6-jan02-ledger-categories.sha256)。
- 两笔各 58,000，在两张收据间往返保持各自选中和滚动位置，期初 358,000 加 116,000 等于 474,000。这里用 MOBA 续季样本，其他财务入口仍须按各自记录核实。

[375 项证据](unity6-campaign-ledger.sha256)以 Program/ESCUnity6/Builds/Session-20261226 为根。原版来自 NativeUI/Test 下 SponsorLabDetails 的 Media30 系列。迁移版为 Review-30-0944/Standalone/Screens，输入 `25b87a5daea9d437`。经理 MOBA、FPS 均核简中和英文、1280×720 和 1920×1080。四条路径各四次，共 16 段、376 次指针操作、248 张图。

- 商业经营 → 公关推广。原版与迁移版均查看媒体列表、选择首个平台、两周、10% 强度、确认费用、在投卡、悬停和移出。待选与在投使用各自的原版浮窗偏移。四项影响图、简介、徽标不阻断点击。签约当天显示 14 天，推进 13 次后进入最后一天结算。新增投放记录入口保留。
- 原版单独记账核对见 ChineseSponsorLabDetailsMediaCheck30。基础费用 3,000 × 2 × 10% = 600，原版当时设为欧元，显示 −€574，实际扣 600。迁移版使用美元，确认窗、平台费用和流水均按同一基础额格式化。不同建档的初始好感值独立生成。
- 在投时点击平台查记录，定位费用流水，回单不能重复下单。再从该记录进入联赛报价，只有确认签约后才加款，关闭后回原记录。保存后重新读取，确认只保留一笔投放与一份联赛合同。
- 单周投放走到结算日，邮件 202 列四组受众。打开历史、查看邮件、确认、关闭后回原记录。取消再投分别返回历史或对应的回单。从回单确认相同的第二次 300 支出，流水选中新入账的一笔。关闭财务回到第一份结果，当前投放期间不能下第三单。重新读取后确认邮件无待办，余额只减少一次。
- 历史、流水定位和回单再投属于迁移版扩展，检查行为与重载。原版仅对照原有入口和画面，隔离副本的统计 SDK 不作验证。原生产品、全赛季极端组合和最终发行验证另计。