# Unity 6 首发范围

当前范围按 Unity 6 Windows x64 离线包制定。B6 仍按试玩验收执行，F2 负责正式候选包的安装、存档升级与回退。Steam 和 WeGame 发布渠道待另行立项。这里的「首发」表示候选包应交付的功能。

| 项目 | 首发决定 | 工程现状与验收环境 |
| --- | --- | --- |
| 语言 | 简体中文和英文纳入离线验收，其他语言延期 | 标题设置可切换简体中文和 English，默认简中，确认后保存在本机。Windows 常规包以 1280×720 和 1920×1080 检查标题、经营设置、邮件、赛报与生涯文字截断和缺字。分辨率与窗口选项保存到本机 |
| 安装 | Windows x64 ZIP 首发。其他系统和商店安装延期 | 完整解压后启动 `ESportsClub.exe`，同目录保留 `ESportsClub_Data`、`MonoBleedingEdge`、`UnityPlayer.dll` 和 `UnityCrashHandler64.exe`。`cd14667` 的常规包已在独立目录核对运行文件和应用标识，首发以 F2 的清洁环境结果为准 |
| 崩溃记录 | 本机 Unity 日志首发。CrashSight 与远程收集延期 | `ProjectSettings.asset` 开启 Player 日志。常规构建的应用标识为 `DefaultCompany/ESCUnity6`。核对 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ESCUnity6\Player.log` 及上一次的 `Player-prev.log`。常规包包含 Unity 崩溃处理器。F2 记录异常时可取得的本机文件。CrashSight 的应用配置、提交内容与接收端均需另验 |
| 存档与云存档 | 三种模式按现有流程使用本机存档。云存档延期 | 核对手动与自动存档、关闭进程后在标题读回、旧档备份与失败恢复。独立验证包更换产品标识以隔离测试存档，正式包使用固定标识 |
| 成就 | 平台成就延期 | 现有 Windows 包仅含 xLua 原生插件。接入 Steam 或 WeGame 后，用平台测试账号验证解锁、同步与重启 |
| 模组 | 离线模组载入和自定义开档延期 | 标题模组入口锁定，自定义模组开档页隐藏。开放前验证资源兼容、错误提示和禁用模组后恢复存档 |
| 创意工坊 | 对首发离线 ZIP 不适用。平台接入延期 | 标题工坊入口锁定。开放前在 Steam 测试分支验证订阅、更新、取消订阅和缺失内容 |
| 在线服务 | 对首发离线 ZIP 不适用。联网玩法延期 | 联网入口锁定。常规包在离线 Windows 环境验收新档、续档与录像。在线模式待服务端及平台测试环境就绪 |

## 验收依据

- `cd14667` 的常规 ZIP 内含 149 个文件，持久化产品名核对为 `ESCUnity6`。本机上一轮普通启动日志记录了图形设备、程序集加载与输入初始化。
- 标题 UI 的语言、模组与联网状态以 [标题设置实现](../Program/ESCUnity6/Assets/Scripts/Club/LegacyTitleSettingsView.cs) 和 [标题菜单实现](../Program/ESCUnity6/Assets/Scripts/Club/LegacyOpeningCareerMenu.cs) 为准。
- [Win64 构建与隔离验证](unity6-jun24-candidate.md#复跑) 提供当前构建命令、启动隔离和样本记录。完成 [执行计划的 F2](unity6-execution-plan.md#6-p4p5--内容收尾与发行) 时记录产品版本、代码提交、ZIP 的 SHA-256、首发范围内的测试结果及上一版可回退包。
