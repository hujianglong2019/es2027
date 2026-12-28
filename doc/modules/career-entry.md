# 生涯入口与存档

Windows 发布版先播放原 `UISplash` 工作室动画和 `UIStartGame` 平台动画，进入原 `UILogin` 标题。标题、模式选择、经理和故事入口复用原 Prefab、Steam 背景和图集。设置和退出位于标题页，退出使用原版确认框。Windows 程序图标使用原工程的 `StartLoading/icon.png`。

经理模式和故事模式均支持新建、继续最近有效本地档及从列表选择载入。经理模式提交新俱乐部资料后从原 `UILoginLoading` 进入联赛选择，继续或载入从同一面板进入俱乐部，Loading 显示实际配置和存档准备阶段。独立选手生涯使用原 `UICareerLoadingGame` 开始或读取章节。

经理开档可选贫穷、普通或富裕。MOBA 和 FPS 可在原版建队菜单开放的 58 个国家和地区中建队，按各自的五个和四个赛区选择乙级、甲级或超级联赛。赛历和结果随对应项目存档恢复。故事模式见[独立选手生涯](player-career.md)。

经理模式的载入对话框复用原版 `UISaveGames.prefab`。本地档可先选择、查看实际游戏日期及文件修改时间，再确认载入。故事模式使用原版 `UICareerSaveLoad` 和 `UICareerSaveLoadPanel` 的独立存档卡，保留二次确认。旧版 Unity 6 单档 `legacy-opening.json` 继续可读，新俱乐部生涯和故事模式分别使用独立文件。损坏档可识别为不可读。云存档标签、游戏组模、选手注册和联机入口保留在原位置，这一版接入本地存档和单机流程。

## 全局设置

标题设置沿用原 `UISetting` 的游戏、画面、声音三页。窗口模式、分辨率、画质、后台运行及总音量、音乐、音效可调整，并在本机保存。取消会恢复上次确认值。俱乐部邮件规则沿用各存档中的[邮箱设置](mail-settings.md)。

俱乐部 HUD 的齿轮打开原 `UIPause`，支持继续、保存当前档、命名另存为、载入、全局设置、存档自定义及退出到标题。经理存档页可在标题与暂停菜单使用，支持删除非当前本地档。覆盖、载入和删除各有二次确认。运行中读取失败时可返回当前俱乐部。

经理模式的日期可按日／月／年、月／日／年或年／月／日显示，货币可显示美元、人民币、欧元或英镑。换算沿用原固定汇率，账本和存档金额仍以原值记账。

自动保存可设为每 1、7、14 天，每月、每年或从不，按实际推进日期触发。每个职业有独立的轮转自动档。标题的「继续游戏」可恢复最新进度，载入列表显示手动档与正式自动档。重载时按原版规则重启自动保存周期。

语言目前固定为简体中文。原版 Steam Build 3483620 开放英语和简体中文，英语迁移见[离线完整迁移计划](../unity6-offline-migration-plan.md)。新手引导开关可控制新经理档，首页与日历已接入。云存档和其他平台功能仍待接入。[经理模式引导](manager-tutorial.md)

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

正式标题流程和开档矩阵分别覆盖中国 MOBA、FPS 各三档初始资金，共六种组合。标题流程验证输入表单、原 Loading 和联赛选择，三档余额分别为 100,000、300,000 和 600,000。开档矩阵验证每种组合生成五名首发，完成 1 月 22 日首场友谊赛，并从存档恢复对阵、胜方、注册顺序、财政档位和余额。[正式入口专项](../../Program/ESCUnity6/Assets/Editor/LegacyOriginalFrontendValidation.cs) · [开档矩阵专项](../../Program/ESCUnity6/Assets/Editor/LegacyOpeningManagerStartMatrixValidation.cs)

2026-12-14 两项通过。日志位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-ManagerFinance/` 的 `OriginalFrontend-retest.log` 和 `ManagerStartMatrix.log`。

### 亚洲区 FPS 海外开档

国家到赛区按原版 `NewGameData.division` 读取 `CfgNation.divisionFps`。建队菜单中亚洲区包括中国、澳大利亚、印度尼西亚、印度、日本、哈萨克斯坦、韩国、蒙古、新西兰、菲律宾、朝鲜、新加坡、泰国和越南。澳大利亚、新西兰从大洋洲下拉进入。原版建队菜单隐藏 HKG 和 TPE，移植继续使用相同名单。

2026-12-14 开档矩阵扩到 45 种组合。14 个国家和地区各验证三档 FPS 财政，并回归三档中国 MOBA。每个组合生成与俱乐部同国籍的五名首发，完成首场比赛，读档恢复国家、地区、联赛、阵容、余额和赛果。日志 `ManagerStartMatrix.log` 位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-AsianFpsOpening/`。

该批次的正式标题 Play Mode 从亚洲选择日本、从大洋洲选择新西兰，分别完成联赛选择、阵容确认、进入俱乐部及从标题续玩。见同目录 `OriginalFrontend.log`。

日本东京和中国浙江样本各完成 FPS 2018 春夏两季，分别验证 44 场玩家比赛、220 场 AI 比赛、冬窗签约和跨季存档。日本档年末重载后仍保留国家、地区及下一赛季名额。见同目录 `JapaneseFps2018.log` 与 `ChineseFps2018.log`。

### FPS 四赛区开档

亚洲区、欧洲区、美洲区、非洲及中东区分别从乙级 31、32、33、34 开始。赛季升降级按原联赛链路加载各自的甲级和超级联赛。存档用所选国家重新解析赛区，并校验保存的初始联赛 ID，原有亚洲区档沿用 31。

2026-12-14 开档矩阵通过 95 种组合。58 个国家和地区均验证普通财政，亚洲区以及德国、美国、沙特阿拉伯另验证贫穷与富裕，并回归中国 MOBA 的三档财政。每种组合完成 1 月 22 日友谊赛，读档核对国家、地区、联赛、阵容、余额和赛果。日志 `ManagerStartMatrix.log` 位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-FpsDivisions/`。

正式标题 Play Mode 通过日本、新西兰、德国、美国和沙特阿拉伯的建队、阵容确认和续玩。联赛选择卡片使用原 `CfgCompetition.nameCN` 和赛区图标，切换赛区会重新生成三张卡片。见同目录 `OriginalFrontend-final.log`。

德国、美国、沙特阿拉伯和中国样本各跑通 FPS 2018 春夏两季，分别验证 44 场玩家比赛、220 场 AI 比赛、晋级后赛程、冬窗买入、赛果读档及下一年度注册。三个新增赛区另验证超级联赛附加赛落败后转入本赛区甲级、退役日和历史赛季升降级记录。日志位于同目录。

### FPS 甲级和超级联赛直接开档

四赛区分别开放甲级 21–24 和超级联赛 11–14。联赛选择读取对应级别的俱乐部、首发重抽和职员配置。档案记录初始联赛、建队时每次选级和首次生成的阵容姓名，支持返回联赛列表换级、保留已编辑资料及读档重放。首季保留同赛区三个级别的积分和名额交换，夏季按实际升降级结果注册。旧乙级存档缺少逐次选级字段时沿用原有的初始联赛。

`LegacyOpeningRegularSeasonValidation.ValidateFpsAdvancedOpening` 用中国、德国、美国和沙特阿拉伯验证两个起始级别，共八种普通财政样本。各样本核对原版席位、换级后保留编辑过的选手资料、首场原生 FPS 正赛、阵容姓名和赛果读档。甲级样本控制首季赛果取得第一，升入本赛区超级联赛。超级联赛样本以第十一名参加附加赛，落败后读回夏季甲级注册。旧格式乙级样本验证初始联赛、阵容 ID 和手工改名恢复，过去未写入存档的随机姓名仍按旧机制生成。复跑证据在本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-FpsAdvancedOpening/`。

标题 Play Mode 覆盖德国甲级和美国超级联赛的建队、联赛卡片、确认阵容、返回标题和继续。回归覆盖中国 FPS 2018 春夏两季、冬窗买入以及五个 MOBA 赛区的首季晋级和杯赛读档。

### MOBA 五赛区开档

通过原版 `CfgNation.divisionMoba` 将中国、韩国、欧洲、北美和外卡赛区接到乙级 231–235，并按本赛区原联赛链路加载甲级和超级联赛。俱乐部人员页显示当前联赛简称，联赛选择和赛果邮件读取 `CfgCompetition.nameCN`。地区杯抽签使用当前赛区的实际联赛注册名单，全球俱乐部池包含玩家接替的原俱乐部席位。存档按国家恢复赛区，校验保存的初始联赛 ID。旧中国 MOBA 档仍用 231，缺少财政字段的老档沿用普通档。

2026-12-14 使用 Unity 6000.3.30f1 在隔离工程验证 `10dd1ad` 加本地改动。开档矩阵通过 160 种组合，包含 68 种 MOBA 和 92 种 FPS。两项目都覆盖 58 个国家和地区的普通财政，另对部分样本覆盖贫穷和富裕。每种组合运行首场友谊赛并核对读档后的国家、地区、联赛、阵容、余额和赛果。

`LegacyOpeningManagerStartMatrixValidation.RunMobaDivisions` 覆盖中国、韩国、德国、美国和澳大利亚。五个样本均验证了 240 队的全球俱乐部池、本赛区超级联赛赛程、2 月杯赛参赛和抽签读档，以及控制玩家赛果取得乙级首名后升入本赛区甲级。夏季读档后再次核对甲级注册与地区杯的本赛区抽签池。日志和输入文件哈希位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-MobaDivisions/`。

`LegacyLeaguePreviewValidation.RunOriginalFrontend` 通过韩国、德国、美国和澳大利亚的标题建队、三张联赛卡片、阵容确认、俱乐部人员页简称、联赛赛果邮件名称及标志、保存后返回标题并继续。海外多年的赛季与本轮 Win64 桌面包仍待验收。

### MOBA 甲级和超级联赛直接开档

五赛区分别开放甲级 221–225 和超级联赛 211–215。联赛卡片读取所选级别的俱乐部、专精和奖金。建队沿用原版席位、首发重抽和职员规则，返回联赛列表换级时保留选手资料。存档记录首次生成姓名及选级顺序，首季保存三个级别的赛果与附加赛，夏季按实际升降级重新注册。地区杯使用对应赛区的注册名单，季中冠军赛按实际超级联赛积分榜确认参赛资格。

`LegacyOpeningManagerStartMatrixValidation.RunMobaAdvancedOpening` 用中国、韩国、德国、美国和澳大利亚验证两个起始级别，共十种普通财政样本。各样本核对原版席位、换级后保留选手资料、首场原生 MOBA 正赛，以及 2 月杯赛抽签和读档。甲级样本按控制赛果取得首名后升超，超级联赛样本以第十一名参加附加赛，落败后降入甲级。十种样本均重新读回夏季注册和赛程。

`LegacyOpeningManagerStartMatrixValidation.RunMobaAdvancedWorldCup` 用德国超级联赛样本验证季中冠军赛等待正赛完成、联赛第一名取得参赛资格、首场杯赛结算及读档恢复。标题 Play Mode 通过韩国甲级与德国超级联赛的选卡、确认阵容、人员页简称、赛果邮件赛事名称及标题续玩。专项日志与输入文件哈希位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-MobaAdvancedOpening/`。

2026-12-14 在 Unity 6000.3.30f1 隔离工程回归五个 MOBA 乙级赛区、八种 FPS 高级联赛组合和缺少选级字段的旧 FPS 存档。待验收范围包括海外多年赛季和包含本轮改动的 Win64 桌面包。
