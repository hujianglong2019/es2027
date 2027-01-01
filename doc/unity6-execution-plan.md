# ES 2027 Unity 6 开发与发行实施计划

## 1 月 1 日　22:06 普通版桌面结果

[五组隔离副本、六次启动](unity6-jun24-candidate.md)已核故事重载、直播、LG 夺冠重开回退、FPS 两张地图的投掷和安拆定位。264 图和六份日志，见[摘要](unity6-jan01-desktop-2206.sha256)。此版仍见英文属性、战棋飘字和攻击气泡的遮挡。全程测试静音，听感不作通过结论，不打新标签。

## 1 月 1 日　15:22 普通版桌面结果

[六次启动](unity6-jun24-candidate.md)覆盖两种语言和尺寸的旧档与直播、LG 15–9 夺冠、重开、回退和经理双图声画。[证据清单](unity6-jan01-desktop-1522.sha256)相对 Builds。仍见 MOBA 标记重叠、FPS 定位后原坐标误悬停。后续改动需在更新的普通包重测。

## 1 月 1 日 12:43 普通版桌面结果

[003b80f0 桌面验收](unity6-jun24-candidate.md)已归档，[校验清单](unity6-jan01-desktop-1243.sha256)相对 Builds。双尺寸复查旧档和直播，青年赛 15–9 冠军并重开回退，双图 X1 录像和十人统计，声音保留重叠限制。普通版仍有直播署名和棋盘遮挡、误选，待统一修复包重验，不更改历史标签。

2026-12-28 更新　[Win64 阶段预览与证据](unity6-dec28-preview.md) · [本轮离线迁移清单](unity6-offline-checklist.md)。下文历次候选包、验收结果与标签仅适用于各自版本。

制定于 2026-12-12，基于 `origin/main` 的 `3a18f0c` 和 [6 月 11 日试玩版交接](unity6-stage-handoff.md)。下文 4–6 月的日期均为游戏内 2017 年日期。任务框记录本计划的执行情况，已有成果及其证据保留在[模块文档](README.md)。

**执行进度（2026-12-14）**　B6 和 F2 通过。`3a6a522` 的常规包在桌面实打 12–8 赢下 LG，验证 500G 奖金、重启读回冠军、回到决赛早晨以及技巧和关系记录。Train、Mirage 的十人结算与系统输出录音已归档。[桌面证据](unity6-jun24-candidate.md#3a6a522-常规包最终验收)

**内部试玩交付 `unity6-jun24-preview` 对应 `3a6a522`。** 从正式菜单载入 6 月 11 日旧档的采访、训练、工资、直播和决赛路线有桌面及跨进程证据。冠军开赛样本另核对了实际胜局、第一章结局和重启回退。

## 1. 从哪里开始

B6 常规包实点、F2 版本回归与 FPS 视听结果见[最终桌面验收](unity6-jun24-candidate.md#3a6a522-常规包最终验收)。D2 已完成 903 赛季奖金。D4 已跑通 MOBA／FPS 五年日历和年末读档，房间展示和后续内容的补齐见各专项。

| 阶段 | 对应[迁移待办](migration-backlog.md) | 预计投入 | 交付物 |
| --- | --- | --- | --- |
| P0 工程基线 | M01–M03、M06 | 1–2 人日 | 可独立检出的工程、基准存档、回归日志和 Win64 包 |
| P1 6 月 24 日试玩版 | X03 | 5–8 人日 | 可续玩的生涯、五场实战记录和版本标签 |
| P2 FPS 模拟与观战 | X02 | 5–8 人日 | 新旧录像对照、观战及赛季回归报告 |
| P3 俱乐部经营 | F01–F02、B01–B05、P04–P06 | 7–12 人日 | 可对账的比赛结算、人员和经营事件 |
| P4 核心内容补齐 | X01、X03、M04–M05、M07 | A3 后估算 | 原版可达剧情、经理模式和界面覆盖表 |
| P5 发行候选版 | M06、X04–X05 | 确认发行范围后估算 | 可安装包、存档升级报告和回退方案 |

人日是首轮估算，按单人有效投入计算。P1 已取得可复跑的模拟胜局，余下工作以独立包实测为准。2027 年是发行目标，具体日期取决于剩余内容和验收结果。

## 2. P0 · 固定可复现的工程基线

- [x] **A1 确认工作目录与资源归属。** 从远端 `main` 检出独立开发目录，记录提交号。核对 Unity `6000.3.30f1`、工程 `Program/ESCUnity6`、首个启用场景 `Assets/Scenes/LegacyOpeningLeaguePreview.unity`。核对早期工作区独有的 CrashSight 启动代码和配置加载差异，以及迁移工作树的字体、地图元数据和四个预制体。逐项记录保留、单独迁入或排除的理由，原目录保持可恢复。验收时能列出干净检出与本地试玩环境的差异。
- [x] **A2 复跑旧版，依赖 A1。** 用第 7 节命令跑生涯、棋盘、FPS 录像及正式入口，构建到独立目录。从标题进入 MOBA、FPS 和已解锁的选手生涯，分别保存、退出、重载。归档 5 月 28 日、6 月 11 日、经理跨年档和 Mirage 录像，注明真实赛果或测试样本来源。若缺少旧档，使用对应旧版生成并记录步骤。干净检出无法复现时，先定位缺失资源或环境依赖。
- [x] **A3 盘点剩余内容，依赖 A1。** 在[选手生涯](modules/player-career.md)补一张从 6 月 12 日到可达结局的事件表。逐行列出日期、原表或脚本、入口、前置条件、分支、奖励、下一个存档点和缺失资源。标明已核实、待核实、仅菜单预留，单列 LG 的阵容、天赋和对白。交付剩余比赛数、剧情节点数和分段估算。原版第 2、3 章为预留入口，未核实内容不计入首发工作量。

## 3. P1 · 生涯续跑与真实赛果

工程内路径以下均相对 `Program/ESCUnity6/Assets/`。先阅读 [生涯模块](modules/player-career.md) 和 `Editor/LegacyPlayerCareerJuneValidation.cs`。本轮通过 `LegacyPlayerCareer.Calendar.cs` 合并四段日程，以末日偏移 75 为上限，预告与侦察复用 `Fixtures`。决赛和结局回退在 `LegacyPlayerCareer.Final.cs`。

| 完成 | 任务与依赖 | 实施位置与动作 | 验收结果 |
| --- | --- | --- | --- |
| [x] | B1 赛历与存档，依赖 A2、A3 | 检查 `Scripts/Club/LegacyPlayerCareer` 的 `.May.cs`、`.Calendar.cs`、`.April.cs`、`.June.cs`。让日期上限、下一场预告和侦察读取同一份赛程。保留旧字段读取和历史奖励索引 | 旧档仍能停在 6 月 11 日，进入 12 日后保存再载入。IBOX 后预告指向 LG。未结算时不可跳日，缺少配置时能定位日期 |
| [x] | B2 采访和特训，依赖 B1 | 扩展 `Resources/PlayerCareer/Training/` 下日程及剧情。接入 12 日第五次采访、13–23 日的 `Dig_15` 至 `Dig_18`，按原表穿插常训和休息日 | 采访各分支、特训命中和未命中均有样本。检查经验、参训人、历史训练计划和次日日期，旧档不会补发过去的奖励 |
| [x] | B3 工资和直播，依赖 B2 | 16 日工资和 20 日第三次直播分别保存结算依据与结果。核对 `.Settlement.cs`、`.MayStream.cs` 和奖励界面，保留此前工资与直播记录 | 在领取前、领取后、跨日后各重载一次。按原表核对金钱、粉丝、压力和经验，连续读档不重复入账 |
| [x] | B4 LG 正赛，依赖 B3 | 接入 24 日 `Team_B006` 原阵容。复用已有正式赛的准备、BP、对局、归档与重试逻辑。把对手、日期、剧情入口和奖励集中配置，检查 `.Preparation.cs`、`.Qualifier.cs`、`.AbilityAllocation.cs` 和存档校验 | 赛前可重载，失败可重试且不发胜奖，胜后对白与奖励符合原表。结局菜单可重载，载入赛前时撤销本次决赛奖励 |
| [x] | B5 自然胜局，复用 A2 样本，LG 依赖 B4 | 按下表建立独立实战用例，记录可复跑输入和真实终局。新增专项与现有剧情测试分开出报告 | 五场各有至少一份原阵容自然胜局、一次败局重试和胜后存档。每场从赛前档复跑得到相同终局，胜负路径均可重载 |
| [x] | B6 发布试玩版，依赖 A2、B4、B5 | 从正式菜单实点续跑 6 月 11 日旧档，另用新档检查开局及历史节点。用已提交代码构建 Win64，执行第 7 节版本验收 | [桌面验收](unity6-jun24-candidate.md#3a6a522-常规包最终验收)记录 12–8 冠军、500G 奖金、重载与回退。`unity6-jun24-preview` 对应 `3a6a522` |

### B5 实战证据表

按 `RunReleaseRoute` 在同一成长档上复跑。每场另取赛前副本跑败局，重试后回到当日早晨。胜局均拆毁对方基地，奖金各 500G，读档后不重复发放。测试从 Gaint 赛前样本起步，未覆盖从独立包标题开始的操作。

| 日期 | 对手 | 胜局种子 / 终局步数 | 击杀 / 奖金确认前后 / 重载结果 |
| --- | --- | --- | --- |
| 4 月 29 日 | CrazyPink | 1242593854 / 688 | 16–11，7300 → 7800G，继续至 KingBilil |
| 5 月 13 日 | KingBilil | 752298621 / 642 | 15–12，7800 → 8300G，继续至 ACGame |
| 5 月 27 日 | ACGame | 138080317 / 689 | 10–8，13600 → 14100G，继续至 IBOX |
| 6 月 10 日 | IBOX | 1071936507 / 621 | 12–12，14300 → 14800G，继续至 LG |
| 6 月 24 日 | LG | 1621759454 / 675 | 12–8，19600 → 20100G，冠军菜单读回后可撤销至赛前 |

每场保存赛前档、合法成长路径、双方首发、BP、天赋、战术、随机种子、关键操作、终局步数、胜方、结束原因及结算前后数值。现有 `WriteWinReceipt` 复用 FFG 终局，可继续验证剧情分支，不能计入自然胜局。找不到胜局时记录尝试次数、输入范围和失败分布，逐项核对原版成长、阵容和模拟规则，保持该项未通过。

## 4. P2 · FPS 观战与录像兼容

- [x] **C1 固化 V1，依赖 A2。** 将旧版生成的序列化录像和预期摘要作为固定输入。Mirage 基准为 16–13、1,681 步、`EBE4F64BA51A723B`。当前 `LegacyOpeningFpsReplay.Restore` 遇到不同规则版本会只保留比分。先验证从旧档读取固定录像，再改规则，避免只比较同一新版生成的两次结果。
- [x] **C2 分开模拟规则和播放表现，依赖 C1。** 在 `LegacyFpsMatchSimulation`、`LegacyFpsMatchFrame` 和录像读取层区分 V1 与新版。接入游戏内道具消耗、事件和结算，复用现有回合进度状态驱动 HUD。验收新局事件、库存、回合统计与重播逐步一致，V1 仍能播放，未知版本保留历史比分。
  V3 已按发行版恢复投掷库存和落点事件。原版三种投掷的模拟效果方法均为空，观战表现接入列在 C3。[V3 验收](modules/fps-simulation.md#c2-v3-投掷库存与落点)
- [x] **C3 观战与赛季，依赖 C2。** 接入对应动画、音效、进度显示与中断清理。通过正式入口检查直播、暂停、重播和下一回合，切换后无残留或重复播放。跑一季 FPS，检查 800、801 邮件、统计、跨季和读档。
  [投掷视听](modules/fps-simulation.md#c3-投掷物表现)、[安拆与买枪音效](modules/fps-simulation.md#c3-安拆开始与开局买枪音效)及跨季读档回归通过。常规包的桌面画面和扬声器听感列在 B6。

## 5. P3 · 经营结算与人员

- [x] **D1 建立单场结算记录，依赖 A2。** 先核对 MOBA、FPS 的原版计算口径与生效时点。用赛事、场次和结算类型定位唯一记录，保存体力、经验、奖金、信用币、俱乐部及个人粉丝变化。复用现有账本和人员状态。用同日两场、待确认重载、重复确认及旧档检查漏发与重发。
  Steam Build 3483620 的 `EMMatch.EndPlayerMatch` 在单局结束时扣体力、发经验。`UIEmailContentGameResult.OnClickConfirm` 在整场结果确认时入账、增加信用和选手粉丝。当前 MOBA 和 FPS 已通过现有赛果保存单局体力与经验，记录首次入库的实际变化。801 已保存整场收入、胜场奖金、信用币和选手粉丝，确认后应用。球队总粉丝由注册成员汇总。详见[经理模式单局结算](modules/player-development.md#经理模式单局结算)与[比赛收入与信用币](modules/finance-business.md#比赛收入与信用币)。
- [x] **D2 接入邮件和公关，依赖 D1。** 观众好感参与粉丝计算，赛果信、选手资料和财务读取相同结果。独立核对 903 赛季结果信与奖金。实测手动确认、自动确认和屏蔽，检查账本余额、粉丝、代言门槛和合同估值。[财务与商业](modules/finance-business.md) · [邮箱与设置](modules/mail-settings.md)
  801 的观众好感及粉丝已接入。MOBA 和 FPS 的 903 在联赛收官后第二天发出，按原名次比例在确认日入账。专项覆盖手动确认、自动确认、屏蔽、重复确认、邮件过期和重载。财务、15 次 Win64 隔离启动和 V1–V4 录像逐字节对照通过。[赛季奖金](modules/finance-business.md#联赛赛季奖金)
- [x] **D3 人员与设施，依赖 A2。** 按原触发条件补出售队友诉求、情绪升级与解除、职员解锁、教练研究成长、球探候选和 AI 解雇返池。核对其余房间效果与展示。每类事件覆盖触发前后、跨日、重载和条件不满足的情况。[队内关系](modules/team-relations.md) · [人员与转会](modules/personnel.md) · [设施](modules/facility.md)
  已接入职员解锁、队友诉求、情绪提示、AI 裁员返池、球探搜寻、MOBA 教练选派和休息室、康复中心、餐厅的经营效果。通过触发、期限、重复处理、重载和候选签约专项。三级基地和 80 套房间模型通过资源加载、建设时替换及存档重建验证。[职员](modules/personnel.md) · [队内关系](modules/team-relations.md) · [设施](modules/facility.md)
- [x] **D4 长期回归，依赖 D2、D3。** 分别续跑 MOBA 和 FPS，目标覆盖五个赛季年度。记录每年期初余额、收支、期末余额、注册人数、退役补员、升降级和历史赛果。每年末重载并继续到下一窗口，逐年对账，异常保留首个复现档。
  2017–2021 年十个年度样本和 2022 年开窗已通过。补员空档卡住及世界赛读档错误均已修复。独立定向样本另行通过注册队员实际退役和空位签约重载。[五年回归与首个失败档](unity6-five-year-regression.md)

## 6. P4–P5 · 内容收尾与发行

| 完成 | 工作与依赖 | 可验收交付 |
| --- | --- | --- |
| [x] | E1 剩余生涯，依赖 A3、B6 | 已推进到核实的原版结局，补齐晨练对白、高阶天赋、自由时间和天梯局内恢复。对局中保存再载入，棋盘、回合、可用操作和后续结果与连续游玩一致。B6 的桌面发布验收仍在 B6 记录 |
| [x] | E2 经理模式与表现，依赖 C3、D4 | 核对 MOBA 同一事件和帧的差异、录像列表、荣誉、历史筛选、引导和支持的开档组合。每种组合可开档、完成首赛并重载，历史查询与实际赛果一致 |
| [x] | F1 发行范围，可从 A3 开始 | 列出语言、安装方式、崩溃记录、云存档、成就、模组、创意工坊和在线服务的可用性及验证环境。逐项标明首发、延期或不适用。仅菜单预留或服务不可用的功能不承诺上线。[首发范围与验收环境](unity6-release-scope.md) |
| [x] | F2 发行候选版，依赖 E1、E2、F1 | 在无工程缓存的干净目录安装 Win64。新档和上一版存档分别走关键流程，验证升级前备份、失败恢复、分辨率、语言、长时间运行和崩溃日志。归档构建哈希、测试矩阵、已知问题及上版回退步骤 | [构建和证据](unity6-batch-review.md#3a6a522-win64-最终包)记录两种分辨率、旧档备份、两份 FPS 存档实屏及录音和四个常规进程正常退出 |

E1 的[天梯局内续玩](modules/player-career.md#天梯局内续玩)与[4 月晨练](modules/player-career.md#4-月-12-日和-14-日晨练)已通过，恢复晨练后用实战复跑至[城市冠军及回退](unity6-career-champion.md#恢复晨练后的连续回归)。[自由活动入口、原场景和三家午餐](modules/player-career.md#自由活动与午间用餐)已接入。[五处日常活动、20 条随机事件、晚间团队烧烤及酒吧推广](modules/player-career.md#午间活动与随机事件)已通过对白、消耗、属性、粉丝与读档检查，聚餐减压已进入后续实战。[餐厅商品与背包](modules/player-career.md#餐厅商品与背包)已通过买卖、补货、赠送和实战开局检查。[六处训练计划商店](modules/player-career.md#训练计划商店)已通过原版数据对照，书店和酒吧的购买、训练及跨日读档已复验。[社交动态](modules/player-career.md#社交等级与动态)通过采访升级、推广降级和续玩检查。新档六个初始天赋已接到原版战斗效果。[第 1 章原版结局](modules/player-career.md#第-1-章结局范围)已核对，6 月 24 日胜、败和放弃均归到原结局菜单，菜单可读档、重开和退出。

[NPC 关系事件](modules/player-career.md#npc-关系事件)已接入 11 位角色的对白图及全部角色的一级关系领奖回归。赵峰与选手宿舍的网络喷子另通过实景入口和赛前选择。网吧老板验证了品格不足时的拒绝以及达标存档的领奖。[高阶天赋与关系奖励](modules/player-career.md#关系等级奖励与高阶天赋)中的 25 项新增天赋已逐项施放，另用关系等级存档夹具核对 20 项技巧的解锁，以及技巧容量、精神和压力上限奖励。

E2 已通过[比赛历史、录像和 MOBA 原版轨迹复验](modules/moba-match.md#比赛历史与录像)。六种经理开档组合、引导与 902 赛季荣誉通过。

F2 最终包 `3a6a522` 的常规 ZIP 在干净目录中逐项验证了 149 个文件。常规包双分辨率启动与实屏通过，隔离包各通过 15 次独立进程。两份升级备份与输入档逐字节一致，旧录像帧及事件记录与 `27f6438` 相同。[最终包、证据及回退记录](unity6-batch-review.md#3a6a522-win64-最终包)

## 7. 如何复跑与交付

建议优先使用[已入库的 PowerShell 脚本](../Program/ESCUnity6/Migration/Validation/Invoke-Unity6Checks.ps1)，新档、旧档及完整检查命令见[冠军路线复跑说明](unity6-career-champion.md#复跑)。Win64 构建、15 次独立启动和跨环境录像核对见[候选包复跑命令](unity6-jun24-candidate.md#复跑)。以下为手动调用示例。

在仓库根目录打开 PowerShell，关闭占用同一工程的 Unity 实例。按本机安装位置设置 `$unity`。以下示例使用新目录保存日志与构建，不覆盖旧包。编辑器同步专项使用 `-quit`，进入 Play Mode 的 `LegacyLeaguePreviewValidation` 由脚本完成后自行退出。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
$project = (Resolve-Path 'Program/ESCUnity6').Path
$output = Join-Path $project ('Builds/Check-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $output -ErrorAction Stop | Out-Null

function Invoke-Es2027Check([string]$Method, [switch]$PlayMode) {
    $log = Join-Path $output "$Method.log"
    $arguments = "-batchmode -projectPath `"$project`" -executeMethod ESportsClub.Editor.$Method -logFile `"$log`""
    if (-not $PlayMode) { $arguments += ' -quit' }
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Unity exit $($process.ExitCode) — $log" }
}

Invoke-Es2027Check LegacyPlayerCareerJuneValidation.Run
Invoke-Es2027Check LegacyCareerChessTalentValidation.Run
Invoke-Es2027Check LegacyOpeningFpsReplayValidation.Run
Invoke-Es2027Check LegacyLeaguePreviewValidation.RunOriginalFrontend -PlayMode
Invoke-Es2027Check LegacyLeaguePreviewValidation.RunFpsPresentation -PlayMode
$previousOutput = $env:ES2027_WIN64_OUTPUT
try {
    $env:ES2027_WIN64_OUTPUT = Join-Path $output 'Win64/ESportsClub.exe'
    Invoke-Es2027Check LegacyOpeningWindowsBuild.Run
} finally {
    $env:ES2027_WIN64_OUTPUT = $previousOutput
}
```

| 何时执行 | 检查范围 |
| --- | --- |
| 每次功能修改 | 编译、对应专项、关键操作前后各重载一次。检查退出码、日志中的完成标记和异常 |
| 跨模块合入 | 增加相邻模块回归。经营改动用上述函数分别运行 `LegacyOpeningPublicityValidation.Run`、`LegacyOpeningEndorsementValidation.Run`、`LegacyOpeningFinanceLedgerValidation.Run`、`LegacyOpeningTeamRelationsCoreValidation.Run`、`LegacyOpeningSalaryDialogueValidation.Run` |
| 每个试玩版 | 先核对提交号和工作区，再跑专项与 Win64 构建。独立启动成品，从标题实点新档、上一版旧档、跨年档、赛中重载、同日邮件与支出。检查余额、历史和录像。阻断推进、坏档、重复结算或已支持录像失效时暂停打标签 |

**完成记录。** 每次合入在对应模块文档附一行证据，更新[迁移待办](migration-backlog.md)和本计划。下表可直接复制。没有实跑的项目标为待验证，保存可访问的样本与日志位置，避免提交个人存档和整个构建目录。

| 任务 | 负责人 / 日期 | 提交 / 构建 | 输入档与操作 | 预期 / 实际 | 日志或报告 | 结论与剩余问题 |
| --- | --- | --- | --- | --- | --- | --- |
| A1 | 开发 / 2026-12-12 | eae6284 | 独立检出、目录及资源核对 | 已核对 | [基线](unity6-jun24-validation.md) | 通过，CrashSight 留待 F1 |
| A2、A3 | 开发 / 2026-12-12 | a326de4 | 旧格式样本、发行表、标题与本地存档槽 | 日程核对和专项通过，独立包窗口启动成功 | [事件表](modules/player-career.md#6-月-1224-日日程与存档) | A2 仍需在独立包完整退出并重载三模式 |
| B1–B4 | 开发 / 2026-12-12 | 5f0d3e8 | 6 月 11 日旧格式测试档 | 推进至 LG 正赛。败局可重试，胜后样本到达章节结局 | [生涯](unity6-jun24-validation.md#生涯事件范围) | 已完成专项，LG 自然胜局另见 B5 |
| B5 | 开发 / 2026-12-12 | a326de4 | 4 月真实胜局、26 场友谊赛 | 连胜 CrazyPink 和 KingBilil，复现 ACGame 赛前 | [实战](unity6-jun24-validation.md#可复跑的比赛结果) | 首轮结果，后续见下行 |
| B5 | 开发 / 2026-12-12 | 82beb3d | 赛前实战、技巧研发、午休和旧档训练回执 | 工程配置连续赢至 IBOX，重载至 6 月 24 日 | [后续核验](unity6-career-followup.md) | 当时缺 LG 胜局，后续见下行 |
| B5 | 开发 / 2026-12-12 | 5ad094d | 发行包阵容、天梯解锁和五场败局副本 | 五场实胜均可重载，LG 结局和回退通过 | [冠军路线](unity6-career-champion.md) | 专项通过，后续见下行 |
| A2 | 开发 / 2026-12-12 | 80eadc4 | MOBA 赛季起点、FPS 2026 年跨年档、6 月 11 日剧情旧档 | 三种模式分别保存并重启读回，已核对跨日两段动画 | [独立包](unity6-standalone-validation.md) | 隔离包通过，后续见 B6 |
| B6 | 开发 / 2026-12-13 | 149b72e | 旧档赛程、冠军开赛档、经理跨年与 Mirage V1 | 15 个进程退出正常。两条决赛路径、工资和直播重载通过，旧录像逐帧一致 | [候选包](unity6-jun24-candidate.md) | 常规包启动通过，待桌面实测后打标签 |
| B6 桌面复验 | 开发 / 2026-12-13 | 622dafb | 选手登记、关闭窗口、6 月 11 日旧档、FPS 跨年样本 | 修复常规包实点发现的问题。15 次独立进程和四种分辨率的登记复验通过 | [新版候选包](unity6-jun24-candidate.md#2026-12-13-桌面复验与修复) | 剩余常规包流程待实测 |
| B6、F2 | 开发 / 2026-12-14 | 3a6a522 | LG 0126、Train f4、Mirage f5、720p 与 1080p | 12–8 冠军，19600G → 20100G → 19600G。录像十人统计和系统输出音频已核对。30 次隔离进程通过 | [最终桌面证据](unity6-jun24-candidate.md#3a6a522-常规包最终验收) | 通过 |
| C1 | 开发 / 2026-12-12 | 5f0d3e8 | 固定 Mirage V1 录像 | 比分、步数、指令与摘要一致 | [录像](modules/fps-simulation.md) | 通过，C2–C3 待开发 |
| C2 第一部分 | 开发 / 2026-12-13 | 6a1e816 | 固定 Mirage V1、V2 自定义购买和五图战术 | V1 摘要原样，V2 回放逐帧一致，254 个落点校验通过 | [FPS](modules/fps-simulation.md#c2-规则版本安拆包和投掷落点) | 投掷消耗、事件与效果结算待接入 |
| C2 | 开发 / 2026-12-13 | e2d71e5 | Train V3 原战术、开局购买和空库存对照 | 40–36、4973 步、6 次落点。结算后存档可逐帧回放，V1 和 V2 基准保持一致 | [FPS](modules/fps-simulation.md#c2-v3-投掷库存与落点) | C3 待接粒子和音效 |
| C3 第一部分 | 开发 / 2026-12-13 | 6957da5 | Train V3 录像的六次投掷落点 | 验证三类粒子、声音绑定、暂停、跳转和退出清理 | [FPS](modules/fps-simulation.md#c3-投掷物表现) | 通过 |
| C3 | 开发 / 2026-12-13 | 278dc6f | 安拆包开始声、实际购买和 2018 春夏赛季 | 6 项 Play Mode、15 次隔离进程，V1–V3 帧记录与历史基准一致，V4 事件跨环境一致 | [FPS](modules/fps-simulation.md#c3-安拆开始与开局买枪音效) | 通过，常规桌面复验列在 B6 |
| D1 单局成长 | 开发 / 2026-12-13 | 76aed48 | FPS 实际出场名单、MOBA 训练、待确认赛果与旧档 | 重复赛果只结一次，成长明细可重载，三项 Play Mode 和 15 次隔离进程通过 | [经理模式单局结算](modules/player-development.md#经理模式单局结算) | 通过 |
| D1 整场财务 | 开发 / 2026-12-13 | 875267a | FPS 合同奖金负净额、MOBA BO3、同日两封 801 | 逐笔结算、信用币、屏蔽及确认后重启通过，录像与前版一致 | [比赛收入与信用币](modules/finance-business.md#比赛收入与信用币) | 通过 |
| D1 与 D2 粉丝 | 开发 / 2026-12-13 | cd14667 | MOBA 与 FPS 801，健身房、观众好感、低粉丝败局 | 确认与读档的粉丝明细一致，代言、公关、财务、902 和 15 次隔离启动通过 | [比赛粉丝](modules/finance-business.md#比赛粉丝) | 903 战队赛季结果信及奖金仍待接入 |
