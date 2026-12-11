# 独立选手生涯

主菜单中的「选手生涯」进入原版 MOBA 故事模式。第 1 章沿用原经理模式解锁条件，已有有效俱乐部存档即可进入。第 2、3 章在原版菜单中预留。

## 可玩范围

- 2017 年 4 月 8 日晚上接听赵峰的电话。可选择接受邀请，也可完整查看原版拒绝分支再进入选手登记。原登记表提供五个位置及各自的起始能力。
- 4 月 9 日上午到基地报到，认识原班人马并选择战队名和队标。玩家占据所选位置，原队员进入替补位。
- 4 月 9 日中午使用原 `TrainPlan_10001`，从原选手生涯的 30 名英雄中选 1 名。结算时消耗 40 行动力，六名队员各获 4 选手经验，所选英雄增加 5 专用理解。原 `Train` 动作内的 `_trainAddHeroUnderstand=10` 没有进入原结算函数。
- 首次「开发英雄技巧」沿用原 20 步说明和等级成本，显示临时演示理解。教学结束后保留训练实际获得的理解，晚间正式研发按存档余额扣除。
- 4 月 9 日晚接通原训练赛对手选择。首场为对 Gaint（原资源拼写，队伍 100）的 BO1，固定对手为 Grrr、CelerD、BigFoot、HugeMouth、BigEye。界面显示原代码计算的友谊赛次数，Gaint 没有额外首胜物品。
- 可交换己方上场选手与替补，并保存全自动、自定义自动、手动三种 BP 预设。自定义自动可填写最多六项禁用优先级及每位首发的选用优先级。首场赛前教学按原规则覆盖为手动并从蓝方禁用开始。
- 首场点击「跳过」使用原版自动策略执行双方 6 次禁用与 10 次选用。英雄熟练度、保护己方英雄、天赋适配与所选技巧均读取原生涯数据。
- 禁选后依次进入原职责、天赋和战术面板。可调整五名首发的职责，突袭敌方后排最多两人。天赋受已选英雄定位约束，玩家可调整本人已有天赋。战术沿用原设置的对线期／中后期重点、全队／个人控制、游走和线上态度、自定义分路及防御策略。
- 原赛前页可点击按钮或按 Enter 继续。「开始比赛」锁定双方首发、英雄、技能、天赋、职责与战术，使用原 `UICareerLoadingMatch` 的队旗、提示和三秒加载。
- 地图沿用原生涯 HUD 的记分牌与双方首发栏，在原比赛时间 01:00 开始。前期走位、兵线和战斗集结由模拟推进。原战斗事件集结完成后地图停步，沿用原 `UIMobaSimBattleNew` 确认参战名单。棋盘的普通攻击和防御塔结算可回写到本场地图，之后恢复步进。详见 [独立选手生涯棋盘](player-career-chess.md)。

- 首场比赛终局保存胜负、时间、终局原因和双方击杀，并进入原 `UICareerMatchResult`。结算展示五名首发各自的经验。Gaint 首胜奖金为 100，胜场为实际出战的玩家英雄增加 1 专用理解。确认后播放原 `UICareerNext` 的日期翻牌和上午动画，恢复至 4 月 10 日上午，行动力恢复到 90。

- 4 月 10 日上午接续基地日常训练。原开档只解锁 `TrainPlan_10001`，使用原 `UICareerHeroSelect` 与 `UICareerHeroSelectPanel` 选择 30 名可用英雄中的一名。查看待确认回执消耗 40 行动力，确认给六名队员各 4 经验，并给选中的英雄增加 5 专用理解。两次训练独立存档，重复训练同一英雄会累加。
- 确认上午训练后播放原同日换时段动画。中午由赵峰说四句原台词，包含卢明姓名插值，最后进入自由时间。原日程该时段没有随对白自动发奖的动作。
- 中午自由时间可进入选手宿舍。卧室沿用原场景底图、声音和床／门的点击范围。点击床后可取消，确认休息按原规则降低 20 压力，最低降到 0。原数值回执后进入 4 月 10 日晚间，保留当日行动力，读档不会重复扣减压力。
- 晚间从「自由时间 → 前往战队基地 → 赵峰」进入教练活动。教练保留交谈、赛前准备、天梯、战队训练赛、开发英雄技巧和离开。赛前准备打开原 `UICareerTeamMember`，显示早期日程对应的 Team_B002（CrazyPink）五名选手、英雄池和天赋。原短信预约按场景、时段、关系等级和关系值触发，可接受或拒绝，同等级响应随档保存。普通新档的 4 月 8–14 日剧情没有触发这些关系等级的动作。
- 友谊赛每天一次。原教练对白进入对手选择时占用当日资格，原 `Times` 栏显示正在使用的这次资格 `1/3`。可挑选 Lttle M、R.O.S.E、Bank Gaming，退回改选或读档都复用同一次预约，确认赛果后进入原疲惫台词与日期翻页。
- 4 月 11 日走原 `ScheduleDay_DailyTrain_106`，指定队员获得剧情 20 经验，继续训练保留正常经验与理解。4 月 12–14 日走原 `CommonTrain`。每天重置一次友谊赛和行动力，保留压力、研究与已结算战果。
- 晚间 BP 支持全自动、自定义自动与手动。采用原 6 禁 10 选次序，手动锁定蓝方选择，红方按原自动规则。自定义按已输入的优先序选择并跳过冲突项。锁定逐手存档，完成后进入原职责、天赋、战术、加载和实际 BO1。
- 友谊赛胜利给 100 资金，败场不发资金。经验按原对手等级与首发分配，获胜时上场玩家的实际英雄增加 1 专用理解。每队首胜永久记录两项通用职业技巧等级解锁，复赛只结算普通战果。赛果回执待确认状态可重载，记录与首场 Gaint 独立。
- 天梯沿用原英雄选择和单场战棋：被抓、抓人、小团战、大团战。可选全队手操、仅操控自己或全自动。战棋终局扣 10 行动力、加 10 压力，确认回执后写入分数、经验、英雄专用理解和达到目标后的奖励记录。当前目标为 2250，后续目标为 2500、2750、3000。已匹配的存档可重开同一种子对局，待确认的结果直接恢复回执。
- 4 月 15 日上午进入原资格赛日程。读取原运行包 `Team_B001`（9901，FFG）的队徽、五位 Lv.3 首发、技巧与赛前天赋配置。原赛前总览保留阵容、三种禁选和备战。正式比赛为 BO1，不占友谊赛额度。
- 对 FFG 获胜后确认正式回执，入账 500 资金。每个对手贡献 6.05 经验，池子 30.25，均分给角色等级不高于 8 的首发。玩家首发时，实际选中英雄获得 1 专用理解。该场经验触发升级时按每级 3 点进入原分配界面。确认的能力分配用于后续棋盘和地图。
- 败局保存实际赛果和玩家压力，直接进入原莫静解散对白，不经过正式回执。结局保留载入最近存档、重新开始和退出三个原选项。载入恢复当前生涯档的 4 月 15 日赛前断点，重新开始建立新档。
- 胜后沿原对白去烧烤店庆祝，再回基地与罗涵见面。当天晚间无活动，自动翻到 4 月 16 日原周末休息。原场景背景、半身角色画、队徽和结局选择使用发行包对应资源。
- 4 月 17 日早晨从原五套记者采访等概率抽取一套，使用原基地背景、赵峰立绘和黑屏过场。三次回答和分支逐项存档。原评分奖励为 300 粉丝、100 粉丝或增加 70 压力，压力按角色上限结算。节目提到 12 天后对阵 CrazyPink。
- 4 月 18 日先走莫静的原发薪对白。基本工资 4500G，当前首访获得粉丝时社交等级额外发 100G。工资只发一次，随后自动进入当天的原常规训练。
- FFG 五项天赋已接入棋盘，包括大声声援、迟缓碰撞、暴力突刺、污泥刻痕和默默欢歌。敌方按原精神预留和目标条件决定何时施放。原天赋按钮显示名称、图标、精神消耗与合法目标。
- 技巧研发复用原 `UICareerResearch`、`UICareerResearchResult`、`UICareerSkillManage`。选英雄专用或职业通用、熟练度、原攻击和效果后合成。原消耗依次为 10、50、150、300、600 理解，技巧池最多 5 项。通用等级由原首胜奖励解锁，职业理解由天梯目标到账。可读档恢复结算、遗忘技巧、在赛前原技巧页装备，装备随真实首发进入地图和棋盘。

选手档使用独立的 `legacy-player-career.*.json`。禁选逐手保存，职责、天赋、战术和当前页面也随修改保存。首次开赛额外保存独立的模拟种子。中途返回生涯后读取同一存档会从已确认阵容与战术重新开赛。原停在开赛前的旧档首次读取时补记模拟种子。

## 原版依据和验收入口

- `ModScheduleManager`、`ModPlayerManager`、`ModChampionManager`、`ScheduleDay_StoryStart_000/001` 与原章节／登记表 Prefab。
- `EMCareerActionManager.TakeAction(Train)`、`UICareerTrainPlanSelect`、`UICareerHeroSelectPanel`、`UICareerTrainResult`、`UICareerResearch` 的首次教程。
- `EMCareerActionManager.TakeAction(PracticeMatch)`、`Team_Frist`、`UICareerPractice`、`UICareerPreMatchOverView`、`UICareerPreMatchBP` 和 `UICareerStartMatch`、`UICareerStartMatchBP`、`UICareerStartMatchDuty`、`UICareerStartMatchSkill`、`UICareerStartMatchTactic`。
- Unity Play Mode 方法 `ESportsClub.Editor.LegacyPlayerCareerValidation.Run` 覆盖开档、首训、禁选、备战及读档。实测在 02:30 冻结地图进入真实中路抓人，棋盘普攻产生结算，从原返回按钮回到同一场地图。
- `ESportsClub.Editor.LegacyCareerPracticeMatchValidation.Run` 验证 01:15 首轮兵线、实际集结和战斗结果回写，重复提交同一棋盘结果不会二次发放局内数值。
- Unity 验收方法 `ESportsClub.Editor.LegacyPlayerCareerValidation.RunDraftParity` 对照 Steam Build 3483620 在原 `AutoSelectBan_OpHero` 与 `AutoSelectPick_SelfHero` 出具的 150 组禁选与技巧索引。样本包含 5 种注册位置、5 个首发席位与替补、5 个随机种子。
- 自由时间按原 `Scene_LivingRoom2`、`DT_SleepBed`、`UICareerDialogue` 和 `UICareerResult` 接入。晚间使用 `ScheduleDay_StoryStart_002`、`DT_GameLadder_NewTarget`、`LadderGoal_01_01..04` 与 `Team_M001..003`。

## 近期验收

- 首场完整 Unity Play Mode 验收通过真实前期、中期与后期遭遇，在基地被拆后保存终局。重新打开待确认结算可继续，确认进入下一天后再读档不会重复入账。入口为 `ESportsClub.Editor.LegacyLeaguePreviewValidation.RunPracticeSettlement`。
- 4 月 10 日验证覆盖旧上午断点、原英雄选择、待确认回执重载、六人奖励一次入账、同日中午动画和完整教练对话。
- 鼠标验收覆盖原床的取消和确认、压力从 35 到 15、结果回执重载不重复扣减、同日换到晚上、天梯 2000 当前分与 2250 首目标。主菜单实际跑通选英雄、全自动战棋、回执重载和记分，随后恢复友谊赛赛前存档。
- `ESportsClub.Editor.LegacyPlayerCareerLadderValidation.Run` 验证原英雄与操控选择的鼠标命中、真实自动败场、写档暂时受阻后的同一结果、重复确认，以及本人手操棋盘重载的相同出生位置。
- 从选队界面实际开打 R.O.S.E 后重载赛果。另用 `ESportsClub.Editor.LegacyCareerEveningPracticeSimulationValidation.Run` 跑完三队实际拆基地结果。Lttle M 首胜入账 100，R.O.S.E 和 Bank Gaming 实败无首胜，第一次胜利后再开赛保留压力。
- `ESportsClub.Editor.LegacyPlayerCareerCalendarValidation.Run` 覆盖原教练预约、预留后换队和读档、两天真实友谊赛、4 月 11 日原训练奖励。`LegacyPlayerCareerEveningPracticeValidation.Run` 与 `RunMixed` 覆盖跨日三队战果、首胜和复胜奖励、天梯压力水位。
- `ESportsClub.Editor.LegacyPlayerCareerDraftModeValidation.Run` 在晚间实际手动锁定蓝方八次并重载，验证自定义优先序与冲突回退，以及实际合成的技巧从原管理窗装备并进入棋盘。`LegacyPlayerCareerResearchValidation.Run` 实点五步研发、预览费用、结果读档、赛前装备、取消遗忘和确认遗忘。通用技巧专项覆盖入口和锁定条件，并用原 2500 分和首胜奖励验证通用合成扣账。

- `ESportsClub.Editor.LegacyPlayerCareerQualifierValidation.Run` 从开场训练赛进入 4 月 15 日，使用原发布阵容跑出 FFG 真胜和真败，验证结算、跨等级三点分配、拒绝超额、进度重载和 4 月 16 日衔接。`RunOverview` 实点原总览和三种禁选模式。

- `ESportsClub.Editor.LegacyPlayerCareerInterviewValidation.Run` 从真实 FFG 胜档进入采访，实点三套回答路径、逐题重载、验证粉丝 300／100 或压力 30→90，以及次日工资 4600／4600／4500G 和训练回执。压力测试先完成两场周末天梯。
- `ESportsClub.Editor.LegacyCareerChessTalentValidation.Run` 验证五项天赋数值、精神储备和行动顺序。资格赛专项在真实胜负对局中观察到 AI 施放，`LegacyCareerChessViewValidation.Run` 实点天赋按钮与目标棋格。

## 待迁移

- 4 月 19 日及以后的赛历、后续关系剧情和其余自由时间场景仍待迁移。运行包 4 月 12 日和 14 日的附加晨练对白也待补齐。
- 采访引起的社交升级通知、其余棋盘天赋、后续天梯训练方案、局内棋步存档和时间上限终局的完整 UI 对照仍待迁移。天梯中途读档从同一种子重开。
