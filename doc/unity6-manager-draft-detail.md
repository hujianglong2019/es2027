# 经理禁选的双方资料与英雄技巧

## 1 月 2 日　点当前首发和撤回局间换人

`6ed54b4e`、`a38b1e0f`。原 UITeamTacticMOBA 的 OnPlayerSelceted 在选择当前槽位时会重新展开名单和资料。现在[点当前首发](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaBenchNextCurrentStarter-zh-1280x720.png)不会换人或产生存档事件。移入资料时收起名单，合同层打开时不关闭下层，返回键先收名单再收资料。不同位置仍按实际换人流程收起。

[首局后恢复原上单](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaBenchNextUndoSubstitute-en-1920x1080.png) → [再换回治疗中的替补](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1606/Standalone/Screens/MobaBenchNextRestoreTreated-zh-1280x720.png)，核对已付治疗、余额、士气 −4、首局首发和比分、第二局 BP 进度。撤回通过再次选择原选手完成，无额外撤销按钮。测试采用已付款未康复的受控副本，实际付款见医疗中心 Editor 用例。两次不同人选各记录一次变化。同一测试包简英通过，[证据](unity6-jan02-moba-lineup-charts.sha256)含指针操作以及调用游戏 Esc 处理入口，不等同于物理键测试。

## 1 月 2 日　备战、下一局与 BP 设置看合同

`ebfc9ae0`、`40503ead`。按 UIPerGame、UIPerGameOverviewMoba、UITeamTacticMOBA 和 UITeamBPSettingMoba 的选手入口接回原版 contractSelf/btnRenewal，计时禁选不开放。选择替补[谈判](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1548/Standalone/Screens/MobaCupPregameRenewal-zh-1280x720.png) → 报价 → 确认签字费 → [复看新合同](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1548/Standalone/Screens/MobaCupPregameSigned-en-1920x1080.png)，返回同一张资料卡。核对资金、存档事件、首发、替补与原准备页。新合同不会立即改动本场阵容。

[局间概览首发](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1548/Standalone/Screens/MobaSponsorNextStarterContract-zh-1280x720.png)与[换人后的 BP 设置](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1548/Standalone/Screens/MobaBenchNextBpContract-en-1920x1080.png)也能查看。首版 QA 在标题读档列表初始化后才安装赛季副本，现已提前安装。[整组 Win64 验收](unity6-jan02-moba-pregame-renew.sha256)简中 1280×720、英文 1920×1080 各四段，共 697 次操作、483 张图。此组已含[伤病修正](unity6-health-center.md)，下文早期的能力减半结论已撤回。

## 1 月 2 日　经理 BP 分层返回

`3dda9213`。原 UIHeroBanPick.OpenBPDetail、OpenRestraint 用 top 层打开，俱乐部按 Esc 先关顶层。现在[手动首禁](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1459/Standalone/Screens/MobaCupDraftPending-zh-1280x720.png) → [详情对比](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1459/Standalone/Screens/MobaCupDraftCompare-en-1920x1080.png)，名单或筛选展开时先收一级，再退回原入口。退出技巧克制页也保留本轮选择，不把预览当作提交。[英雄技巧](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1459/Standalone/Screens/MobaCupBrowseSkills-zh-1280x720.png) · [返回](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1459/Standalone/Screens/MobaCupPickGuideReturn-en-1920x1080.png)。[MobaCup、MobaCupNext 中英四段](unity6-jan02-draft-escape.sha256)，383 次指针操作、287 图，覆盖 Esc 对应方法和 uGUI Cancel 事件，实体键待验。

## 1 月 2 日　禁选两侧士气与已治疗的次局上场

7ea3c87d 依原 UIBanPickNew、UIMoraleHint 及 UIMoraleDetail 接回两侧士气提示。本队可看原因，对手只显示档位。移开即关闭，建议和选手资料仍可点。[本队](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1343/Standalone/Screens/MobaBenchNextDraftMorale-zh-1280x720.png) · [对手](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1343/Standalone/Screens/MobaBenchNextRivalMorale-en-1920x1080.png)。

- `0a57ae1857698cfd` 的 InjuryLineup 通过实际 BO1、受控 BO3 的诊断、付款一次、换人及撤回。Win64 的次局路径使用**已付治疗的构造进度**，从禁选打完次局。原 2 月 15 日样本没有康复项目，不能据此声称自然触发了治疗。原版 beTreated 不阻断上场，心理减半数值仍须另分来源核对。
- 次局四组简英与 720p、1080p 交叉，另有两项目的常规续约及关系续约各两组。合计 12 段 568 次输入、346 图，[366 项校验](unity6-jan02-bp-morale-renew.sha256)。7ab31e15 将禁用详情检查与 UIHeroBanPickDetail 对齐，点已禁英雄不丢待定候选，关闭再开才清空。

## 1 月 2 日　局间换人与士气建议

`c03f9b16` 按 UIHeroBanPickMemberDialog 处理换人后的同路建议，士气极差保留分路提示并明确不能使用技巧，较差时显示降低的熟练度。[替补警示](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1310/Standalone/Screens/MobaBenchNextReserveBad-zh-1280x720.png)、[熟练度](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1310/Standalone/Screens/MobaBenchNextSkilledPoor-en-1920x1080.png)。MobaBenchNext 简英各 720p 和 1080p 通过。[清单](unity6-jan02-preview-1314.sha256)

编辑器 InjuryLineup 首轮在首局后的第三次换人引用了旧对象，`1e2aef0a` 在检查中按 ID 重新取当前替补。实战 BO1 和受控 BO3 的伤病换人、撤回和再换均通过，连续上场及轮换人员各计一次。精神伤病 50% 属于迁移扩展，未确认原版有此数值。

## 1 月 2 日　独立切换首发和同路对比

`0ef2e06f`。原 UIBanPickDetail 的十个首发按钮使用 UIHeroBanPickDetail.OnMemberClick，只重绘选中侧并更新中间对位。完成禁选后[左射手、右辅助](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1154/Standalone/Screens/MobaCupDraftSplit-zh-1280x720.png)可同时保留，选择一人不清空对方的英雄资料、禁用英雄或定位筛选。主动点击“查看双方本局技巧”才[回到同路](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1154/Standalone/Screens/MobaCupDraftTarget-en-1920x1080.png)。期间不卸下本局技巧。

输入 `9f89aaee7c34210a`。MobaSpectate 通过，含双方首发、定位筛选和悬停禁用英雄切换。MobaCup 简中 720p 和英文 1080p 共 264 次指针、198 图。[与标题检查合计 292 项](unity6-jan02-draft-title.sha256)。

## 1 月 2 日　读档恢复选人与查看资料

`b37c6b5e`。MobaSpectate 首次复跑在旧断言“查看对手禁用英雄后清空待选”失败。原版 UIHeroBanPickDetail.OnHeroClick 先换资料，再对已用英雄提前返回。保留原实现。测试现在确认对手禁用和己方已选均不改变待选头像及待选提示，实际选用前存档仍未写入该位置。关闭详情后重开应清空临时选择，再次查看对手禁用后点击确认只落原打野的目标英雄。复跑[同一套两种语言的完整检查](unity6-moba-meetings.sha256)通过。

## 1 月 1 日　查看已禁英雄后继续确认

`295f9398`。原版 UIHeroBanPickDetail.cs 第 391–397 行的 OnHeroClick 允许翻看双方已禁或已选的英雄资料。迁移版此前在查看时会清空待选对象，现保留其卡片高亮、目标位置、比较和确认键。没有待选对象时仍然不能提交。资料区显示正在看的英雄，待禁或待选提示点明实际要提交的对象。

[Win64 四档实测](unity6-manager-draft-pending.sha256)来自 `ff655cf2a4ee2175`，简中与英文各 720p 和 1080p。首禁后等对手回应，先点已禁卡确认无法提交，再预选另一位，查看对方禁位和己方已禁卡，对比后确认，核对只有待禁目标入列一次。四段 MobaCup 走到 BO3 首局赛后，共 520 次指针、380 张图。抽看 DraftInspectBan，中央待禁、查看对象和确认按钮同时可读。选用轮复用同一判断，专项操作覆盖禁用轮。

12 月 30 日。运行代码 `9774609`，隔离 Win64 源清单 `a2c5f503c0a0e3d9`。06:15 试玩包不含这项更改。

## 从原版进入详情

在用户提供的原版副本开经理档，进入杯赛禁选，点 UIBanPickNew 的详情。对照双方阵容、第五位辅助、对手定位筛选与关闭。简中、英文在 1280×720、1920×1080 共四组，各有八张原版实屏。

此前只有主板采用原版节点，详情为另外搭建的四列选择页。转换脚本现保留 UIBanPickDetail、双方 Member/AllPanel、两侧英雄资料和技能列表。每侧一行五张英雄卡，熟练度和定位分别筛选，中央显示双方所选选手、队徽、禁用和预选。搭配与技巧可以分别折叠。原版的筛选项背景在转换后未接收指针，已恢复点击区域。己方可切换本局技巧，对手只读。比原版多的对比摘要保留在顶部，避免覆盖底部操作。

## 实际验收

`Review-30-0635` 的 MobaCup 在同样四种组合下通过。每次完成禁用预览、关闭后回到主板、切换技巧、收起和打开搭配与技巧、阵容切到辅助、选择对手战士定位、返回对局、比赛结算、录像和下一局。共 164 次指针操作、116 张图，含每组 29 张流程图。另有 32 张原版图、4 份原版日志、4 份 Win64 日志及构建日志。[157 份文件的相对路径与 SHA-256](unity6-manager-draft-detail.sha256)以 Builds/Session-20261226 为根，不收录调试替换程序集。

此证据只覆盖 UI32 的详情和关联流程。禁用空槽轮换、长名换行、赛前交换英雄和全部克制提示仍需补做同场对照。

## 赛季联动

同一输入的 [MOBA 长赛季](unity6-manager-calendar-advance.md#12-月-30-日-moba-长赛季)已跑完四季重载、升降级和附加赛。此项检查比赛推进，双方详情的画面依据仍见上节。

## 12 月 30 日　经理选禁、建议与交换

原版经理对照来自 NativeUI/Test 下 ChineseManagerBPExchangeB30、EnglishManagerBPExchangeB30 及各自的 1080 目录。原版调用选禁界面的禁用、交换菜单和选项处理，按轮次查看空槽、五名首发与辅助位。五个位置的拖动标志在该次经理界面均未开启。中文第一轮探针空引用，留作失败记录。

- 点选交换后，仍适用于新英雄的手选技巧跟随本人。原代码可能留下失效索引，迁移版遇到失效组合会按技巧星级重选。拖回则重新排序。辅助位菜单沿用向下偏移，超出底边时收回画布。
- 双方名字在原有栏内缩字。临时以 MidnightChampion、挑战者联盟首发选手压测两队栏位，截图后立即还原。使用受控可用技巧组合检查交换和重载，保留手选的较低星技巧。
- Review-30-0958（输入 `08d07b35ae95396f`）在简中和英文 1280×720、1920×1080 各跑 MobaCup、MobaCupNext、MobaBenchNext、MobaBattle。16 段通过，共 594 次指针事件、414 张图。[489 项哈希](unity6-draft-exchange.sha256)以 Builds/Session-20261226 为根。点击和拖动均来自迁移版隔离 Player，原版拖动仅作源码对照。
- [10:14 同组补测](unity6-moba-charts.md)从选手建议浏览全部技巧并返回，确认选中、筛选和交换没有吞掉后续进入比赛的操作。详情双栏、目标栏与选中反馈为迁移布局。

## 12 月 31 日，禁选卡片悬停

- 经理杯赛的建议、已禁、已选和交换候选重新支持悬停显示英雄资料。按原版名牌和熟练条覆盖区处理，按钮仍可禁用、选择或交换。移出、切换和实际交换后清除旧卡。源改动 `4413815`，未改生涯禁选。
- 合入 `be33648` 后的隔离 Win64 `Review-31-0042`，输入 `b9a337f0e36ea67f`。MobaCup 简英 1280×720、1920×1080 四段各 60 图。查 AdviceHero、BannedHero、RivalHero、SwapHero、ExchangedHero 及后续开局，检查命中区与退出，抽看两种语言的资料卡。此次新增证据为新版交互，原版取材沿用前文。未宣称每张卡逐像素完全一致。
- 连同集训，8 段都通过，共 424 次指针、284 张截图。[295 项校验表](unity6-draft-camp-participants.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。
