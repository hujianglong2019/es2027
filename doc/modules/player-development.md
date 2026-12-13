# 训练、伤病与年龄

个人训练使用原计划、经验和耐力成本，训练房按结业日等级生效。伤病从实际出场名单结算，影响训练与比赛，休赛日自然恢复。年龄每月 15 日扣减属性，AI 比赛和转会也使用衰退后的能力。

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
