# 邮箱和设置

邮箱按原类别展示报告和邀请。需回应的邮件可以暂停日历。外交邀请支持稍后处理，已读、确认和业务结果分别存档。

## 核对与验收

- [邮件原版核对](../ui-parity-audit.md#2026-12-10-续迁)记录了赛前分析、赛果、本轮和赛季总结来信的原正文、发送条件和回放入口，以及仍待接入的明细。

- 原版 EMEmail、UIEmail、邮件内容控制器及设置。
- Unity 入口 `RunLeagueSponsorMail`、`LegacyOpeningMailboxTimelineValidation.Run` 与 `RunMemberEvent` 覆盖赞助、混排、队员事件和重载。既有 `RunClubSocial`、`RunPlayerTraining` 和 `RunWorldCup2023` 验证延期、完成确认与赛程阻塞。
- 新增邮件时测试屏蔽、可用时的自动确认、同日多邮件，以及重载后的未读和日期状态。
