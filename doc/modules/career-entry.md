# 生涯入口与存档

Windows 发布版先播放原 `UISplash` 工作室动画和 `UIStartGame` 平台动画，进入原 `UILogin` 标题。标题、模式选择、经理和故事入口复用原 Prefab、Steam 背景和图集。设置和退出位于标题页，退出使用原版确认框。Windows 程序图标使用原工程的 `StartLoading/icon.png`。

经理模式和故事模式均支持新建、继续最近有效本地档及从列表选择载入。经理模式提交新俱乐部资料后从原 `UILoginLoading` 进入联赛选择，继续或载入从同一面板进入俱乐部，Loading 显示实际配置和存档准备阶段。独立选手生涯使用原 `UICareerLoadingGame` 开始或读取章节。

中国 MOBA 正常财政开档走建队、选择乙级联赛、人员与设置确认。中国 FPS 普通财政用同一俱乐部入口选择亚洲区乙级，赛历和结果按 FPS 存档恢复。故事模式见[独立选手生涯](player-career.md)。

经理模式的载入对话框复用原版 `UISaveGames.prefab`。本地档可先选择、查看实际游戏日期及文件修改时间，再确认载入。故事模式使用原版 `UICareerSaveLoad` 和 `UICareerSaveLoadPanel` 的独立存档卡，保留二次确认。旧版 Unity 6 单档 `legacy-opening.json` 继续可读，新俱乐部生涯和故事模式分别使用独立文件。损坏档可识别为不可读。云存档标签、游戏组模、选手注册和联机入口保留在原位置，这一版接入本地存档和单机流程。

## 全局设置

标题设置沿用原 `UISetting` 的游戏、画面、声音三页。窗口模式、分辨率、画质、后台运行及总音量、音乐、音效可调整，并在本机保存。取消会恢复上次确认值。俱乐部邮件规则沿用各存档中的[邮箱设置](mail-settings.md)。

俱乐部 HUD 的齿轮打开原 `UIPause`，支持继续、保存当前档、全局设置、存档自定义及退出到标题。运行中另存为和载入仍由 M03 跟踪。

语言、货币、日期格式、自动存档频率、正式教程以及依赖平台服务的功能仍待接入。

## 核对与验收

- [Steam 实机](../steam-reference.md)确认原版标题和经理模式分层、云端／本地存档及载入确认。
- Unity 入口 `LegacyLeaguePreviewValidation.RunCareerMenu` 覆盖原档和新档共存、最近有效档、选档确认与损坏档。
- Unity 入口 `LegacyOpeningTitleValidation.Run` 已通过真实指针射线点击。覆盖原版背景、标题设置、退出确认与取消、经理模式本地档预览及确认、故事独立入口和联机锁。
- `LegacyLeaguePreviewValidation.RunOriginalFrontend` 在 Unity Play Mode 覆盖工作室和平台标识到标题、设置往返、继续经理档、俱乐部暂停、创建俱乐部进入联赛及故事章载入。
- `LegacyStartupValidation.Run` 验证启动平台分支、画面动画、声音和完整的进度显示。
- M03／M04／X01 继续跟踪存档管理、云同步、其他开局和正式教程。
