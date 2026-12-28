# 训练、伤病与年龄

个人训练使用原计划、经验和耐力成本，训练房按结业日等级生效。伤病从实际出场名单结算，影响训练与比赛，休赛日自然恢复。年龄每月 15 日扣减属性，AI 比赛和转会也使用衰退后的能力。

## FPS 专项训练

从 FPS 经理首页进入「专项训练」，可以选择首发或替补、原版 `initialTrainingPlanFPS` 的五项基础方案，以及在职教练按 `CfgStaffSkillRandom` 解锁的额外方案。教练档案显示五个 FPS 职位的指导能力和本人特训专长。

训练安排沿用原 `UITrainingPlan` 的经验和体力条件。指导按选手第一职位读取教练能力，同一教练并行指导时按原规则扣减加成。方案用时和成长系数来自 `CfgTraining`，训练后的属性进入后续比赛阵容。结课由队务邮箱发送选手训练报告，显示枪法、身法、意识、反应和战术能力。进行中的课程、指导教练、已消耗的资源以及报告确认状态沿用本地存档。

2026-12-14 使用 Unity 6000.3.30f1 通过 `LegacyManagerTutorialValidation.Run`。覆盖真实指针报名和扣费、教练档案及指导加成、日进成长进入 FPS 比赛阵容、课程与报告读档、确认及空阵容页面。MOBA 训练与 FPS 赛前、结算和录像专项回归通过。中国 FPS 2018 春夏两季回归覆盖 44 场玩家比赛、220 场 AI 比赛、冬窗买入及跨季读档。本机日志和输入哈希位于 `Program/ESCUnity6/Builds/OfflineMigration-20261214-FpsTraining/`。

## FPS 地图理解研发

从 FPS 经理首页进入「专项训练」的「地图理解研发」。可查看每位选手在五张地图上各星级的理解数量。发行版 `CfgMapKnowledgeLevelUp` 的二至五星研发都消耗 15 份同地图、低一星的理解，耗时七天。同一选手同时进行一项研发。完成后通过队务邮箱领取，也可在研发页处理成果。地图理解上限为每人 45 份。进行中的研发、已扣材料、待领取成果和邮件状态随本地档保存。

Steam Build 3483620 的研发完成信为选手类邮件 407。发行程序集保留 `EMMatch.FpsKnowledgeOutput` 和 `CfgFpsKnowledgeMatchOutput`，其赛后知识产出方法没有调用方。旧 Unity 5 源码只有编辑器测试调用。Unity 6 保留发行版的结算行为，新档和旧 Unity 6 档缺少知识记录时以空库存进入。研发验证使用独立存档样本提供材料。

2026-12-15 使用 Unity 6000.3.30f1 通过 `LegacyLeaguePreviewValidation.RunPlayerTraining`。验证正常专项训练入口、按选手和地图分开扣除材料、第六天读档、第七天收到邮件、领取及再次读档。FPS 赛前、观战、结算及录像和 MOBA 研发也通过 Play Mode 回归。原版核对、验证摘要和输入 SHA-256 位于 `Program/ESCUnity6/Builds/OfflineMigration-20261215-FpsMapResearch/`。

## FPS 技巧研发

在专项训练的研发页选择「技巧研发」。选手需要同地图、同星级的地图理解、M4 理解、探身理解和在任教练。原版确认窗口在材料名称中去掉地图行时保留了数量列表，因此发行版实际扣除一份地图理解、与星级相同数量的 M4 理解，以及按星级递增的 2／4／8／16／32 份探身理解。55 个选项按发行版的 11 个名称和五个星级显示。

技巧默认研发六天。教练对选手第一职位的指导能力达到发行版条件时，按星级缩短一至两天。完成走选手邮件 407，领到的技巧按星级占 2／3／5／10／20 点容量。研发页可遗忘已学技巧并释放容量。用已有容量时沿用该值，缺少 FPS 容量时以本局种子和选手 ID 得到稳定的 50–69 点。档案会保存材料、项目和已学技巧。新档仍沿用发行版的空库存。

2026-12-15 使用 Unity 6000.3.30f1 通过 `LegacyLeaguePreviewValidation.RunPlayerTraining`，覆盖二星技巧的材料与耗时、读取进行中的研发、容量不足时保留待领成果、遗忘后领取、在正常比赛阵容中读取加成和已学技巧读档。验证使用有材料的独立存档样本。

## 经理模式单局结算

代码 `76aed48` 为有完整比分统计的 MOBA 和 FPS 赛果保存个人体力、经验的前后值。记录沿用赛果的比赛日期、赛季、场次及局号。MOBA 继续应用原有成长流程，FPS 在有效赛果首次入库时结算实际出场的五名选手。只有比分的赛果仍可保存。存档恢复使用既有训练状态，历史赛果中的结算记录用于查询，缺少该字段的旧档照常读取。

Steam Build 3483620 中，`EMMatch.EndPlayerMatch` 在每局结束时更新耐力和经验。`Utility.GetRating` 按（击杀 ＋ 助攻）÷（死亡 ＋ 1）排序。FPS 的经验按对手首发中最高能力、队内排名、胜负和经验上限结算。旧档中已有的比分、录像和统计照常读取，新结算可查询个人成长明细。

邮件确认的发放时点已核实。`EMMatch.SimMatch` 按赛事级别读取友谊赛或正式比赛的胜负收入，`UIEmailContentGameResult.OnClickConfirm` 确认 801 时才记入比赛收入、累计信用并增加选手粉丝。`EMEmail.SendMatchResult` 在生成胜场邮件时按当场出场选手的合同胜场奖金保存费用。整场收入、胜场奖金、信用币和粉丝已接入 801，选手资料从同一结算读取粉丝。球队总数按已注册成员汇总。[比赛收入与信用币](finance-business.md#比赛收入与信用币) · [比赛粉丝](finance-business.md#比赛粉丝)

FPS 观战、MOBA 训练及 800、801 邮件专项通过。实测五名 FPS 首发成长、重复赛果入库、邮件待确认时重启及缺少成长明细的旧档，也验证了 MOBA 训练存档中保留已应用的成长记录。FPS 2018 春夏赛季覆盖 44 场玩家比赛及 220 场 AI 比赛。Win64 常规构建与 15 次隔离进程检查通过，四份 V1–V4 对照文件与前版逐字节一致。

本机开发包和证据目录为 `Program/ESCUnity6/Builds/Check-20261213-125550-820/`。`ES2027-D1-Win64-76aed48.zip` 的 SHA-256 为 `31d2aa09c6001c49e3b0a2a2e19ceb08df456f8f9271ce5fcb107fd76366a0ab`。`ES2027-D1-76aed48-verification.zip` 含原版核对、四份逐帧记录和 Win64 验收日志，SHA-256 为 `5d27f42e1db624bcbc50cfcc897acd119d0cd03d69e40e664a8d475878a94154`。

## 核对与验收

- 原版 CfgTrainingRoom、CfgTeamMemberStatus、CfgAbilityAging。
- Unity 入口 RunPlayerTraining、LegacyOpeningInjuryValidation.Run、LegacyOpeningAgingValidation.Run、LegacyOpeningTrainingRoomValidation.Run。
- 验证同日结业与衰退顺序、训练加成、系列赛轮换及读档。原版付费治疗缺少有效恢复规则。
