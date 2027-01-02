# 经理日历的交锋记录

## 1 月 2 日　从日期进入联赛或同日对局

4f41f11a 对照 UICalenderDay.ShowMatch、UICompetitionIcon、UITMPTextSelector。原日历的简称关联赛事，对手名称关联球队。常规赛单场现可分别点简称、对手和日期，空日与多赛日不抢点击。工具栏的待赛入口沿用 game_main/Btn_Next，移到导航与继续游戏之间。页签复用 UICenter/TabsBg 的图和文字，叠加入口沿用迁移版功能。

- [原版日历](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseCalendarB31/Calendar.png) · [原版联赛赛程](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/ChineseLeagueDesk31/LeagueSchedule.png)。同日其他场次为扩展入口，用 league_competition 的原赛程行显示时间、队徽、队名、排名和比分，两边均能下钻到选手后返回。FPS 只存胜负的多图后台赛不推测分数。
- 输入 `978ff50e07319cef`。MOBA、FPS 各简中 720p 和英文 1080p，4 段 378 次输入、242 图。先查已赛五场，再查未来同日五场，旧分数已清且没有提前生成比赛结果。另有早期输入 `7a26701fa1715b63` 的 FpsCalendar 编辑器通过。[普通版复走](unity6-jan02-preview.md) · [底栏](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/MobaTableCalendarBack-zh-1280x720.png) · [联赛](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/FpsTableCalendarLeague-en-1920x1080.png) · [同日](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/MobaTableOtherMatches-zh-1280x720.png) · [未赛](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1408/Standalone/Screens/FpsTableUpcoming-en-1920x1080.png) · [259 项校验](unity6-jan02-calendar-links.sha256)。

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

## 12 月 31 日　杯赛和本队比赛在同一天

原版 `UICalenderDay` 只有一场比赛的悬停详情，`UICalenderDayMatchItem` 是过往交锋。迁移版的多场选单属于扩展，之前只列三列文字。这次复用 `UICalendar/detail` 原框、赛事区、双方队徽、队名与比分，横向排列以容纳上海杯首日四场。`cuplogoBg` 按徽标后缀读取 11 张配套底图中的一张，避免统一浅底冲掉青年杯白标。

- 已报名赛事与俱乐部赛程重合时，日期左侧的小杯徽进入当届签表，日期主区域按场次进入备战或战报。无本队比赛时仍用原整格。翻月返回不丢赛事。比赛名可分两行，保留 AI 入口，已完成场次只在队徽旁显示一次最终比分。
- FPS 在 2017 年 1 月 22 日打开两场同为 08:00 的比赛。先看 16–9 的友谊赛战报，再回日历打开系列 1–1 的游轮挑战赛半决赛，继续第三图。前场只有比分，画面注明没有选手统计。打开签表、看战报和返回都不推进日期或改变资金。MOBA 在 2 月 15 日从青年杯签表返回同日半决赛，继续选禁、比赛与回看。
- 编辑器 Cups 覆盖上海杯的 4 场与 3 场比赛日，按独立比赛对象区分同一时间的场次，核第二场选禁读回、前两场战报、待处理邮件与第三场的入口。第一次核对因仍借用旧构造与单行对手文字失败，更新为分开核对两队、赛事、赛制和操作状态后通过。

| 版本与输入 | 本机隔离记录 | 范围 |
| --- | --- | --- |
| `9045642f` · `69006c36f5f174dc` | [Review-31-0945](unity6-calendar-cup-links.sha256) | FPS 和 MOBA 简中、英文各 720p 和 1080p，8 段、576 次指针、384 图。验证入口，仍为旧多场列表。 |
| `c98ce207` · `323e4dabeb87ad52` | [Review-31-0959](unity6-calendar-same-day.sha256) | 同四组尺寸语言 8 段、592 次指针、392 图。双队徽详情及先看战报再备战，编辑器 Cups、FpsCalendar。 |
| `48ec0bff` · `9cfadf726048e98b` | [Review-31-1006](unity6-calendar-cup-art.sha256) | 两项目各简中 720p 和英文 1080p，4 段、296 次指针、196 图。原配底图，编辑器 CupPreparation 和 FpsCalendar。 |
| `e733a87b` · `f29024d6a6062f77` | [Review-31-1015](unity6-calendar-captions.sha256) | 两项目各简中 720p 和英文 1080p，4 段、296 次指针、196 图。核完整赛事名和单一比分，编辑器 FpsCalendar。 |

查看 `Standalone/Screens` 下的 FpsCupDualDay、DualCup、DualMatches、EarlierReport、DualReopen 和 MobaCupDualDay。前一版 `bd8ecc8a147f4f26` 通过 FpsCalendar 与 FpsPresentation，Win64 英文长标题仍漏末词，被新增的可见字数检查挡下。此轮补两行显示后复测。校验清单相对本机 Program/ESCUnity6/Builds/Session-20261226。实机输入经 EventSystem 派发，实体鼠标与最后同版集中回归另计。
