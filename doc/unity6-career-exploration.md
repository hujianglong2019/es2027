# 第一章外出与选手状态

## 1 月 2 日　训练室当面拜访赵峰

发行版 3483620 的 `DT_CommonNight_Teamclub` 从节点 2 赵峰问候进入节点 4 五项选择。原工程 `UICareerDialogue.prefab` 开启 `skipOnInput` 和 `waitForInput`，`UICareerDialogue.cs` 逐字展示，选项出现时隐藏人物立绘。对照隔离发行包 4 月 14 日晚 `NativeUI/Test/ChineseEveningCoachC30` 的 Club、Coach 和 Chat0。

从训练室点赵峰头像，显示立绘与简英问候。字未出完时点按先显示全文，再按进入五项选择。上下键跳过隐藏和不可选项目，回车或空格确认，Esc 返回训练室。选择交谈后依次显示两句台词，返回原地。关闭天梯或研发回到教练菜单。日程快捷入口保留赛前准备。问候不另存进度，重开沿用上次实际存档的地点。

轻编译三项通过（警告 8/8/1）。临时 .NET 测试沿用 35 份剧情副本，以替身提供 Unity 资源、JSON、语言和随机接口，490 项断言通过，含 68 项地点、问候、选项文案和未改档检查。未启动 Unity 或游戏。

Win64 简英待验。将 02C 导入的独立 `April10Room.json` 副本放到测试包 `Samples/Night5.json`，运行 Night5。4 月 10 日晚宿舍 → 基地 → 训练室 → 赵峰 → 点显全文 → 回车 → 下键 → 鼠标点交谈 → 两句后返回 → 再点赵峰 → Esc。检查 TrainingRoom、Greeting、Coach、HoverCoach、Chat0、Chat1、ChatBack 及读回宿舍。NightMap 仍使用 FreeEvening，另验日程备战入口。

## 1 月 1 日　状态页五项属性

原 UICareerStatusPanel 的六角图适合德智体美劳的短标签。22:06 普通版载入 6 月 11 日旧档，英文 Intelligence 越过图形，逼近进度条。在 1fbd990d 中英文全称和可用进度改在原条形图上方分列，等级标记随进度条移动。简中保留六角图内的短标签。原规则和数据未变。

2221 Career，输入 246273b0244755b7，FreeNoon 与 FreeEvening 简中和英文 720p、1080p 全部通过。共 8 段、270 次指针、144 图。逐行检查原图、全名、进度分数、单行字符与边界。复核 FreeNoonStatus、FreeEveningStatus，见[156 项校验](unity6-career-traits-fit.sha256)。

## 1 月 1 日　从关系列表查看天赋实际效果

`bca0b5a9`。对照 UICareerRelationLevelResult.cs:108–114、UICareerNavRelationTalentItem.cs:25–31 → EMCareerUtility.GetTalentDescription。关系列表和升级结果都显示目标、数值公式和持续时间。杨小石 10 级 P 型刻痕显示 50 + (物攻 + 魔攻) × 射手技巧 × 0.3，自身物攻提升 20%，持续 20 回合。护盾以 EMMobaWarChessRoleBuff.OnStart 及战棋实际容量为准，保留选英雄时的效果预览。

[Rank10、RankReload、Rank2、Rank3 和英雄图鉴](unity6-relation-talent-effects.sha256) 输入 `8c190c07676518f5`，Review-01-1434 共 12 段、435 次指针、80 图。10 级和重开覆盖简英双尺寸。另按 26 项天赋 × 两语 × 两页核对 104 份文本。

## 1 月 1 日　对手头衔及工资加成

`04526c2e`。原 UICareerNavStatus.cs:68 读取对手的 _title。原图中的「城市冠军」是头衔，保留原始值，增加归属提示。工资加成和粉丝数按 SNS 紫底斜角向内对齐，ESC 与日程复用同一处。原问题见 [hd40 实图索引](unity6-jan01-desktop-1357.sha256)。

Review-01-1422，`e76a7bc00a753e0c`。CareerRoster 简英 720p、1080p 四段，查对手名与头衔、角标安全区、粉丝与实际工资加成、返回我的选手。见 CareerRosterStatus 和[清单](unity6-status-and-opening.sha256)。

## 1 月 1 日　晨练的英雄提示

`9acb31c4`。原 UICareerChampionScroll:163 和 HeroSelectSlot:30 都经过 ChampionItem:101–102 走 ChampionHint:15。英雄池与已选格接回同一份 `hero_hint`。选中前后名称、射程、移动、定位与能力一致。提示不拦指针，移开、打开详情或撤下英雄会收起，不写存档。

Review-01-1251，`c48d5b370c89db72`。MentorTrain 简英各两档，PlanTrain 英文 720p、简中 1080p，6 段均过。PoolHint 与 SlotHint 能看到同一英雄和 1.5 格射程。[192 次指针、72 图](unity6-mentor-champion-hint.sha256)。

2026-12-28 · [离线清单 A08、A17](unity6-offline-checklist.md) · [Win64 预览](unity6-dec28-preview.md) · [证据清单](unity6-career-exploration.sha256)

第一章日历进入「外出」后先到训练室。Q 退到基地，再退到城市。按时段显示能去的地点。Esc 打开状态菜单，可以查本人、战队、英雄、关系、背包或设置。取消设置和逐层返回保留出发地点。右下另保留回日程入口。

## 原版与改动

- 参照本机原版运行的训练室、网吧、地图和状态页，按原 UI 源文件和 ArtAssetIndex 复核。还原时间、当前状态、交互、访客、下场比赛、导航和底栏的组合。原图和脚本共用的按钮用当前剧情状态和开放时间驱动。迁移脚本 `Migration/Validation/convert_career_exploration.py` 验过 6 个面板和 14 张人物头像。
- 地点列表改为在图上点击。恢复原地点按钮、开放条件、按 Q 返回及场景内访客。训练室可以访问教练。保留原画自带的暗色区域，关闭 15 张 JPG 的最近二次幂缩放，避免将 16 比 9 的画面挤为 2 比 1。状态页展开时收起下层时钟、访客和行动按钮。
- 修复状态的等级、选手位置、英雄名称、熟练度和技能等级缺字问题。日期与倒计时独立排版，语言调整见 [L039](unity6-localization-review.md)。原版参考常用 4 月 10 日，新版检查用 4 月 14 日，不比较特定队员、时段、剩余天数和用户数据的像素值。

## 本机复验

使用同一份 `ee7d2e1e458d1e51` 输入，共 3,852 个文件。Teams 通过 PCalendar、PCoachScout、POverview、ChessView 和 CareerLadder。Visual 使用独立产品名，Release 构建常规包。没有启动常规包碰触个人槽。

| 输入 | 操作和检查 |
| --- | --- |
| 原版 | 中英各 5 张 720p 和 3 张 1080p，含基地、城市、午间、状态和晚间。仅作为渲染参照，原版工具在图形关闭阶段异常，不记作正常退出。 |
| 独立测试包 | 从实际推进到 4 月 14 日的日历数据分别导出午间和晚间。标题继续 → 外出 → 训练室 → 基地 → 城市 → 网吧或深夜酒吧 → 手机 → 状态 → 个人资料 → 本队 → 设置取消 → 英雄 → 关系 → 背包 → 原地点 → 城市 → 基地 → 训练室 → 原日程。核对图上按钮开放、日期间隔、文字实际可见、停留地点和浏览前后存档字节相同。 |
| 结果 | 午间与晚间各跑简中、英文的 1280×720 和 1920×1080，8 个进程各 12 张。英文 1080p 晚间首跑在第一张等待超时，20:29:46 在同一构建重跑 12 张齐全。第一次输出排除在成功证据之外。 |
| 范围 | 96 张截图都检查了文件与尺寸，抽看训练室、菜单、资料、地图等关键页。仍需逐项比较过场动画、人物对话、奖励、跨区购买和长文本。未据此认定整章或全部 UI 通过。 |

证据清单的 130 个文件相对 `Program/ESCUnity6/Builds/Session-20261226`，含 16 张原版图、96 张新版图、8 份独立进程记录、5 份编辑器记录、两份构建记录与三份源清单。原图和运行记录保留本机。

## 12 月 29 日 · 从日历直接进入场景

新到午间或晚间就显示训练室。旧剧情已有当前位置时保留地点。电话、比赛、收据和未完对话仍然优先。右下角“返回日程”只切换界面，“结束自由时间”进入当天晚间，“休息”结算当天并换日。三者分开，查看菜单和换区不改变日期或存档。对话时隐藏跳时按钮，宿舍、训练、餐馆仍走各自的结算规则。

队员页补上雷达图标题，用原版场景按钮和快餐图标打开食品选择。1080p 下 Unity 会将当前值的首选宽度取整，斜线换行后只剩上限可见。已允许当前值单行完整排版，简英两种分辨率逐项检查标题、精神、压力和上限。

[证据清单](unity6-career-direct.sha256)含 193 项。原图和运行记录留在本机，相对路径从 `Program/ESCUnity6/Builds/Session-20261226` 开始。

| 输入 | 操作与结果 |
| --- | --- |
| `62685a69002fb542`，Review-29-2029 | 16 次隔离 Win64 启动、344 次点击、171 张图。FreeNoon 和 FreeEvening 覆盖简英 720p、1080p，训练室 → 城市 → 社交 → 队员 → 设置 → 返回日程 → 重进 → 时段推进。午间核同日进入晚间，两条路线均核日期只加一天。其余 8 次含研发、午睡、食品使用和重载、训练商店、答题重载与电话。抽查队员图，全部截图检查文字节点并核散列。 |
| 同源编辑器 | 采访、工资、宿舍和研究经过真实指针。日历测试遇到编辑器单帧超过滑入动画，未将失败运行算作通过。 |
| `88249ebfd504da56` | 调整编辑器电话检查，在动画开始期间验证点击无效，等到控件就绪后再点。PCalendar 通过。运行时界面代码与上述构建相同。 |

这是自由活动入口和指定操作的证据。全章分支、更多旧剧情节点及常规用户目录运行仍待独立复验。

## 12 月 31 日，外出地图、教练和宿舍结果

- 原版 `NativeUI/Test/{Chinese,English}{DayMap30,EveningMap30,EveningCoachC30,EveningBed30D,EveningPC30D}{,1080}` 共 20 组、184 图。白天 City、Street、Venue 对照从基地到美食街与工作餐，晚间 Venue、Coach 对照酒吧和训练室。原版自由活动教练有五个选项，备战需要返回日程。原版部分对白在英语环境中仍为中文，按动作和布局核对。宿舍以 Bedroom、Ability、Value、After 核对电脑和床。
- `Review-31-0012/Standalone/Screens`，Ledger 输入 `1e49abcc47e3e0d8`。DayMap、NightMap、NightPC 及重载、NightBed 及重载均有简英各 1280×720 和 1920×1080 的通过记录。核对地区与城市切换、返回及点击，包含 DayMapStreet、DayMapVenue、NightMapVenue、NightMapCoach、ChatBack、ScheduleCoach、Prepare、Recap。新版保留日程内的备战入口。四组对照无按钮重叠或裁切。UI39 对应导航、进场和教练回流，不推及所有日期与随机事件。
- 首轮中文 1080p 床铺读回未在减压数字消失前截到该步，断言失败，准确原因尚未确定。用相同程序与同一输入重走存读，证据另存 `Review-31-0012-bed`，原失败日志保留。主组 22 段及补测 2 段合计 318 次指针、220 图。另用 `Review-31-0018` 输入 `d2b779e626d355b1` 复验这两段，15 次指针、8 图。两次均过，未改断言。见 [473 项证据](unity6-outing-navigation.sha256)，相对 `Program/ESCUnity6/Builds/Session-20261226`。
