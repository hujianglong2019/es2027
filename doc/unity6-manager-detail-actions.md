# 经理模式的团建、商谈和 MOBA 击杀提示

2027 年 1 月 1 日。下列检查都在与用户目录隔离的 Win64 里执行。摘要相对工程 Builds/Session-20261226。原版依据为项目源码和预制体，未把这一轮专项计作普通包验收。

## 团建卡查选手

- `ca9ac972`。UITeamRelationActivityItem 和 UITeamMemberHead.ShowUITeamMember 将头像接到选手面板。此前只会重新定位关系图。保留定位后也能直接看资料、编辑、返回并核对存档。按卡片人数分配头像与姓名范围，五人时也可点末位。
- `Review-01-1154`，输入 `4dabdd33593a06f4`。Relations 专项通过。MobaTeam、FpsTeam 各跑简中与英文 720p、1080p，8 段 788 次指针 392 图。正常流程核改名读档。另用受控的五人活动检查名单第十人位于卡片第五格，并未通过自然事件随机等待满员。[405 项摘要](unity6-activity-player.sha256)。

## 商谈详情查收付双方

- `c1b20a4c`。原 UICommunicationNewTrade 的 Player/BtnMember 绑定 ShowUITeamMember。原版 UIEmailContentTradeRequestItem 按收付方向和改选后的阵容更新选手。迁移版此前隐藏了头像按钮。现在点头像打开资料与能力，改选资源接收人后应打开新选手，返回仍能继续处理原商谈。
- `Review-01-1158`，输入 `c3b121e796e95157`。TradeMail、ClubTrade、ClubShort 和 CampRepeat 均简中 1080p 与英文 720p。另验简中 720p 的 ClubCash、ClubDecline 及英文 1080p 的 ClubBundle。含资金、条件不足、拒绝和集训原流程，非所有分支都有两种语言。11 段 171 次指针 100 图。[115 项摘要](unity6-communication-players.sha256)。

## MOBA 实况和录像击杀提示

- `ce90884f`。原版 MobaCorePlayer.KillPlayer、MobaUIPlayerInfo.ShowKillLog 和 MobaLogger.ToKillString 分别记录击杀、更新选手行和比赛记录。按实际击杀顺序标记首杀，前后相隔不超过 10 个模拟步的多杀和本次复活后的连杀各自计数。双提示先多杀，2 秒后切换连杀。录像回退按回到的时点重建，避免提前显示后续击杀。不改变模拟计分。
- `Review-01-1157`，输入 `0ecb866add4a7400`。MobaCup、MobaCupNext 各英文 720p、简中 1080p，实况及录像对应首杀画面、回退、结算一致性通过。另用受控序列检查 10 步边界、双阈值和复活，不声称每级连杀均在同场自然发生。4 段 312 次指针 222 图。[230 项摘要](unity6-moba-kill-notices.sha256)。
