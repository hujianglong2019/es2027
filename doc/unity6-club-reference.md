# 原版经理首页和商务对照 · 2026-12-28

## 样本和范围

本机证据根为 `Program/ESCUnity6/Builds/Session-20261226/`。按根目录相对路径保留 [SHA-256 清单](unity6-club-reference.sha256)。原图、存档、原程序、日志不入库。

- 原版 `NativeUI/Test/StartZh`、`NativeUI/Test/EnglishStart` 各有 20 张 1280×720 实屏。独立副本使用原版 MOBA 队伍初始化、确认、邮箱和商务面板。DayOne 为 1 月 19 日，调用原版 SimAddDay 和 SimSponsor 后的 Sponsors 为 1 月 20 日。这一步只核对赞助生成，不代替完整跨日。
- 两轮均写出 UI_COMPLETE。副本移除了平台和遥测依赖，退出时出现旧版 Mixpanel 销毁异常，残留的副本进程已结束。图像只用来比对可见内容，不代表原程序正常退出。
- Unity 6 `Main/sources-9ffee1353d704947.sha256` 对应 `Review-28-1416/Win64-Test` 的独立测试包。MOBA-save 在首日后保存，MOBA-reload 各跑一次简中和英文 1280×720、1920×1080，带赞助、管理和建议检查。共五次退出码 0。每组 28 张，含有构造训练与研究条件的截图。截图数量不表示每个画面都通过目视验收。

## 复核结果

| 原版截图名 | Unity 6 在 Review-28-1416/Standalone/Screens 下对应前缀 | 结论 |
|---|---|---|
| Home | ClubHome、AdvicePlayers、AdviceSearch | 原版确认为满编开局显示空闲分析师和建设建议。沿用 UIGameAdvise 的选手、员工和俱乐部三排卡片。训练、研究、指定分析师和建设入口已实点。研究门槛、停止训练后第 59 与 60 天及读档、派遣后卡片消失有检查。原版潜力突破入口待核。 |
| DayOne、Sponsors | Sponsors | 开局看商务不发报价也不签约。次日各三个请求、两封提醒，联赛无签约时留空，可从联赛赞助标题进入。恢复商务、三页签、双卡、星级、角标、导航与基地虚化。 |
| Offers | Offers | 真实列表和品牌牌面已可见。仍须逐组核对已签约、奖金、待领角标和原信回流。二级窗口的背景遮罩尚需对照。 |
| Endorsements、Publicity | Endorsements、Publicity | 没有历史或回款时收起对应入口。保留原栏间距和项目解锁提示。 |
| Transfer、Training、Facility、Settings、Settings1 | Scouting、Facility 等 | 已取得参考图，仍有自制布局或未核对的控件。基地尚缺实景人物，环境光偏蓝。 |

旧存档继续沿用已有报价。训练日期新增单人记录，旧存档按尚存的训练报告补最近完成日，无法推断未留记录的历史中止。英文截字处理见 [L031](unity6-localization-review.md)。

## 定向检查

Cups、CupSponsorBusiness、LeagueSponsorBusiness、Publicity、Endorsements、Tutorial 在开发期间分别通过。731efbb4dede4ea6 对应 Teams 的 LeagueSponsorMail 和 Visual 的 Finance 均通过，覆盖账簿、跨日和经营流程。这些异版检查不能替代同一版集中回归、生产包人工操作或打标条件。

## UI24 和基地实景 · 14:42 常规包同期

[原版 80 张、独立 Win64 120 张和输入校验值](unity6-facility-reference.sha256)。根目录同上。Unity 6 测试包和[常规预览](unity6-dec28-preview.md)均为 5187f0a949074800，图来自测试包。原版在隔离副本中按相同初始化流程运行，将画质设为 5 再打开首页。四轮都已写出 UI_COMPLETE，退出阶段仍有旧版遥测异常，取图完成后的残留进程单独结束。

| 语言与尺寸 | 原版在 NativeUI/Test 下的目录 | Unity 6 在 Review-28-1438/Standalone/Screens 下的文件后缀 | 结果 |
|---|---|---|---|
| 简中 1280×720 | HighQuality | -zh-1280x720.png | 30 图，实点通过 |
| English 1280×720 | EnglishHigh720 | -en-1280x720.png | 30 图，实点通过 |
| 简中 1920×1080 | ChineseHigh1080 | -zh-1920x1080.png | 30 图，实点通过 |
| English 1920×1080 | EnglishHigh1080 | -en-1920x1080.png | 30 图，实点通过 |

- **首页**　对照 Home.png 与 ClubHome。原版最低画质的灰色地面、无投影在同画质复拍后不再是差异。按头型选择三套骨架，发型、眼镜和胡须按原子物体顺序绑定。原版 FacilityManager3D 在每个时钟循环都重置至 10:00，因此沿用电脑前的 PlayComputer 动画。对每位队员检查动作时间前进和网格在镜头内。原版厂牌或球员随机外观、姓名、跨日提醒与测试档不同。独立 Facility 检查 92a5356661a690ef 验证开局、三级基地、二级训练室、读档后的名单和座位、动画资源、退出时恢复环境光。
- **设置**　对照 Settings.png、Settings1.png 与 MailSettings、AutomaticMail。实际入口为主页齿轮 → 存档自定义 → 屏蔽邮件 → 自动确认邮件 → 返回第一页 → 确认 → 继续。原版四列，保留原版十个屏蔽项和十二个自动确认项。迁移版续用战队赛季结果及球探结果开关，共十一和十四项。测试档主动屏蔽了欢迎信。验证切页保留编辑、选框初值、反向切换、确认及返回，逐项检查文本可见字符数。OriginalFrontend 用相同源码通过启动、语言切换和存档设置回归。长文案见 L032。
- **报价**　Offers.png 对照 Offers。整屏虚化第一次在 Direct3D 上下倒置，修正贴图方向后复验。报价保留新版本的切换合同、消耗说明和签约对象，不能按逐像素相同处理。

本轮没有覆盖所有队员的进出队、超员重叠、每档画质、每一份签约结果及主机实机手动操作。原版员工建议头像有白块时，迁移版仍显示有效头像。

## 12 月 31 日　同一选手有多项建议

原版 EMGameAdvise 更新后，UIGameAdvisePlayer.Show 按类型降序取最后一条。选手有未答复的对话时优先显示对话，其后依次是观望、基础训练、技巧研发、突破。原版潜力突破、训练、研发、分析师派遣和建设入口另见上文及[潜力进度](unity6-potential.md)。

修正 `0c8f7ba`。旧首页用出场和薪资两项期限的最大值，把尚未承诺的投诉期限也算入观望。原版读取事件列表里第一条 waitAndSee。现在仅选仍处于观望的第一条，沿用调解、关系页的事件次序。两类记录分开存储，按创建日期排列，同日按游戏内日结更新顺序先薪资、再出场或队友。提示区分加薪、补强和出场，不改变承诺时限与答复结果。

本机证据根为 `Program/ESCUnity6/Builds/Session-20261226`，见 [71 项校验清单](unity6-advice-priority.sha256)。

- `NativeUI/Test/{Chinese,English}AdviceC31[1080]`，4 组、36 图。旧版隔离测试临时设置 5 人的观望与未承诺事件，Concerns 显示 7、6、12、1、44 天。另把五类建议同时交给首位卡片，逐次移除已显示项，核对 Dialogue、Waiting、Training、Research、Breakthrough。早期采集脚本沿用了别的页面的结束标记和截图名，已停止这两次隔离采集并重跑，旧输出未计入。
- `Review-31-0309/Standalone`，输入 `fb3e7483a2cdece4`，AdvicePriority 的简中、英文各 1280×720、1920×1080，4 段、36 次指针点击、20 图。测试槽设置不同的剩余期限。Waiting 前四位观望，第五位先显示出场对话。第三位的 Relations 可见薪资与出场两项，12 天优先于 44 天。第五位暂缓出场要求后，AfterReply 保留 44 天的薪资观望和其余四张卡，资金不变。第五位原版用颠倒的事件顺序，测试版用待答和观望并存，均核查显示值，样本状态不同。
- `f551c8bb995c4427` 的 RelationsPlay 通过。该输入桌面检查在回复刚结束时命中背景，增加 Decision 截图等待画面绘出后再点击，保留原命中检查。以上覆盖界面路径及合成冲突状态，未自然推进两个月生成全部并发事件。
