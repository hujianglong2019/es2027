# 经理界面复核 · 2026 年 12 月 28 日晚

[原版界面清单](unity6-ui-restoration.md) · [旧档范围](unity6-original-seasons.md) · [本机证据 SHA-256](unity6-dec28-club.sha256)

## 怎么复查

原图、日志与测试存档留在本机。以下目录以 `Program/ESCUnity6/Builds/Session-20261226` 为根。每个入口用简中、英文的 1280×720 与 1920×1080 各跑一轮。证据清单包含本次原图和隔离包截图的相对路径、输入清单和相关日志指纹。

| 程序 | 目录和命名 | 样本 |
| --- | --- | --- |
| 原版 Build 3483620 独立副本 | `NativeUI/Test/{ChineseContract,EnglishContractB,ChineseContract1080,EnglishContract1080}/`，文件为下表的英文图名加 .png | 每组十张，含开局、原信、第一张报价、已签、返回、二级训练室 |
| Unity 6 Win64 测试包 | `Review-28-2142/Standalone/Screens/`，图名后加语言和尺寸，如 `SponsorSigned-en-1280x720.png` | 输入 `4f7e9d9994461646`，16 个进程共 68 张。另有建队存储步骤。 |
| Unity 6 修订版 | `Review-28-2152/Standalone/Screens/`，相同命名 | 输入 `503a668437c1e9cc`，FPS 分图结果表头和背景修订后四轮 20 张 |

对照用的原版进程在独立桌面中启动。走原版建队、UI 和合同确认方法，调用原版跨日及赞助方法生成报价。为对照训练室，直接在测试进程中给六人队设定相同等级房间，重新加载建筑并交换第一个和第六个位置。这个设置只用来对照画面。第一轮取图后旧副本退出时在 Mixpanel 销毁阶段报错，已单独重采四轮，按截图写完的信号收取并结束各自的旧版测试进程。未用这些进程证明原版能正常退出。Unity 6 使用新建独立档案，通过控件点击进入各页面，要求进程正常结束。

## 实际入口和结果

| 编号 | 入口与图名 | 核对结果 |
| --- | --- | --- |
| UI01 | 经营图标与页签另见[原始对照](unity6-club-reference.md)和[同日桌面检查](unity6-dec28-desktop.md)。邮箱打开 SponsorLetter，选择赞助，签约后关闭经营，回到 SponsorLetterReturn。 | 原版信头、三列两排品牌及操作区均在，签约后已读。新版补秘书头像、签约标记和点击说明。两端取到的随机品牌集合有差异。原版左上方的上一步、下一步另列导航项，不能据签约回信推断通用导航已验。 |
| UI02 | SponsorComparison → SponsorSigned。 | 保留报价选择高亮、品牌、星级、四档门槛与奖金、剩余次数和确认取消。双方首项均为 Online 8，剩余 3 次，城市冠军 5,000、地区前四 2,000、洲际前八 1,000、世界前十六 9,000。另一槽保留三份。新版补换槽、用量说明和查合同入口。联赛未签时参考画面也为空。每轮从同一未签档复制到新槽，避免读入上一轮已签的恢复档。 |
| UI52 | Home → TrainingRoomReserve → TrainingRoomSwap。 | 两版建筑、训练室、床位、餐厅和康复室的位置相符。Unity 6 起始五人实屏另见[经理首页](unity6-club-reference.md)，通过招募和八次下单完工准备存档。标题重读后逐个检查六名选手的机位、朝向、可见模型、播放中的 PlayComputer 动作。调用正式换人方法后再次逐个核对并留图。此处未从转会界面点击换人。 |
| UI28 | 在 FPS 杯赛 BO3 打成 1 比 1 后重开。FpsCupLocked → FpsCupTerms → FpsCupMap1 → FpsCupMap2 → FpsCupReturn。 | 在真实系列赛记录上点进两张地图及返回，均只读。合同不能换，第三图、资金、剩余次数不变。修正透底、英文刀局按钮换行、两队表头混语及挤字。待同场景原版分图对照。 |
| UI33 | WorldInvitation、WorldGroups、OriginalCupReward、OriginalPreviousCup、OriginalJournal、OriginalBonus。 | [世界赛和往届回单](unity6-original-seasons.md)完成实际点击和查账。仍需原版同场景、未领奖金及切到下一封等分支。 |

本轮比较结构、内容、状态与实际入口，保留原版使用不便处的改动。已验行只覆盖所述操作，其他语言、存档、数据组合和整包回归各自记录。
