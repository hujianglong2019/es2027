# MOBA 杯赛备战、赞助与战报返回

## 1 月 1 日　赛前双方首发

原 UIPerGameOverviewMoba 两队的 Item 使用 UITeamMemberHead.ShowUITeamMember。dfee12a8 恢复从十个首发入口直接查人。己方按选手 ID 回查当日阵容，查状态或英雄池，切换阵容再换回。对方按这场的名单与当日侦察资料展示，不提供换人和合同操作。收起后仍能点原来的战队、杯赛、赞助和准备入口。

[2145 Staff](unity6-moba-both-starters.sha256) 输入 860a5c4f539c590b，MobaCup、MobaSponsorNext、MobaBenchNext、MobaCupNext 各跑简英 720p、1080p，另两次 MobaSponsorStart。18 段、1274 次指针、882 张图。代表图为 MobaSponsorNext 的 OpponentStarter、OwnStarter、StarterPool、StarterSwap、ChangedStarter。

- 2137 的额外拖回验证固定挑第一个人，其自动技巧在这局恰好与手选相同。同一包 2142 复跑通过。现查找同时允许手选和自动且结果不同的人，仍验证拖回的英雄和实际技巧效果，没有样本即报错。
- [综合经营校验](unity6-market-reopen.sha256) 4b9af2fb，Ledger 927caf4ef0f4389c，RenewalContracts 和 LeagueSponsorMail 先后通过。先前分别卡在球探卡层级、把耐力说明算作格子、遗漏双方队名和首发、默认选中了另一封信以及打开合同后点到底层的关闭按钮。现按实际可见控件检查十六格和说明、全部十七个入口、工资信及合同返回后的余额。

12 月 30 日，修订点 `f472e69`。UI40 对应中国青年电子竞技大赛的资格赛和半决赛。两语言两分辨率实际点过杯赛、概况、战术、BP，以及赛事详情、赞助、战报返回。

- 原版隔离目录 NativeUI/Test 的 ChinesePreCupB30、EnglishPreCupB30 及其 1080 组。用原版 501 号杯赛构造一局比分和锁定合同，再切到未开赛双合同，换选、切过四页并回来。原版样本的对手、品牌、金额与新档不同。早期取图探针把 1 比 0 的比分误判为 1 比 1，已重跑。
- 编辑器 CupPreparation 输入 `d92213dbaf28c190`，用实际报价签两份合同。导出 MobaSponsorStart，然后选择第二份，控制资格赛胜出，用实际比赛流程打半决赛第一局，重载核对后导出 MobaSponsorNext。生成方法为设置 ES2027_MOBA_SERIES_SAMPLES 指向新的空目录，再执行 LegacyOpeningCupValidation.RunCupPreparation。
- 初版回到战报后点击概况左边缘命中 TabsBg。改为共用原斜页签点击范围，装饰标题、选中框与文字不遮挡。每页按宽度 16% 和 84% 处命中检查，再实点切换。战报关闭后焦点回到打开它的首局。
- Review-30-1136 输入 `f0c4923f5d7de728`，简中和英文分别测试 1280×720、1920×1080。两套杯赛路径 8 段、204 次指针、144 张图。资格赛换选、清空、重选、进商务、回原场，对照恢复档仍选第二份且比赛未开。半决赛核对锁定、赛程、204 领取和返回本届赞助、首局战报、各页签和下一局。204 使用已到期的受控计划，真实翻日与错开领取另见[经营对照](unity6-endorsement-return.md)。
- 同包复跑[十人换人及战术读档](unity6-manager-tactics.md)8 段、279 次指针、187 张图。另 4 段为撤牌，计入经营对照。整批总数 20 段、551 次指针、375 张图，各分项不能再叠加。

[证据校验清单](unity6-cup-preparation.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。保留早期探针及页签失败日志摘要。原版战报列表与新档的可点击复盘、赞助帮助和当局击杀提示有差异，扩展操作单独验证。10:35 普通包不含本批改动。
