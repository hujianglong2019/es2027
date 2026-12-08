# 训练、伤病与年龄

个人训练使用原计划、经验和耐力成本，训练房按结业日等级生效。伤病从实际出场名单结算，影响训练与比赛，休赛日自然恢复。年龄每月 15 日扣减属性，AI 比赛和转会也使用衰退后的能力。

## 核对与验收

- 原版 CfgTrainingRoom、CfgTeamMemberStatus、CfgAbilityAging。
- Unity 入口 RunPlayerTraining、LegacyOpeningInjuryValidation.Run、LegacyOpeningAgingValidation.Run、LegacyOpeningTrainingRoomValidation.Run。
- 验证同日结业与衰退顺序、训练加成、系列赛轮换及读档。原版付费治疗缺少有效恢复规则。
