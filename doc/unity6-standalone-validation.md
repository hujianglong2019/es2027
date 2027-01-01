# Win64 三模式跨进程存读档核验

## 1 月 2 日　Windows 默认图形接口与退出

普通程序 04:27 默认 D3D12。签约、看阵容并回主场后关窗，Unity 日志已显示输入系统关闭，退出码却是 3221225477。Windows 事件 1000 记录了该实例的 D3D12Core.dll、c0000005。只看游戏日志或添加 `-force-d3d11` 会漏掉这个结果。同一包指定 D3D11 读回副本并查合同，退出码 0。这里只说明本机复现和规避，不能断定驱动根因。

`46698d15` 仅将 WindowsStandaloneSupport 默认接口设为 Direct3D 11，沿用一直执行的 QA 后端。`98ae89c8` 去掉脚本中的强制参数，检查日志所示接口和退出码。用普通程序复跑时也不要加 `-force-d3d11`。04:37 版默认运行后签约、关窗、重开均返回 0。[桌面复核](unity6-jan02-preview.md)含首次异常和成功复测，避免用后一次覆盖前一次。

[14 项校验](unity6-win64-graphics-defaults.sha256)相对 `Builds/Session-20261226`。Review-02-0445 的全新隔离包用 Invoke-StandaloneChecks.ps1 跨进程存读 MOBA、FPS、Story，含 Train V3。6 次均使用程序默认 D3D11，逐次读回测试音量 0。

## 1 月 1 日　静音执行

`d1819cba`。Invoke-Unity6Checks.ps1 加 `-noaudio`。Invoke-StandaloneChecks.ps1 校验独立 Win64-Test 产品标识后，随每次启动轮询 Windows Core Audio。只将本次子进程独占的播放会话音量设为 0 并读回，运行中继续检查设备切换。不动系统总音量、其他进程及普通玩家配置。没有单独的音频会话时输出未验证警告，不将其记作已静音。音量从发现会话起生效，未做听感验收。

[Win64 实测](unity6-quiet-player.sha256)基于 23:44 版同输入 `cfe0ef941387c424` 的新测试包。按仓内脚本运行 MOBA、FPS 和生涯的保存与重读，6 次均读回 0，跨进程状态一致。两份 PowerShell 脚本语法检查通过，助手在 Windows PowerShell 和 PowerShell 7 下均能编译。另验无音频的临时进程没有误报。本次 23:00 的 Editor 集中回归也逐日志核实启动参数包含 `-noaudio`，当时使用的是隔离副本的启动脚本。

> 本文记录 `80eadc4`。后续已完成旧档至 LG、退出确认、邮件核对和跨环境回放，详见[B6 候选包记录](unity6-jun24-candidate.md)。

2026-12-12 · `development/unity6-jun24` · Unity 6000.3.30f1

本轮对应[实施计划](unity6-execution-plan.md)的 A2。前一轮的[城市冠军路线](unity6-career-champion.md)使用编辑器模拟器。本轮独立启动 Win64 包，通过游戏的标题和存档按钮事件执行，进程调用 `Application.Quit` 正常退出。第二个进程重新经过启动画面和标题，再次读取同一存档。每次均要求退出码为 0、日志完成标记正确、读回信息一致。

## 在独立包复现的两个问题

### FPS 跨年档进不了俱乐部

2026 年 1 月 1 日的 FPS 档在联赛层可恢复，独立包从标题继续时却报 `Missing original coach option label 'STRINGS.CONFIG.POSITION_MOBA.IGL'`。教练界面把 FPS 的指挥位拿到 MOBA 表中查询，导致主页加载中断。建队页的五个 FPS 位置也一直显示问号。

`bf11c3d` 让[教练界面](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningCoachView.cs)和[建队页](../Program/ESCUnity6/Assets/Scripts/Club/LegacyTeamInitView.cs)复用既有的 [FPS 位置名称](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningFpsPresentation.cs)。独立包逐项检查突破手、辅助、自由人、指挥、狙击手，并用同一份跨年档恢复、另存和重启。MOBA 档仍允许缺少 `game` 字段。原始失败日志在 `Builds/Check-20261212-211131-654/Standalone/FPS-save.log`。

### 选手生涯跨日存档正常，画面没有正确翻页

`bf11c3d` 已能从 6 月 11 日晚推进到 12 日并再次读回。检查 `Builds/Check-20261212-211627-531/Standalone/Story-save.log` 时发现 26,495 条动画采样错误。日期和时间动画都需要在独立包的采样根对象上挂载 `Animator`，原预制体没有这个组件。编辑器专项未复现。

`80eadc4` 在[日历切换](../Program/ESCUnity6/Assets/Scripts/Club/LegacyPlayerCareerSettlementView.cs)创建时补上缺失组件。回归追加两项位移断言，要求日期栏横坐标低于 −190，时间遮罩横坐标超过 2200。遇到采样失败、经理档恢复失败或异常日志即判失败。

## 复跑

使用[构建脚本](../Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1)和[跨进程检查](../Program/ESCUnity6/Migration/Validation/Invoke-StandaloneChecks.ps1)。在仓库根目录执行，每次使用新构建，关闭占用同一工程的 Unity 实例。

```powershell
$project = './Program/ESCUnity6'
& "$project/Migration/Validation/Invoke-Unity6Checks.ps1" -Suite IsolatedBuild
# 将下面的目录换成上一步输出的 Check 目录
& "$project/Migration/Validation/Invoke-StandaloneChecks.ps1" -Build "$project/Builds/Check-..." -Inputs "$project/Builds/Jun24-evidence-a326de4"
```

- `8b94976` 起可构建独立测试包。`IsolatedBuild` 生成唯一的 `ESCUnity6-Test-<GUID>` 产品名，构建后恢复工程设置。脚本检查 `app.info` 并拒绝复用已有测试目录。隔离包使用独立的 LocalLow 目录和偏好设置。
- [验收入口](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningPreview.StandaloneCheck.cs)仅在指定构建定义和命令行参数时运行。通过场景中的按钮事件驱动。未覆盖鼠标命中、分辨率适配或菜单退出确认框。常规 `Build` 和 `All` 不编入测试入口。
- 输入为[第一轮的本地归档](unity6-jun24-validation.md)，需 `manager/fps-january-2026.json` 和 `inputs/June11/legacy-player-career.*.json`。前者来自长期联赛专项，后者是旧格式剧情测试档。MOBA 样本由固定种子建队并保存赛季起点。5 月 28 日剧情样本、6 月 11 日旧档、跨年档和 Mirage 旧录像的来源与限制见首轮记录。样本和构建均留在本机。

## 最终结果

`80eadc4` 隔离包的六个进程均通过。下表列出本机实测，游戏日期为存档中的日期。采访题组由游戏选择，后续复跑允许在 6 月 12 日抽到不同题组，同一对保存和读档必须完全一致。

| 模式 | 保存 / 重载进程号 | 测试路径 | 两次读数 |
| --- | --- | --- | --- |
| MOBA | 52032 / 54224 | 标题继续，进入俱乐部暂停菜单，另存为 Standalone MOBA，退出后重启继续 | Season Test，2017-01-19，种子 17729，同一槽 |
| FPS | 46260 / 33928 | 跨年档从标题继续，另存为 Standalone FPS，退出后重启继续 | FPS 2025 Test，2026-01-01，第 3269 天偏移，种子 1729，同一槽，398 条赛果一致 |
| 选手生涯 | 50604 / 9172 | 从标题选取 6 月 11 日晚的旧档，推进一天，翻页后退出，再选同一档 | 2017-06-12，`interview:2:start`，14100G，旧档版本仍为 0 |

日期栏最低横坐标 −200，遮罩最高横坐标 2280.629。六份独立包日志未发现上述错误。逐个比较进程前后的 JSON 快照，三份目标手动档均保持一致。FPS 自动恢复档唯一的内容变化是第 398 条比赛邮件的 `read` 从 false 变为 true，未改写赛果。后续在 B6 人工检查邮件是否实际展示、何时应标为已读。测试前后默认目录四份存档的 SHA-256 均未变化。

| 交付物 | 本机位置（相对 `Program/ESCUnity6`） |
| --- | --- |
| 6 份日志、32 份存档快照、提交号和校验清单 | `Builds/Check-20261212-212022-916/ES2027-Jun24-A2-80eadc4.zip` |
| 常规 Win64 开发包 | `Builds/Check-20261212-212155-100/ES2027-Jun24-Win64-80eadc4.zip` |
| 4 项 Play Mode 复测 | `Builds/Check-20261212-212240-767` |

常规包包含 149 个文件，压缩包 CRC 通过，SHA-256 为 `f7e0516be8eb687771947e4efb77d96db95c05d539f0111a8001c3739afa4f47`。核对产品名为 `ESCUnity6`，运行程序集没有 `RunStandaloneCheck` 入口。后台窗口模式启动后 D3D11 初始化成功，12 秒时进程响应正常，脚本结束了该诊断实例。

此前 `5ad094d` 跑过 `All`。修复后在 `80eadc4` 重跑独立包、构建和四项 Play Mode，均通过。四项 Play Mode 仍各记录一次基线已有的 `UnityEditor.Search.SearchDatabase.EnumerateAll` 越界异常，独立包未见同类异常。没有把前一提交的全套结果当成当前提交的新一轮全套验收。

**A2 跨进程专项通过，B6 未发布。** 电脑操作工具未能建立可操作的游戏窗口。仍须在常规包实点标题、检查退出确认和显示效果，跑完 6 月 11 日旧档至 LG 的后续赛程，并核对新档、录像和同日收支。参见[下一步](unity6-execution-plan.md#1-从哪里开始)。
