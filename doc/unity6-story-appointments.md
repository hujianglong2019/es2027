# 第一章　自由活动的手机邀约

## 1 月 2 日　收到来信后的电话动画与普通按键

`6c711e94` 对照 UICareerNPCAppointment.Show 和 UICareerDialogueCustomItem。来信打开后手机用一秒滑入，期间重复输入不跳过字幕。普通按键先补完全句，再按才前进，遇到[回复选项](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1150/Standalone/Screens/ContactQueueReply-zh-1280x720.png)停下，不替玩家作选择。[重开到场](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1150/Standalone/Screens/ContactReloadTalk-en-1920x1080.png)沿用原有预约。

`fe7ce32e4d47e812`，Win64 ContactQueue、ContactReload、PhoneVisit 简中 720p 和英文 1080p，另有简中 MentorTrain、英文 BarVisit。8 段共 106 次点击、75 图。测试按键通过游戏的处理方法触发，未模拟系统键盘。[与合同专项共 293 项](unity6-jan02-contract-career.sha256)。

## 1 月 1 日　来信和邀约的键盘操作

`20b9482a`。对照 UICareerDialogue.cs:621–637，空格或回车推进消息，上下键切换答复，确认时只处理当前一项。关闭关系回执的按键不连带跳过刚打开的第一句，收起时清掉旧焦点。

Review-01-1404，`80c0f5d2af20405f`。ContactQueue 和 ContactReload 简英 720p 与 1080p，8 段通过，48 次指针、72 图。键盘拒绝苏凌云（IceSword，18），鼠标接受罗涵（12），到城市赛场重开后仍可赴约交谈。[清单](unity6-appointment-keys.sha256)。

2026-12-29。工作目录为 `Program/ESCUnity6/Builds/Session-20261226`，见[本机文件校验清单](unity6-story-appointments.sha256)。未收录个人存档和原始日志。

- 从发行版 career_data 的 NPC 引用取回 54 个邀约对话图，连原来的 149 个合计 203 个。OpenUIPhone 引用的是单独的聊天内容。共 45 组 97 条，含一组普通拜访内的消息。原入口独立处理教练，其余 9 人增加满 100 好感且达到对应等级时的来信，按日期、星期及午晚时段筛选。按原顺序从末尾取出，邀约开头就存下已通知等级，中途重开能继续同一条，拒绝后不会同级重复。
- 首轮运行虽能到达网吧，左侧却显示社交动态。对照原版 UICareerNPCAppointmentSingle 后换成原聊天气泡、头像、关系等级、字幕和两个选项。头像来自角色的 imageHead，6 张复用，4 张按索引和原 .meta 校验引入。英文首条气泡曾裁掉最后一个词，已按字体排版高度扩展并在实屏断言可见字符数。
- 原版参考为 NativeUI/Test 的 *PhoneUIA* 四个隔离副本。以脚本构造 5 月 20 日午间，调用原版日程检查、对话继续及回复按钮。发行版切到英文后该处仍显示中文。Unity 6 的 Review-29-1034/Standalone 使用旧档转入后生成的日期样本，实点继续故事、查看消息、接受邀约、进入网吧、点击苏凌云。输入 `67f7b71f1b9d5d18`，简英 1280×720、1920×1080 四次运行、20 张截图。并非不同角色所有分支的通关证明。
- 同输入 Career、Import 通过。对 4,004 条不同的对话、回复和手机字符串检查中英切换及占位符。11 份原版样本中 10 份可续玩，另 1 份模组保留只读。两份新增原版测试档分别覆盖已通知的罗涵和同一时段两个人待通知，逐步重开、拒绝、接受、二次邀约、到场交谈和防重复。不支持直接导入原版存档中已经弹出的对话队列。
- 仍需核对其他角色及全日历。已发现到场页漏了网吧、神秘人和神秘教练的原版卡片，不把邀约通过当成整页还原。教练的专用入口仍单列，不混入其他角色的待办队列。未打试玩标签。
