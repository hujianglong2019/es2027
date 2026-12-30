# 经理日历的交锋记录

2026-12-29 · [界面清单 UI08](unity6-ui-restoration.md) · [本机证据摘要](unity6-calendar-meeting.sha256)

悬停单场比赛时，卡片下半区显示这个对手的已完赛交锋。原版 `UICalenderDayMatchItem` 对应 `UICalendar` 的 `detail/bg/fighthistory/Scroll View/Item`。用 `convert_club_panels.py --calendar-meeting` 单独转换这一行的 8 个对象，沿用赛事图、分隔线、双方队名和分色比分。每页两行，滚轮换页。新增日期、BO 和空历史提示。保留迁移字体和滚轮分页，未复刻原生拖动惯性。

## 实测

- `Review-29-2250` 使用输入 `25276aff2c31eabd`。FPS 英文 720p、中文 1080p，MOBA 中文 720p、英文 1080p，共 4 组、72 次点击、34 张截图。载入经理档，进入日历，以 EventSystem 派发悬停，检查交锋行和射线目标，再操作历史、战报或回放并返回。截图 `FpsArchiveMeeting` 的 Cruise Challenge Cup 16-9 和 `MobaArchiveMeeting` 的季中冠军赛 BO5 当前 0-2、此前 BO1 1-0 互相独立。
- Presentation 覆盖未交锋时的空态。FpsCalendar 还验证联赛 22 轮、日历 19-17、队员详情五项能力和存档恢复。首次在旧测试反射调用中缺少退役参数，补传在役标志后输入 `dca3e55e8a60763c` 通过，仅改 Editor 测试。
- 样本未触发第三条同队交锋，未验证长列表滚动或实体鼠标轨迹。多场日、独立录像文件与完整跨年仍单列。

## 12 月 31 日 · 原版滚动区域和日期拖动

[校验表](unity6-calendar-history.sha256) · 运行输入 `a508b4825c6a4bc4`。上面的“未复刻原生拖动惯性”和长列表待验是 12 月 29 日的状态。

- 原版隔离副本 `ChineseCalendarB31` 和 `EnglishFpsLabCalendarB311080` 取本队 22 场中的一场，先看空态，再受控加入 7 条同对手历史仅用于验证滚动。两组 14 张图。原始视口 401 × 133.5，纵向惯性 0.135，实测滚到底偏移 353.5。原界面两个标题显示词条键，迁移沿用简英译文。
- 从 `UICalendar/detail/bg/fighthistory/Scroll View` 转换原视口、裁切、内容区和滚动条，行仍用单独的原 Item。悬停日期显示战绩，滚轮每次两行。左键从日期拖动时可离开日期，松开后关闭，重新悬停回到顶部并清空惯性。浮层不挡日期点击。保留日期、BO、完整历史和新到旧排序，每个系列只记一次。
- `Review-31-0547` 8 组交互通过后，目检发现办公室未虚化。`Review-31-0550` 首组因测试在日历自身查找背景而失败，保留证据。改查紧邻日历下方的实时渲染层，去掉重复深色遮罩。
- `Review-31-0553` 运行 FPS、MOBA 简英 × 720p、1080p 共 8 组，152 次指针操作、80 张图。MOBA 实际档有超过两条记录，检查滚轮翻页、拖出、松手和重入。FPS 检查战绩、战报与录像返回。悬停、滚轮及拖动由 EventSystem 派发，未用实体鼠标。相同输入的 FpsCalendar、FpsPresentation 通过。
- 本项不覆盖同日多场排列和完整跨年。
