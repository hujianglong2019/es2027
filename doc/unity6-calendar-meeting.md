# 经理日历的交锋记录

2026-12-29 · [界面清单 UI08](unity6-ui-restoration.md) · [本机证据摘要](unity6-calendar-meeting.sha256)

悬停单场比赛时，卡片下半区显示这个对手的已完赛交锋。原版 `UICalenderDayMatchItem` 对应 `UICalendar` 的 `detail/bg/fighthistory/Scroll View/Item`。用 `convert_club_panels.py --calendar-meeting` 单独转换这一行的 8 个对象，沿用赛事图、分隔线、双方队名和分色比分。每页两行，滚轮换页。新增日期、BO 和空历史提示。保留迁移字体和滚轮分页，未复刻原生拖动惯性。

## 实测

- `Review-29-2250` 使用输入 `25276aff2c31eabd`。FPS 英文 720p、中文 1080p，MOBA 中文 720p、英文 1080p，共 4 组、72 次点击、34 张截图。载入经理档，进入日历，以 EventSystem 派发悬停，检查交锋行和射线目标，再操作历史、战报或回放并返回。截图 `FpsArchiveMeeting` 的 Cruise Challenge Cup 16-9 和 `MobaArchiveMeeting` 的季中冠军赛 BO5 当前 0-2、此前 BO1 1-0 互相独立。
- Presentation 覆盖未交锋时的空态。FpsCalendar 还验证联赛 22 轮、日历 19-17、队员详情五项能力和存档恢复。首次在旧测试反射调用中缺少退役参数，补传在役标志后输入 `dca3e55e8a60763c` 通过，仅改 Editor 测试。
- 样本未触发第三条同队交锋，未验证长列表滚动或实体鼠标轨迹。多场日、独立录像文件与完整跨年仍单列。
