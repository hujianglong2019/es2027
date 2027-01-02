# 生涯战棋表现与参战资料

## 1 月 2 日　嗜血奇术、基础穿透和升级加成

`db3669ce`。核对发行版 career_data 的技巧效果和 MobaCorePlayerChampionNew.GetBaseAbility、TakeTalentSkillEffect、SetAbilityScale。40401014 的触发对象仍是敌人，31 类效果加给施法者。自己生命恰好 50% 时攻击后给自己双防各加 25% 持续一回合，51% 时不加。40409015、40409505 为 30 类，基础双穿分别提高 10% 和 15%。30 名英雄基础穿透为零，六级 4 号英雄的升级穿透 0.06 不会因此再增加。

成长与升级奖励分开计算。三级物攻 58 + 4 × 2 先乘 1.1 再加 6 得 78.6，乘 1.15 得 81.9。旧顺序为 79.2 和 82.8。新比赛战棋规则 10、天梯 14，旧档按记录版本恢复已执行的指令，下一场再切换。[七项 Editor 复验](unity6-jan02-chess-release.sha256)涵盖天赋、战斗、棋盘表现、研发、天梯、备战和生涯实战。技能数值以断言核对，未把它计成普通包实屏。

## 1 月 2 日　乱嚎哭碰撞会同时削弱两项攻击

`237e3254`。天赋 25201 的源工程散装资源写过魔攻正加成。原入口使用 Windows 的 career_data，工程随附包和发行副本均为负数。核对发行包中 Talent_25201 两项 11 类临时效果，目标属性 1 和 2，战士评分各乘 −3。25202 同类效果作用在 3 和 4。实战和预览同时对齐，保留各效果独立命中。

[发行表摘录及三次 Editor 运行](unity6-jan02-chess-attacks.sha256)。战士评分 6 时，预览两项 −18 且不抽取随机数。斜向相邻施放耗精神 50，敌方行动从 60 降到 12，伤害、行动和两项属性总共四次抽取。第一轮仍双减 18，第二轮准备时恢复。另验直线两格不可选、25202 双防、战棋实战和原棋盘。此项未把天赋专项当作普通版中恰好遇到该对手的实测。

## 1 月 2 日　三人叠加护甲与反击

e8789201 扩展实战检查。种子 1701，5 号坦克用 30009 增防和限制位移，9 号战辅用 20009 及 401、40404015 叠加减防，23 号射手用 201 追击。按伤害、反击、效果到期逐段核护甲 21.2 → 24.2 → 26 → 10。只增加组合验证，原运行规则未改。

`7a26701fa1715b63` 经过经理解锁、英文低画质和简中常规画质，3 段 255 次输入、144 图。[普通](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1356/Standalone/Screens/ChessStackedDefense-zh-1280x720.png) · [低画质](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1356/Standalone/Screens/ChessStackedDefense-en-1920x1080.png) · [154 项校验](unity6-jan02-chess-armor.sha256)。仅覆盖上述配表和队伍。

## 1 月 2 日　行动交接和撤回

`3552a06e` 恢复约半秒的移动过程、交接提示和行动强调，移动与撤回时防止再次触发。先前低画质英文检查等到效果过期才取图，`3315bede` 只在专项取图时暂缓驱动，操作前恢复，仍验证两项修正和到期。

[检查清单](unity6-jan02-chess-handoff.sha256)含编辑器 ChessView、解锁、ChessFX / Low、LadderAuto、Resume、Team、Player 共 7 段 Player，411 次指针输入、245 图。[英文转移详情](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1304/Standalone/Screens/ChessTransferDetailSolo-en-1920x1080.png)、[组队移动](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1304/Standalone/Screens/LadderTeamMove-en-1920x1080.png)、[简中重开](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1304/Standalone/Screens/LadderResumeRestored-zh-1280x720.png)。不代表已逐项验证全部可用天赋。

## 1 月 2 日　护盾完全吸收的实际扣血数

`ffd1bd6d`。原版 MobaCorePlayerChampionNew 第 921–942 行和 EMMobaWarChessTower 第 84–85 行取 DamageInWarChess 返回的整数，包括全吸收时的 0。此前迁移版写出护盾吸收量后跳过了伤害数字。现在上方显示青色吸收量，另显示实际生命损失，物理黄、法术紫、防御塔白。没有改命中和扣盾规则。

[439 项校验](unity6-chess-blocked-hit.sha256)相对 Builds/Session-20261226。Review-02-0404 输入 `7eab4fa66b776cd0`。ChessFX 简英 720p、1080p 四组，ChessFXLow 简中 720p、英文 1080p 两组，共 648 次指针、426 张图，进程音量 0。ChessShieldBlock 使用技能 50007 两层护盾，实点普攻先破一层、第二层剩余，血量不变，吸收数与黄色 0 同时出现，检查飘字分离。该全吸收样本是物理伤害，其他伤害颜色沿用原分类。

## 1 月 2 日　行动后头像回落

`2eaa5679`。对照原 EMMobaWarChessRole.FinishAction 第 396–404 行和 ProgressItem.OnProgressReset 第 77–96 行。行动后头像在实际保留值处淡入 0.5 秒，并用 0.2 秒从左侧滑回，最多移动 10 像素。相邻头像空间小时缩短位移。连动、死亡、跳过和切盘清理未完成的表现。回合推进和回放计时保持独立。

[ChessFX 和 ChessFXLow](unity6-chess-gauge-reset.sha256) 输入 `ac5bd16e9fe4e8ed`。常规画质简中、英文各 720p 和 1080p，低画质简中 720p、英文 1080p。6 段共 636 次指针和 420 张图。ChessGaugeReset 对应 49001「倾斜刺痛」保留 20 点，逐帧检查起始位置、回落和后续衔接。

## 1 月 2 日　战棋视角与操作按钮

从玩家反馈的纯色面板抽取两种色值，按同名画面保留代表图，筛查 3,685 种画面。在 160×90 的缩图中，背景色与按钮色分别至少覆盖 2% 的有 0 与 5 张。四张塔行动图暴露了右侧自制按钮，另一张为早期选秀对比，后续已替换。这种筛查只能定位疑点，无法证明其余界面已复原。

参照原工程 PlayerCareer/Chess/change_view 与原版 Actor、Attack。旋转仍用原按钮。全盘、塔目标、概览、保存和退出移动沿用同一按钮框并去掉误导性的旋转图标。视角说明改在悬停时用技能浮窗展示，离开即收起。扩展操作不计作原版原有按钮。

[零点专项](unity6-chess-camera-controls.sha256) 7080e1ad，输入 d35d9f0134cad795。简中和英文各 720p、1080p，四段 ChessFX 共 416 次指针、276 张图。核对按钮框、悬停提示、旋转和恢复全盘，复看简中与英文提示换行。归档含 8 张原版参照和筛查清单，按 Session-20261226 核对。23:44 普通包尚未包含此变更。

## 1 月 1 日　紧邻棋子的剑形提示

[22:06 普通版](unity6-jun24-candidate.md)lg27a 和 lg97 中前排已选中，原 HeroHud/Item/Tip 的气泡却盖在后排脸上。89545360 复用拾取用的头像投影，未挡住人或血量时继续放在血条上方。挡住时移到血条侧边，指回本目标，剑或支援图标保持直立。两侧都拥挤时按遮挡面积选位置，不保证任意十人组合都能完全避开。保留原出现时长、指针穿透和命中规则。

[2250 Career](unity6-chess-target-tip.sha256) 输入 c4ce83ab40a7a737，ChessFX 简英 720p、1080p。ChessFrontTarget 看纵向重叠，ChessClearTarget 在另一角度看无遮挡原位。核对血量、后排头像、指向和点击。

## 1 月 1 日　多人行动和暴击飘字

[22:06 普通版](unity6-jun24-candidate.md)的 lg51 中 524 点暴击压到血量，lg67 中多人同时获得行动值时文字交叠。6891b61c 按实际血条边界和飘字上升路径留位，保留克制星、伤害、播放时序和已有镜头。同格错开起始时间，多人同帧时分开放置。

首次 2236 验证错误地假定 Quiet Song 仅有一个合法施放目标。改为点施放者并断言五人覆盖，未改技能规则。2239 Visual 输入 35a3e401ce3d7a5a，[四档 ChessFX](unity6-chess-floating-paths.sha256)简英 720p、1080p 共 416 次指针、268 图。核对 ChessTeamActionGain、ChessTechniqueHit、ChessTowerHit。22:06 版 lg27a、97 中另有贴近时的攻击提示遮挡，单独处理。

## 1 月 1 日　头像遮挡和出手镜头

对照 EMMobaWarChessRender 第 170–187 行，鼠标落在棋子上优先选该棋子，露出的格子仍可用于移动和撤销。实机首轮在 1920×1080 英文天梯队赛发现射手 (10,3) 被详情按钮盖住。调整行动镜头，先上移，再按遮挡情况后退。手调和全盘镜头不变。

b6123b02，输入 7f360bcb2f44530c。[2128 Career](unity6-chess-foreground.sha256) 覆盖 LadderTeam、LadderPlayer 交叉语言和尺寸，ChessFX 四档及 ChessFXLow 两档。共 10 段、852 次指针、528 张图，复查 LadderTeamAttack、前排攻击、误走保护和可走格。不以此推定其他技能组合均已验证。

## 1 月 1 日　战棋伤害和旧战局

原版 EMMobaWarChessRole.GetPlayerAbility 627、MobaCorePlayer.DamageInWarChess 1124–1169。普攻和主动技按场合取单杀或团战修正后的非负整数，再乘 0.003 算增幅，随后抵盾。预估使用相同顺序。新天梯规则 13、新比赛 9，旧 11／7 和 12／8 备战继续走各自规则。20001 迟缓碰撞、30005 物理盾检查临界伤害、读回和回放。

[七件证据](unity6-chess-hit-shield.sha256)中，ad3aa28a264650b3 的 ChessTalents、ChessBoard、CareerLadder、PreparedLG 通过。旧 LG 693492941 为 594 步、11 场，500 只入一次。496e876ef8c3a870 的 Route 从头开档到 LG 1071936507 为 655 步、11 场、12 比 9，胜后和退回均通过。

全新路线初跑在 CrazyPink 和 ACGame 的旧步数断言停止。对照后保留固定种子 1720500717 与 752298621，新路线断言分别从 535、647 更新为 510、635。CrazyPink 用两份备赛数据各套规则 8 和 9 交叉重放，旧数据均 535 步、11 场、16 比 3，新数据均 510 步、10 场、15 比 4。差异可追到训练赛第 13 次对 103，种子 1495493404 从 14 比 13 胜变为 11 比 15 负，每人经验从 8.857806 变为 3.543123，改变了升级及验证脚本分配点数的时机。两份都是 8 级、共 21 点，实投分别 15 和 21，团战分别 19 和 25。不要把步数差解释为仅改该场的伤害就直接少 25 步。

## 1 月 1 日　战棋待机返还行动值

`EMMobaWarChessRole.Wait` 355 及 GetPlayerAbility 对照。先取压力修正后的非负整数判断，再除以 5 得到待机返还值。正常进度保留小数。新天梯用规则 12、新比赛用规则 8，旧战局不换算。对比 8 组、每组 12 回合的记录和回放。

[新规则](unity6-chess-wait.sha256)与[旧战局](unity6-chess-wait-legacy.sha256)输入 `732dd6a769e11ae6`，Career Editor。ChessBoard、CareerLadder、Route 通过，新 LG 路线 11 次交锋、655 tick、12–9。PreparedLG 载入旧战局，保留 11 次交锋、594 tick，500 只入账一次。这是规则专项，未替代普通包桌面操作。

## 1 月 1 日　切换战棋镜头

`6da1fe01` 依据 EMMobaWarChessCameraControl.ChangeView 和 MobaWarChess.prefab 的四个取景位。切换按独立的方向序号循环，从自由拖动回到下一固定方向。滚轮后点切换恢复近景跟随，同时保留全图和开场自动取景。

1931 首跑英文 1080p 在离开技能目标时失败。原检查把精神和提示收起混为一条断言，不能从该次失败确认是哪项。现在退出当帧和提示收起后分别核对，按实际动画帧计时，仍检查箭头和头顶提示缩至零。1940 输入 `0f8a6afa1a5a179f`，ChessFX 简英 720p 和 1080p，4 段、396 次指针、264 图。查 ChessOverview、ChessQuarterTurn、ChessMovePath。[272 项校验](unity6-chess-presets.sha256)。

## 1 月 1 日　战果参战者的双队卡

从战果看双方十个参战者，点红队末位、蓝队首位核对选框和英雄池。[实机证据和仍待核对的范围](unity6-ui-secondary-pages.md)。

## 1 月 1 日　血条左侧的普攻技巧

`5e38d088`。对照 EMMobaWarChessHeroHud.Init:38–40、Sim/MobaWarChess.prefab 中的 skill/value，双方恢复 34×34 普攻技巧。换局按当前攻击更新，死亡或撤退时移除，避让范围含图标。图标不拦截棋盘点击，原战斗和回放规则保留。[ChessFX 隔离 Win64](unity6-chess-attack-hud.sha256) 输入 `66ae4fdaf273e7e7`，简英 720p、1080p，4 段、388 次指针、264 图。

## 1 月 1 日　爆发标记与实际倍率

`908c6f05`。原 EMMobaWarChessUISkillDetail:64–76、EMMobaWarChessUI:235–244 和 MobaCorePlayerChampionNew:807–815、946–963。二象性状（40402012）在比赛模拟中触发爆发。战棋仍用普攻公式，悬停现在说明两者区别，未添加倍率。用有物攻的英雄对照 101，装备与卸下时均为 57 × 5.5 取整 313。普通 901 为 57 × 4.8 取整 273。

[同包截图与日志清单](unity6-chess-burst-caption.sha256)，输入 `acde4db27eebdc7e`。Review-01-1549 运行简英 720p 和 1080p，1556 用同一 Win64 文件复跑英文 1080p，共 5 段、485 次指针、330 图。ChessBurstHint 可见效果名、两句说明和伤害公式，卸下后说明隐藏。ChessTowerHit 实际扣血 87.72，整数飘字 87。

1538 的英文断言仍查旧句。1542 按固定时间取塔弹飘字过早，退出时另有鼠标回调读取已销毁的舞台对象。保留两轮失败记录。现按首次命中和实际伤害核对文字未被裁剪、字形齐全且透明度至少一半，退出时忽略无效舞台和输入事件。

## 1 月 1 日　行动条受击反馈

`1c950473`。原 MobaCorePlayer.OnDamage → EMMobaWarChessProgressItem:46、136–143。群攻按实际受击目标分别点亮原 attack 红层，0.1 秒一段、往返 5 段，峰值不透明度 0.5。辅助、未中和完全被护盾挡住时不点亮。连续伤害重启反馈，阵亡保留一秒淡出，退出清除。红层不接收指针。

[Review-01-1509](unity6-chess-gauge-impact.sha256)，输入 `b3bf022d0f52de20`。ChessFX 简英双尺寸，ChessFXLow、FullEncounter 各两组。共 8 段、624 次指针、428 图，含 ChessGaugeDamage 的双目标、塔弹和阵亡清理。

## 1 月 1 日　团战入场显示优劣

`5916777b`。比对 EMMobaWarChessManager.cs:333–390、EMMobaWarChessUI.cs:131–150、CfgChampionDistribution.cs:65–71 和 MobaWarChess.prefab 的 Advantage。开场采用真实部署的七档强弱，按原阈值和人数修正。只在完整团战显示，停留两秒再淡出两秒。沿用原图集 bg_jianbian2、字号 40、636.8 × 74.05 和位置 350.71。战斗模拟及快速结算不加等待。

Review-01-1422 的 ChessFX 四种简英和尺寸组合均通过，ChessOpeningDisadvantage、ChessTechniqueHint 可对照大劣与均势，含关闭和随后不挡操作的检查。输入 `e76a7bc00a753e0c`，与标题、状态共用[校验清单](unity6-status-and-opening.sha256)。

## 1 月 1 日　移动受限、卡片遮挡与攻击前技巧

- `80cc7c6d`。原 EMMobaWarChessUI.cs:263–272、296–299 在人物被限制移动时点亮 Lock/bg_Red 和 icon_lock3。陈然关系 5 的危情断路（30006）及罗涵关系 1 的集中的断路（30009）各限一回合。悬停查时长，仍可攻击和切换天赋。下一回合 17 格移动、撤销恢复，已走完不误报锁定。
- `96d07744`。Review-01-1333 简中 720p 自盾和 1340 英文 720p 第 25 图后 40001 范围预览被滑入卡片拦截。保留原断言，补真实指针命中，整卡 BtnDetail 到位才接收鼠标，离场先停用。Review-01-1348，`8cba6417208a82eb`，ChessFX 简英 720p、1080p 及 ChessFXLow 英文 720p、简中 1080p 全过。共 522 次指针、372 图。[移动与命中清单](unity6-chess-movement-locks.sha256)。
- `c9825a51`。按 EMMobaWarChessUISkillDetail:60–76 和实际伤害路径说明五种攻击前技巧。普攻悬停及战场总览可看目标生命不高于 50%、行动不高于 60、爆发、近身和远程五个触发条件。原表瞬时物攻和魔攻 +25% 不留状态，结算仍取基础攻击，提示如实说明。Review-01-1358，`a3279832000e7dd4`，ChessFX 四段通过，380 次指针、252 图，见 ChessPreAttackHint 和[清单](unity6-chess-pre-attack.sha256)。

## 1 月 1 日　十人行动条和前后排选取

普通包 12:43 的 LG 手动决胜局发现三处操作问题。Desktop-01-1243/screens 下 lg81-ready8 同侧英雄挤在一起，lg104-basic 的普攻文字遮挡目标，lg105-t18 指到前排头像上沿却取到后排，lg106-finish 再点下方才打中。原 EMMobaWarChessRender:174 优先判断英雄碰撞体。

`a8a26f50` 只调整呈现和指针判定。按真实行动条顺序让出头像间距，保留数值。提示靠左，选中技能即收起。点选与悬停优先可见头像，移动按地格。新建手动战要等操作栏渲染后再实点。Review-01-1316 原用例同帧点移动落在棋盘，补等一帧并保留射线和攻击检查。

Review-01-1318，`2f381ba1a1dc725b`。ChessFX 简英 720p 和 1080p，加 ChessFXLow 英文 720p、简中 1080p，6 段通过。ChessFrontTarget 检查从 (2,2) 到 (4,2)，点 (5,3) 头像上缘攻击。ChessCrowdedGauges、ChessHintAttack、ChessHintTalent 复查拥挤和遮挡。[390 次指针、360 图](unity6-chess-front-target.sha256)。

## 自动回合查看资料与头顶血量（2027 年 1 月 1 日）

原 `EMMobaWarChessUI.ShowOperate` 第 173–193 行通过 CurrentPlayerDetail 和 UIPause 提供当前角色资料。普通自动回合可点当前卡片或英雄资料键暂停查阅，退出后继续原回合。为给 0.5 秒的卡片滑入动画留出可点时间，自动出手等待从 0.35 调至 1 秒。快速结算和录像不变。另按画面投影错开相邻棋子的血量、数值与状态图标，兼顾缩放和旋转，规则、消耗和行动顺序保持不变。

12:14 普通包 LG 对局暴露出显示重叠。Review-01-1230 只命中小图标，补回整卡命中区。1233 在卡片滑入时悬停，随后卡片移动令预览消失。改为动画稳定后再悬停，保留命中和天赋范围检查。提交 `003b80f0`，Review-01-1239，Teams 输入 `f50b61ac57cbb949`，ChessFX 简英各 720p、1080p 及简中 720p 低画质，共 5 段、295 次指针、290 图，核过 ChessAutoActor、ChessAutoProfile、ChessOverview、ChessQuarterTurn。[301 项校验](unity6-chess-actor.sha256)，相对 `Program/ESCUnity6/Builds/Session-20261226`，含原问题桌面两图。

## 2027 年 1 月 1 日 塔弹决胜后再显示结算

`bb5d9e98`。参照 EMMobaWarChessManager.DelayToEnd，致死弹在命中并显示伤害后等待 1.5 秒。此前 Review-01-1152 在最后一击的切换帧出现空字，弹道刚结束就会被结算遮盖。保留原文字检查，验证命中伤害 87、飘字、等待中按 Esc 不能跳过、同一胜负只结算一次。

Review-01-1202 的 Visual Win64 输入 `78dd86e185d1f730`。ChessFX 简英两档尺寸加简中 720p 低画质共 5 段，275 次指针、280 图。[289 项校验](unity6-chess-last-hit.sha256)，路径相对 `Program/ESCUnity6/Builds/Session-20261226`。

## 2027 年 1 月 1 日 群体天赋的选点和作用范围

`d89175d9`。原版 EMMobaWarChessManager.ShowSkill、地图 ShowSkillRange 和角色点击按施法距离选主目标，LaunchSkill 再对全体生效。50004、55301、29003 的手动选点、提示和预览现在遵循该区分，附带的指定技巧仅影响主目标。保留原 AI 全体候选和历史指令的可回放性，不增加存档字段。

隔离输入 `4dabdd33593a06f4`，ChessTalents 通过。`Review-01-1152` 使用受控战棋阵容，1742 远处队友不能作主目标，点自己仍使远处队友获益。1729 在射程外不能用 29003，走近后配合 40401011 施放。ChessFX 简中、英文各 720p、1080p，另加简中 720p 低画质和天梯英文开局、简中重启。7 段、314 次指针、300 图，[312 项摘要](unity6-chess-skill-reach.sha256)相对 Builds/Session-20261226。首次自动实点在新棋盘第一帧命中视口，等待一帧后重新跑全段，仍检查实际命中对象。塔弹尾帧有一条独立的行动栏空字提示，另查。

## 1 月 1 日　转移标记与蓝塔决胜（d362037b）

原版隔离副本在 5 月 26 日手动战棋关闭教学后，用 LaunchSkill 对场上同队目标分别施放 40404012 和 40404013。英文 1280×720、简中 1920×1080 每次向双方各登记一项持续一回合的 ChangeTargetAbilityValue_InBattle。单杀标记 −3 / +3，双方单杀仍为 6。团战标记 −2 / +2，双方团战仍为 4。与 GetBuffPlayerAbility 只读百分比修正相符。此次明确指定了技能和对象，没有验证自然抽取、装备概率或触发率。

Unity 6 读取配置中的 transferAbility，分别给双方显示原版 buff_qita 图标，负值红框、正值绿框。双方各自在下一次行动开始时移除自己的标记。计算英雄物攻和魔攻时排除同编号的选手标记。攻击后效果的悬停卡片也显示附加条件和说明。详见[简英修订 L184](unity6-localization-review.md)。

[260 项校验](unity6-chess-transfer.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。包括原版两段 34 图、探针及输出摘要、隔离版构建和实机证据。Visual 输入 7cd6ee6c16d060ef，ChessFX 双语 × 两档分辨率，4 段 192 次指针操作、212 图。指定阵容后通过攻击按钮点队友，核对双方效果、施放前后六项英雄数值、右键原版资料和各自下一行动的到期行为。蓝塔另用 30 生命进攻者，命中前保留血条并拦截 Esc，命中后显示死亡和蓝方胜利，返回与重开不重演。保留红塔非致死对照。Ledger 4c30730672114c77 的 ChessTalents 检查另过，三份相关模拟源码逐字节一致。

前次 10:16 的指针早于布局，10:18 发现技能提示遗漏，10:20 的检查访问了错误的面板。这三轮不计通过。输入均为隔离测试，普通版桌面重启和更多技能与护盾组合另验。

## 1 月 1 日　塔弹命中、血条和塔影（de404257）

对照 EMMobaWarChessTowerRender.Show / FireAndWait、EMMobaWarChessTower.Tick。塔身两秒上升、两秒下降，阴影同步由 0.75 缩至 0.70 再复原。弹体从当时的塔顶脱离，原地蓄力 0.5 秒后飞行 0.5 秒。保留模拟的行动步长与存档结果，画面在命中前保持同一个目标和血量，落地才显示血量、飘字和下一次行动或战果。替代下文旧版缩短塔弹动画的做法。其他行动不受影响。

[Win64 记录](unity6-tower-flight.sha256)对应 Visual 输入 8385d9f345d42de9。ChessFX 简英双尺寸，四段、160 次指针操作、180 张图。检查防御塔阴影、发射点、飞行、命中帧、飞行中返回和重开不重复攻击。可看 ChessTower、ChessTowerFlight、ChessTowerHit。实测红塔射击，初始 500/500，飞行中仍为 500/500，落地后显示 413/500。这组未单独构造蓝塔致死或普通版重启。

## 1 月 1 日　双方各一名队员时查看资料

`b4995605`。原版 `UICareerChampion` 在同队仅一人时左右翻人无效，Q 切到对方。原版 `UICareerTeamMember` 依本队人数隐藏翻人按钮。用隔离版实际战棋对局里的两名选手，给原版选手页各传一名，观察我方、对手、天赋和返回，双方翻人按钮都隐藏，返回解除暂停。这里控制了名单，未认作原版自然单挑。

Win64-Test 建立单挑和塔的战斗，查看英雄资料，检查简中及英文长昵称、左右不跨队、Q 查看对手、空格切基础属性、鼠标切回、返回后位置和回合保持。结合[十人天梯](unity6-chess-shortcuts.sha256)的 T、英雄池、比赛天赋、逐层返回和此前的选中标记复核。触发快捷键时使用游戏实际按键处理函数，未模拟硬件键盘。

[430 项校验](unity6-chess-duel.sha256)。证据根 `Program/ESCUnity6/Builds/Session-20261226`。原版 `NativeUI/Test/{Chinese,English}Duel01[1080]` 4 组 60 图含进场过程。Win64 简中、英文，1280×720、1920×1080，普通和低画质各跑 ChessFX 对应档位。0323 首图比资料页早一帧，未用作通过依据。0329 输入 `ed56db65f907c78c`，8 段共 320 次指针操作、352 图。四类 ChessSolo 截图各 8 张，已额外按资料页或棋盘底色复核。带前缀的文件是同轮另一画质。

## 1 月 1 日　鼠标指向棋子时的四枚箭头

原版 `EMMobaWarChessRoleRender.MouseEnter/MouseExit` 驱动棋子下的 Select，另有头顶的敌我提示。`MobaWarChess.prefab` 中有多个同名对象，按角色的序列化引用提取四块平面、WarChessTarget 材质、bg_sanjiao 纹理。未加载旧脚本和碰撞体。Attack 图形渲染器在实测时关闭，不额外叠加。转入原场景时补回地格中心到表面的半格高度差，直接目标用原版箭头，保留其他范围受影响者的辅助色块。缩放在 0 与 0.1 之间，进出各 0.1 秒。初版的亮黄格和过高位置已修正。

- 原版隔离副本 `NativeUI/Test/{Chinese,English}Aim01[1080]` 各有 Ready、Select、Exit。英文两档从可选技能取得合法目标。简中两档首回合没有现成的合法目标，调用原版 ShowCanAttack 后走原鼠标进入、移出，只作表现对照，不计技能判定。四组记录均为 0.1 → 0，Attack 渲染器关闭。
- Win64 `3308ce05c89103ee` 的 `Review-01-0232/Standalone`、`Review-01-0233/Standalone` 以 ChessFX 和 ChessFXLow 各跑简中、英文 1280×720 和 1920×1080，共 8 段、296 次指针、320 图。复核单体与范围、箭头贴地和移出清除、无多余点击层、悬停未扣精神或触发命中。原生动画使用原技能 UI，迁移版操作检查使用隔离战局，非同种子逐帧对比。
- 转换器核对索引和 104 份输出文件。同一最终输入 ChessView 通过。早期输入 `229fbe61eb6c1fe6` 的 ChessView、ChessTalents 编辑器通过，Player 测试脚本当时有重名变量，未计为 Win64 通过。见 [401 项校验表](unity6-chess-targets.sha256)，根目录 `Program/ESCUnity6/Builds/Session-20261226/`，其中原版 56 图、Win64 320 图。

## 2027 年 1 月 1 日　Esc 与战果、参战资料

原版 `EMMobaWarChessUIResult.Update` 在 Esc 时调用返回。迁移版先处理教学和当前覆盖层。撤退动画中已产生胜负、但返回按钮尚未可用时，Esc 不结算。战果显示后按 Esc 与点击返回走相同按钮，只播一次确认音，回到地图或天梯回执。离开战棋后不拦下一次返回。

- 隔离 Win64 输入 `59dc29bcd6f9c0bf`，Review-01-0022。LadderTeam、LadderPlayer 和 ChessFX 覆盖简中及英文 1280×720、1920×1080，12 段，596 次指针、408 张截图。ChessView、ChessCombat、CareerLadder 同输入通过。[本机 428 项校验值](unity6-chess-shortcuts.sha256)。
- LadderTeam 从十人战果打开参战详情，验证末位与首位双向切换、Q 换队、Space 切换基础与战斗属性或天赋与英雄池、T 切换玩家和英雄。按 Esc 从英雄详情逐层返回直到领取，验证重新读取不重复发放。LadderPlayer 保留点击路径。键盘分支调用与按键相同的处理函数，Esc 走外层 HandleEscape。未向桌面注入物理按键。
- 画面示例见 `Standalone/Screens/LadderTeamAllyBase-zh-1280x720.png`、`LadderTeamOpponentTalents-zh-1280x720.png`、`LadderTeamOpponentReturn-en-1920x1080.png`、`ChessRetreat-en-1280x720.png`。ChessFX 单独覆盖撤退时提前返回、战果出现后离开和关闭后再按 Esc。音效核对触发次数，人工听感未验。
- 同时复核原版 `UICareerChampionScroll.OnHeroPointExit` 与 `UICareerHeroPool.ChampionDetailCheck`。移出卡片会清空悬停序号，空白处无需全局右键入口。正式比赛按 `UICareerHeroAndSkillItem.OpenHeroPool` 保留限制。

2026-12-29，`7d4a467`，输入 `cb83a2d7934cdf4d`。对应 A07、A08、A17、UI27、L051。[13:16 试玩版](unity6-dec29-preview.md) · [本机校验索引](unity6-chess-feedback.sha256)。

## 操作

- 移动沿实际寻路经过的格子播放。撤销立即回原位，血条和右键选人跟随头像。相邻的树木不再挡住可点头像。队名移到行动条下方，危险区说明出现时让位。选目标提示与待机、撤销分开。
- 点“参战详情”查看我方第一位英雄。点当前人物图标看正在行动的英雄。右键看光标指向的人物。三种入口打开 `UICareerChampion` 战斗页，支持基础属性、换队、查看选手、返回。原来的双列对照单列为“战场总览”，仍可查战斗效果、等级、金币和撤离要求。
- 区分无法加载战斗数据与暂不支持的规则。停止后保留返回生涯及赛前存档，关闭暂停和倍速。结算保存失败仍能重试，错误不记作胜场。

## 来源及取舍

`Migration/Validation/convert_career_chess_feedback.py` 接收原工程 Assets 目录。先按 `ArtAssetIndex.csv` 比对来源和 meta。仅提取 `Resources/Sim/MobaWarChess.prefab` 中 Hit、MagicChargeBlue、Die_Blue、Die_Red、BulletBlue、BulletRed 和材质纹理依赖，移除旧脚本。另取克制图标与原运行时确认的七条短音效。加 `--write` 生成，不加时逐文件核对 61 项。

原版 `EMMobaWarChessRoleRender.PlayAttack` 向目标前进半格再返回。塔弹按 `FireAndWait` 的蓄力与飞行比例播放。为了跟上每 0.35 秒一次的自动行动，在展示层缩短动画，保留原有指令、存档、随机序列和行动时钟。快进、换局、隐藏后重开不补播上一条命中。范围技能逐个记下真实受击者、属性类型和吸收量，沿用原版护盾相等时的特殊分支。

`EMMobaWarChessPopText` 的世界偏移 2、上浮 60、淡入淡出 1 秒、同格间隔 0.35 秒。普通命中与技能伤害沿用黄、紫，塔伤白色。克制时显示原图标。塔伤为 87.72 的实测例飘字显示 87，底部保留小数。当前为 Unity UI 字体，尚未逐项对齐所有被动、持续增减益和原版镜头节奏。

## 本机复核

- 由同一输入运行 CareerLive、ChessView、ChessCombat、ChessBoard、ChessTalents、PracticeFull、PracticeStart，均通过。覆盖原训练赛准备、地图第 50 步遭遇、战棋再回地图、首发和替补结算、护盾、队伍切换和错误提示。五职责 Duties 另在此前 `d01615d7f4b16e79` 通过。
- 隔离包 `Review-29-1316` 的 `ChessFX`，中英文各 1280×720、1920×1080，4 次启动、60 次指针操作、48 图。实点移动、右键、战斗与基础页、换队、撤销、施放、暂停返回。另跑自动命中、阵亡、塔弹与快进，核对 6 组材质和 7 条音效。4 份运行日志都记录了音源已播放。未录制系统声音，尚未评价实际听感。
- 抽查 720p 英文当前英雄、中文我方首位。此前 `Review-29-1312` 抽查了蓄力和塔伤，`Review-29-1306` 对照修正遮挡和按钮位置。全套截图未逐张做像素比对。
- 索引相对 `Program/ESCUnity6/Builds/Session-20261226`。其中 Teams 的 ListedTransferFilters 属于 12:22 转会版，详见[转会记录](unity6-transfer-screens.md)。常规包未使用玩家存档启动。仍需全量及同版最终桌面验收。

## 12 月 30 日　棋子头顶状态

- 对照原版 `EMMobaWarChessHeroHud.OnBuffChanged` 和 `UICareerChampionBattleBuff`，从 `Sim/MobaWarChess` 还原四槽状态条。前四个生效的战斗状态按顺序出现，保留增益和减益边框。护盾、双抗、限制行动及重置行动按原图标对应，完整列表可在参战详情查看。击败搭档后连携加成及图标一起撤下，不改变存档。
- `55b1ffd`，源指纹 `c6ad76722e56ce48`。相同输入隔离通过 ChessTalents、ChessCombat、ChessBoard、Duties、ChessView。Win64 ChessFX 简英各 720p 和 1080p 通过，68 次点击、64 张截图。第一轮发现血量与状态行相交，改按文本上沿留空，并检查护盾生效、到期撤下、图标分隔和鼠标穿透。抽看英文 720p 护盾画面。转换器核对 63 个文件一致。
- [本轮 76 项证据索引](unity6-chess-effects30.sha256)相对同一 Session 目录。没有把声音播放状态当作扬声器听感验收。尚需检查左右信息窗及技能提示窗。

## 12 月 30 日　行动者、悬停资料、技能和视角

`74c777d`，指纹 `dd9adb24c89f11a3`。对应 [112 项摘要](unity6-chess-cards30.sha256)，其中原版 4 份运行记录及 20 张图、Unity 6 四组运行记录及 76 张图、两份源码清单和 6 份构建及编辑器记录。路径相对 `Builds/Session-20261226`，本地存放。

- 从 `MobaWarChess/Canvas/WarChessUI` 还原 Player、DetailWindow、SkillWindow、BtnChangeView 和 BtnEscape。转换时同一原件包含两种 UnityEngine.UI 组件引用，两张卡各校验 25 个文字节点。左下行动者与右下悬停对象分别显示头像、英雄、熟练度、生命、精神、压力和六项属性。指针移开后保留三秒。左下详情图标、原有右键及参战入口保留，卡面其余区域不截走落点。
- 取原版相机的初始方位，选目标时兼顾双方棋子与合法格。手动缩放、右键旋转和全盘仍可用。远端地块合并为一个网格，不改变寻路。翻转四次后回原投影，移动、撤销、护盾、击杀和防御塔仍过。
- 英文原版 EnglishChessB 和 B1080 取首场可操作遭遇，简中 ChineseChessD 和 D1080 使用相同参赛人员切换成手动显示，均在独立副本跳过首场教程。简中前两轮遇到自动结算的黑图或没有战斗截图，未计入。手动参考仅用于界面，不判定触发条件。抽查 720p 英文左右卡和中文攻击提示。旧版压力次序、翻译和英文字段相撞见 L090。
- 隔离 Win64 Review-30-0328 的 ChessFX 在中英文 720p 及 1080p 共 84 次点击。抽查英文攻击与天赋图，确认实际显示效果和数值。同源 ChessView、ChessTalents、ChessBoard、ChessCombat、Duties 通过。普通存档、全部战况、整盘光照与原版逐帧一致性未验。

## 12 月 30 日　首战教学和行动标记

- `4316b9b` 还原 UICareerTutorialBattle 的 3 页和 4 张图。按回车或点确认逐页阅读，在教学时冻结时钟。正常手动战斗首次出现，可点左上教学重看。完成状态随下一个生涯存档写入，早期存档默认为未看。自动结算和赛后回看不弹出。支持鼠标实测，回车和小键盘回车接入但尚未实际按键验证。
- `Review-30-0331` 输入 `29d721d832550e45`，ChessFX 简英两档尺寸 4 组，共 100 次指针操作、88 张截图。另过 ChessView、PracticeStart、PMixed。更新测试以悬停核对原版视角图标，恢复旧档后先看教学。CareerLadder 最终通过的 `2f958eafd381bc35` 与上述清单只差编辑器测试文件。实测中断、重进、暂停、完成、手动保存、续读不重复、恢复旧档后再遇、全队指挥、判负和结算。首轮失败没有计入通过数。
- 对照原版在 NativeUI/Test 下的 ChineseGuideA 与 EnglishGuideA，各有 720p 和后缀 1080 两组。取原版教程三页及返回图，简中使用手动遭遇测试条件。抽看中文攻击页对照，移动和撤销配图保留。发现原版模糊背景，后续接回公共弹窗模糊。简英内容修订见 L091。
- `Review-30-0337` 输入 `ca5df12be1d23d13`。接回红蓝棋子底框、圆框、脚下阴影及原版 tip.FBX，使用场景共享着色器为指示器着色。确认棋子随运动和出招移动，指示器只属于行动者。英文 720p、中文 1080p 共 50 次指针操作、44 张截图，ChessView、CareerLadder 同源通过。此后 `ae6467c` 再加血量描边、教学背景模糊，另用 03:40 包验证。本轮不据此宣称与原版光照、投影、伤害提示或技能表现逐项一致。
- [171 项校验索引](unity6-chess-lessons.sha256)相对同一 Session 目录，含四组原版对照、教学与行动标记的独立批次，原版副本与 Unity 6 的存档不互用。

## 12 月 30 日　普攻基础伤害和空天赋槽

- 发行版隔离副本的 `GetCfgTalent(901)` 返回总攻击 × 4.8。旧工程 `TS_Common_901.asset` 使用 × 5。按实际发行版对齐 901，不改其余六档技能系数。原版英文实屏的示例为 (5 + 45) × 4.8 = 240。
- 代码 `ccf7a2c`。战棋的普攻悬停与参战资料页取当前攻击分量、星级系数和伤害类型，向下取整显示基础值。战斗继续以浮点值计算命中、防御、克制、护盾等。悬停不触发攻击前被动，不推进随机数。赛前仍只读已装配的参赛信息，不创建棋盘。
- 按 `EMMobaWarChessUI.SetTalentButton` 恢复原槽位的“无”与 “None”。未装备时禁用，清掉图标、技能名和精神值。无消耗技能不再写 0。开局连看有技能与空天赋角色，取证等左侧资料卡滑入完成。
- `Review-30-0357` 输入 `16b415a73bf0d742`。中英文各 720p 和 1080p，4 组 100 次操作、96 张图。检查 901 的 (0 + 48) × 4.8 显示 230、空槽和悬停、护盾及消退。双边手动为受控用例，红方行动者显示对方回合。另有战棋、天梯、训练赛等 8 项专项通过。[114 项本机记录](unity6-chess-power.sha256)相对同一 Session 目录。03:40 包不含本节改动。

## 12 月 31 日，主动天赋与已学技巧

`5b65a23` 并入 `50843d8`。主动天赋触发已学技巧，区分敌人和友军，处理自动出招、范围技能主目标和击杀后的重置。恢复选人时的目标标记、技巧触发条件及行动值反馈。旧对局沿用原规则。

输入 `5a3f233e3dbb7985`，ProbeQA 的 ChessTalents、ChessCombat、ChessView、CareerLadder、PracticeFull 均通过。同源 `Review-31-0027/Standalone/Screens/Chess*` 在简英 720p 和 1080p 通过 ChessFX，4 段、108 次指针、112 图。核对 TechniqueHint、TechniqueAim、TechniqueHit 和 ShieldAim，含敌方、友方与切换。测试用实际结算和受控配置，未穷举全部英雄组合及长战局。见 [125 项清单](unity6-chess-techniques.sha256)，以 `Program/ESCUnity6/Builds/Session-20261226` 为根。

## 12 月 31 日　战果卡片、入场和回看成员

代码 `372f6f4`。从 `Assets/Resources/Sim/MobaWarChess.prefab` 的 Canvas_Top/BattleResult 重新提取两队原生模板，保留 battle_result.prefab.meta。转换器校验原文件与素材索引，校验时共 90 个文件。移除原控制器已注释停用的 Notice。沿用原版红蓝不同边框、位置标、选手头像、英雄图标、等级、经验和局内金币。无登记信息的对手和天梯匿名选手用剪影。阵亡置灰，撤退只标存活的进攻方。按原版两侧 ±700、0.2 秒、同列间隔 0.1 秒滑入，卡片高 141、行距 15。

保留迁移扩展。标明胜方，点击卡片可查看成员，关闭后不重新播放入场。双方显示血量或阵亡、精神与压力前后值。原版只单列蓝方精神及压力变化。局内收益与天梯积分分开确认。

- 本机根目录 `Program/ESCUnity6/Builds/Session-20261226`。[121 项校验清单](unity6-chess-result-cards.sha256)含原版 `NativeUI/Test/{Chinese,English}ResultC31[1080]` 的 4 组 60 图。原工程隔离副本在真实三人遭遇时将快速结算开关置为真，走 StartBattle。ScoreOpening、ScoreEntering、ScoreFinal 的偏移记录从左右滑入到 0，AfterResult 返回比赛。辅助脚本直接控制原版入口，未修改原工程。较早 B 组手动转快速结算出现回调异常，未计入。
- `Review-31-0259/Standalone` 输入 `732bde33697b477c`，原版与迁移版均采简中、英文各 1280×720、1920×1080。迁移版 LadderAuto 在隔离检查中从真实匹配规则选出十人种子，恢复全局随机状态，不改比赛数值。4 段、72 次点击、44 张图。Entering、Battle、Member、BattleBack、Opponent、Receipt 查双向顺序、停靠、每行图文、末位可点、切回与积分。原版三人遭遇和新版满员天梯使用同款卡片，阵容和场景背景有差异。
- 同输入 Main 的 CareerLive、ChessView、CareerLadder 通过。覆盖真实遭遇停靠后点击、红方详情、撤退压力、读档重试及最后一人离场。最初编辑器在入场中点到背景，改为等候实际停靠。早期 `5dc5ab4684bb8dbc` 在名单外参战者上查找失败，已修复回退并重新验证。此处未验所有角色与全赛季。

## 12 月 31 日　战果提示和观众声

原版 EMMobaWarChessUIResult.Show 在战果出现时触发一次战斗结束界面音效，再按蓝方胜负播放欢呼或倒彩。迁移 `2929fa6` 从原工程 Assets/Assets/Sound/Career 提取 UI_战斗结束界面、UI_战斗胜利欢呼和 UI_战斗失败倒彩三个短音效。沿用原音效音量，复盘或重绘同一战果时不重复触发，离开战棋时停止。战斗行动的独立音源在快速结算时仍保持静默。

- 转换器核对源文件与 meta，10 个音效和其余资源共 96 文件一致。03:00 普通包早于本提交。
- Visual 输入 `859954279631012b`，ChessView 及 `Review-31-0310/Standalone` ChessFX 简英 1280×720、1920×1080 四组均过，共 108 次点击、112 张图。验证资源时长、音源播放、匹配实际获胜方、音量、重绘时采样位置和关闭停止。四组共用同一场固定遭遇，未分别听验胜负两条，也未人工验收响度。[120 项校验清单](unity6-chess-result-sound.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　天梯英雄池和逐层返回

从天梯暂停页的英雄池或选手资料点英雄头像，进入原版 UICareerHeroPool。默认选中刚点击的英雄，显示该选手的专属和职业通用技巧。主角沿用研究进度，匿名对手取本人的角色技巧与剪影。点技巧区仍可快速预览，右键查看英雄资料。对局和复盘均不开放技巧管理。正式比赛沿用原版限制，不能从这里跳出战斗查完整英雄池。

- 原版隔离副本的 MemberPool31 四组 16 图取自主角自由活动，覆盖英雄池、详情、返回、职业卡。旧版 UICareerHeroAndSkillItem 在正式比赛阻止展开。原图只比窗口及操作，不把原版自由活动当作天梯对局实证。背景、字体和可管理状态按场景有所不同。
- 编辑器 5f721ff709d06bc4 的 CareerLive、CareerLadder 和 d40d265e2aa95855 的 ChessView、CareerLadder 通过。覆盖中途读档、两层返回、查看后仍可撤销、未改棋局和存档。2261eda165d5f97d 的 PResearch 通过。
- Review-31-0325 截图发现英文底栏混入中文，截图时已将头像白底限制在头像范围。修订底栏后的 Review-31-0330（2261eda165d5f97d）在简中、英文 1280×720 和 1920×1080 的 LadderAuto 全过，124 次指针操作，76 张图。实点十人战果、主角快捷行、对方资料、头像、详情和返回，核对原选手、英雄、已学技巧、遮罩及结算。等原版式淡入完成后采图。[证据校验表](unity6-chess-member-pool.sha256)以 Builds/Session-20261226 为基准。
- 本次未穷举职业、星级、键盘组合和所有遭遇战，UI27 保留局部。

## 12 月 31 日　塔伤、临时属性和旧战斗

原版 `MobaCorePlayer.DamageInWarChess` 两个重载都从 `EMMobaWarChessRole.GetChampionAbility` 取防御。战棋先将技巧和天赋的百分比相加，再给基础值乘一次，最后加固定值、搭档效果，穿透最多 100%。原 `MobaCorePlayerChampionNew.TakeTalentSkillEffect` 和 `MobaDataConfig` 读取基础攻击，包含常驻能力与金币，不把面板的临时攻击再加一次。

- 处理前防御塔漏算技巧减防，临时攻击改动也没有完全显示在资料页。现在防御塔、普通受击、穿透与资料共用角色属性。暂时降低物攻法强时，面板与技能基础伤害保留各自来源。
- `40404015` 降低两项防御一回合。实测基础护甲 14，减防 30% 后为 9.8，塔伤为 91.07468。下次行动时恢复 14。旧算法同一测试仍为 87.7193。另验 `40404014` 在新面板降低两种攻击 30%。位置由测试安排，随后走真实攻击、推进、塔击和下一回合。
- 天梯新局保存规则 8，7 仍在天赋前后触发技巧，并保留原塔伤。训练赛和正式赛新种子记录战斗规则 4，已有 0 至 3 继续按原版本。保留旧天梯和训练赛的技能触发、职责与英雄平衡分界，不重写文件。
- 输入 `79c6017b845bcce1`，见[本机九项清单](unity6-chess-attributes.sha256)。Main 的 ChessTalents、ChessCombat、ChessBoard、Duties 和 Ledger 的 CareerLadder、PracticeFull、PracticeStart 全部通过。天梯检查 8 及既有版本重建，训练赛为仓库旧规则固定样本，未据此认定所有版本及正式赛实屏均通过。

## 12 月 31 日　战果和资料的背景

原 `EMMobaWarChessUI.ShowResult`、`ShowAllDetail` 和单人资料都要求模糊下层画面。读取 `Resources/Sim/MobaWarChess.prefab`，两台相机使用半分辨率、半径 1.86、两轮 FastBlur，亮度为 1。现共用弹窗背景组件，按该参数冻结战场与界面后合并虚化。结果页下层改用较浅遮色。原版分别处理两台相机，合成方式有差异。

- 简英各 1280×720 和 1920×1080。原版取前文 ResultC31 的 ScoreFinal。对照 `Review-31-0330` 和 `Review-31-0408` 的 LadderAutoBattle、Member、BattleBack，检查场景方向、人物清晰度和关闭返回。
- 快照 `0c0d1ded09054258`，独立 Win64 十人天梯 4 段、124 次点击、76 图。战果背景纹理存在且宽高各为屏幕一半，进入资料增加一层，返回后原层保留，卡片没有再入场。英雄池与积分回执通过。见[83 项校验清单](unity6-chess-background.sha256)。本次未覆盖无显卡或批处理模式，后两者保留遮色。

## 12 月 31 日　撤退与战果衔接

- 旧工程 `EMMobaWarChessManager.EscapeFromBattle / DelayToEnd`、`EMMobaWarChessRoleRender.Escape` 和 `Career_UI_BattleEscape` 对应 `UI_撤退.wav`。仅存活的进攻方立即收起底盘和血条，头像、边框与阵营标记用一秒淡出，逐人飘出“撤退”或“Retreat”。1.5 秒后展示战果。沿用原有资格、积分、回放记录和写档顺序，天梯即时保存引起的同局重绘不中断计时。读回已结束战斗直接展示结算。
- 初测看到英文飘字压住防守方血条、底部重复提示。上移飘字并合并底部提示后，`Review-31-0455` 快照 `cbc049390509e645`，简英 1280×720 和 1920×1080 各跑 ChessFX。合计 112 次指针、116 张图。三攻两守场景核对本方 3 人淡出、对方 2 人保留、退场音效、重绘及重开不重播，快速结算仍正常。CareerLadder 从真实可撤退回合保存后切英文重开，确认战果展开前已存撤退、展开后可看积分。ChessView 同版通过。
- 转换器按旧资源索引复算 98 文件，包含 11 段音效。这里只新增撤退短音效和对应 meta。[126 项证据](unity6-chess-retreat.sha256)路径相对 `Program/ESCUnity6/Builds/Session-20261226`。未把这次专项计作全部天赋组合或全章节验收。

## 12 月 31 日，技能蓄力与出击

对照原版 `EMMobaWarChessRoleRender.PlayAttack` 和 `EMMobaWarChessActionAttack`。施法时立即提交本次操作、显示施法者、名称和精神消耗，经过 0.8 秒蓄力再显示受击、追击、死亡、血量与增减益。普攻和技能的出击回位改为 0.5 秒。AI 在一步中先移动再施法时只走一次。展示停顿不重复执行战斗指令，快速结算保留原路径，切换战斗清理上一局表现。

- `6dffe3f802e095c4` 的 ChessView 和 ChessTalents 通过。CareerLive 指出施法文字也被延迟。修复后输入 `4067abbeb2032278` 的 CareerLive、ChessView 均通过，原即时文字及存档检查未改。
- `Review-31-0655` 和 `Review-31-0657` 分别对应上述两次输入。独立 Win64 各跑 ChessFX 简英两档 4 组，均为 112 次指针、132 图。分帧复查蓄力、护盾、受击闪光和两次行动值变化，并检查重开不重放。前后结果见[285 项证据](unity6-chess-cast.sha256)，相对本机 `Program/ESCUnity6/Builds/Session-20261226`。不据此推断其他技能、被动及全部镜头等价。

## 12 月 31 日　当前指令、攻击技能和爆发标记

`888ff11d`。原版 `MobaWarChess/Operate/Buttons/Select` 的图片和忽略布局设置已接回，选中框跟随移动、攻击或天赋，不能拦截点击。攻击栏及瞄准提示读当前选手的技巧名称与图标。按 `EMMobaWarChessUI` 的额外效果判定显示爆发标记。原版初始 BurstCD 为零，本次未调整伤害、冷却或存档字段。

- `Review-31-0902` 复现连续打开不同局但沿用同一技能时静态标题回写。现将技能名排除在静态翻译刷新之外。ChessFX 连测 101 加 40402012、101 无该效果和 901 普通技巧。逐项检查实际图标、文本可见字符、标记开关、选中框位置和穿透点击。天梯读档后也核对行动者的技能图标、射程和有无目标。
- 原版 `NativeUI/Test/*LadderUIBoard31*` 四组共 40 图，首轮 901 有图标且无爆发标记。隔离 Win64 `Review-31-0909` 输入 `fcb44b871063ae03`，ChessFX、LadderTeam、LadderPlayer、LadderAuto、LadderResume 各四组，共 20 段、760 次指针、480 图，全部通过。编辑器输入 `724460ed32c3ea60` 的 ChessView、ChessCombat、CareerLadder、PracticeSettlement 都通过。两份清单唯一差异为编辑器文件 `LegacyPlayerCareerLadderValidation.cs` 的读档断言。
- [555 项 SHA-256](unity6-ladder-commands.sha256) 以 `Program/ESCUnity6/Builds/Session-20261226` 为基准，含采集器、日志、截图和输入清单。失败样本留本机。地形、镜头、走位指示和完整比赛另计。

## 12 月 31 日　十人战场、指挥轨迹和双范围圈

`dd6c1fd0`。从原版天梯选人进入团战。在隔离采集器调用选人确认前固定一次随机源为 1，按原版 `Utility.Random` 选择第 4 种遭遇。四组均记录团战字幕、镜头、材质和首轮攻击。参照物为 `NativeUI/Test/*LadderUIWorld31*`，每组 10 图，含教学、首轮和攻击。两版同为十人，队员、位置和装饰随机数未强求相同。

- 依据 `EMMobaWarChessBackGroundManager` 与原预制体，用约六分之一泥地、场外约五分之一树林和原树高区间，场外按草地、泥地、树林批量合并。采用独立随机流，不消耗战斗随机数。原版地形与树木分层受光，新版使用隔离图层的方向光和软阴影，未改全局画质。原版上下渐暗参数用单列透明度贴图表现，保留界面亮度。
- 使用原版俯角及 30° 视场，按存活者、生命条和可选格拉远。发光界线使用原 `line_1` 和白色底线。保留迁移版查看全盘和手动缩放。早期全盘视角左上角露底，已扩大场外地形，采集时对四角发射视线检查与地面的交点。
- 依据 `EMMobaWarChessMap.FindPath` 和 `EMMobaWarChessManager.GetMoveRangeCantMove`，红格用不穿过队友的路径，终点按临时解除阻挡处理，移除终点后核距离。岩石和塔仍不可穿越。预览不写棋盘，也不扩大合法目标。移动范围恢复 `bg_white_yuanjiao`、`kuang_12/13` 和四段 `path_0…3`，鼠标离开或换指令清除。
- 原 `MapCircle.shader` 与元数据随资源迁入，仅规范空白。红色施法范围与黄色效果区共用着色器，各用独立的参数。天赋 40001 实测红圈 2.5 格和黄圈 1.5 格，移出目标只留红圈，切回移动不扣精神、不发动攻击。保留目标格高亮和人物明暗提示。

隔离 `Review-31-0931` 输入 `f8d57b08c1831596`，ChessFX、LadderTeam、LadderPlayer 简英各 720p、1080p 全部通过。共 12 段、616 次指针、400 图。覆盖四次旋转、路径预览与落点相同、撤销、射程、技能、塔伤、回执和返回。旧版英文一次在截图写盘后未观察到塔命中，已先检查弹道消失和命中粒子，再等待截图写完，保留伤害数字核对。编辑器输入 `04363e1386582c04` 的 ChessView、CareerLadder、ChessCombat 通过，清单只差独立包 `ChessCheck`。见[466 项校验清单](unity6-chess-terrain.sha256)，基准为 `Program/ESCUnity6/Builds/Session-20261226`。未覆盖每种技能、极端站位、低画质阴影和人工听音。

## 12 月 31 日，低画质及命令提示音

`5eadc765`，输入 `a84028d0e0ec6bdd`，含前排与辅助[回防规则](unity6-career-chess-duty.md)。对照原版 EMMobaWarChessUI.Awake 的五个 click1 和 EMMobaWarChessUIResult.OnBackClick 的 Career_UI_Click。移动、攻击、待机、撤销、撤退各按点击触发一次，结算返回使用生涯通用确认音。与移动、攻击命中、撤退过程和结算本身的音效分开。

- 隔离 `Review-31-1530/Standalone` 的 ChessFXLow 在真实 Low 档（索引 1，实时阴影 Disable）运行简中、英文各 1280×720、1920×1080。只改本进程的画质，结束时还原。另有默认 Ultra 档简中 720p 和英文 1080p。复核 ChessTowerHit、ChessShield、ChessCommandNormal、ChessRetreat 的落点、标记、范围圈、技能面板与字幕。低画质仍显示素材自带的地面投影，没有打开实时阴影。
- LadderTeam、LadderPlayer 各简中 720p、英文 1080p，LadderAuto 英文 720p、简中 1080p。三种模式均从战果回查资料，再核回到比赛的确认音和领取界面。12 段合计 530 次指针、402 图。[417 项校验](unity6-chess-low-preset.sha256)，目录相对 Program/ESCUnity6/Builds/Session-20261226。按钮提示音按调用计数，非人工听感。天赋、塔伤、护盾仅对受测组合负责。
