# 生涯入口与存档

Windows 发布版先播放原 `UISplash` 工作室动画和 `UIStartGame` 平台动画，进入原 `UILogin` 标题。标题、模式选择、经理和故事入口复用原 Prefab、Steam 背景和图集。设置和退出位于标题页，退出使用原版确认框。Windows 程序图标使用原工程的 `StartLoading/icon.png`。

经理模式和故事模式均支持新建、继续最近有效本地档及从列表选择载入。经理模式提交新俱乐部资料后从原 `UILoginLoading` 进入联赛选择，继续或载入从同一面板进入俱乐部，Loading 显示实际配置和存档准备阶段。独立选手生涯使用原 `UICareerLoadingGame` 开始或读取章节。

中国 MOBA 正常财政开档走建队、选择乙级联赛、人员与设置确认。中国 FPS 普通财政用同一俱乐部入口选择亚洲区乙级，赛历和结果按 FPS 存档恢复。故事模式见[独立选手生涯](player-career.md)。

经理模式的载入对话框复用原版 `UISaveGames.prefab`。本地档可先选择、查看实际游戏日期及文件修改时间，再确认载入。故事模式使用原版 `UICareerSaveLoad` 和 `UICareerSaveLoadPanel` 的独立存档卡，保留二次确认。旧版 Unity 6 单档 `legacy-opening.json` 继续可读，新俱乐部生涯和故事模式分别使用独立文件。损坏档可识别为不可读。云存档标签、游戏组模、选手注册和联机入口保留在原位置，这一版接入本地存档和单机流程。

## 全局设置

标题设置沿用原 `UISetting` 的游戏、画面、声音三页。窗口模式、分辨率、画质、后台运行及总音量、音乐、音效可调整，并在本机保存。取消会恢复上次确认值。俱乐部邮件规则沿用各存档中的[邮箱设置](mail-settings.md)。

俱乐部 HUD 的齿轮打开原 `UIPause`，支持继续、保存当前档、命名另存为、载入、全局设置、存档自定义及退出到标题。经理存档页可在标题与暂停菜单使用，支持删除非当前本地档。覆盖、载入和删除各有二次确认。运行中读取失败时可返回当前俱乐部。

经理模式的日期可按日／月／年、月／日／年或年／月／日显示，货币可显示美元、人民币、欧元或英镑。换算沿用原固定汇率，账本和存档金额仍以原值记账。

自动保存可设为每 1、7、14 天，每月、每年或从不，按实际推进日期触发。每个职业有独立的轮转自动档。标题的「继续游戏」可恢复最新进度，载入列表显示手动档与正式自动档。重载时按原版规则重启自动保存周期。

语言目前固定为简体中文。新手引导开关可控制新经理档，首页与日历已接入。云存档和其他平台功能仍待接入。[经理模式引导](manager-tutorial.md)

## 核对与验收

- [Steam 实机](../steam-reference.md)确认原版标题和经理模式分层、云端／本地存档及载入确认。
- Unity 入口 `LegacyLeaguePreviewValidation.RunCareerMenu` 覆盖原档和新档共存、最近有效档、选档确认与损坏档。
- Unity 入口 `LegacyOpeningTitleValidation.Run` 已通过真实指针射线点击。覆盖原版背景、标题设置、退出确认与取消、经理模式本地档预览及确认、故事独立入口和联机锁。
- `LegacyLeaguePreviewValidation.RunOriginalFrontend` 在 Unity Play Mode 覆盖工作室和平台标识到标题、设置往返、继续经理档、俱乐部暂停、创建俱乐部进入联赛及故事章载入。
- `LegacyStartupValidation.Run` 验证启动平台分支、画面动画、声音和完整的进度显示。
- `LegacyManagerPauseSaveValidation.Run` 用真实临时文件和鼠标射线验证命名、覆盖、取消、损坏档保护、载入和删除。
- `LegacyManagerPauseSaveValidation.RunAutosave` 验证实际日推进、自动档与手动档独立、以及标题继续后保留恢复进度。
- `LegacyTitleSettingsValidation.Run` 验证设置确认、取消、真实经理 HUD 刷新和六档保存周期。


## 经理开档组合

专项覆盖中国开档下 MOBA、FPS 各三档初始资金，共 6 种当前支持的组合。每种组合生成五名首发，完成 1 月 22 日首场友谊赛，并从存档恢复对阵、胜方、注册顺序和余额。三档余额分别为 100,000、300,000 和 600,000。[开档矩阵专项](../../Program/ESCUnity6/Assets/Editor/LegacyOpeningManagerStartMatrixValidation.cs)
