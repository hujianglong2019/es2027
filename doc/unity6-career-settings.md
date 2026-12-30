# 生涯设置和原版导航

12 月 30 日。原版 `UICareerNavigationBar` 的最后一页挂载 `UICareerSettingPanel`，由 `UICareerNavSetting` 处理读档、返回主界面和退出游戏。之前从外出菜单点齿轮直接进通用设置，遗漏了这三项。已从原始预制体转换，恢复底部返回和三项操作。保留进入系统设置的独立入口，可调整语言与显示格式。

| 操作 | 核对结果 |
| --- | --- |
| 午间打开状态，向左操作。从最右设置再向右操作 | 左右端均停在原页。背包和设置可以互切，不绕回首尾 |
| 退出、返回主界面 | 显示生涯确认字幕，默认取消。取消后仍在设置，确认返回可到标题页。没有按下确认退出进程 |
| 载入存档 | 当前存档可以重读，不能从这里删除。取消后返回，重载后读回同一进度 |
| 午间和晚间外出 | 经过队伍、英雄、关系、设置和背包，再关导航，回到原来的地点 |

## 原版与实机对照

从 `Program/ESCUnity6/Builds/Session-20261226` 进入下表目录。独立原版与隔离 Win64 均采集简中、英文各 1280×720、1920×1080。对照原三键、选中反馈、确认字幕、底栏 Esc 和返回标签。独立产品的存档与玩家目录分开。

| 来源 | 文件 |
| --- | --- |
| 原版 | `NativeUI/Test/{Chinese,English}NavSetA30{,1080}/` 中的 `Settings.png`、`Bag.png` 和 `ReturnPrompt.png` |
| Win64 | `Review-30-1351/Standalone/Screens/` 中的 `*CareerSettingsMenu`、`*CareerSettingsBag`、`*CareerSettingsReturnPrompt`、`*FreeNoon*`、`*FreeEvening*` 等，后缀为语言和分辨率 |
| 构建 | 输入 `0b2aacbdd2f580f9`。首轮英文午间超时，保留失败日志。逐文件核对同一包后换盘重跑，20 段、510 次指针操作、254 张实屏通过。[294 项校验](unity6-career-settings.sha256)含原版图和日志、构建记录、包一致性及重跑证据 |

此处只验导航和设置。UI35 还需独立对照对手与队员资料。