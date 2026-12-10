# 邮箱和设置

邮箱按原类别展示报告和邀请。需回应的邮件可以暂停日历。外交邀请支持稍后处理，已读、确认和业务结果分别存档。

## 核对与验收

- [邮件原版核对](../ui-parity-audit.md#2026-12-10-续迁)记录了赛前分析、赛果、本轮和赛季总结来信的原正文、发送条件和回放入口，以及仍待接入的明细。

- 原版 EMEmail、UIEmail、邮件内容控制器及设置。
- Unity 入口 `RunLeagueSponsorMail`、`LegacyOpeningMailboxTimelineValidation.Run` 与 `RunMemberEvent` 覆盖赞助、混排、队员事件和重载。既有 `RunClubSocial`、`RunPlayerTraining` 和 `RunWorldCup2023` 验证延期、完成确认与赛程阻塞。
- 新增邮件时测试屏蔽、可用时的自动确认、同日多邮件，以及重载后的未读和日期状态。

## FPS 赛果

- 原版 `EMEmail.SendMatchResult` 和 `EMMatch` 的玩家赛后分支让友谊赛与联赛都在结算日发送 801，并要求回应。原邮件标题使用系列赛比分，`UIClubMatchResultItem` 在正文显示 FPS 实际回合比分。
- FPS 801 沿用原资产 `Content_GameEndResult`，正文“比赛数据”可打开已保存比分。已读、回应与设置一起保存。带录像的比赛也显示“比赛录像”，用当场地图、首发能力、照片、队徽、种子和实际指令重放。旧 FPS 存档缺地图字段时按原 `CfgFpsMap` 的 Train（4）还原，缺录像的数据仍保留原赛果。早期原版共用录像按钮调用的是 MOBA 录像格式。
- 原版邮件编号中 801 后为 900。FPS 的赛前分析 800 需要对手本季选手统计，仍待迁移。原赛果信的奖金、声望与粉丝结算也待迁移。
