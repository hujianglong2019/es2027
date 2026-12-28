# 12 月 28 日 Win64 离线预览

2026-12-28 10:55，Unity 6000.3.30f1，`development/unity6-jun24`。从本机 Unity6 工作树同步到独立工程构建。此版可用于试玩。新建存档，保留原档和旧版程序。当前未打新试玩标签。[离线缺口与复验清单](unity6-offline-checklist.md) · [FPS 五图对照](unity6-fps-v18.md) · [语言修订](unity6-localization-review.md)

## 常规版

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
