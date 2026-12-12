# B6 · 6 月 24 日 Win64 内部候选包

2026-12-13 · `development/unity6-jun24` · 代码 `149b72e` · Unity 6000.3.30f1

**自动验收通过，常规包的桌面操作待验。** 6 月 11 日旧格式样本从标题续玩到 LG 败局，重启后能重试。同一程序另载入[冠军路线](unity6-career-champion.md)的新版 LG 开赛档，打出胜局并验证重启和回退。两条线路的成长历史和训练选择不同。没有把旧档记为夺冠，也没有写入指定胜负。

## 可以直接检查的文件

均位于本机工程 `Program/ESCUnity6/Builds/Check-20261212-233422-743/`。Git 跟踪源码、验证工具和报告，构建与样本留在本机。

| 文件 | 内容 | SHA-256 |
| --- | --- | --- |
| `ES2027-Jun24-Win64-149b72e.zip` | 常规包，解压后运行根目录的 `ESportsClub.exe` | `7d685d0a5728be4f22247712e16e8919021320edebf859c04a8a9019cfed7c7f` |
| `ES2027-Jun24-B6-149b72e.zip` | 样本、15 份进程日志、103 份存档快照、两份逐帧数据和校验清单 | `fbb636787173936dd680119f1410e23ad97a4f37276677bbc9db8b67c1830957` |

常规包已检查 CRC，解压后的 149 个文件逐个与构建目录比对一致。产品名 `ESCUnity6`，运行程序集不含隔离包验收入口。以 1280×720 窗口模式从解压目录后台启动，D3D11 初始化成功，12 秒时进程响应正常，脚本停止了该诊断实例。启动前后默认目录的四个 JSON 存档哈希相同。

## 生涯实测

日期为游戏内的 2017 年。实际日志位于 `Program/ESCUnity6/Builds/Check-20261212-233313-775/Standalone/`。表中每一行在独立进程中开始，部分行还包含一次重新启动。旧档来源为第一轮回归的剧情样本，未写入阵容版本。胜局输入是 B5 保存的 `.json.prepared`，开赛时尚无 LG 赛果。

| 日程与输入 | 实际结果 | 可查日志 |
| --- | --- | --- |
| 6 月 11 日晚旧档 | 从标题选取，跨日到 12 日第 5 套采访题，钱 14100G，粉丝 1300。重启后题组相同 | `Story-save`、`Story-reload` |
| 12–16 日 | 采访得 300 粉丝，训练后到工资回执。一次入账 4800G，余额 18900G | `Preview-pay` |
| 16–20 日 | 从已领工资的回执继续。直播第一轮加 40 粉丝，读回 1640，资金不变 | `Preview-stream` |
| 20–24 日 | 直播剩余两轮再加 80 粉丝。确认 LG 首发、禁选、职责、天赋和战术。10 场棋盘遭遇，第 487 步败，击杀 0–19。余额 18900G | `Preview-loss` |
| 24 日败局 | 重新进入结局并选重试。读回 `may:lg:morning:6`，余额仍为 18900G | `Preview-retry` |
| 24 日另一份开赛档 | 从 19600G 开始，实际完成 8 场遭遇，第 675 步胜，击杀 12–8。确认后 20100G | `Preview-win` |
| 24 日冠军菜单 | 重启后仍为城市冠军和 20100G，回退后读回赛前 19600G，头衔已撤销 | `Preview-rollback` |
| 4 月 8 日新档 | 建立角色 Pilot，阵容版本 3483620，存至 `invite:40`，重启后继续到 `invite:42` | `Preview-new`、`Preview-resume` |
| 标题退出 | 先取消退出，再打开确认框并确认，通过应用实际退出事件判定 | `Preview-exit` |

**平衡性观察。** 旧档在最后八次训练都选择英雄 1，未安排额外晚间比赛，输到 0–19。新版冠军路线此前打过 65 场友谊赛、46 场天梯，成长和阵容版本均不同。单次对比无法判断难度是否异常。后续若调平衡，应使用相同版本、成长与对战条件，分别改变一项输入。本轮没有调低 LG 难度。

## 经理、录像与财务

- MOBA 在 2017 年 1 月 19 日另存并重启。FPS 在 2026 年 1 月 1 日另存并重启。两份样本的存档槽、俱乐部、日期、种子和账本保持一致，FPS 保留 398 条赛果。
- [A2 记录](unity6-standalone-validation.md)提到的第 398 条比赛邮件对应赛季 `2025001011`、比赛 126。加载后邮箱确实打开该结果面板，自动恢复档只把这一封从未读改为已读，`acknowledged` 仍为 false。手动档未变，未发现后台代为确认。保留原有行为。
- 财务专项核对工资重复确认、建设、转会与签约收支、赛季对账和旧版账本结转。跨年档的历史支出未在重启后重复记账。
- **修复 V1 录像评分差异。** 独立包首次复播 Mirage 时比分和步数正确，摘要却为 `F651FDE9CBB5057E`。比对 1682 帧，首处差异在第 97 步。16820 个评分中 35 个各差一个单精度浮点间隔，其余记录字段都相同。定位到第一项比值的中间精度，现按编辑器旧版先把三个比值分别舍入为单精度，再按原权重加总。保留旧录像、版本、基准值和比赛规则。
- 修复后编辑器、Win64 和修复前编辑器的帧记录逐字节相同。固定录像仍为 4 条指令、16–13、1681 步，摘要 `EBE4F64BA51A723B`。含初始帧的文件 SHA-256 为 `dea8661bf48b5cfbd7c13966fa5d5198c37a463186ea3d60f7904e2b58908e27`。对照范围是[现有摘要覆盖的字段](../Program/ESCUnity6/Assets/Scripts/Club/LegacyMirageValidation.cs)。

## 复跑

在仓库根目录运行 PowerShell。关闭占用同一工程的编辑器。将证据包解压到空目录，`$fixtures` 指向里面的 `fixtures`。两个构建命令各输出独立的 `Check-*` 目录，分别填入下面的变量。

```powershell
$check = './Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1'
& $check -Suite All
& $check -Suite IsolatedBuild
$regular = '<All 输出目录>'
$test = '<IsolatedBuild 输出目录>'
$fixtures = '<证据包解压目录>/fixtures'
& './Program/ESCUnity6/Migration/Validation/Invoke-StandaloneChecks.ps1' -Build $test -Inputs $fixtures -ChampionEvidence $fixtures
Get-FileHash -LiteralPath "$regular/mirage-frames.txt","$test/mirage-frames.txt"
```

[独立包脚本](../Program/ESCUnity6/Migration/Validation/Invoke-StandaloneChecks.ps1)检查产品名，拒绝复用已有测试目录。省略 `-ChampionEvidence` 只跑三模式的六次启动。使用旧归档时，`-Inputs` 指向首轮带 `inputs/June11` 和 `manager` 的目录，`-ChampionEvidence` 指向 B5 带 `results/LG/*.json.prepared` 的目录。题组由游戏选择，必须验证同一次存档在重启后保持同一题组。

本次 `All` 通过 8 项逻辑与财务检查、4 项 Play Mode、2 条连续赛程及常规 Win64 构建。四项 Play Mode 各记录一次原有的 `UnityEditor.Search.SearchDatabase.EnumerateAll` 越界异常，已保留日志。15 次隔离包启动均正常退出，未见相同异常。隔离包用 [Unity 界面射线检测](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningPreview.PreviewCheck.cs)验证 376 次按钮点击的首个命中对象，角色文本由脚本填写，比赛通过[合法棋盘指令](../Program/ESCUnity6/Assets/Scripts/Simulation/LegacyCareerBoardValidation.cs)自动打完，部分跨日动画加速执行。

## 发布前剩余验收

桌面操作工具启动窗口时返回 `unknown or expired node_repl continuation`。目前的桌面输入和画面检查仍未完成，保留 `unity6-jun24-preview` 标签待验。常规包使用默认目录，人工验收应在与个人存档分开的 Windows 测试账户中执行。

1. 从解压后的常规包实点标题、输入姓名、确认建档、退出和重启。检查系统鼠标焦点、文本显示、按钮遮挡和窗口切换。
2. 使用经理样本解锁生涯，选取 6 月 11 日旧档，按表复核采访、工资、训练、直播和 LG 正赛。另验冠军开赛档。确认重载前后的结算、技能及关系记录一致。
3. 复核 FPS 跨年后实际显示的邮件、录像与收支。记录提交号、分辨率和可复现问题。通过后再按[实施计划](unity6-execution-plan.md)标记内部试玩版。
