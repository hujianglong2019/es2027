# 球探与人员中心的三个考察位

## 1 月 1 日　转会页的分析师空位

`51a9e20b`。按 UITransfers.prefab:14508、17632、17929、23775、31421，UITransferObserverItem.cs:16–34 和 UITransferObserver.cs:20–49，已解锁的空岗可点加号进职员中心。只给解锁位排人，锁定位保持原样。取消招聘费用或发起后返回均保留来源、筛选排序，已在招聘时显示剩余天数。原来隐藏的 RecruitBtn 不另开第二入口。

Review-01-1403，`80c0f5d2af20405f`。MobaStaffUnlock 和 FpsStaffUnlock 各简英 720p 与 1080p，8 段通过，344 次指针、128 图。见 MarketVacancy、MarketExpense、MarketReturn、MarketRecruiting 和 MarketBusyReturn。[清单](unity6-market-vacancy.sha256)。

2026-12-31 · [UI06 与 UI68](unity6-ui-restoration.md) · [882 项证据校验表](unity6-analyst-slots.sha256)。相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 还原范围

- 原版 `UIStaffDetail/Observer/Viewport/Content/investigate/content` 有 3 个独立位置。用 `convert_club_panels.py --investigation-slots` 取出 33 个对象，保持原分隔线、底色、进度条、国旗、姓名、单独剩余天数、红色取消按钮与空闲状态。人员中心原先借用转会任务的两行文字，球探页原先用自制按钮，本版两处共享原始行。
- 继续使用迁移版球探的俱乐部和选手栏，也能查看已完成报告。自由选手额外显示到期日、能力与潜力了解度。人员中心只占用在办任务的位置。取消保留目标和分析师校验，点姓名看资料。
- [转会窗口内的分析师面板](unity6-analyst-desk.md)仍由原双列页面管理。球探三栏是扩展，此批只核了共用的三行任务与相关操作，未把扩展页当成整个原版窗口。

## 验证

- 隔离原版用同一名分析师依次考察三个真实对手，简英和两个项目共 4 组、28 张图，记录 `Slots0` 到 `Slots3`。这 4 组各取一种分辨率。
- `f37f7a75` 的 `Review-31-0604` 输入 `44bb7479eb60ab8f`。PlayerMarket、FpsMarket、MobaStaff、FpsStaff 简中与英文 × 720p 和 1080p 共 16 段通过，合计 1,600 次指针、824 张图，统计涵盖整条转会和职员路线。目检抽查 SlotsOne、SlotsFull、SlotProfile、SlotConfirm、SlotsAfter、Investigations 和 StopInvestigation。
- 球探页从资料窗依次实际派出三单，点中间行打开本人资料，取消时先选保留再确认。内存和恢复档只移除中间这人，日期、资金和杯赛积分不变。人员中心样本先用业务接口设三单，再从页面逐个取消并核恢复档。简英均检查名字和天数独立显示。
- 同源 TransferScreens 通过，含自由选手报告和读回后进度检查。前一输入 `59ed4a3016c85a92` 的 MarketRoster 通过，Win64 专项首次因测试变量重名编译失败，改名后重新构建。尚未穷尽超长自定义姓名和所有离队、换岗时点。05:59 普通包不含此改动。
