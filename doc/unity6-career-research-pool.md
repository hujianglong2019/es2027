# 选手生涯的英雄理解和技巧研发

## 原版对照

用原版隔离进程在 2017 年 5 月 19 日晚上打开教练研发。保留 ChineseResearchUIB 下英雄池、筛选、排序、等级、类型、效果、预览与结果共九张图。对照 UICareerChampionItem、UICareerChampionScroll、UICareerResearch、UICareerSkillWindow、UIHeroSkillItem 与 UICareerSkillManage。原版和迁移版都以英雄 5、一级、攻击 301、效果 40409014 为例。

- 用原筛选和排序控件切换英雄池。等级卡分列 10、50、150、300、600 点费用，根据余额变色。选手等级和友谊赛解锁条件单独判断。五段效果条显示技巧等级。
- 结果页恢复原熟练度档名、颜色、收支和日历底栏。管理页悬停显示英雄或职业、熟练度、攻击、附加效果与适用类型，点选时保留详情。采用原技巧窗的标题与说明节点，详情固定于列表右侧，避免遮挡下一项。英文操作提示与容量分开。
- 保留改进项。提前列出当前可解锁的友谊赛队名，支持管理页返回与遗忘二次确认。尚未逐项验完天梯直达、所有组合的长文案以及原版的动态背景。

## 验证

输入 `647906b313804fe0`。Play Mode 通过职业通用与专属来源、五页切换、结算回读、赛前装备、取消及确认遗忘、保存失败后重试。Win64 隔离版 Review-29-1956 的 HeroResearch 在简中与英文 1280×720、1920×1080 共四组通过，88 次指针操作，64 张截图。按理解排序后核对英雄 5 和 6，预览不写盘，五个费用都有字形。理解从 65 扣至 55，读回回执并进入管理，显示双防 +10%，取消遗忘后字节不变。桌面实测没有点击最终删除，实际删除由 Play Mode 验证。

[原版截图、构建、测试和 Win64 证据摘要](unity6-career-research-pool.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。未包含用户存档或本地运行日志。

## 12 月 31 日　职业筛选、天梯奖励和教练办公室

- 对照原 UICareerChampionScroll 及 UICareerResearch。原预制件默认禁用“全部”，选职业时原代码会重新启用其他选项。迁移版只移动标记，导致选择战士后不能切回全部。在 Review-31-0430 中右键首名、翻看次名并返回后复现，保留失败日志和十张定位图的校验值。已按当前职业逐个恢复按钮状态，筛选、排序、选中英雄和查看详情各自独立。
- 原按钮用禁用图表示当前阶段。未开放阶段现用原灰底和遮盖，不能提前跳转。晚间研发采用原一楼办公室素材，英雄、等级、类型、效果、预览、结果和管理共用一次虚化。保留装备与队员管理自己的背景。旧版画面对照见本页上方的原始证据。
- 修复后 Review-31-0433 输入 `d440b385ecd5759b`，简英 720p 与 1080p 四次 HeroResearch 通过，136 次指针，108 图。从 2290 积分的晚间样本退到已领 2250 奖励，点效果直达研发，关闭回相同奖励与提示，不写档。返回教练再次进研发，战士、右键看英雄、前后翻看、原筛选、全部、按理解排序、五个阶段、费用、实际扣费、回执回读、管理、取消遗忘和长列表滚动通过。验证当前页金色与背景纹理复用。
- PResearch 修复前后均过，PracticeSettlement 通过于修复前的 `2545d8156a2475e6`。这也说明脚本直接设置筛选值无法代替点击控件。尚未穷尽所有技能、长队名、天梯奖励组合或动态场景逐帧对照。[134 项证据](unity6-research-roles.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　原版四组补拍

此前 ChineseResearchUIB 只是一组简中对照。现已补到原版 NativeUI/Test/{ChineseResearchUI31,EnglishResearchUI31B,ChineseResearchUI311080,EnglishResearchUI311080}。依次检查 Hero、Filter、Sort、Hero5、Level、Attack、Effect、Preview、Result。简中与英文各 1280×720 和 1920×1080，2017 年 5 月 19 日晚间、英雄 5、一级、301、40409014。额外的 ChineseResearchUIDesc31B、EnglishResearchUIDesc31B 在同场景逐项读取 9 种攻击、38 项效果的原版动态说明。

Win64 Review-31-0433/Standalone/Screens/HeroResearch{页面}-{zh,en}-{1280x720,1920x1080}.png 与原版同一选择链。补拍发现两处差异。原版英文仍有中文技能名，防御加成误作解锁条件。迁移版已有简英文本，但攻击只显示了短名，缺目标、范围和伤害算法。后续修正与实测单列。

[原版 64 项校验表](unity6-research-reference.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。

## 12 月 31 日　恢复攻击范围与附加效果目标

`14786684` 在类型悬停、选中、预览和已学详情共用描述。攻击和附加效果分开读配置中的 target。原版 EMCareerUtility.GetTalentDescription 把零范围解释为英雄攻击距离，普攻用英雄总攻击乘 4.8，其他按物攻或魔攻与熟练度计算，支援可选友方且不会对其造成伤害。附加效果另列自身、友方单体或敌方单体，匹配职业与不兼容提示保留。

- 原版四组对照和两份说明见上文。Review-31-0842 输入 `50460124bc78c701`。HeroResearch 简中、英文各 1280×720 与 1920×1080，四段通过，136 次指针、108 张截图。核对 Screens/HeroResearch{Attack,Effect,Preview,Inspect}-{zh,en}-{尺寸}.png。英雄 5、一级近身物攻、奥术覆体，攻击目标为敌人，双防 +10% 给自身。进入预览前后理解仍为 65，确认后 55，重新载入记录正确。复核四个界面，类型、效果和预览的文字实际可见字符数另有断言。
- 本轮先前的 Career 在切回简中时仍要求逐字等于旧短句。现逐项检查目标、范围、两语言切换、条件、正负号及持续时间。仅编辑器验证文件有变化，输入 `b070b496454fc13b` 的 Career、PResearch 均通过。完整桌面只走上述一组技能，其他组合没有逐一实拍。
- [118 项校验表](unity6-research-conditions.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。数值和措辞另见 [L148](unity6-localization-review.md)。
