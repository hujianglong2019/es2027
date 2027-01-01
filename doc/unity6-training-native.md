# 经理训练与原版对照

## 1 月 2 日　训练计划与五项能力提示

`5994f4e3`。按 UITrainingChangeItem.ShowItem 恢复近期训练结果和变化页的五项悬停说明，逐项核对所属项目与说明内容。主页、对比、翻页和应用上次计划使用原训练图标及确认、取消控件。选择计划只改变预选，最终确认仍在训练页。

Win64 `59add710b7b0457d`。FpsTrainingMail 与 MobaTrainingMail 各跑简中和英文 1280×720、1920×1080，8 段 328 次指针操作、164 张图。Review-02-0059 中的 ResultHint、ChangeHint、Comparison 与 Overview 可对照。[176 项校验](unity6-training-plan-controls.sha256)。

## 1 月 1 日　训练报告进入结业明细

选用上次计划只预选，不提前扣除体力与经验。[原版参照、Win64 实测和构建证据](unity6-ui-secondary-pages.md)。

## 1 月 1 日　训练中查看当值教练和学员

`8fd7498f`。从原版名单与教练入口（控件 153028、180784、162848）查看当值教练，或从 100440 回到对应学员。比较两名教练、改名、打开续约再返回，仍能继续编辑方案。安排两人开训并重新读取，取消解约保持原状，确认后两人都解除指导、只结算一次，基础训练计划草稿保留。

Review-01-1247 与 1245 的 `24a43019c8efbb9b` 包逐文件相同。TwoCoaches、MobaTraining、FpsTraining、MobaIdentity、FpsIdentity 在简英 720p 和 1080p 的 20 段均过。TwoCoachesCoachEdited、CoachRenewal、BothAssigned、Training 可分别核对改名、续约时机、两人开训和解约后名单。[984 次指针、640 图与日志清单](unity6-training-coach.sha256)。

2026-12-28　[Win64 试玩包](unity6-dec28-preview.md) · [实屏 SHA-256](unity6-training-native.sha256) · [界面记录 UI13](unity6-ui-restoration.md)

## 实际入口

经理首页点训练，或点选手的训练建议。UITraining 的基础训练页显示选手列表、当前计划、指导教练及周、月、年初始能力和变化。点击选手查看侧栏，支持能力和英雄池、挂牌、合同、解约及情绪。通过「添加训练计划」打开 UITrainingPlan，可并排查看两张卡，翻页、选计划、折叠栏目、滚动至教练和总结。确认前预览扣费、预计结业、指导人数及同教练受影响的队友。接回原版的经验和耐力色块、技能图标、指导条和训练倒计时。MOBA 可进入技巧克制说明。另保留计划对比、近期结果和队务邮箱三个入口。

未满潜力且有足够体力和经验才可开始。确认时按原有训练规则检查选手、方案和教练，成功后回到刚才的选手。停止须二次确认，不退还体力和经验，不发结业训练房加成。

## 取证

路径均相对本机 `Program/ESCUnity6/Builds/Session-20261226`。源图和测试产物随机器留存，索引按实际 PNG 字节计算。导出预制体的工具 `Migration/Validation/convert_club_panels.py` 先核对素材索引的原版 SHA-256 及图片依赖。

- 原版 `NativeUI/Test/{Chinese,English}Training{,1080}` 的隔离副本有 20 张专项截图。720p 与 1080p 均采集基础、选择、点击计划及教练。1080p 另取底部和进行中的计划。原版第一个选手与迁移测试档第二个选手不同，按控件和状态比对。
- 迁移版 `Review-28-1555/Standalone` 的独立存档进程新建成功，简中、英语各在 1280×720、1920×1080 重开。每组 9 张，含 TrainingBase、TrainingChoice、TrainingCoach、TrainingProgress、TrainingCounters 和建议、潜力相关四张。使用单独副本补足体力与经验，点击前记录两项余额。实点能力页、关开资料、年度下拉、计划翻页、取消、收展、教练、开训、保留、停止与克制说明，断言重复提交无二扣、取消无损耗和提前停止不退款。测试未将补足资源写入原槽。
- 同一输入清单 `27f958c4ef085592`。Main 的 Training、Tutorial 通过，含 FPS 引导、空名单、教练、比赛经验、训练结业、报告确认与重开。Visual 和 Release 的构建均通过。测试构建含专用入口及隔离档名，常规包没有该入口。
- 回看发现折叠按钮只有箭头能点，眉眼缺图层、体力条固定为红色、背景未切换、英文积分和状态标题截字、克制说明图片压行。逐项修正后重新截图，详见 [L035](unity6-localization-review.md)。

## 边界

计划对比和结果回看是额外页面。12 月 28 日时尚未开放的身份编辑及 FPS 计划卡，后续见[选手编辑](unity6-player-editor.md)。多人共用教练与悬停见下文。尚未逐一覆盖有两位在职教练时的全部方案组合。技巧研发、转会等页面另列，不能按本项通过。

## 12 月 31 日　报告、教练人数和取消训练

在经理首页打开训练，选中队员，在周、月或年报上指向能力名。MOBA 与 FPS 各有 5 个解释，分别从原版 UITrainingChangeItem 的 STRINGS.CONFIG.MOBA_ABILITY_DESC 和 FPS_ABILITY_DESC 核对。说明使用现有 UIHint，指针离开即收起，不改变选手、计划或余额。具体用词见 [L135](unity6-localization-review.md)。

选择计划和教练后，指导人数先加一，取消选择即恢复。原版总结列出受影响的人，当前版补上每位队友指导加成的当前值和开训后值。两者分别取 CoachBonus 和 BonusWithAdditionalTrainee，长名单按实际行高增加可滚动区域。停止流程使用原版 Title/dialog、模糊背景和两个按钮。保留训练不扣资源，确认停止仅针对点中的学员，已用经验和体力不退。

原版 UITrainingMemberItem.ShowItem 会把满潜力按钮设成不可交互，OnClickSetPlan 里仍留有两种提示。原版对照由隔离副本直接调用该处理函数。迁移版允许点开提示，明确区分尚无任务、可选突破、进行中和待领奖。只读告知，不能从此绕过训练条件，也不代选突破。

| 输入 | 实测 | 边界 |
| --- | --- | --- |
| 原版隔离副本 | TrainingHint31 与 TrainingModal31 各 8 组，MOBA 和 FPS 的中英文各 720p、1080p，共 224 图。先给一名选手安排训练，再为第二名选择同一教练，核对人数 1 → 2 → 保留 2 → 停止 1。 | 训练悬停和满潜力走原版处理函数。满潜力用构造条件，不能计为原版按钮实点成功。 |
| `15a13fd63eaad1c3` | Review-31-0206，MobaIdentity 与 FpsIdentity 各简英双档。8 段、464 次点击、352 图。包含五项能力的坐标命中、周月年切换、提示消失、编辑、开训和重读。 | 初版说明专项。后续新增独立训练入口并增大长英文边距。 |
| `2936cf92b24516e8` · `a03bc79` | Ledger 的 Training 编辑器专项通过。Review-31-0212 中 MOBA 简中 720p 和 FPS 英文 1080p 共 2 段、66 次点击、42 图。核对第三人加入后前两人的加成、取消选择、保留、停止一人、重读另两人及费用。 | 另在同进程内的独立主页面构造四种满潜力状态，用日结和测试胜场计数推进，未将构造名单写入存档。 |

[首批校验清单](unity6-training-choices.sha256) 相对本机 `Program/ESCUnity6/Builds/Session-20261226`，共 655 项。脚本通过游戏事件系统做坐标命中及派发，截图做文件、尺寸和关键画面抽查。本项不包含普通包交互、真实硬件或整季验证。

## 12 月 31 日　正在训练的计划及位置

基础训练中，指向正在进行的计划图标，查看计划名、项目、适用位置和年龄、两项消耗、天数及训练效果。复用 UITraining/TrainingBase/TrainingPlanPanel，和计划选择页共用一套字段。原版把第一行浮窗放到屏幕上沿外，原图还有未翻译的字段名，迁移版将卡片限制在窗口内，应用对应语言。指向位置可展开其他位置，FPS 会显示该位置的职责。图标和标签保留点击选手的操作，滚轮仍交给名单。

- 原版 `NativeUI/Test/{Chinese,English}[FpsLab]TrainingActive31[1080]` 共 8 组 136 图。隔离副本使用原版的计划回调和位置指针事件。对照 ActivePlan0、ActivePlan1、RoleHint、DetailClosed。原版选手与测试档不同，重点比对入口、字段和进度。
- `Review-31-0221/Standalone` 对应 `3beb707765ac2fde`，MobaTraining、FpsTraining 的简中、英文各 1280×720 和 1920×1080 共 8 段、264 次点击、192 图。ActivePlan0 和 ActivePlan2 核对首行和靠下行的边界、计划名、图标、项目、消耗、天数及能力数量。Role3 使用三位置样本，指针退出后收起。四类上限、三学员加成、重开和能力提示也同场通过。
- `18d9c5c` 进一步加亮后两张标签，调整渲染顺序，避免提示框盖住位置名。`Review-31-0224/Standalone` 对应 `bb401e771c17db43`，简中 FPS 720p 和英文 MOBA 1080p 共 2 段、66 次点击、48 图，增加标签与浮窗不相交断言。更早 `3ca0fa133dd7e7ef` 的测试将位置和能力提示混计，在首项失败，未计入成功记录。
- [详情校验清单](unity6-training-detail.sha256) 404 项，含同输入的生涯 PDraftMode 与 PResearch 编辑器记录。所有路径相对 `Program/ESCUnity6/Builds/Session-20261226`。不含计划全量组合、整季或硬件输入验收。

## 12 月 31 日　切换两位在职教练

原版 `UIStaffHead.ShowCoachEffect` 按在训人数显示教练的当前效果。选中后才将新学员计入预估。旧界面在未选中时就提前减了 0.06，导致人数与效果条不符。代码 `098a1a5` 将显示和实际训练共用的计算集中到 `CoachEffectForCount`。结算规则不变。

- `TwoCoaches` 编辑器用中国区 MOBA 经理档经城市杯 6 号两次获胜解锁第二个席位，招聘、签约、开训、发薪并重读。测试专用导出使用新建文件，不能覆盖已有样本。输入 `c4168f7b30d6a6fd`，本机 `CoachInputs/TwoCoaches.json` 的 SHA-256 为 `7514ea2b80d57cdc44857e46b463afea74e94b737c845469ce3cfcbef526d098`。测试档未提交。
- `Review-31-0233/Standalone`，输入 `bc5e874603b4b5e9`。简中、英语各 1280×720 和 1920×1080，TwoCoaches 从 Page1 翻至 Page6，核对图文，再翻回第一页。Compare、Second、First、BothAssigned 检查切换、退选、恢复、相关学员提示。确认后重读，两位学员均由第二位教练指导。
- 同输入 Training 编辑器及 MobaTraining、FpsTraining 各 4 段桌面复测通过。含双教练共 12 段、352 次指针点击、236 张图。[254 项校验清单](unity6-training-two-coaches.sha256)采用上文的本机证据根目录。双教练仅用上述 MOBA 样本，其他赛区和计划组合未穷举。02:29 普通包早于效果条修正。

## 12 月 31 日　训练侧栏与英雄池

从经理训练点首位选手，切到能力页，滚至底部。MOBA 点英雄池的更多，弹窗开启时禁止操作底层选手。确认后仍停在刚才的能力页，可回总览继续选计划。FPS 的原版 `UITeamMemberItem.ShowAbility` 明确设置 `_mapPoolGO.SetActive(false)`，保留雷达图和能力详情，地图研发另有入口。原版测试图名 MapPool 是对隐藏状态的记录。

- 原版隔离 `NativeUI/Test/{Chinese,English}[FpsLab]TrainingPoolB31[1080]` 调用能力切页、OpenHeroPool 和 Close，8 组 56 图。核对 Profile、HeroPool 或 MapPool、ProfileBack。测试档首位选手不同。
- 代码 `d9803b3`，`Review-31-0259/Standalone`，输入 `732bde33697b477c`。MobaTraining、FpsTraining 各简英双尺寸，8 段 296 次点击 212 图。由选手行进入能力页、英雄池、返回总览、选教练和开训，读取资料不扣费、不改变学员。并覆盖三人共用教练、下方计划悬停、停止与上限提示。[289 项校验清单](unity6-training-pool.sha256)采用上文的本机证据目录。
- UI13 的指定训练入口已完成对照和操作。对比页是迁移扩展，原版没有独立的训练报价窗。技巧研发、伤员治疗、转会和自然长期训练进度各自核算。
