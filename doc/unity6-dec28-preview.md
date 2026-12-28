# 12 月 28 日 Win64 离线预览

2026-12-28　[离线缺口与复验清单](unity6-offline-checklist.md) · [FPS 五图对照](unity6-fps-v18.md) · [语言修订](unity6-localization-review.md)

## 21:56 常规版

[本机 Windows 试玩包](../Program/ESCUnity6/Builds/Preview-20261228-2156/ESportsClub-Preview-20261228-2156-Win64.zip) 解压后运行 `Win64/ESportsClub.exe`。保留 20:28 版可回退。包含[经理跨季续玩、账簿及 FPS 购买指令](unity6-original-seasons.md)和[赞助、分图、训练室实屏复核](unity6-dec28-club.md)。后续顶栏导航改动不在本包内。

- 三份构建与复核输入清单一致，标识 `bd479ee5d052fe82`。常规 ZIP 为 141,054,162 字节，SHA-256 `751f9469d7aabd9bcca0a45788c4660fc2ee27082af8c2634c5dc8866f7977a5`。干净解压后 149 个文件逐个比对一致。提交[证据清单](unity6-dec28-2156.sha256)，路径相对本机 `Program/ESCUnity6/Builds`。
- ProbeQA 的经理开档组合通过 160 组，包括两个项目、不同国家和财政、第一场实战及重读。更新训练检查，从原版基础训练页点击计划对比，再检查计划、教练、取消和语言往返。FPS 开档校验使用当前 V19。
- 同源隔离包 `Session-20261226/Review-28-2158` 在 1280×720 完成 15 次进程、415 次命中。经理 MOBA 与 FPS 存取、故事新档与重开、工资、直播、败局、重试、胜局、回退、新章入口、接续和退出均通过。LG 败局在第 483 步，胜局在第 594 步。Train V3 为 40–36、4,973 步，Mirage V4 为 16–13、1,681 步。另有 9 张 FPS 研发实屏。
- 本轮未使用常规版的用户目录跑桌面流程，未用同版重录系统声音。历史候选的常规桌面结论不转移。本包只作阶段试玩，未据此打标签。

## 20:28 常规版

[Windows 试玩压缩包](../Program/ESCUnity6/Builds/Preview-20261228-2028/ESportsClub-Preview-20261228-2028-Win64.zip) 解压后运行 `Win64/ESportsClub.exe`。相对 16:34 新增[选手战棋五职责及已备战旧档兼容](unity6-career-chess-duty.md)和[第一章外出、地点与状态菜单](unity6-career-exploration.md)。日历进入外出，Q 回地图，Esc 打开菜单。

Teams、Visual、Release 共用 `ee7d2e1e458d1e51`。独立包通过外出中英双分辨率和午间晚间共八组操作。常规版干净解压核对 149 个文件，141,037,547 字节，压缩包 SHA-256 `cca2cbf94d1d66abb232941785e870b62d76f585c550d5972d7ff16666afe646`。整体回归尚未完成，未打试玩标签。

## 16:34 常规版

[Windows 试玩压缩包](../Program/ESCUnity6/Builds/Preview-20261228-1634/ESportsClub-Preview-20261228-1634-Win64.zip) 解压后运行 `Win64/ESportsClub.exe`。本版在 15:55 版上增加了[经理 MOBA 研发](unity6-moba-research-native.md)和[FPS 地图及技巧研发](unity6-fps-research-native.md)。包含原版四个 FPS 面板和两套模式的遗忘多选。尚未包含接下来处理的生涯战棋改动。

Teams、Visual 和 Release 使用 `3797dc9157c91402` 的 3,804 个输入。隔离版的两项目各四种语言和分辨率组合已通过。常规版解压后逐个核对 149 个文件，压缩包大小 119,939,652 字节，SHA-256 为 `6d5287e2e871b58929c82d05a22467e864843d578fc350d2eaaff9a20c622667`。文件清单的 SHA-256 为 `2d30040132e5300d041ef9a95c102f95b42fa97de47d73495150f40defe8d1c2`。未完成同包全部桌面验收，未打标签。

## 15:55 常规版

[Windows 试玩压缩包](../Program/ESCUnity6/Builds/Preview-20261228-1555/ESportsClub-Preview-20261228-1555-Win64.zip) 在本机解压后运行 `Win64/ESportsClub.exe`。相对 14:42 新增[潜力挑战](unity6-potential.md)、[基地房间](unity6-facility-rooms.md)和[训练页及计划](unity6-training-native.md)。研发页的新改动尚未打入。

27f958c4ef085592 的 Main、Release、Visual 三份清单 3,774 个输入一致。常规版以全新目录解压并逐个核对 149 个文件，包大小 119,818,961 字节。ZIP SHA-256 为 `09a84da2ab835eda8069dc30a026473e8e21a75d8361e2a7cde7a05fe74ca506`，Win64.sha256 的 SHA-256 为 `4cb7c3b6bed12ef40b0a3f052a1aecbe1f2dc837902215ba27d73de9e55af6ca`。

Play Mode 训练、引导与专用 Win64 的简英双分辨率训练流程通过。常规版尚未完成全量桌面验收，未打标签。压缩包、清单和原图为本地构建产物。

## 14:42 常规版

[Win64 压缩包](../Program/ESCUnity6/Builds/Preview-20261228-1442/ESportsClub-Preview-20261228-1442-Win64.zip) 在本机解压运行 `Win64/ESportsClub.exe`。Unity 6000.3.30f1，源码快照 `5187f0a949074800`。包含基地角色和动画、首页建议、商务和存档自定义修订。后续进行中的潜力突破未编入。

新目录解压，149 个文件哈希全同。包大小 117,534,558 字节。ZIP 的 SHA-256 为 `2007d055e21f40d740ba7a4c063ede53fd7ca99d125b6735322e540c81b54f85`，Win64.sha256 文件本身为 `4fa84cb5216ed48159d73923e04f0f49b17457e11bd7658604b0162bfc0aa94f`。

运行验证使用同源码的独立身份测试版，生产目录不写入测试档。原版和迁移版双语双分辨率、设置和人物证据见[对照记录](unity6-club-reference.md)。上轮 FPS、生涯和冠军路线不能直接结转，保留开发预览状态。

## 13:08 常规版

本机 [Win64 压缩包](../Program/ESCUnity6/Builds/Preview-20261228-1308/ESportsClub-Preview-20261228-1308-Win64.zip) 是本地构建产物，不随源码入库。基于 `9fa52cf`，Unity 6000.3.30f1，源码快照 `1f1289bceed644bc`。新建空目录，解压保留数据目录，从 `Win64/ESportsClub.exe` 启动。建议另开存档。此包含 2017 春季经理档初版接续、杯赛抽签及开赛和闭幕邮件，后续的身心状态与理解点修订需新包。

| 文件 | SHA-256 |
| --- | --- |
| `Win64/ESportsClub.exe` | `b7243301fa0a434d866d45774687187fd730bdcd553609920db3d5c2bab42f50` |
| `Win64/ESportsClub_Data/Managed/Assembly-CSharp.dll` | `22a504a83591d69bb23add0c685dd84ef747e8fe1809b295fe6323a3cbbc06c4` |
| `Win64.sha256` | `967bec2a711570fc0e4390d9de8e5d377b28ecab205022d774daa9311894a3db` |
| `ESportsClub-Preview-20261228-1308-Win64.zip` | `2dc9fe7d3065d0d991e079cdcc78c0cc6b66e24edb33093dad06bba253d46f2b` |

压缩包 117,340,552 字节。重新解到空目录后，149 个文件的路径、长度和 SHA-256 均吻合，共 442,097,031 字节。

### 隔离桌面检查

本机证据在 `Program/ESCUnity6/Builds/Session-20261226/Review-28-1314/Standalone/`，`steps.txt` 记录 18 次独立进程通过，`Screens/` 有 88 张页面原图。两份源码清单共 3,537 项，检查版 `37b889faf89eedc8` 仅改了两个在常规版排除的检查入口。检查版使用专用存档目录，不改玩家的常规存档。

- MOBA 独立保存，重开后实际点击赞助、报价、教练、队伍编辑、交流、团建、职员、转会、球探和日历等 22 屏。简中、英文各测 1280×720 和 1920×1080。
- 先前 `Review-28-1308` 在 FPS 第二次读取时中断，保留了失败证据。更新后的日历会优先展示阻塞进度的赛果。检查现在核对首次展示、另存、重开时 398 封比赛信的已读和确认状态，确保 126 号赛果只改变一次、退役报告保持未读。另验 Mirage 旧录像和 Train V3 的 4,973 步、六处落点及三类特效。
- 选手生涯保存、重开、薪资、直播、落败、重试、决赛胜出、冠军结算、回退、新开、继续和退出通过。

检查结果仅适用于上述路径。仍需常规包同版实测、与原版画面对比及同版集中回归。尚未打新试玩标签。

## 10:55 历史版本

2026-12-28 10:55，Unity 6000.3.30f1，`development/unity6-jun24`。从本机 Unity6 工作树同步到独立工程构建。此版可用于试玩。新建存档，保留原档和旧版程序。当前未打新试玩标签。[离线缺口与复验清单](unity6-offline-checklist.md) · [FPS 五图对照](unity6-fps-v18.md) · [语言修订](unity6-localization-review.md)

本机目录 `Program/ESCUnity6/Builds/Preview-20261228-1055/`。从 `Win64/ESportsClub.exe` 启动，也可将压缩包解压到独立空目录后运行同名程序。保留同级数据目录。源码快照 `90fe44960337b074`。清单覆盖 149 个文件，合计 441,799,095 字节。压缩包已重新解压比对文件集合、大小和 SHA-256。

| 文件 | SHA-256 |
| --- | --- |
| `Win64/ESportsClub.exe` | `b7243301fa0a434d866d45774687187fd730bdcd553609920db3d5c2bab42f50` |
| `Win64/ESportsClub_Data/Managed/Assembly-CSharp.dll` | `5a63c76584be30c6c29b0fd28eda9ab2354adb1448c56f1e4baed9df234b83c4` |
| `Win64.sha256` | `5531744dfda596c203600ba34b813679014a065709af85bddaf2f644b0315cb6` |
| `ESportsClub-Preview-20261228-1055-Win64.zip` | `113f6aa28907cd42a894689b404dd8ec5a98e6dcde5fa16c804cb271bf8e1a36` |

## 独立检查

源码快照 `e4e1334f9c239515` 与上述构建的 3,507 个输入相比，仅编辑器录像验证脚本增加了 V18 摘要断言。运行时代码和资源输入一致。检查版独立产品目录，含指针测试入口。以下是检查版跨进程证据，常规包的人工桌面验收另列。

| 路线 | 本次结果 |
| --- | --- |
| 经理 | MOBA 和 FPS 均可新建、保存、退出和从新进程读回。 |
| 经营和阵容 | MOBA 读档后实点杯赛赞助和报价、分析师、交流、队内关系、团建、训练邀请、职员、球队编辑、资料、挂牌、招募、球探、日历和积分榜等。简中与英语各在 1280×720 和 1920×1080 采集 22 屏，共 88 张。 |
| 选手生涯 | 新建保存与重开、工资、直播、失利、重试、击败 LG、冠军结算、读回和回退、新档、继续、退出流程均通过。 |

共 18 次独立启动。结果在本机 `Program/ESCUnity6/Builds/Session-20261226/Review-28-1058/Standalone/steps.txt`。同级 `Screens/` 留存界面原图，文件名由页面、语言和分辨率组成。截图存在不代表与原版逐项比对通过。对照[界面还原记录](unity6-ui-restoration.md)继续核查。

同日隔离编辑器通过 V18 的 Matrix、Replay、Manager 和 Presentation。旧版 `3a6a522` 的 B6、F2 记录仅适用于该旧包。旧档转换、其他未覆盖界面、同版集中回归和新常规包的桌面实测仍属待办。不得复用旧证据给新版打标签。
