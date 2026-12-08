# 邮箱和设置

邮箱按原类别展示报告和邀请。需回应的邮件可以暂停日历。外交邀请支持稍后处理，已读、确认和业务结果分别存档。

## 核对与验收

- [邮件原版核对](../ui-parity-audit.md#本轮迁移)记录了已复原的日期分组、发件人、两封赞助信和两种训练事件与说唱事件，以及尚待接通的来信。

- 原版 EMEmail、UIEmail、邮件内容控制器及设置。
- Unity 入口 `RunLeagueSponsorMail`、`LegacyOpeningMailboxTimelineValidation.Run` 与 `RunMemberEvent` 覆盖赞助、混排、队员事件和重载。既有 `RunClubSocial`、`RunPlayerTraining` 和 `RunWorldCup2023` 验证延期、完成确认与赛程阻塞。
- 新增邮件时测试屏蔽、可用时的自动确认、同日多邮件，以及重载后的未读和日期状态。
