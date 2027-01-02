# 选手生涯存档操作

## 1 月 2 日　已选生涯档的提交焦点

`1511e395` 对照 UICareerSaveLoadItem.Update 和 OnConfirm，恢复宿舍电脑保存、设置读档时的选中档提交。回车、小键盘回车和空格沿同一提交逻辑，确认框首先选取消，关闭后回有效档位。标题界面和格式未变。

StorySlots 简英各 720p 和 1080p，CareerSettings、DormPC 各简中 720p 与英文 1080p，加解锁共 9 段、220 次指针输入、124 图。[已选存档](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1319/Standalone/Screens/StorySlotsDormSelected-zh-1280x720.png)、[确认](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1319/Standalone/Screens/StorySlotsOverwrite-en-1920x1080.png)、[清单](unity6-jan02-story-slots.sha256)。专项验证焦点与提交路径，实体键另验。晚于 13:14 包。

12 月 30 日，A16、UI72。代码 `ccb1db2`，输入 `41d3733a8587a384`。

## 入口和操作

原版 UICareerSaveLoadPanel 在已有存档选中时显示删除按钮，D 也会进入确认。迁移版先前一直隐藏 BtnDelete，载入和覆盖使用经理窗口。现已在选手生涯标题读档、章节读档和宿舍电脑存档共用的选档页恢复原按钮与 UICareerDialogueCustomItem 的两项选择。Esc 或取消都能返回。弹窗期间列表不能操作，初始焦点在取消。文字规则见 [L097](unity6-localization-review.md)。

- 新建、正在游玩的当前档和不可读取项不允许删除。电脑页保留一个独立新建入口，列表按修改时间排序。标题读档保留原版的 20 行下限。列表编号只表示当前顺序。
- 删除前核对选中档、UTC 修改时间和上次读到的文件内容，和写档共用互斥文件。发生冲突就保留原文件，要求重新打开列表。不清理外部副本、备份或同目录其他文件。
- 删除后刷新选中态。标题关闭选档页后按剩余有效档更新“继续”和“载入”。章节入口关闭后重列档位。

## 可复查记录

| 环境 | 覆盖 |
| --- | --- |
| 原版 Build 3483620 | NativeUI/Test/{Chinese,English}{Story,Dorm}Slots30{,1080}，共 8 组、24 图。内存样本只走选档、选择已有档、点击删除至确认提示，未执行原版写入或删除。 |
| Review-30-0513/Standalone | StorySlots 简中、英文 720p、1080p，4 次启动、104 次指针操作、56 张实屏。在独立随机目录验证快捷键处理方法、取消、同一文件时间未变但内容不同的冲突、标题删除及保留备份、电脑页新建或覆盖取消、删除其他档、保护当前档、最后一档移除后返回标题。电脑页直接打开共用选档控件。 |
| 专项 | 同源 TitleCards、Practice 通过，含标题真正载入和宿舍新档写入。 |

[校验清单](unity6-story-save-prompts.sha256)共 97 个文件，相对 Program/ESCUnity6/Builds/Session-20261226。前一轮编辑器缺少 CanvasGroup 已修正，确认按钮顺序和日期修正后重跑。快捷键调用同一处理方法，未注入系统实体键。未在用户目录删除存档。键盘焦点、长名单滚动、章节界面单独对照仍未覆盖。