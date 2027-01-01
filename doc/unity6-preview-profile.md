# 普通版独立试玩存档

2027 年 1 月 1 日，`5ff3ca60`，自 [12:14 版](unity6-jan01-preview.md)启用。用于同一电脑上的干净试玩和复验。

- 正常双击 ESportsClub.exe 延用原存档和游戏设置。下面的项目参数只对 Windows 普通包生效。不会添加存档、解锁进度、改变赛果或进入测试场景。
- 在解压后的 Win64 目录打开 PowerShell，运行以下命令并保留生成的编号。以后要看同一进度就沿用该编号。

```powershell
$profileId = [Guid]::NewGuid().ToString('N')
Write-Output $profileId
.\ESportsClub.exe -previewProfile $profileId
```

- 独立位置为 `%LOCALAPPDATA%/ES2027/PreviewProfiles/<编号>/`。存档与该目录中的 preferences.json 分开保存。后者保存语言、日期和货币、自动保存、教学、游戏内显示与音量设置。更换编号会开一个新目录。无需复制原档。Unity 自身日志、系统显示和硬件设置不在此保证内。
- 编号为 32 位十六进制非零 GUID。拒绝路径、重复参数、链接目录和链接设置文件。不能打开指定编号时不应回到原档。首次启用空目录可重新设置语言。复验用 -logFile 将日志写入单独目录。

Editor TitleSettings 通过，包含两组独立配置和不合法参数验证。[运行及输入校验](unity6-preview-profile.sha256)，路径相对 `Program/ESCUnity6/Builds/Session-20261226`。普通包另经干净解压、指定独立编号并从标题手动读入一份测试故事档。
