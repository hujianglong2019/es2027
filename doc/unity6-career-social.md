# 生涯社交手机与读书会发帖

## 1 月 2 日　UI18 从日程打开手机的背景

`11f4c4a2`。原 `UICareerMain.OpenSNS` 和 `UICareerSNSPhone.Open` 收起主界面，保留场景。[原版训练室](../Program/ESCUnity6/Builds/Session-20261226/NativeUI/Test/EnglishSocialSlideA1080/Window.png)。09:02 的[训练室](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/z15.jpg)正常，[日程](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/z12.jpg)却只剩深色背景。现在从日程打开，手机只取当前地点的原纹理、取景和宽高比，不带地图按钮、时钟或模糊裁切。关闭后释放引用并回原日程。

09:21 清洁解压。[午间日程](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z10.jpg) → [中文手机](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z11.jpg) → [原日程](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z12.jpg) → [训练室手机](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/z14.jpg)。英文[当天动态](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f14.jpg) → [跌级](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f15.jpg) → [返回](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/f16.jpg)。另在隔离 Win64 同输入用 FreeNoon、FreeEvening 核对原图、遮挡、返回、未改档，含[简中午间](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0916/Standalone/Screens/FreeNoonScheduleSocial-zh-1280x720.png)和[英文夜间](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0916/Standalone/Screens/FreeEveningScheduleSocial-en-1920x1080.png)，保留 SocialFeed 地图和对话路径。

## 1 月 2 日　原档社交动态

`1a53ff1c` 读取原 `EMCareerActionManager.cs` 326–335、`EMCareerGame.cs` 1108–1148 写下的 0 型外出帖、1 型升级和 2 型降级。对照外出表 23 条文案和对应英文，校验常量或浮动范围及日期，只恢复记录，不再次增减粉丝。用原版 `AddSNSNotice`、`Fanchange`、`SaveData` 在隔离环境生成六条动态样本（含 −200、+200、0、两次升级和一次降级）以及三条反例。

[09:02 导入检查](unity6-original-career-feed.sha256)共 39 份，35 份可恢复，拒绝 9,999 异常涨粉、未知文案、未来日期和原先的模组档。构造副本为定向覆盖，不能据此推算全部旧档兼容率。原版隔离环境有统计 SDK 缺失提示，未验联网统计。可用 `ES2027_STORY_FIRST_WEEKEND` 和 `ES2027_STORY_SOCIAL_COPIES` 分别指定这两组样本。

普通包[英文动态](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/f14.jpg) → [掉粉和降级](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/f17.jpg) → [17 日傍晚 500 粉丝](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/f18.jpg) → [18 日 4,500 + 200](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/f21.jpg)。退出后仍从原档入口[回到发薪确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/j08.jpg)。确认后[进入训练](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/j10.jpg)，再次退出、重读同一副本[保持训练](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0902/screens/k08.jpg)，已支付标记为真，后两次的进度和设置逐字节一致。另发现从日程打开手机时右侧近黑，需对照原界面底图。

原版 UICareerSNSPhone.Open 在一秒内按 OutQuad 将 SNS 从横坐标 −285 移到 307，纵坐标保持 −14，返回键从 300 移到 0。迁移版复用原预制体并采用不受暂停影响的计时。地图、场景操作和重复打开入口在手机上方不再响应。关闭后恢复原地标。剧情触发时不显示手动关闭，手机滑入期间拦截抢点对话。

## 复核路径

1. 隔离原版 ChineseSocialSlideA、EnglishSocialSlideA1080 各取 Before、Opening、Window、Return 四帧。
2. SocialFeed 进入 4 月 14 日午间的商业区。主动打开、确认地图入口隐藏、截取滑入中间帧、校验手机与返回键终点、关闭。原地区入口应恢复，存档文件应逐字不变。
3. 读书会先拒绝再报名。讨论时选发帖，校验发帖内容、粉丝增加 45 至 54、知识提高 5。滑入时点继续不得提前写盘。结束对话后重新读档，核对只支付一次 50G、知识与粉丝只奖励一次、午间活动结束。

尚需更多长帖、长称号、主日程及其它语言的滚动和排版样本，未以这条路线替代整章验收。

## 12 月 29 日 18:47 复验

[阶段包](unity6-dec29-preview.md)同源输入 `0f642ea71b273829`，简中、英文各测 1280×720 及 1920×1080。SocialFeed 四次共 140 次点击、52 张画面，编辑器 PCalendar 通过。[哈希清单](unity6-dec29-1847.sha256)相对 Program/ESCUnity6/Builds，原版与隔离测试目录均在 Session-20261226 下。

## 社交手机和书店返回（12 月 30 日）

12 月 30 日。复用原版 `UICareerSNSPhone`。人物头像、当前等级、称号、粉丝、升级要求、帖子、升级和降级行均来自生涯数据。零加成时不显示多余的工资行，升级后保留原先可用的加成提示。帖子日期跟随显示设置。NPC 邀请使用独立的预约对话，见[来电和赴约](unity6-story-appointments.md)。

### 复现和修订

1. 同一份午间样本进入宿舍，打开社交，关闭后回到电脑和床。浏览购物广场再打开，滚动到底，调用 Esc 的返回处理，重开回到最新一条。验证未改存档。
2. 进入书店，拒绝活动。之前刷新时先打开默认地点，把书店覆盖掉了。改为按发起地点或 NPC 指定目的地刷新一次。确认仍可和店员对话，资金和时段不变。再付费参加，完成发布分支后只加一次粉丝和知识。
3. 手机从左侧滑入。剧情中没有独立返回键，滑入结束前不能跳过对话。读旧帖不结算，再继续才退出活动。隔离副本填满十条记录，含长帖和升降级，实际书店事件再产生一条。
4. 首次滚轮检查只看下边界，弹性越界时滚到空白也能满足条件。实图复核发现问题后，限制在有效范围，滚轮从屏幕坐标命中当前行，再交给 Unity 事件系统。独立手机和剧情均核最末条目上下边界在视口内。修改前的图保留作反例。

### 对照与实测

下表路径相对 `Program/ESCUnity6/Builds/Session-20261226`。原版与新版本都检查简中、英文 1280×720 和 1920×1080。原版用独立副本和游戏自身的新增帖子、等级通知接口填十条，背景为宿舍。英文原版未翻译部分动态正文。新版采用对应译文，样本人物和时间不同。

| 版本 | 证据 |
| --- | --- |
| 原版 | `NativeUI/Test/{Chinese,English}SocialHistory30{,1080}/Social.png` 和 `Closed.png` |
| 书店修复 | `Review-30-1354` 保留首次取消失败日志。输入 `abda96223186ec26` 的 `Review-30-1401/Standalone`，社交、预约、书店和餐厅 16 段、408 次指针、168 张图。[199 项校验](unity6-city-return.sha256) |
| 14:10 同源 | `Review-30-1407` 英文 720p 的 Oldest 和 PostHistory 画面越界。简中 1080p 晚间读档另有超时。这轮不作为通过依据 |
| 修复后 | `Review-30-1420/Standalone/Screens`，输入 `8dae60c42bf1d79c`。SocialFeed 四段、156 次指针、76 张图，含 Dorm、DormReturn、Oldest、Reopened、Post 和 PostHistory。另午间、晚间各四段，合计 12 段、376 次指针、196 张图。[226 项校验](unity6-social-wheel.sha256)，含反例和原版图 |

指针、滚轮事件和返回处理均在隔离版运行，未把脚本调用统计为手工键盘实测。
