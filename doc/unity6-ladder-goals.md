# 晚间天梯的目标、奖励与重进

## 1 月 2 日　晚间天梯的下一步

`8e3f77e6`。原版 UICareerLadderResult.OnResultEnd 之后由 EMCareerGame.Continue 决定是否再练。战果之前会直接回办公室。现在沿用原版 rest_effect、dialogue，在还可以继续时提示行动值、压力，再选“再来一局 / Play again”或“结束今天的训练 / End the day”。条件不足时走疲惫分支。保留旧版已经领过的存档，不为它们补扣一天。存档占用时可重试，不重复奖励。

[原版结算](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseLadderUIReceipt01B/Result.png) · [自动战果重新打开](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderResumeRestored-zh-1280x720.png) · [行动值](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderResumeStamina-zh-1280x720.png) · [压力](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderResumeStress-zh-1280x720.png) · [确认后日历](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderResumeReturned-zh-1280x720.png) · [次日事件](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderResumeMorning-zh-1280x720.png) · [本人操作后英文日历](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0618/Standalone/Screens/LadderPlayerReturned-en-1920x1080.png)。

- Review-02-0600，输入 `0873b8c66baf171e`，自动、重开、整队与本人 8 段，376 次指针、202 图。原版简英两种尺寸 36 图。[259 项校验](unity6-ladder-end-day.sha256)另含 PracticeSettlement、CareerLadder、CareerLive。后两项更新过查找规则，按实物核对相机图标、提示、取消操作和原版字幕。
- 早一轮换日抓图有淡入黑幕。`1f4311a4` 等日历淡入、核对日期和晨间事件。Review-02-0618，输入 `abfe670ac13fa86b`，简中 720p 与英文 1080p 的自动、重开、本人 6 段，224 次指针、134 图。[147 项校验](unity6-ladder-morning-transition.sha256)相对 Builds/Session-20261226。另有[普通版三次启动](unity6-jan02-preview.md)。

## 1 月 2 日　天梯保存失败与返回

`a02aa5e3`。自动对局保存、已保存后返回沿用原版生涯设置页的 BtnQuitToMain。未能落盘时使用原版商店对话框和办公室背景。控制方式失败可以重选，奖励失败可以退回结算。重试保留选择和战果。原版没有这个冲突分支，交互是迁移新增。

[238 项校验](unity6-ladder-save-dialog.sha256)。Review-02-0025 输入 `09c28ee15b3acac0`，自动、另进程读档、整队与本人共 4 段。此轮发现冲突页黑底。补上办公室背景和奖励占用测试后，Review-02-0028 输入 `0e6520a754c2f6b4`，LadderAuto 和 LadderResume 简英各 720p、1080p，8 段。合计 362 次指针，210 张图。

测试只占用隔离存档的写锁。保存指挥失败后重选，第二次失败后解除占用并重试。重新启动读取未领战果，领奖失败、退回、再次失败后重试。核对失败时未改存档，成功只发一次积分与奖励。手操两分支仅在前一输入跑过。没有逐一诱发选人和战斗中途写入失败。

## 1 月 1 日　自动选敌与原有对局

`ad5cfd2d`。原 EMMobaWarChessRoleAI.FindAttackTarget → RoleSkill.GetAttackableTargets → Manager.GetAttackRange:975。自动动作先筛敌人，再检查技能自身限制。三角形突刺不再打到受伤的自己或队友。眼下的关爱只允许友方，自动候选为空，回到普攻。手动仍可按技能选择友方和自己。新天梯规则 11、比赛规则 7，旧对局分别保留 0–10 和 0–6 的行为。

[天梯和第一章](unity6-ladder-targets.sha256)。Review-01-1459 `2617f3ebc6866881`，LadderTeam、LadderPlayer、LadderAuto 及另进程 LadderResume，简英双尺寸共 16 段、604 次指针、356 图。Editor 同输入 ChessTalents、CareerLadder、FinalPrep 通过。另对 32 个种子、两种技能及新旧规则的 128 组内存指令进行录制重放。旧规则突刺 11 组击中己方，新规则 32 组均击中敌人。

第一章完整路线另用 `5e3245317137d0f5`。Teams Route 完成训练、正式赛、败局后读档及 LG。11 次遭遇，第 655 步 12 比 9，奖金 500 使余额 20,100 变为 20,600，重读和回退通过。这是独立编辑器样本，与普通版桌面赛果分列。

## 1 月 1 日　战果长昵称、队员资料与跨进程领奖

`84d0f293`。按原版 `EMMobaWarChessUIResult` 的蓝红两列和 `MobaUIPlayerInfo.GameInit` 的昵称核对。原版这里没有独立的荣誉称号字段。检查对象包括角色名、英雄名、结局状态与队名，另保留本版的精神和压力行。使用原版战果资料入口和本版十人样本分别判断，未把三人样本算作十人实战。

- `Review-01-0426 · 8f593295e7cc8afa`。在晚间训练副本里使用登记上限的十位宽字符昵称、十字姓名与八位队名，保留原夹具。简中、英文各 720p 和 1080p，自动对战后另启进程领取、手操个人、手操整队共 16 段，604 次指针，356 张图。[378 项本机校验表](unity6-ladder-titles.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。
- 逐个检查左右五行的头像、英雄、职业、等级、经验、金币和全部摘要文本。进入队友与对手资料，查看英雄池、技巧和天赋，返回原战果。训练奖励滚到末行，检查存档里尚未领取的积分，读取后领取并返回。补证见[正式赛手操和快速遭遇](unity6-career-live.md)、[界面音输出与抽听](unity6-chapter-opening.md)。外部扬声器及全部音乐效果未做听感验收。

12 月 29 日以 4 月 14 日晚间训练室进入天梯。原版 UICareerLadder 创建奖励行，UICareerItemHint 按指针进入、离开显示和关闭。恢复后首次打开不再预选技能遮住头像。指到奖励显示说明，移开收起。这里只调整天梯，其他界面的提示保留原行为。

## 画面与操作

- 实屏发现中英标题都有文字却没有绘制字形。保留原字号并允许标题行容纳字高。底部返回、开始原先都画成 Enter，分别改用原 Esc 与 Enter 键帽。
- 简中和英文各跑 1280×720、1920×1080。每组从训练室进目标、查看奖励、选择英雄、开自动对局、查看参与者、到未领取积分回执，存档后退出。另起进程，核对原积分差、体力、英雄理解和领取状态。领取后验证不能再领，退出训练。
- 隔离 Win64 共 8 次启动、84 次点击、44 张画面，文字绘制检查未报空字形。编辑器 Practice 验证奖励悬停和移开，CareerLadder 验证英雄详情、保存限制、总览和继续对局。

[证据摘要](unity6-ladder-goals.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。Review-29-2321 是修复前例图。Review-29-2330 来自 `390e6aa288f0d91d`，CareerLadder 的输入为 `95c315c5ebd9e607`。仍需逐项对照原版的转场、长名、手动战斗与更多奖励档。UI26 保持局部。

## 12 月 31 日　天梯选人后的两句对白与指挥选择

`888ff11d`。选人保存成功后，在原版基地背景和 `Room/dialogue` 上逐字显示训练提示及本局遭遇。每字 0.05 秒，显示完才亮等待箭头。点按或键盘第一次补全，下一次翻页，读完两句才显示三个选项。已保存的遭遇重新进入时保留英雄与遭遇，直接恢复选择。指挥方式写入失败时不进战棋，可重试。取舍见[语言修订 L149](unity6-localization-review.md)。

- 原作依据为 `UICareerLadder.StartLadderBattle` 和 `UICareerDialogueCustomItem`。隔离原版选英雄后显示两句，记录等待输入、可补全和选项。采集器在等到箭头后调用原对白推进，用原按钮事件选择第一项。没有把这段记录当作旧版物理键盘实测。原版仍有旧 SDK 缺失的日志，按画面、语言、回调和采集完成标记核对。
- 新版 `Review-31-0909` 的 LadderTeam 和 LadderPlayer 都走十人团战，分别限制全队和只控本人。检查初战教学、首个手动回合、走位、攻击、待机、战果、双方资料、领取和返回。LadderAuto 接 LadderResume 核对跨进程待领和回到训练，防止重复入账。四条路线均在简中、英语各 1280×720 和 1920×1080 运行。
- 这批原版参照为局部战斗。只比较训练对白、选项、教学和指令，不拿它判断十人站位。正式比赛的手动与快速结算、长称号和人工听音另验。汇总见[战棋指令](unity6-chess-feedback.md)和[本机校验清单](unity6-ladder-commands.sha256)。
