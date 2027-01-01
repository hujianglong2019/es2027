# 标题设置的语言预览、取消和读回

## 1 月 1 日　选手注册与经理模式

`b72642a5`。原 UILogin.ShowRegsiter 通过 Steam 或 WeGame 的内置浏览器访问网络服务。离线包保留原按钮和位置，复用同菜单未开放入口的提示行，不请求外部地址。英文统一 Player Registration 和 Manager Mode，故事解锁说明及原版存档预览跟随。

Ledger TitleCards 输入 `4307af1b647667b2` 通过。Review-01-1422 `e76a7bc00a753e0c` 的 SettingsApply／SettingsReload 先英后中实测四段，检查未开放说明、按钮禁用、单行完整、进入模式和返回。与生涯状态和战棋开场共计 12 段、608 次指针、378 图。[清单](unity6-status-and-opening.sha256)。

## 1 月 1 日　按实拍语言记录联测

`f5ceff57`。原验证只对列举过的场景设置语言，新增场景可能保留先前设置。除专测预览及持久化的 SettingsApply、SettingsReload 外，所有隔离专项在启动时按要求指定语言，截屏时核对。设置回读使用同一独立目录，英文 720p 应用、英文 1080p 重读、中文 1080p 应用、中文 720p 重读。普通版的玩家偏好不变。见 [1359 联测及首次失败](unity6-league-competition.md)。

12 月 30 日补 UI66，范围是从正常标题进设置、切换游戏／视频／声音、预览语言、继续修改、确认放弃、保存、重新打开游戏。原版 UISetting 在更换语言后重新载入页面，改动后点取消会弹出 UIDialog。此前迁移版不预览，直接关闭设置。邮件的开关由 UI24 单独跟踪。

## 玩家能看到的变化

- 更换语言立即更新本面板标签和下拉选项，货币、日期、自动保存、画质和窗口模式保留待确认值。确认才写入偏好并更新主菜单。未更改时直接取消。
- 有未保存的改动时询问是否放弃。继续修改保留预览，确认放弃恢复原来的画质、声音与后台设置。原版“之前设置数据将丢失”改为指明只放弃本次修改。复用原版确认框和背景虚化，防止穿透点中主菜单。
- 英文 Run in background 原先只绘制 Run in，现两行完整显示。日期样例按实际四位年显示。测试以未知语言回落到简体中文，退出预览不覆盖未知值。

## 对照路径与验证范围

[校验清单](unity6-title-settings.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。

| 分辨率 | 原版简中 | 原版英文 | Win64 |
| --- | --- | --- | --- |
| 1280×720 | NativeUI/Test/ChineseSettingLab29 | NativeUI/Test/EnglishSettingLabB29 | Review-30-0002/Standalone/Screens 下 *1280x720.png |
| 1920×1080 | NativeUI/Test/ChineseSettingLab291080 | NativeUI/Test/EnglishSettingLabB291080 | 同目录 *1920x1080.png |

原版隔离副本各取 Game、Video、Audio、Discard。首次英文采样实为中文，已排除，改核语言下拉框后重取。原版从独立启动场景直接进设置，底层是黑色，Win64 从正常标题进入，底层保留虚化后的标题图。原版测试副本关闭时的统计模块异常发生于采图之后，原版图片仅用作控件对照。

Win64 测试输入 `5439ee3356aa65f1`，8 次启动、96 次点击、32 张图。每个分辨率中文切英文并重启，再切回中文并重启。SettingsApplyEnglish、SettingsApplyChinese 表示目标语言，文件名末段 en、zh 是已保存语言，未确认时不同属预期。SettingsReload 检查重启后的菜单、完整英文标签、300,000 美元与人民币换算和 2017 年 1 月 19 日日期格式。实际点选和窗口层级通过，未见空字形。

同输入编辑器核对声音与画质预览和恢复、取消、保存、下拉选项、日历和游戏内格式。启动旧用例漏点确认放弃，更新后在 `518517941b2032a5` 复验通过，差异仅为 LegacyOriginalFrontendValidation.cs。以上未代替多显示器全屏、其他场景设置入口和实际听音。
