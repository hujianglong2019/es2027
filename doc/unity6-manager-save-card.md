# 经理模式的存档信息卡

## 1 月 2 日　UI71 原档确认层

`073a1ab3`。09:02 实屏[确认框右侧和预览重叠](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/f06.jpg)。沿用原 UISaveGames 及 UIDialog，确认时暂时隐藏右侧资料卡，取消恢复进入前可见性与原选择。09:21 [选择](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f05.jpg) → [英文确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f06.jpg) → [取消](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f07.jpg) → [滚动预览](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f08.jpg) → [再确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f09.jpg) → [再取消](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f10.jpg) → [载入](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f12.jpg)。另有[简中确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z06.jpg)、[取消](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z07.jpg)和[载入](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z09.jpg)。两份测试原件字节一致。

## 1 月 1 日　等待保存进度和原槽保护

`0979f515`。Ledger 的 ManagerPause 在输入 `5e3245317137d0f5` 首次失败。游戏已显示保存进度条，原检查仅等待一帧便枚举新文件。验证现在先要求进度条及写入标记有效，再等实际保存结束、条消失及槽位刷新，超过 15 秒失败。保留另存新槽、覆盖备份、取消、删除、无效阵容载入失败后原俱乐部不变、备战草稿读回的检查，未改实际存档逻辑。

[8 件复验摘要](unity6-manager-save-progress.sha256)。仅改 Editor，`3260ab293fc36911` 的 ManagerPause、AutoSlots、TitleSettings 均过，首轮记录也保留。

12 月 30 日，A16、UI71。04:49 阶段包只显示存档名与部分日期。本次 `dc96ddf` 恢复标题下读档、暂停菜单另存为和读档的原版卡片。

## 选档行为

- 选择前隐藏右侧整张卡。选中后用原 UISaveGamesItemInfo 显示存档名、队徽和俱乐部、比赛日期、地区、资金、当前联赛标志和名称、文件大小、创建和修改时间。保留原预制体中默认关闭的粉丝与等级。恢复绿色名称、冻结并模糊下层。列表保留游戏日期方便区分同名档。
- 资金和联赛取自保存当日，不从开局资金和初始联赛推算。每个存档仅新增两个展示字段，不参与还原。文件属性取本机实际文件，复制后时间可能变化。没有新增字段的旧档相应位置显示“—”，不显示前一个存档的数据。点击行不回放历史，也不再次读盘。
- 旧版导入副本保留滚动详情。战术草稿在卡片下方提示。旧档损坏仍禁用加载，当前正在使用的存档禁止删除。简英差异见 [L096](unity6-localization-review.md)。

## 证据

| 对象 | 验证内容 |
| --- | --- |
| 原版 Build 3483620 | NativeUI/Test/{Chinese,English}{,FpsLab}Slot30B{,1080} 的 LoadEmpty、LoadSelected、SaveEmpty、SaveSelected 共 32 张。隔离副本在内存提供测试俱乐部及文件信息，跳过原本地和云端目录刷新。使用原版列表选中事件与信息卡渲染，未执行原版读写。 |
| 隔离 Win64 | Review-30-0500/Standalone，MobaSlots 与 FpsSlots，各简中、英文 720p、1080p。8 段 144 次指针操作及 72 张图。选档 → 旧字段样本 → 切回 → 进入俱乐部 → 暂停另存为 → 取消覆盖 → 读档确认后取消。复查队徽、联赛标志与单行名称、余额、创建与修改日期、文件大小、取消后时间戳和暂停状态。 |
| 专项 | 输入 `bebd027f1db33c65` 的 Visual 与 Teams 一致。TitleCards、ManagerPause、CareerMenu 和 AutoSlots 全过。保留旧版副本滚动和草稿标记回归。 |

[校验清单](unity6-manager-save-card.sha256)按 Program/ESCUnity6/Builds/Session-20261226 中的 127 个文件计算。前一次取原版图时缺少存档系统，改用上述内存样本。首轮桌面功能通过后发现英文联赛换行及下层透出，修正后重新取图。原版离线统计插件报错未作为游戏功能断言。此项不覆盖跨版本全量还原、外部队徽或常规包实操。

## 22:45 补验外部变更与重新选择

提交 `f4595e5`，隔离 Win64 输入 `f2dd6c2b19c0c6d2`。标题加载、局内确认加载、确认覆盖和确认删除之前校验列表时记下的文件时间和长度。文件已移除或元数据变化时，重新列档、取消之前的选择并显示本地化提示。即使两个存档同名，也要先重新选择。写入及删除仍使用原有文件锁和时间校验。这里只校验元数据，未承诺识别同时保留时间戳和长度的内容替换。

实机路径为标题的载入游戏，以及经理暂停后的存档和载入。用测试产品现场生成两个唯一名称的槽，选中较早一份，再在首次加载或二次确认前更改其文件时间，点击原按钮。四处均显示重新选择提示，旧档文本逐次保持一致。重新选中有效文件后能继续读档并从暂停菜单返回。覆盖失败后输入框为空。未在此专项注入文件被移除、目录拒绝访问及磁盘写满。

`Review-30-2245/Standalone` 下 MobaSlots 和 FpsSlots 简英 720p、1080p 共 8 段，228 次指针操作，124 张实屏。其中 StaleLoad、StaleConfirm、StaleDelete、StaleOverwrite 各 8 张。人工抽看简中标题及英文暂停覆盖。原版布局沿用上节证据。文件冲突提示为兼容多实例的新增行为。按同一证据根复查[135 项记录](unity6-manager-refresh.sha256)，含构建输入和隔离包 149 项文件清单。

## 12 月 30 日后续　暂停与 Esc

原版对照为 `NativeUI/Test/{ChinesePauseG30,EnglishFpsLabPauseG30}`，另有目录名附 1080 的两组。原版 4 组 28 张图，Home、Pause、Mail、Back、Resume 均保留。俱乐部顶栏和场景在菜单后一起虚化，恢复后重新清晰。更早的迁移版只叠菜单，仍能清楚读到底层顶栏。

- `5f8ed70` 与 `1d023a5` 恢复分层返回及全屏模糊。Review-30-2330 隔离 Win64 基于 `3e06046`，构建输入 `1c7bb220fd1066a4`。MobaSlots 与 FpsSlots 简英 720p、1080p 各过一轮，合计 8 段、260 次指针、156 张图。见[201 项清单](unity6-pause-keyboard.sha256)，路径相对 `Program/ESCUnity6/Builds/Session-20261226/`。
- 对照 Standalone/Screens 下的 KeyboardPause、KeyboardResume、KeyboardMail、KeyboardDiscard。检查重复打开时背景纹理在菜单正后一层、恢复无残留拦截、邮件设置和草稿逐层返回，并重走存档切换、覆盖和过期操作拦截。键盘专项调用实际返回处理，未替代普通包真人输入验收。
- Review-30-2313 的简中 720p FPS 检查曾在等待进度截图时漏过末帧。现从渲染回调观察可见的 100%，仍要求加载结束和面板关闭，以上 8 段均已验证。
