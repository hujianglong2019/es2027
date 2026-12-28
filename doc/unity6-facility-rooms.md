# 俱乐部建设 · 2026 年 12 月 28 日

## 实际入口

经理首页点击工具图标，也可以点击建设建议。左栏按已建、可建、锁定分组，同组按原版房间编号。基地显示下一级新解锁设施、已开放房间、日常状态和维护费。点击左栏或清单进入详情。锁定时能预览效果、价格、工期及所需基地等级。确认报价才扣款，施工期间显示剩余天数和完工日期。

还原 UIFacility、UIHome、UITrainingRoom、UIRestRoom、UIEnterainmentRoom、UIGym、UIDiningRoom、UIHealthCenter、UIMediaRoom、UIPeripheralRoom。复用 UICenter 及 UIDialog。原版预制体里包含未使用的业务页，沿用原版开局仅显示房间信息。保留现有维护费预估、账单、康复建设计划和选手状态。建设和升级共用原来的一条施工队列。

## 缩略图

原项目有三套基地和 80 个房间模型组合，预制体中 HomeImage 指向的生成资源未随源工程提供。用这批模型在 Unity 编辑器内重新渲染，按房间的外墙裁出地板和墙面，补全三级基地中借用相邻房间的单面墙。光照、部分开口、装饰屏幕及墙面与旧版仍有细微差异。原本地模型和 .meta 没有修改。

- 83 张图位于 `Assets/Resources/Build/Facility/Icon`。目录受 Build 忽略规则影响，已逐文件纳入版本控制。
- 转换器 `Migration/Validation/convert_club_panels.py` 用原预制体 SHA-256 核对输入，仅清除运行时必定换掉的 HomeImage 占位引用。
- 复现图片可在独立 Unity 6000.3.30f1 项目副本中设置 `ES2027_FACILITY_ICON_OUTPUT` 指向空输出目录，使用图形模式的 `-batchmode -executeMethod ESportsClub.Editor.LegacyFacilityIcons.Run -quit`。不要传 `-nographics`。重新渲染后先对照，保留项目现有图片的 .meta。

## 已验证

原始实屏和测试工程留在本机，以下路径相对于 `Program/ESCUnity6/Builds/Session-20261226`。[SHA-256 清单](unity6-facility-rooms.sha256) 可复核每一张图。

- 旧版 `NativeUI/Test/{ChineseRooms,EnglishRooms,ChineseRooms1080,EnglishRooms1080}`，每组 Room1–Room9，对应左栏九个房间，共 36 张。先完成建队再直接打开建设，排除其他窗口残留。
- 快照 94095ca0cad55374。独立 Win64 `Review-28-1532/Standalone`，重开同一测试档，简英 1280×720 及 1920×1080。每组实点九个房间、升级与建造取消、从清单返回详情，校验锁定条件、文字、余额和图标。另从该档内存副本按下七次确认，复看开工、二级、三级基地和康复中心开放。每组 42 张经营画面，其中含建设入口、九个房间、两类报价和六个施工节点，共 168 张。英文页不应混入简中或显示未解析键名。
- 康复路线从游戏内 2017-01-20 的 300,000 起，七笔工程合计 62,040，余额 237,960。按预估的最早工期于 2017-03-01 开放治疗。此路线仅推进建设时钟，未计入正常赛程的工资、其他支出及收入。
- 同快照 `Teams/steps.txt` 中 15:32 起的 Maintenance、Treatment、Tutorial、Facility 均通过。覆盖每月 15 日入账、撤销报价、重复确认、在建重开、自动付款设置、伤病处理、新手引导与三级基地替换。前一快照 458fc29a5a33c64a 的 LeagueSponsorMail 也通过，覆盖开局 UI 的价格、解锁和完整显示检查以及原版联赛赞助邮件。
- 实屏发现施工图标遮日期、报价透出背后文字、简中说明断行，已重新拍摄确认。另见 [L034](unity6-localization-review.md)。当前未逐一实点全部 80 个家具等级组合，未核对长赛季中全部建设与比赛同日组合。保留为局部验收。
