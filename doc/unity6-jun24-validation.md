# 6 月 24 日开发版首轮核验记录

> 以下记录对应 `a326de4`。最新分支已实胜 ACGame 和 IBOX，新增压力与训练用例，见[后续核验](unity6-career-followup.md)。

2026-12-12 · 分支 `development/unity6-jun24` · 起点 `eae6284` · 生涯及录像 `5f0d3e8` · 显示修正 `0446db4` · 连续实战 `a326de4` · Unity 6000.3.30f1

**首轮可以从 6 月 11 日的测试档推进到城市决赛。** CrazyPink、KingBilil 已在同一条成长路径连续实战获胜，存档可推进到 ACGame 赛前。ACGame、IBOX 和 LG 仍只有实战败局及胜后剧情样本。尚未完成从新档连续夺冠的验收，暂不发布 `unity6-jun24-preview`。

## 工程基线

| 核对项 | 现场结果和处理 |
| --- | --- |
| 源码 | 远端 main 已含完整迁移源码。新检出在独立工作树，首场景为 `LegacyOpeningLeaguePreview.unity`。旧 main 的未跟踪工程和 Copilot 工作树保持原样 |
| 建队与 Lua | 迁移版的 `LegacyClubBadgeView`、`LegacyCreateClubForm` 和 `LuaConfigLoader` 已有新增逻辑，保留迁移版。早期工作区另有 Windows CrashSight 启动及依赖，留待 F1 单独核对发行配置与采集范围 |
| 资源 | 迁移工作树的字体图集、BG Match 元数据和四个建队预制体未复制。干净工程导入及专项后，共发现 101 个既有资源文件变化，含这六个路径。自动改写与旧工作树的实际差异不能视作完全相同。此次提交排除这些自动改写，仅增加 LG 队徽和日程等显式变更 |
| 基线回归 | 6 月 11 日专项、棋盘、Mirage、标题与 FPS 观战通过。Win64 构建成功，D3D11 初始化后独占全屏切换失败并回退，后台进程未自行退出，已停止。以窗口模式另测开发版 |
| Win64 窗口模式 | 修正标题覆盖启动参数的问题。在 `0446db4` 和 `a326de4` 构建上以 `-force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720` 启动，12 秒后进程有响应，D3D11 初始化成功，未再记录独占全屏回退或运行时异常。隐藏实例无法正常关闭，测试结束后已停止。尚未验证独立包内三模式退出重载 |
| 编辑器异常 | 基线和开发版 Play Mode 日志均有 `UnityEditor.Search.SearchDatabase.EnumerateAll` 索引越界。专项随后输出完成标记并正常退出。保留异常，发行前复查编辑器环境及独立包日志 |

## 本次构建与样本

在 `a326de4` 执行 `-Suite All`。9 项回归和 1 次构建均以 0 退出且有预期完成标记。四项 Play Mode 日志各记录一次上述编辑器异常。所有路径相对 `Program/ESCUnity6`，构建、个人路径和存档不入库。

| 范围 | 结果与证据 |
| --- | --- |
| 领域逻辑 | 4 月生涯、6 月续档、棋盘天赋、Mirage 固定录像通过 |
| Play Mode | 标题设置与资料、选手菜单存档槽、采访工资及直播和 LG 阵容点击、FPS 赛前与暂停及回放通过 |
| 连续实战 | `Route` 复跑两场原阵容胜局，重载后推进到 5 月 27 日。ACGame 后续诊断另行执行，未计入通过数 |
| 本地构建 | `Builds/Check-20261212-172310-590/Win64/ESportsClub.exe`。同目录上一级有构建日志及 `ES2027-Jun24-Win64-a326de4.zip`，归档 149 个文件，已校验 CRC |
| 本地样本 | `Builds/Jun24-evidence-a326de4/` 下的 `inputs` 含 5 月 28 日及 6 月 11 日测试档，`results` 含两场实胜前后档，`manager` 含跨年档和录像，`diagnostics` 含日志。文件校验清单见 `SHA256SUMS.txt`。自动导入补丁仅供本地排查 |

本次 ZIP 的 SHA-256 为 `aad2e624f87fbdbd2a7c907bfa0ea750106aba95517174fdf4e1df3755fa9aee`。5 月 28 日与 6 月 11 日测试档由专项构造，使用过 FFG 胜后样本。6 月 11 日另移除新增字段，检查旧格式能否载入。真实用户旧档迁移以及独立包 MOBA、FPS、生涯三种模式的进出与续玩仍待验证。

## 生涯事件范围

以本机 Steam Build 3483620 的 `career_data`、`strings.pot` 与原工程脚本交叉核对。表内索引从 4 月 8 日算起，存档偏移小 2。新文件 `Assets/Resources/PlayerCareer/Training/june_final.json` 收录 13 个日程、157 个运行时剧情节点、1 场正式赛及 5 个对手角色。采访、工资和常规训练复用已有流程。

| 日期 | 发行表事件 | 实现与检查 |
| --- | --- | --- |
| 6 月 12 日 | `DT_Interview_Root` | 第五次采访独立保存抽签、回答和天梯基数。固定测试题组验证 0 或 300 粉丝 |
| 13、15、19、22 日 | `Dig_15` 至 `Dig_18` | 经验加成 80%。两条路径分别验证本人及成员 18、18、20、17 获奖，旧训练历史索引不变 |
| 14、21、23 日 | 常训 | 保留训练计划和英雄历史，跨日重载 |
| 16 日 | `DT_GiveSalary` 后常训 | 保存发薪时粉丝与金额，测试档 4800G。直播后工资不重新计算 |
| 17、18 日 | `DT_WeekendRest` | 按周末日程进入自由时间，允许正常跨日 |
| 20 日 | `DT_LiveStream_003` | 发行包训练分支按升级经验的 85% 发放，原工程旧资源为固定 1000。三次常规回答合计 120 粉丝。实点并重载首个 +40 回执 |
| 24 日 | `Team_B006`，LG BO1 | Ninboon、Mie、Bouns、QQQ、CreepX，均为 25 级。阵容页点击和重载到偏好页通过。原天赋 55401、25401、15001、45401 已补，50004 复用 |
| 24 日终局 | `END_Defeat` / `END_FInish` → `END_Choose` | 失败回到赛前。胜后样本验证 500G、城市冠军、结局对白及载入后回到赛前，不重复发奖 |

原表还有同日午间 `DT_DTalk_05`、25–30 日的休息和训练（含 `Dig_19`、`Dig_20`）。`END_FInish` 的最后一个 DialogStart 引用 `END_Choose`，三项操作为载入、重新开始和退出。当前按此结束本章，未将后续表行开放为主线。载入操作沿用本项目赛前重试语义。结局实机逐帧对照、其他选择组合、自由时间和天梯局内存档仍需验收。

## 可复跑的比赛结果

- CrazyPink 的独立专项从 FFG 胜后开始。4 月 29 日保留原阵容，配置序号 15、全队操作、优先使用可用天赋并集中攻击。种子 `1831693190`，8 次遭遇，779 步，击杀 13 比 13，蓝方拆毁基地。重载后确认 500G、城市 16 强、聚餐关系 +20 和 4 月 30 日存档。原败局与重试用例保留。
- 固定 BP、只换赛前种子的初次诊断为 60 败。补齐 LG 天赋后，用正常 BP 和战术入口每队试 40 组，共 200 败。再启用全队操作和集火策略，CrazyPink 第 15 组取胜，另外四队各试 16 组未胜。不同组会复用种子，不能当作独立随机胜率。
- 从上述真实 4 月 29 日胜局继续，每天选择当日列表末位训练队，完成 4 月 30 日至 5 月 12 日共 13 场友谊赛，并保存至 KingBilil 赛前。不加点时测试 32 组均未胜。
- 保留上述日程，升级时按 18、3、3、24 投入共 48 点团战。5 月 13 日本人 Lv.17、四名队友 Lv.9，对方五名 Lv.13。第 21 组种子 `482084547`，8 次遭遇，第 687 步 11 比 9 拆毁 KingBilil 基地。7700G 增至 8200G，重载后第二次确认被拒绝。再打 13 场友谊赛，读回 5 月 27 日 ACGame 赛前。
- ACGame 前本人 Lv.22、四名队友 Lv.12，对方五名 Lv.17。自动禁选第 1–48 组和自定义优先禁用英雄 8、4、12 的第 1–160 组均因己方基地被拆而败。对比各自前 48 组，平均击杀差由 −10.27 变为 −7.29。26 场新增友谊赛全部落败，下次优先比较可击败的训练队与当前末位训练队的实得经验、队友等级和首胜奖励，再验证装备技巧。保留相同赛前种子与对手，不改能力或终局。
- LG 的专项种子为 `743183925`。实战终局由模拟生成。败后验证不发奖和重试，再用 FFG 终局样本独立检查胜后分支。测试输入可能包含此前的剧情样本，不能替代一份全流程自然获胜档。

## 复跑

从仓库根目录运行。脚本会建独立的 `Builds/Check-*` 输出目录，保存提交号及每项日志。关闭占用同一工程的 Unity 实例，路径不同时传 `-Unity`。脚本同时检查进程退出码和完成标记。

```powershell
$check = './Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1'
& $check -Suite All
# 以下命令适合单独复跑
& $check -Suite Domain
& $check -Suite Play
& $check -Suite Replay
& $check -Suite Route
& $check -Suite Build
```

`a326de4` 的 `Route` 可独立从 4 月跑到 5 月 27 日，不调用 `WriteWinReceipt` 生成上述胜局。其输出 `ACGame inputs` 可以直接作为下文的 `<acgame>`。实战搜索单独执行。用 `Inputs` 日志中输出的目录代替 `<inputs>`，用 `Training` 日志中的目录代替 `<trained>`。指定范围内未找到胜局时 `Live` 以非零状态退出，检查日志的 `LIVE` 行。每组日志记录双方位置、成员、等级、英雄、天赋、技巧、职责、禁选、战术、种子和终局。首个胜局保留赛前文件、待确认回执和确认后的存档。不要指向个人存档目录。

```powershell
& $check -Suite Inputs
& $check -Suite Live -Inputs '<inputs>' -Team CrazyPink -First 15 -Trials 1 -Focus
& $check -Suite Training -Inputs '<inputs>' -Team KingBilil -Invest
& $check -Suite Live -Inputs '<trained>' -Team KingBilil -First 21 -Trials 1 -Focus
& $check -Suite Live -Inputs '<acgame>' -Team ACGame -Bans 8,4,12 -Trials 160 -Focus
```

FPS V1 固定输入在 `Assets/Editor/mirage-v1.json`。从文件重播得到 16 比 13、1681 步、4 条指令和摘要 `EBE4F64BA51A723B`。另跑 `LegacyOpeningRegularSeasonValidation.ValidateFpsContinuingCareer`，2024–2025 年 88 场玩家比赛、440 场 AI 比赛与 2026 年 1 月重载通过。V2 规则及旧版播放分派尚未实施。
