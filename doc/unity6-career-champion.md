# 选手生涯冠军路线与旧档兼容

2026-12-12 · `development/unity6-jun24` · 代码 `5ad094d` · Unity 6000.3.30f1

[实施计划](unity6-execution-plan.md)的 **B5 专项通过**。采用 Steam Build 3483620 阵容，沿同一份成长档从 Gaint 打到 6 月 24 日，五场目标赛全部拆毁对方基地。五个赛前副本各跑出一次败局并重试。冠军菜单重载后显示「城市冠军」和 20100G，选择回到赛前后回到 6 月 24 日早晨，头衔撤销，余额恢复到 19600G。

[验证入口](../Program/ESCUnity6/Assets/Editor/LegacyPlayerCareerLiveValidation.cs)先用正常新档构造器检查版本，再使用带该版本的 Gaint 开赛样本。比赛由实际模拟器按固定输入结算，未调用剧情测试的 `WriteWinReceipt`。下述结果证明所记录的路线可复跑。种子与战术经过筛选，不能据此估计普通玩家的胜率。独立包从标题开始的完整操作另列在 A2 和 B6。

## 阵容与存档

[第二轮对照](unity6-career-followup.md#阵容对照)发现，直接更新全局等级会让旧档的 51 条友谊赛经验回执全部失配。现在按存档选用[队伍数据](../Program/ESCUnity6/Assets/Scripts/Club/LegacyPlayerCareer.Rosters.cs)。旧档缺少 `rosterVersion` 或值为 0 时保留历史等级和经验算法。新档写入 `3483620`，通过[配置表](../Program/ESCUnity6/Assets/Resources/PlayerCareer/Training/rosters_3483620.json)覆盖 12 支队伍。读档拒绝未知版本，继续校验历史经验。侦察、禁选、开赛和经验结算使用同一版本。交替加载新旧档不会修改共享的旧配置。

| 对手 | 旧档等级 | 新档等级 |
| --- | ---: | ---: |
| 友谊赛 101–103 | 3 | 7 |
| 友谊赛 104–106 | 16 | 13 |
| 友谊赛 107–109 | 25 | 23 |
| FFG、CrazyPink | 3、8 | 3、8 |
| KingBilil、ACGame、IBOX | 13、17、22 | 11、15、20 |
| LG | 25 | 25 |

- 对照本机发行包的 9 支友谊赛队和 6 支正式赛队。75 个首发位置的角色 ID、顺序、等级、精神与压力上限及 375 个按等级计算的能力值均吻合。101–103 的精神与压力上限从 52／52 调至 50／90。首次训练对手 Gaint、逐项天赋和 AI 行为不在该对照范围。
- 早期侦察曾显示 CrazyPink 为 5 级，实战是 8 级。新档侦察现与实战一致。专项还检查了后续五场目标赛的侦察与实战数据源。
- 另一个问题是笔试经验导致升级后缺少分配入口。现在 5 月满分的 420 经验和 6 月达到 60 分的 1020 经验若引发升级，会先进入加点。单测覆盖奖励、低分、重载和实际投入。连续路线在笔试当日暂缓投入，保留点数供后续升级使用。

## 成长与赛果

4 月 9 日 Gaint 开局，随后记录 65 场友谊赛（9 胜、56 负）和 69 次午休。4 月 16 日研发英雄 28 的技巧 302。按有资格的晚间安排天梯，使用英雄 28 和全队控制，逐局结算。每日以 `2017000 + 游戏内年内日序` 初始化随机序列。46 场天梯中 45 次涨分、1 次降分，保留全部结果。5 月 18 日达到 2262 分，6 月 7 日达到 2764 分。次日开始优先选已获得的高级计划。训练历史中 10001、10101、10102 各有 23、11、10 次。更高四档的可用性由独立专项验证。

| 日期 / 对手 | 胜局配置 / 种子 | 遭遇 / 终局步数 | 击杀 | 确认前后资金（G） | 败局种子 |
| --- | --- | --- | --- | --- | --- |
| 4 月 15 日 FFG（前置） | 2 / 1720500717 | 10 / 642 | 15–11 | 2100 → 2600 | 本次仅取胜局 |
| 4 月 29 日 CrazyPink | 30 / 1242593854 | 10 / 688 | 16–11 | 7300 → 7800 | 199432973 |
| 5 月 13 日 KingBilil | 1 / 752298621 | 11 / 642 | 15–12 | 7800 → 8300 | 752298621 |
| 5 月 27 日 ACGame | 1 / 138080317 | 8 / 689 | 10–8 | 13600 → 14100 | 138080317 |
| 6 月 10 日 IBOX | 1 / 1071936507 | 7 / 621 | 12–12 | 14300 → 14800 | 1071936507 |
| 6 月 24 日 LG | 2 / 1621759454 | 8 / 675 | 12–8 | 19600 → 20100 | 712313479 |

- 胜局使用集火操作（`focusFire=true`），FFG 后的禁用顺序为 8、12、9。正式赛副本用不同禁选或战术跑败局，同一种子可以产生不同胜负。每场胜局在确认前、确认后和再次读取时检查资金，败局读回结局后重试，检查日期、节点和余额。
- ACGame 和 IBOX 前各留一晚，LG 前留三晚不打友谊赛。决赛赛前压力为 0，本人 30 级，队友均为 22 级，LG 五人均为 25 级。通过首发调整操作将本人改到中路（位置 2），选英雄 28，技巧 302。决赛胜利后读回 `may:lg:win:options`，回退后读回 `may:lg:morning:6`。

## 恢复晨练后的连续回归

2026-12-13 的 `ReleaseRoute` 从带 Steam 阵容版本的 Gaint 赛前档出发。4 月 12 日和 14 日实际获得晨练奖励。CrazyPink 和 LG 赛前将本人调整到中路，其余场次沿用原先站位。六场均实战拆毁基地，奖金各 500G，五场目标赛各用赛前副本检查败局、读档和重试。冠军档重载后为 20100G，回到赛前恢复为 19600G。

| 对手 | 胜局配置 | 模拟种子 | 终局步数 | 击杀 |
| --- | ---: | ---: | ---: | --- |
| FFG | 2 | 1720500717 | 642 | 15–11 |
| CrazyPink | 5 | 934760956 | 682 | 17–15 |
| KingBilil | 1 | 752298621 | 642 | 15–12 |
| ACGame | 1 | 138080317 | 738 | 14–10 |
| IBOX | 1 | 1071936507 | 621 | 12–12 |
| LG | 2 | 1621759454 | 675 | 12–8 |

本机验证日志为 `Builds/RevisedChampion-20261213-180904/Champion.log`。这一份 4 月至 6 月的成长档保留了历史初始天赋规则。新建档的发行版天赋由同目录的 `Starter.log` 单独验证。

## 复跑

在仓库根目录运行[核验脚本](../Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1)。先关闭占用同一工程的 Unity 实例。每次写入独立的 `Program/ESCUnity6/Builds/Check-*`。

```powershell
$check = './Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1'
& $check -Suite ReleaseRoute
& $check -Suite Route
& $check -Suite All
```

- `ReleaseRoute` 复跑恢复晨练后的线路，检查固定种子、胜方、终局步数、奖励和结局回退。日志中 `Training inputs` 与 `Live match results` 分别指向六场赛前、赛后目录，`RETRY` 与 `PAYOUT` 列出复验结果。末行标志为 `Release champion route and rollback passed.`，后附结局目录。
- `Route` 仍使用未写版本的旧档路线，连续胜至 IBOX 并读回 LG 赛前。`All` 含两条路线、逻辑专项、Play Mode 和 Win64 构建。
- `ArchivedRosters` 另需[第二轮](unity6-career-followup.md#本地验证与归档)的旧档目录，含 `lineup/LG/*.json` 与 `results/{KingBilil,ACGame,IBOX}` 下的 `.json` 和同名 `.json.receipt`。命令使用副本结算。不要传本轮新版存档。
- [阵容核验工具](../Program/ESCUnity6/Migration/Validation/compare_career_teams.py)需 Python、UnityPy 及本机的 `career_data`。下列路径为示例占位符。`--save` 依据档案选用版本并核算经验，省略时默认用新档规则，`--legacy` 可单独查看旧配置差异。

```powershell
& $check -Suite ArchivedRosters -Inputs '<旧版 evidence 目录>'
python ./Program/ESCUnity6/Migration/Validation/compare_career_teams.py '<career_data>' --strict --save '<冠军存档.json>'
```

## 验收记录

本机日志与测试档相对 `Program/ESCUnity6`。Git 仅跟踪工具、配置、源码和报告。

| 范围 | 结果 | 本机证据 |
| --- | --- | --- |
| 两次冠军路线 | 赛前配置、6 个终局、6 次领奖、5 次失败重试、友谊赛、午休、天梯和高级计划的日志逐条一致 | `Builds/Check-20261212-184618-327` 和 `Builds/Check-20261212-184917-885` 的 `LegacyPlayerCareerLiveValidation.RunReleaseRoute.log` |
| 发行包核对 | `--strict --save` 通过，属性不符 0/15 队，经验分配不符 0/65 场 | 后一目录的 `evidence/champion` |
| 存档归档 | 36 份，包括各场首发、赛前准备、待结算、胜后、五场败局及重试、冠军和回退。压缩包附提交号、日志、SHA-256 清单，已检查 CRC | 同目录 `ES2027-Jun24-B5-5ad094d.zip` |
| 旧档兼容 | 上一轮 LG 赛前档及 51 条友谊赛历史可读。交替加载新旧档后，KingBilil、ACGame、IBOX 的历史待确认回执各入账 500G，重载后均不能再次领取 | `Builds/Check-20261212-185919-190`，输入为 `Builds/Check-20261212-181534-894/evidence` |
| 全套检查 | `All` 退出码 0。7 项逻辑、4 项 Play Mode、2 条连续生涯路线及 Win64 构建通过。四份 Play Mode 日志均记录下述编辑器异常 | `Builds/Check-20261212-184917-885` |
| 独立包启动 | 1280×720 窗口模式后台启动，Direct3D 11 初始化成功，12 秒后进程响应正常，脚本结束此测试进程。启动日志未见异常 | 同目录的 `Win64` 和 `windowed.log` |

本地 `ES2027-Jun24-Win64-5ad094d.zip` 含 149 个文件，CRC 通过。SHA-256 为 `2dbeba461b29a2391b679585c23e0026edc68ede608d5ec915d644682a998c63`。与基线一致的 101 个 Unity 自动导入文件已另存补丁并还原。

## 本次构建时的遗留事项

> 后续 `80eadc4` 已通过 A2 跨进程检查。当前常规包、FPS 读档和日历动画修复见[独立包核验](unity6-standalone-validation.md)。

1. 四项 Play Mode 均达到完成标记，但各有一次 `ArgumentOutOfRangeException`。调用栈显示 Unity 编辑器的 `UnityEditor.Search.SearchDatabase.EnumerateAll` 在读取列表索引时越界。该问题在基线中也存在，保留日志，未将异常过滤掉。
2. A2 仍需在独立包从标题依次完成 MOBA、FPS、已解锁选手生涯的保存、正常退出和重启续玩。先确认测试档和个人存档分开。记录每个存档的日期、资金、赛果或剧情节点。
3. B6 还需在独立包从正式菜单续跑 6 月 11 日旧档，复验采访、特训、工资、直播、决赛重试及结局，并核对新档开局及历史节点。检查跨年、录像和同日收支，依据[版本验收](unity6-execution-plan.md#7-如何复跑与交付)决定是否打 `unity6-jun24-preview` 标签。
