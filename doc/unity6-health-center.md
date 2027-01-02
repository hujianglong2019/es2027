# 选手状态与康复中心

## 1 月 2 日　取消伤病对比赛能力的额外减半

`106a85c3` 取代此前 50% 的推定。原版 EMTeamMember.Fitness 在伤病时会返回最低档，但发行版 3483620 没有把 attributeFactor 用在上场数值。MobaCorePlayer.Init 和 InitChessMode 把 GetAblilityMoba 的结果乘位置修正。GetAblilityMoba 与 GetAblilityFps 都读取基础值及士气加成。训练的 TrainingData.Continue 单独读伤病的 trainingFactor。

在隔离发行副本对 MOBA 和 FPS 各 5 名首发逐人比对，精神和身体伤病分开施加，各取治疗中和未治疗，再与同一人的健康基线比五项能力。两项目各 100 个值相同。该对照核的是选手属性读取，不是 200 场对局。移植版新建对局移除多余乘数，存过的比赛仍按当时已写入的能力数组回放。训练损失、治疗费用、休息天数和士气照旧。球员资料、伤病通知及备战提示见 [L254](unity6-localization-review.md)。

[发行副本和 Editor 校验](unity6-jan02-injury-abilities.sha256)含两组独立发行进程、InjuryLineup 与 Treatment。BO1 发生身体伤病 8，仍可上场，训练变化按原系数计算。受控 BO3 次局换上已治疗的替补，士气不良仍会禁用技巧，换回与再换均不影响首局记录或重复收费。

## 1 月 2 日　系列赛终局的身体和心理消耗

`106483d9`。原 EMCompetitionMatch.cs 中 SimMatch 未决胜时直接返回，胜负确定后双方各调用一次 EMTeam.EndMatch。EMTeam.cs 1300–1312 只遍历最后的五名首发，EMTeamMember.EndMatch 再按比赛类型和体能条件计算消耗。发行版相同，EMTeam.EndMatch 读取 members 后循环到 5。修复 FPS 没有计入消耗、MOBA 给上过场又被换下的人重复计入的差异。出场奖金、士气及统计仍各自按原逻辑结算。

[专项](unity6-jan02-series-fitness.sha256)包含两项目、四段 Win64，476 次指针操作、278 图。核对 [FPS 决胜图](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1429/Standalone/Screens/FpsCupFinalMap-zh-1280x720.png)、[MOBA 次局轮换](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1429/Standalone/Screens/MobaBenchNextBenchProfile-en-1920x1080.png)。另有 FpsMatchMail、FpsCalendar、InjuryLineup 三项 Editor 检查。友谊和联赛验证结算时点、被换下者和连按，BO3 中途 1 比 1 重开不能透支下一局。MOBA 伤员为受控样本，不能代替自然受伤的赛季组合。

## 原版入口与取舍

在原版隔离副本打开康复中心，分别核对未建成和已建成的一级设施。两者默认都显示信息页。后者显式请求第二页后，`_tabList` 仍未激活。另在测试副本单独显示这块原版隐藏内容，留下 `InspectDormantList` 和点击选手后的 `Profile` 对照图。隐藏名单显示 WORD、STRINGS 等键名，不作为可直接操作的原版入口证据。

迁移版保留设施的原信息页，也保留原已接入的“选手状态”入口。状态页使用 UICenter 的主框、UIHealthCenter 的 TabList 表头和 Item、头像、治疗按钮与 UICenterSide 资料窗。优先列出伤员，健康队员仍可比较生理、心理与训练效率。查看资料时名单在左，右侧可切换能力页。选中伤员的恢复天数、治疗与返回留在底部。窗口保留裁切，英雄池仅供查看。选手编辑、合同与解约仍从人员管理进入。

## 12 月 29 日实测

- 17:27 输入 `16fd0b48ae562d81`，MOBA 和 FPS、简英各 1280×720 与 1920×1080，共 8 次独立启动、100 次指针操作、56 张图。独立球队在隔离内存里依次建设前置场所与康复中心，再给不同球员设置手腕受伤和心理伤病。打开第二名伤员资料，返回、申请、取消，最后从名单付款。MOBA 另经能力页、滚动和只读英雄池。
- 取消后余额不变。MOBA 扣 1,413，FPS 扣 2,485。回执只有一份，第二名变为已治疗且按钮禁用，第一名仍可治疗。金额取对应俱乐部和队员的实际报价。
- 17:24 输入 `fb4d322be9ba04c7` 的编辑器 Treatment 通过，覆盖两次实际伤病、设施与余额不足、取消和旧版存档重读。之后补入背景模糊、侧窗裁切及 Win64 能力页路径。桌面测试未走长名单翻页和自然受伤过程。
- [73 项证据](unity6-health-center.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`，不含档案。17:14 常规试玩包尚未包含本项。

## 12 月 31 日，伤病信与当事人的训练

从经理邮箱选“选手”或在必须确认时点继续。伤病信恢复原版信纸、右侧选手资料和底部操作区。资料关闭后，点发信人头像可重开。点“查看状态”不确认、不扣费。点“调整训练”确认本信并选择该队员，确认过的信也可重开训练。另保留只确认的按钮。以本队成员 ID 重新找人，历史离队者不提供其训练入口。

- 原版 `NativeUI/Test/{ChineseInjuryA31,EnglishFpsLabInjuryA31}{,1080}`，选手 3 受伤的受控样本。中文 MOBA 与英文 FPS 各两种尺寸，InjuryMail 同屏有资料，主按钮印出未翻译键，Training 默认跳到首人。两处修订见 L128。
- `951acde` 对应隔离 Win64 `Review-31-0022`，输入 `f47132c22bc29ff5`。简英 1280×720 和 1920×1080 均过 MobaHealth 与 FpsHealth，8 段、220 次指针、120 图。InjuryMail、InjuryReopen、InjuryList、InjuryTraining、InjuryRead、InjurySwitch 核对资料、查看、阻止跨日、训练定位、已确认重读、切换到设施信。受控双伤员样本中取消无扣费，确认一次扣 MOBA 1413 或 FPS 2485，另一个人仍可治。
- 初版 `Review-31-0018` 虽能跳训练，实屏发信人只有脸型。统一按头、发、胡须、眉、眼、眼镜绘制，保留自定义整图。相同修正覆盖选手发来的 FPS 研发信和合同到期信。本轮后两类只查代码，未复拍头像。切到设施信检查头像、侧窗和点击区域均不残留。
- 编辑器 PlayerTraining 先被旧球员编辑调用少传两个参数拦住。补传对手和离队可选参数后 `d67413489166cdc1` 通过，含分类、只读查看、确认及重开。该轮早于头像修订。历史离队、长名单、全部自然受伤和康复组合仍需复核。[162 项证据](unity6-injury-letters.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　十人名单与连续查看

沿用原康复中心的 TabList 行和两侧资料窗。保留设施初始页、伤者在前、健康成员只读的现有安排。在名单超过八人时显示当前页码，有两名以上伤者可在详情顶端直接查看前后伤员。切到相邻页会带动左侧名单，返回、报价、取消和支付都保留当前页。已治疗者仍能读资料，不可重复付款。连续切换与页码为迁移版扩展。

- 输入 `c11c87327cafb560`，编辑器 Treatment 通过。隔离包 `Review-31-0424` 在 MOBA、FPS 各从市场签满十人，走实际设施建设。仅测试内存把十人设为同类伤病，用来检查排序、翻页、选择和处理对象。非自然同时受伤，也未改正式存档。
- 简英 1280×720、1920×1080 八组。第一页八人，第二页两人，第一、最后一人各禁用对应方向。第九人回第八人并返回第一页，从第八人进第九人、再到第十人。取消后余额和治疗流水不变，重开只为第十人扣 416，前九人均未治疗。来回翻页后末人不可再付，上一人仍可治。
- 另在 720p 复测英文 MOBA 与简中 FPS 双伤员，含邮件、修改资料与治疗。总计 10 段、255 次指针、104 图。[119 项证据](unity6-health-roster.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。自然负荷、跨日康复组合和离队历史另测。
