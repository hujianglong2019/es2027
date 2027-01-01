# 1 月 1 日 Win64 阶段试玩

## 23:44 版

[试玩程序](../Program/ESCUnity6/Builds/Preview-20270101-2344/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-2344/ESportsClub-Preview-20270101-2344-Win64.zip) · [802 项校验](unity6-jan01-preview-2344.sha256)

代码快照 `03994d50`，冻结输入 `cfe0ef941387c424`，4,547 项。ZIP 152,992,813 字节，SHA-256 `a99ca20351d910670f743190281d88d413bb4d39c34488d865c83f366ed8f769`。解压 150 个文件逐项一致。较 23:28 版增加[餐馆数量](unity6-city-shops.md)、[FPS 库存拖放及价格](unity6-fps-shop.md)和[职员还价菜单](unity6-staff-profiles.md)。

同一输入的隔离测试包跑完前版 33 段，以及餐馆、FPS 自定义采购、两项目还价和经理 BP 各两段，共 41 段、1,942 次指针和 752 张图。另以新产品标识从[仓内脚本](unity6-standalone-validation.md)跑三模式保存与重读，六次验证测试进程音量 0。普通版没有测试入口。此后调整的战棋控制按钮另计。

## 23:28 版

[试玩程序](../Program/ESCUnity6/Builds/Preview-20270101-2328/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-2328/ESportsClub-Preview-20270101-2328-Win64.zip) · [471 项校验](unity6-jan01-preview-2328.sha256)

代码 `295f9398`，冻结输入 `ff655cf2a4ee2175`，4,547 项。ZIP 152,992,298 字节，SHA-256 `c35823acc72a3c5bd408fa9548d338b73f62505d525328b97e53632e385036d5`。空目录解压后 150 个文件逐个一致，普通包内未检出隔离入口。包含世界赛日历、英文属性、战棋飘字及剑形提示、个人榜、FPS 回合 MVP、经理旧档单伤付款接续、经理 BP 保留待选和助攻名单重建修正。

同一份源码另建隔离测试包，33 段完成，1,278 次指针、429 张图。经理双项目保存重读、故事和冠军线路、世界赛、存档槽、课程与青训外，加验健康、联赛赞助回单、榜单和 FPS 比赛。另测四段[经理 BP](unity6-manager-draft-detail.md)。普通桌面实机和听感不由此推定。此后餐馆数量、FPS 拖回库存、职员合同反馈另行验证，未进本包。

## 22:06 版

[试玩程序](../Program/ESCUnity6/Builds/Preview-20270101-2206/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-2206/ESportsClub-Preview-20270101-2206-Win64.zip) · [264 项校验](unity6-jan01-preview-2206.sha256)

代码 `58534929`，输入 `13ed3285ba1b0055`，4547 项。ZIP 152,985,192 字节，SHA-256 `30eeaddc761128ccd43a04276e1e10edb1f9d52b06aaf413aae8475311f5770b`。空目录解压比对 150 件，同输入 Win64 测试版 27 段、895 次指针、228 图通过。Windows 测试进程会话音量为零，普通版用户音量不变。隔离验证与桌面验收分开。

含 21:06 版之后的 [UI109–120](unity6-ui-restoration.md)，包括研发与团建的人选资料、球探卡、首发与转会历史、杯赛名次、FPS 选图及倍速弹道、战棋和生涯英雄资料。世界赛日历、英文状态页属于之后的提交。[普通包六次启动](unity6-jun24-candidate.md)已完成，听感及后续改动另验。

## 21:06 版

[试玩程序](../Program/ESCUnity6/Builds/Preview-20270101-2106/Win64/ESportsClub.exe) · [完整 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-2106/ESportsClub-Preview-20270101-2106-Win64.zip) · [264 项校验](unity6-jan01-preview-2106.sha256)

代码 `5b7ab01f`，输入 `39c60b56e47ef0c2`，4547 项。ZIP 152,976,172 字节，SHA-256 `97af14b19e7a155cb9a118e49da87e07fea1df283208363aea6e0aaf7ed7de66`。空目录解压比对 150 件，同输入 Win64 测试版 27 段、895 次指针、228 图通过。Windows 测试进程会话音量为零，普通版用户音量不变。隔离验证与桌面验收分开。

含 20:24 之后 [UI97–108](unity6-ui-restoration.md) 的队伍、合同卖方、职员和英雄资料、采购提示等入口，以及[战棋伤害修正和新旧备战](unity6-chess-feedback.md)。后续的研发对比和团建人选资料未收入此包。

## 20:24 版

[程序](../Program/ESCUnity6/Builds/Preview-20270101-2024/Win64/ESportsClub.exe) · [整包 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-2024/ESportsClub-Preview-20270101-2024-Win64.zip) · [244 项校验](unity6-jan01-preview-2024.sha256)

代码 `a98f3468`，输入 `d5ec73f11f2f0731`，4547 项。ZIP 152,972,521 字节，SHA-256 `e86147b2e7cfcfa1a602dbe47a50d2fa4a0f76aa84bafd2bd8eb70ea5ba22241`。普通包保留独立设置，ZIP 在空目录解压并核对 150 个文件。同源 Win64 测试包独立启动 27 段、843 次指针、208 图，清单相对 Builds。测试音量只调隔离应用会话。普通包 B6 和 F2 单独验收。

- 包含 [UI92–96 队名](unity6-club-links.md)的第一批入口、[合同管理与新旧合同](unity6-transfer-screens.md)、FPS 慢放、战棋四向镜头与待机返还、餐馆加成导入。
- 自由市场分析师、BP 英雄悬停、赛前和赛后邮件队名、采购说明、集训邀请与合同卖方等后续提交尚未收入此包。

## 19:20 版

[程序](../Program/ESCUnity6/Builds/Preview-20270101-1920/Win64/ESportsClub.exe) · [整包 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1920/ESportsClub-Preview-20270101-1920-Win64.zip) · [244 项校验](unity6-jan01-preview-1920.sha256)

代码 `61fd6bf9`，输入 `08a2a2965a5c9507`。ZIP 152,966,925 字节，SHA-256 `327f94c2486960d43e3eefd52fd2603759c1d7b62ca53818fd86a258a4bc2655`，解压到空目录逐项核对 150 个文件。普通包清单从 Builds 起算。同源测试包 27 段、843 次指针、208 图。

- 财务请从赛季总览进流水，点联赛赞助及签约款。原季报和扩展回单的边界见[二级页面](unity6-ui-secondary-pages.md)。
- 新增[到队信、已签合同查阅](unity6-transfer-screens.md)、生涯装备格悬停、FPS 五人采购及首发资料编辑、[MOBA 助攻名单](unity6-moba-series.md)。
- 合同管理选手行和头像查阅的 `fb1b606d` 晚于打包。普通版 B6/F2 未复验。

## 18:48 版

[程序](../Program/ESCUnity6/Builds/Preview-20270101-1848/Win64/ESportsClub.exe) · [普通包](../Program/ESCUnity6/Builds/Preview-20270101-1848/ESportsClub-Preview-20270101-1848-Win64.zip) · [244 项校验](unity6-jan01-preview-1848.sha256)

代码 `7140aaae`，输入 `0ca38469c386a145`。ZIP 152,963,588 字节，SHA-256 `148a8ae5415e31287de363ef4c8bee8cfb19eccb60cff2dba994f3fe8bb51aab`。干净解压 150 项一致。同源测试包 27 段、843 次指针、208 图。已含[玩家截图涉及的财务流水、六类回单及其他二级页](unity6-ui-secondary-pages.md)、合同到期和退役信查人。签入选手到队信、采购五人栏与天赋装备格悬停不在此版。普通版 B6/F2 尚未复验。

## 16:26 版

[程序](../Program/ESCUnity6/Builds/Preview-20270101-1626/Win64/ESportsClub.exe) · [普通包](../Program/ESCUnity6/Builds/Preview-20270101-1626/ESportsClub-Preview-20270101-1626-Win64.zip) · [242 条摘要](unity6-jan01-preview-1626.sha256)

代码 `a2b00da0`，输入 `992a2f7a6921f064`。ZIP 152,953,676 字节，SHA-256 `34ea177abec618db3a2078cf6beb09a9ed3e0a4b16c036e011a621a2d5d0b90a`，干净解压 150 项一致。主线测试包 27 段、837 次指针、206 图。含签表查人和 FPS 回看焦点修正。普通版桌面验收中断，未取得本版实屏。此版本赛季流水与六类回单仍使用独立纯色面板。

## 1 月 1 日　15:22 普通版桌面结果

[六次启动](unity6-jun24-candidate.md)覆盖两种语言和尺寸的旧档与直播、LG 15–9 夺冠、重开、回退和经理双图声画。[证据清单](unity6-jan01-desktop-1522.sha256)相对 Builds。仍见 MOBA 标记重叠、FPS 定位后原坐标误悬停。后续改动需在更新的普通包重测。

## 15:22 联测版

[本机程序](../Program/ESCUnity6/Builds/Preview-20270101-1522/Win64/ESportsClub.exe) · [普通 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1522/ESportsClub-Preview-20270101-1522-Win64.zip) · [242 条校验记录](unity6-jan01-preview-1522.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `cdcefc10`，输入 `42ce42618d154567` 共 4,545 项。普通 ZIP 153,585,238 字节，SHA-256 为 `233bbaa9daeb1fe96ee025ca616912bc2a686ab74d7a6fa6fe8fce9ab22dc951`。干净解压 150 件逐一与原普通包、校验表匹配，普通包未含测试入口。
- 比 14:50 多了[设施原版费用](unity6-facility-rooms.md)、[FPS 自定义采购重开](unity6-fps-shop.md)、[分路阵营提示](unity6-career-live.md)、[消耗红圈](unity6-moba-series.md)、[战棋反馈](unity6-chess-feedback.md)和[自动选敌](unity6-ladder-goals.md)、[经理存档](unity6-manager-save-card.md)、[月初杯赛报名](unity6-cup-schedule.md)。
- 同源测试版 27 段、837 次指针、206 图。主流程、通关、手动存档、教学重启和青年赛均通过。普通版 B6 和 F2 单列桌面结果。

## 14:50 联测版

[本机程序](../Program/ESCUnity6/Builds/Preview-20270101-1450/Win64/ESportsClub.exe) · [普通 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1450/ESportsClub-Preview-20270101-1450-Win64.zip) · [242 条校验记录](unity6-jan01-preview-1450.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `946e2897`，输入 `b933d0f242fd1dbf` 共 4,545 项。ZIP 153,581,375 字节，SHA-256 为 `6f02c84a039d5bcd74f0b518119bb72992e4aae31aac4af2c5f9643e0df77d20`。普通版未带测试入口，干净解压 150 件逐一匹配，校验路径相对 Builds。
- 相比 13:57，包含人员续约、市场空岗、来信回复与杯赛确认，直播达标、推荐文案裁切和工资加成位置，五图架枪、MOBA 双模式地图移动和回城、战棋开场强弱、关系天赋及报名凭证。此包不含之后的工程费原面板、自定义采购重进、分路图标和战棋自动选敌。
- 同源隔离版 27 段、837 次指针、206 图，主线 15 段、双项目通关 4 段、手动存档 2 段、教学重启 2 段和青年赛 4 段均过。普通版 B6、F2 桌面验收单列。

## 13:57 联测版

[本机程序](../Program/ESCUnity6/Builds/Preview-20270101-1357/Win64/ESportsClub.exe) · [普通 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1357/ESportsClub-Preview-20270101-1357-Win64.zip) · [239 条校验记录](unity6-jan01-preview-1357.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `f5ceff57`，固定输入 `a3279832000e7dd4` 共 4,531 项。ZIP 153,491,766 字节，SHA-256 为 `de8b9107941b52fc2b6a50f1a5f9051a76653474eb000146f3e30cc31ef5d2b8`。干净解压后 150 件逐一匹配，普通版不含独立测试入口。哈希路径相对 Builds。
- 新增[战棋滑入命中及攻击前技巧说明](unity6-chess-feedback.md)、[赛季总结信回看历史联赛](unity6-league-competition.md)、[英雄定位](unity6-moba-series.md)与[集训和商谈中的关系入口](unity6-club-communication.md)。13:57 之后的转会空岗、来信键盘答复、报名确认及直播判定修复均未包含。
- 同源隔离 27 段通过，共 837 次指针、203 图。含主线 15 段、双项目通关 4 段、手动存档 2 段、教学重启 2 段和青年赛 4 段。两种语言[普通包桌面复查](unity6-jun24-candidate.md)确认直播署名及正文，英文选项仍有缺字。未放行。

## 13:41 联测版

[本机程序](../Program/ESCUnity6/Builds/Preview-20270101-1341/Win64/ESportsClub.exe) · [普通 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1341/ESportsClub-Preview-20270101-1341-Win64.zip) · [239 条校验记录](unity6-jan01-preview-1341.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `80cc7c6d`，固定输入 `6f3b3853b632086f` 共 4,531 项。ZIP 153,486,376 字节，SHA-256 为 `fbec615f64b509b939243e7835ef7f6ebbbef855630b6a57369ccb7d0eac0ef5`。干净解压后 150 件逐一匹配，普通版不含独立测试入口。哈希路径相对 Builds。
- 包含首页冠军之路、未入围通知、杯赛与训练交互、FPS 代购与暂停、MOBA 交锋前警示、结局按钮和战棋拥挤时选人修正。新增[从空位直接招聘](unity6-staff-profiles.md)、[三场直播工作人员姓名及台词](unity6-career-interview-final.md)和战棋移动受限提示。
- 同源隔离 Win64 的 27 段通过，837 次指针、203 图。主线 15 段、双项目通关 4 段、手动存档 2 段、教学重启 2 段、青年赛 4 段。此版仍有战棋人物卡移动过程中可能抢走指针的问题，修复 `96d07744` 和之后的改动未包含。未作最终普通包验收，不打标签。

## 12:43 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-1243/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1243/ESportsClub-Preview-20270101-1243-Win64.zip) · [237 项校验记录](unity6-jan01-preview-1243.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `003b80f0`，固定输入 `f50b61ac57cbb949` 共 4,527 项。ZIP 152,834,326 字节，SHA-256 为 `5197eca951d57ca28d02495f0429986322a9f04d13191b7f179020e51000410c`。干净解压后逐项核实 150 件。清单相对 `Program/ESCUnity6/Builds`。
- 新增[未签教练和分析师资料编辑](unity6-staff-profiles.md)、[FPS 名单跟看](unity6-fps-round-end.md)、[生涯蓝方复活读秒](unity6-career-live.md)、[战棋自动回合暂停查看资料和头顶血量避让](unity6-chess-feedback.md)。
- 同源隔离 Win64 的 27 段联测通过，837 次指针、201 图。覆盖主线 15 段、双项目通关 4 段、存档槽 2 段、教学与重启 2 段、青年赛 4 段。[普通包六次桌面结果](unity6-jun24-candidate.md)和[校验记录](unity6-jan01-desktop-1243.sha256)已归档。仍有直播署名及棋盘遮挡、误选，未打标签。

## 12:14 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-1214/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1214/ESportsClub-Preview-20270101-1214-Win64.zip) · [237 项校验记录](unity6-jan01-preview-1214.sha256) · [独立试玩](unity6-preview-profile.md)

- 代码 `a031509e`，输入 `f7a7842d4337c50e`。ZIP 155,207,784 字节，SHA-256 为 `8968cc9b20c983f10b53b107d4f29b13654f64e09d5554edae9d877efc81340a`。干净解压并逐一核对 150 个文件。清单相对 `Program/ESCUnity6/Builds`。
- 包含[青年赛片头](unity6-youth-cup-intro.md)、[双方赛前资料](unity6-friendly-scout.md)、[塔弹与技能范围](unity6-chess-feedback.md)、[冠军直升情绪](unity6-league-competition.md)、[安拆包进度](unity6-fps-round-end.md)、[商谈与 MOBA 击杀提示](unity6-manager-detail-actions.md)。
- 同源隔离 Win64 通过 27 段，837 次指针、201 图。主线 15 段、双项目通关看标题和继续 4 段、存档管理 2 段、研发教学和重启 2 段、青年赛双项目双语 4 段。普通桌面验收另记。本包未打标签。

## 11:16 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-1116/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1116/ESportsClub-Preview-20270101-1116-Win64.zip) · [205 项校验记录](unity6-jan01-preview-1116.sha256)

- 代码 `d37e10ef`，构建输入 `1ca9f5237c56a071`。ZIP 153,962,759 字节，SHA-256 为 `419b48fa5cd8e45007d0e152c1537b17c2aa97e00d9c556f7c326c845edf35bf`。从 ZIP 解压到新目录并核对 149 个文件。清单相对 `Program/ESCUnity6/Builds`。
- 增加[早期存档研发教学](unity6-research-lesson.md)、[双项目通关及手动保存](unity6-world-ending.md)，青年赛片头尚未包含。
- 同源 Win64 隔离包通过 23 段，767 次指针操作、173 图。含原有 15 段主线，另验双项目每项两条通关路径、两个经理存档页的快速保存及覆盖、研发教学简中到英文重启。冠军样本由赛季测试准备。普通包仅核包，未在用户资料下启动。B6、F2 未在此包验收，未打标签。

## 10:24 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-1024/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-1024/ESportsClub-Preview-20270101-1024-Win64.zip) · [103 项校验表](unity6-jan01-preview-1024.sha256)

- 代码 `d362037b`，构建输入 `7cd6ee6c16d060ef`。ZIP 153,303,525 字节，SHA-256 为 `bef1d27ce8d8ba6461ff415dcebf3b4e67edfbf6102348ab8975cf195516db58`。解压至独立目录，149 个文件与构建产物逐一比对通过。校验表相对 Program/ESCUnity6/Builds。
- 相比 04:01 版，增加[经理禁选头像、提示与克制指南](unity6-localization-review.md)、[战棋转移状态与塔弹](unity6-chess-feedback.md)、[训练赛异常后的重开](unity6-career-swap.md)和[FPS 自定义派枪、护甲与录像验证](unity6-fps-shop.md)。
- 同源隔离版 Session-20261226/Review-01-1024 通过 15 段，611 次指针操作、79 张图。MOBA、FPS 建档与重读，赞助、经营、采购和录像，生涯训练、直播、败局重试、获胜、回退、新游戏、继续和退出。另有同源战棋四段。普通版只核包，未启动或触碰用户存档。尚未打新试玩标签。

## 04:01 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-0401/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-0401/ESportsClub-Preview-20270101-0401-Win64.zip) · [102 项校验表](unity6-jan01-preview-0401.sha256)

- 代码 `7b716e4d`，普通包和隔离版使用相同源码清单 `d680b6309386e573`。ZIP 153,300,363 字节，SHA-256 为 `4fb1f8b0a6841939065db3ddf323ff4507207b931bbe4ea2a3a0cdeb5007f2a7`。解压至独立目录，149 个文件与构建产物逐一比对通过。校验表路径相对 `Program/ESCUnity6/Builds`。
- 新增[比较自由选手后进入正式合同](unity6-transfer-screens.md)、战棋选人和换队、FPS 长昵称显示及录像定位。可在战报选中一笔采购，切换跟随队员后回到原记录。生涯城市赛同时覆盖夺冠和失利重试。
- 隔离 Win64 `Session-20261226/Review-01-0401` 通过 15 段，611 次指针、79 张图。覆盖 MOBA 和 FPS 建档、重读、赞助、经营、录像，以及生涯练习、直播、失败、重试、获胜、回退、新游戏、继续与退出。普通版仅核包，未启动或写入个人存档。保留此前各版本。尚未打新试玩标签。

## 02:57 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-0257/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-0257/ESportsClub-Preview-20270101-0257-Win64.zip) · [102 项校验表](unity6-jan01-preview-0257.sha256)

- 代码 `9e5ef17b`，普通包和隔离版同源 `918382fe6a8a2fac`。ZIP 共 153,299,227 字节，SHA-256 为 `28faadaee39754dca000ff5cb043c0800457699291c0371efbfee3a06d8caf19`。解压到新目录后逐项复核 149 个文件。校验表相对 `Program/ESCUnity6/Builds`，保留 01:24 版及其独立记录。
- 含[团建选人](unity6-team-building.md)、[球探资料、改名后签约再读档、跨年及查历史](unity6-scout-desk.md)、[战棋选中标记](unity6-chess-feedback.md)和[联赛、国籍菜单修复](unity6-localization-review.md)。启动普通版时请保留同目录的数据文件。
- 隔离 Win64 `Session-20261226/Review-01-0258` 通过 15 段、611 次指针、79 张图。覆盖两项目经理建档及重读、赞助与经营、FPS 录像、生涯练习、直播、失败和重试、胜利、回退、新档及继续和退出。普通版未启动，未写入个人档案。本包仍是阶段体验，未打新标签。

## 01:24 版

[本机启动](../Program/ESCUnity6/Builds/Preview-20270101-0124/Win64/ESportsClub.exe) · [本机 ZIP](../Program/ESCUnity6/Builds/Preview-20270101-0124/ESportsClub-Preview-20270101-0124-Win64.zip) · [102 项校验表](unity6-jan01-preview.sha256)

运行时代码 `550071a0`。普通包与隔离包输入均为 `9442a6aeec7145f8`，此提交比打包时多一处 Editor 测试修正，不影响 Player。ZIP 共 153,291,884 字节，SHA-256 为 `fbb42ef25a5df62366d2b79fc5921bb3d58ce70a80e4af9307f5602cea3a02d5`。解压全部目录后运行 Win64 中的 ESportsClub.exe。已全新解压逐文件比对 149 项，未在真实用户档案下启动。校验表路径相对 Program/ESCUnity6/Builds，包含构建输入、日志、截图和清单的摘要，安装文件留本机。

- 新增[六地导师与跨月课程](unity6-city-activities.md)、[两店、压力上限、英雄熟练度、晨训与天梯结算](unity6-training-merchant.md)，修正战棋返回、手动禁选与资料返回。建议从生涯晨训切换计划进入选人，比较资料后撤选，再从天梯结算退出并读档确认。
- 同源隔离 Win64 的 Review-01-0124 通过 15 段、611 次指针、79 张图。覆盖 MOBA、FPS 经理建档及读取，生涯练习、直播、失败重试、获胜、回退、新档续玩与退出。另见[生涯专项](unity6-career-training-receipts.sha256)。
- 此版是阶段体验包。用户存档、最终全量回归和剩余实屏验收仍需分别核对，不打新试玩标签。
