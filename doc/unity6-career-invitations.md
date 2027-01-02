# 生涯手机邀约与到场续读

## 1 月 2 日　同一条短信按收信人和时段显示

`db3669ce`，修订见 [L253](unity6-localization-review.md)。[中文收信](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1532/Standalone/Screens/ContactQueueCoachMessage-zh-1280x720.png)和[英文收信](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1532/Standalone/Screens/ContactQueueCoachMessage-en-1920x1080.png)均显示玩家昵称，午间城市赛场和晚间训练室用各自地点。选同意后重启再[进对话](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1532/Standalone/Screens/ContactReloadCoachTalk-zh-1280x720.png)，拒绝也重启。静音 [Win64 13 次独立运行](unity6-jan02-coach-contact.sha256)包含一次开档准备、两种语言各三种分支的收信与重启，共 65 次操作、28 张图。喝酒邀请的称谓另以台词占位符检查。

## 1 月 2 日　赵峰主动发短信

原工程 `EMCareerGame.NPCAppointmentCheck/ProceedAppointment` 按排班、关系满 100 和未通知等级逐个发起邀约。`NPC_16_教练-赵峰.asset` 的 base night coach 在晚间训练室，发行版 3483620 的 `npc-stories.json` 另有 6 月 10 日起的午间城市赛场排班。主线 `6e1d76be` 有晚间手动预约，自动队列跳过了 16。

接回发行版短信树 `8130766495508341612`，从宿舍通知进入手机，回应后记录等级和日期。赴约按当期排班到场，拒绝留在宿舍。简英短信同步显示会面地点和玩家昵称。五级跳转 `6611591903662281533` 引用了卢明的短信树，自动邀约跳过该级，保留原手动入口。

三项轻编译通过（警告 8/8/1）。临时 .NET 隔离测试用发行表和 PhoneVisit 副本，替换 Unity 资源、JSON、语言和随机接口，实际邀约与存读逻辑通过 885 项断言，覆盖简英、午晚、赴约、拒绝、排队及读档。这组轻检在 Unity 外执行。

[Win64 已验](unity6-jan02-career-coach.sha256)。中英各跑午间赴约、晚间赴约、拒绝三条，均关进程后重开。含解锁共 13 段、65 次指针操作、28 图。[中文短信](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1446/Standalone/Screens/ContactQueueCoachMessage-zh-1280x720.png)、[赴约重开](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1446/Standalone/Screens/ContactReloadCoachTalk-en-1920x1080.png)。用独立 `PhoneVisit.json` 副本先跑 `ContactQueue -checkCoachCall`，再沿用该档跑 `ContactReload -checkCoachCall`。6 月 13 日午间宿舍 → 赵峰短信 → 同意 → 城市赛场 → 重开继续 → 点赵峰交谈。两阶段同加 `-checkCoachEvening` 验晚间训练室，同加 `-checkCoachDecline` 验拒绝后仍可用宿舍电脑。简英检查 CoachMessage、CoachReply、CoachArrival 和赴约后的 CoachTalk。

## 12 月 30 日　既有联系人

12 月 30 日，`1b146b6`，输入 `207d97846885a613`。使用独立测试产品和样本副本。见 [154 项校验](unity6-career-invitations.sha256)，路径相对本机 `Program/ESCUnity6/Builds/Session-20261226`。15:10 版未含修复。

## 入口和调整

- 5 月 20 日中午，冰剑与罗涵先后来信。先婉拒冰剑，在当前地点继续看罗涵的消息并接受，立刻关进程。重开后在城市赛场和罗涵交谈，不重复提醒。另测只收冰剑一封，接受后到网吧与苏凌云交谈。
- 原版罗涵这一段接受后进入训练室，场内找不到发件人。角色日程在城市赛场。调整这一条的到场目的地，并在同一笔存档保存已回复状态和地点。未指定目的地的邀约沿用原地点。原版从训练室收信，双封样本刻意从宿舍触发，分别核手机内容与来信位置，背景和到场画面有意不同。
- 早期导入档没有性格字段。首次保存时 Unity 将缺失数组写成空数组，导致下次载入失败。与原有属性读取保持一致，缺失或空数组均视为没有初始加成。长度 4 或 6、负数和超过上限仍拒绝。保留原档，未改历史数据。

## 实屏与操作

原版 `NativeUI/Test` 的 Chinese 和 English 分别配 DayPhoneE30、NightPhoneE30，1080p 加后缀 1080。白天看通知、消息、提醒、回复和落点。晚间以原版 6 月 21 日的卢明五条长消息核对排版，日期由隔离夹具设定，超出本章常规日历。原版英文界面此处仍有中文，修订说明见 [L126](unity6-localization-review.md)。

Win64 `Review-30-1523/Standalone` 在简中和英文的 1280×720、1920×1080 各跑三段。全部 12 段、84 次指针、92 张图通过。编辑器原版生涯导入专项另过。

| 入口 | 段数 | 指针 | 图 | 核对项 |
| --- | ---: | ---: | ---: | --- |
| ContactQueue | 4 | 40 | 64 | 早期导入档重存，双封先拒后接，消息和地点 |
| ContactReload | 4 | 16 | 8 | 新进程从标题继续，到场点人交谈 |
| PhoneVisit | 4 | 28 | 20 | 单封到网吧，和既有路线一致 |

每组还在临时副本逐组显示 10 位发件人的 45 组、97 条消息。检查头像、可见字符、屏幕边界、旧气泡清理及存档不变，每人保留一张样图。这部分只计排版，不代表实际走完 45 段人物剧情。商户、教练和其他场内角色的操作另计。
