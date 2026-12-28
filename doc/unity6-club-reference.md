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
