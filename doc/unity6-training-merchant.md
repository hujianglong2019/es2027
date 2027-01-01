# 训练商人与晨练

## 1 月 2 日　6 月商店计划的粉丝扣除

`20255d49`。PCalendar 从实际 6 月商店购买 12113 并过夜，到次日选计划时导出隔离副本。选 30201，确认英雄、训练结果、行动值 −90、粉丝 −50、升级、午间。4,000 名粉丝是先前支付的解锁费。本次训练前 200，结束后和重读时均为 150。原版 UICareerTrainResult.Close 先给字幕，确认后数值卡会和下一条字幕短暂同时显示。保留这一时序，在本次字幕中补上金额和余额。

[扣除前说明](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0636/Standalone/Screens/PlanJuneFans-zh-1280x720.png) · [粉丝 −50](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0636/Standalone/Screens/PlanJuneFansSpent-zh-1280x720.png) · [英文字幕](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0636/Standalone/Screens/PlanJuneFans-en-1920x1080.png) · [午间](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0636/Standalone/Screens/PlanJuneNoon-en-1920x1080.png)。Review-02-0636，输入 `cbccc4a37d523c23`，简英两种尺寸、导师和另一项商店方案共 6 段，234 次指针、102 图。另两次 PCalendar，[119 项校验](unity6-june-fan-training.sha256)。

## 1 月 2 日　逐项查看晨练代价

`0567bb3e`。依据 UICareerTrainResult.Close 的后续事件，从结果页确认后，按实际方案依次显示压力、行动值、粉丝和社会属性。只展示当次存在的项目。原版 rest_effect 的数值和属性进度分开处理，按确认继续到升级或后续剧情，重播提示不改账。

[原版计划](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseMorningUI01M/Plans.png) · [原版奖励](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/EnglishMorningUI01B1080/Reward.png) · [导师行动值](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0608/Standalone/Screens/MentorTrainStamina-zh-1280x720.png) · [导师属性](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0608/Standalone/Screens/MentorTrainTrait-en-1920x1080.png) · [商店计划](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0608/Standalone/Screens/PlanTrainTraitSpent-zh-1280x720.png) · [压力近上限](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0608/Standalone/Screens/MentorNearTraitSpent-en-1920x1080.png)。

Staff 输入 `55182f696d6dda71`，Review-02-0608 简英 720p、1080p 共 12 段，410 次指针、156 图，另原版 8 组共 56 图。[231 项校验](unity6-plan-cost-progression.sha256)。导师计划压力 +5、行动值 −90、德 −5。商店案例行动值 −90、德 −12。压力 84 可练，85 或 86 不可练。6 月扣粉计划另列，不能用这 12 段替代。

## 2027-01-01　训练压力、选人、升级与天梯

### 规则和原版依据

- 原版 UICareerTrainPlanSelect 在压力消耗为正时要求现有压力加本次消耗严格小于上限。原来按钮漏了校验，预制体的中文提示又会常亮。现在同一判定管警告、确认、选计划和选英雄。上限 90 时，84 加 5 可训练并回读 89。85 或 86 加 5 拒绝，不改档，滚轮改选不加压力的基础计划可继续。计划列表改为每格 50，与英雄列表一致。
- 英雄池、已选格、手动禁选、两队候选和队员资料使用六档熟练度。英雄理解和具体技巧等级继续显示数值。晨训、天梯、BP 预设使用原底栏。手动禁选补冻结背景与资料返回，空格键不再镜像或压字。比较资料后原选项、倒计时与存档不变。
- UICareerMatchResultItem 对当前等级内的经验和本次奖励分别绘条，升级显示箭头。修回晨训等级和 EXP 字样、升级动画、英雄熟练度。在训练、天梯和比赛结算共用实际升级计算，允许连续升级，提前领取与显示动画分开。训练与天梯逐人核对预测等级和剩余经验与领取读档值，滚轮到末行。天梯恢复约两秒的积分变化、资金和晚上日期，保留额外的已保存退出入口。晨训保留扣费明细和领取提示。原版的模糊环境与新版深底仍有差别。
- UI17 验收范围为两店签收、购买次日晨练、排序、选人、资料、撤选、领取及天梯共用选人。UI58 包含[六地导师](unity6-city-activities.md)各课领取与代表方案的次日使用，不表示每个方案都单独训练过。各批使用隔离样本，未把游戏声音或单档全章列入这两行的画面结论。

### 实屏索引

证据根为 `Program/ESCUnity6/Builds/Session-20261226/`。每项覆盖简中和英文各 1280×720、1920×1080。按语言标识检查旧版加载结果，旧版只作现场参照，隔离副本有第三方服务或退场异常。

| 路径 | 原版 | Win64-Test |
| --- | --- | --- |
| 训练商人 | 上节 01L 的 Store、Buy、Result | 0034 的 PlanFans、PlanStore、PlanAprilFans、PlanJuneStore |
| 商人 20106、导师 20105 → 次日晨练 | `NativeUI/Test/{Chinese,English}MorningUI01{B,M}[1080]/{Plans,Sort,Heroes,Selected,Removed,Paid,Reward}.png` | PlanTrain、MentorTrain 的 Plan、Sorted、Pick、Details、Return、Reward、RewardLast。另有 MentorLimit、MentorOver 的 Plan、Alternative 及 MentorNear 全程 |
| 天梯开局 → 自动 → 结算 | `NativeUI/Test/{Chinese,English}LadderUIReceipt01B[1080]/{Goals,Hero,Controls,Combat1,Counting,Result,Last}.png` | LadderAuto 的 Hero、Receipt、ReceiptLast 与 LadderResume 的 Restored、Claimed |
| 手动禁选和实战 | 原版主板沿用[首训资料](unity6-career-first-scrim.md)，手动扩展另验 | DraftHand 的 Manual、ManualDetails、ManualReturn，DraftLibrary 的 Details，CareerRoster，Preview-live 的 LiveScorecard 和 LiveScorecardLast |

最终 `Review-01-{0115,0116,0117,0118}/Standalone/Screens/`，依次为英 720、简 720、简 1080、英 1080。输入 `9442a6aeec7145f8`，[44 段、1432 次指针、652 张图和原版天梯 36 张](unity6-career-training-receipts.sha256)。控件点击和滚轮经 EventSystem，城市决赛从实战起点输入，战棋间加速，未指定胜负。

[编辑器补验](unity6-training-receipt-editor.sha256)输入 `9d53747952df7bee` 只改 SettlementValidation。原断言预期 OK，实屏已改用原版返回底栏。拆分标题和操作断言，简中保存后切英文读取，实点 Back 后核对积分、英雄理解与继续选择。PracticeSettlement、CareerLadder、PAbilityAllocation 已通过。

[修复前后对照和原版晨练 56 张](unity6-career-mastery.sha256)含 0102、0104、0105、0106 的输入 `ef32aba38d6a3fd1` 及编辑器 1b5685798dfc782b。手动禁选第一次重试 0053 至 0056 仍镜像，0057 至 0100 键帽与标题过近。0102 等 32 段虽跑通，英文压力行和天梯底栏仍有漏项。0111 的替代方案在屏外，0114 的旧滚轮速度不足。以上均以后续 0115 至 0118 结果为准。

## 2027-01-01　商店确认和返回

- 生涯 → 午间网吧／晚上酒吧 → 训练商人。点过空白，再按回车能继续买入、确认或收起回执。已选取消时保留取消，避免误购。四月和六月分别验证解锁后仅余 1 粉丝、1G，重读确认已解锁且当天不可练。五月两店保留鼠标全流程。
- Win64-Test 以 EventSystem 清空选择并发送 Submit，未模拟物理键盘。首轮缺少独立粉丝样本，补齐准备顺序后 [0026 输入 2c8c51417a8bd968](unity6-training-store-focus.sha256) 共 16 段、456 次指针、144 张图通过。最早的货架截图仍处于淡入中，外观只采用等到不透明后的 [0034 输入 a73800fc24b29db5](unity6-training-store-scenes.sha256)。含晨训共 20 段、556 次指针、168 张图，简中英文各 1280×720、1920×1080。
- 路径均相对 `Program/ESCUnity6/Builds/Session-20261226/`。原版 `NativeUI/Test/{Chinese,English}ActivityUI{Plan,Fans}01L[1080]/{Store,Sell,Bag,Buy,Result}.png`，启动后读取界面文本确认语言，8 组共 72 图。新版 `Review-01-0034/Standalone/Screens/Plan{Fans,Store,AprilFans,JuneStore}{Stock,Sell,Bag,Confirm,Unlocked}-*.png`。对照同月同店，日期和初始余额由各自样本给出。保留原版左右分栏、图标、选中框、限购数量和快捷键，标题补粉丝余额，说明分开标出解锁成本和次日起每次消耗。原版探针只作画面参照。

## 12 月 29 日 17:14 阶段包

- 从原版 `career_data` 分别读取货架道具图和计划本身的图。18 组地点月份、36 个商品配置与原有计划图未改动。对话收起地图和日程，拒绝或说完售罄提示后恢复原地。商店沿用原货架、已拥有、数量、两个方向键和底栏，每个计划限购一次，方向键置灰。付费后出现独立回执，确认前不能继续买或跳到出售。
- 网吧测试用 5 月 20 日午间副本，将资金设为 12,000G。拒绝、切页、取消均不写盘。买入 12002 扣 6,000G，解锁 20106，回读后不能重复购买或当日晨练。商人再次开口提示本月售罄。
- 酒吧用独立晚间副本，初始 6,500 粉丝，六种职业各 4,000 粉丝。购买后粉丝 2,500，现金不变，战士方案从货架消失。其余五项可查看，不能支付。底栏显示晚上。
- 晨练使用另一份 5 月 22 日周一副本，带入购买日和同一商品编号。选人后撤销不写盘。重新选定一名战士，跟进训练对话并选第一项，扣 90 行动力、12 德行进度。领奖后回读经验 0 → 44，英雄理解 +16，不能重复领奖。本例没有连续点击周六至周一的中间两日。
- 编辑器 PCalendar 在较早输入 `b94577fc161fadeb` 已验 6 月书店和酒吧、条件不足、取消、写入失败重试、按次训练消耗和跨日结果。一次性费用与每次消耗分列，避免把 4,000 粉丝看成每次开销。计划名修订见 [L061](unity6-localization-review.md)。
- 同期 PhoneVisit 重验手机通知、地点与 IceSword 立绘。FoodPressure 逐一比对主角和未选队员，只有指定队员改变。20 组含简英各 1280×720、1920×1080，使用隔离名和测试副本。早期商店定位失败与漏走训练分支的轮次未列为通过。
- [同源证据](unity6-dec29-1714.sha256)相对本机 `Program/ESCUnity6/Builds`，含 10 张原版画面对照。原版酒吧截图完成后隔离进程回收超时，已检查无活动线程，截图只作界面对照。尚需其他训练分支和日期的同包复验。

## 12 月 31 日，解锁余额与下一次晨训

`75a9262a` 为购买确认与解锁回执加上同一组余额和用量。货币方案按对应属性的本级可用进度计算，粉丝方案先减一次性解锁价再判断。保留原规则，允许先解锁再攒资源，用到该方案时才扣除本次用量。导师回执也已与实际晨训页统一为“行动力”。

- 4 月 30 日晚间酒吧，用 4,001 名粉丝兑换 30001。支付 4,000 后剩 1，下一次晨训需要 50，还差 49。读档后确认不能提前训练，仍能浏览其他五项。
- 6 月 11 日午间网吧，德行 180 刚到 3 级，本级可花进度为零。6,001G 购买 20109 后余 1G，使用还差 12 点德行。未把德行总值当作可用值。
- 5 月网吧与酒吧保留正常购买、拒绝、取消、换页、最后一项、余款不足与售罄。另测已付费方案的晨练和读回，复核导师单项、双项领取。真实门槛和费用未改。

Win64 隔离输入 `8444458a0ad9efae`，Review-31-1443 的 PlanFans、PlanAprilFans、PlanStore、PlanJuneStore、PlanTrain、MentorVisit、MentorPair 共 28 段简英两档实机，896 次指针，388 张图。[419 项校验](unity6-training-shortfalls.sha256)。边界值来自隔离导入副本。其他门店的自然成长与晨训剧情分支未穷举。
