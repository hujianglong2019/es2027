# 邮箱和设置

邮箱按原类别展示报告和邀请。需回应的邮件可以暂停日历。外交邀请支持稍后处理，已读、确认和业务结果分别存档。欢迎信恢复原 `StartLoading/icon` 发件人头像，Windows 图标复用这份资源。

## 核对与验收

- [邮件原版核对](../ui-parity-audit.md#2026-12-10-续迁)记录了赛前分析、赛果、本轮和赛季总结来信的原正文、发送条件和回放入口，以及仍待接入的明细。

- 原版 EMEmail、UIEmail、邮件内容控制器及设置。
- Unity 入口 `RunLeagueSponsorMail`、`LegacyOpeningMailboxTimelineValidation.Run` 与 `RunMemberEvent` 覆盖赞助、混排、队员事件和重载。既有 `RunClubSocial`、`RunPlayerTraining` 和 `RunWorldCup2023` 验证延期、完成确认与赛程阻塞。
- 新增邮件时测试屏蔽、可用时的自动确认、同日多邮件，以及重载后的未读和日期状态。

## 合同和转会邮件

- `PlayerRenewal` 复用 `Content_PlayerRenewal` 的头像、资料和续约按钮。到期前 90 天归入转会分类，未续约者到期前一天的提醒归入选手分类。邮件确认独立存档，点击续约时保留确认状态。
- 到期离队按 `EMEmail.SendContractOver` 进入转会分类，正文复用原版 `Content_OnlyText`，发件人为离队选手。
- 同日完成的挂牌交易由秘书发一封转会确认信，明细从原版 `Email_Content/Content_HistoryTransfers` 提取，支持原表头排序和选手资料跳转。确认控件复用 `Content_PlayerSale`。玩家确认后按挂牌金额入账，重载已确认的邮件仍可查询。

## 媒体宣传结果

- 202“本次宣传结果”归在媒体宣传分类，由秘书发送，复用原 `Content_PublicityResult` 四列好感度图。确认后播放变化，继续日期的门禁解除。邮件允许屏蔽或自动确认，设置及已读状态可重载。[财务与商业](finance-business.md)

## 投资代言结果

- 204“产品投资和代言报告”由秘书发送，同日到期的方案共用一封，沿用原 `Content_EndorsementResult` 正文及图标。确认日汇总入账，可按设置自动确认或屏蔽。见 [财务与商业](finance-business.md)。

## FPS 赛果

- 原版 `EMEmail.SendMatchResult` 和 `EMMatch` 的玩家赛后分支让友谊赛与联赛都在结算日发送 801，并要求回应。原邮件标题使用系列赛比分，`UIClubMatchResultItem` 在正文显示 FPS 实际回合比分。
- FPS 801 沿用原资产 `Content_GameEndResult`，正文“比赛数据”打开实际结算档中的十人 K/D/A、伤害、累计花费、命中率、爆头击杀比例和评分。带录像的比赛也显示“比赛录像”，用当场地图、首发能力、照片、队徽、种子和实际指令重放。旧 FPS 存档缺地图字段时按原 `CfgFpsMap` 的 Train（4）还原。只有比分的旧赛果仍可查看比分。早期原版共用录像按钮调用的是 MOBA 录像格式。
- FPS 800 在联赛前一日发送，沿用原赛前分析、确认和自动回复。背景 K/D/A 使用原 `EMDataFunctionTeamMember.GetMatchSimStats` 的 FPS 范围和赛程 RNG，玩家参与的正赛使用留档技术统计。原分析按赛季累计值除以带初值 1 的参赛场次。需要旧式比分档中缺失的 K/D/A 时显示空缺。友谊赛不会改变联赛统计。
- 原版邮件编号中 801 后为 900。MOBA、FPS 的 801 已显示记账净额及信用币，并在确认后结算。待确认金额和确认状态均可读档。801 同时列出选手粉丝变化与战队粉丝总数，确认时更新。[比赛收入与信用币](finance-business.md#比赛收入与信用币) · [比赛粉丝](finance-business.md#比赛粉丝)


## 战队赛季结果

- 903 归入战队，在所属联赛收官后第 2 天投递。正文包含最终排名、升降级、场次、胜场、前三名俱乐部和本队奖金。MOBA 的 902 仍在收官次日进入赛事分类。
- 903 支持手动确认、打开时自动确认及投递前屏蔽。待确认时日历暂停。在原 30 天查看窗口结束后仍保留已领取的存档记录。
