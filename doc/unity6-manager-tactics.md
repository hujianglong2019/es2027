# MOBA 局间战术、换人和 BP 资料

## 1 月 2 日　UI29、UI30 普通版修复及重启

[09:35 证据](unity6-jan02-desktop-0935.sha256)。手动档分别取自 MobaOrdersResume 和 09:21 次局那份副本。均以普通程序从标题进入，测试音量为零。

- 使用同一个次局草稿对照 [09:21](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/b04.jpg) 和修复后[编辑](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/m04.jpg)、[放弃确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/m05.jpg)、[丢弃后返回](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/m06.jpg)。编辑器隐藏底层阵容，确认期间不再混入编辑文字，放弃后的指令未改变。
- 01:18 [保留旧稿](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/o05.jpg)，[加选中路](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/o06.jpg)，在[放弃确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/o07.jpg)直接关窗。恢复副本的 liveTick 为 26，laneMask 从 1 到 65。重开仍停在[确认页](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r04.jpg)。[保留两路](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r05.jpg)并[应用一次](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0935R/screens/r06.jpg)，01:48 可见发布和冷却。03:57 再暂停时无未决确认，草稿掩码为 0。后续统计见[伤害筛选](unity6-moba-charts.md)。尚缺两队伤病、士气和换人组合。

## 1 月 2 日　UI30 普通版次局草稿

09:21 普通版用同输入 Win64 MobaBenchNext 实际另存的第二局手动档，首发 126、122、123、124、125。[未应用草稿](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/b04.jpg) → [放弃确认](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/b05.jpg)，关窗。重新从标题继续[保留弹窗](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/c04.jpg)，继续编辑、点窗口关闭叉[再问](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/c06.jpg)，回到编辑并[应用](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/c08.jpg)。第二次重启[同一局、同一首发](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/d04.jpg)。再[改分路](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/d06.jpg)、[放弃](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/d07.jpg)、[回原方案](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0921/screens/d09.jpg)。

原手动档未动。打野指令选项 3 → 4，自定义分路掩码 0 → 1，应用后待编辑标记清空。最后两次退出后手动档、续玩档、偏好 3 个文件字节一致。此为局间备战，赛中暂停另核。实屏还查到阵容文字透入编辑器、放弃框下透出指令，后续修订。

## 1 月 1 日　禁选后改名、换头像和查看克制指南（d8439dd2）

在完成选人后回俱乐部，训练页能改名和换头像。旧版返回时，比赛已使用新身份，名单却仍显示旧头像和 TRUMP。现在刷新双方队徽、昵称、肖像、能力星级及士气，复用已选中的阵容和控制器。MobaSkills 在同一次禁选中学习、装备技巧并改名，实际点击返回。核对同一编号的参赛者与名单均显示新昵称和 11.png，再开赛、结算。

原版 UIHeroBanPick 的技巧克制按钮已接入。对照原版隔离副本，补上指南背后的虚化。手动禁用、选完待开赛分别打开，检查三张不同熟练度的英雄示例及四段说明。关闭后检查原有禁选、技巧、回合和种子未变，底层按钮恢复。原来局数、比分和换人说明在英文 720p 会向下折行，现在按原控件宽度量字。OverPower 在原截图中完整，未改成截断显示。

[证据清单](unity6-manager-skill-guide.sha256)按 Session-20261226 相对路径记录。含原版简中 1080p、英文 720p 对照 32 张、早期问题画面、Teams 输入 59273c0816a5e706 的 4 条流程（MobaCup、MobaSkills、MobaBattle、MobaBenchNext）各简英两档。Win64 共 16 段、1181 次指针操作、738 张图。暂停打断的英文 1080p MobaBattle 用原包重跑后才入账，保留了 steps 中的中断起点。普通版与整版回归另计。

## 1 月 1 日　BP 前查看情绪、士气与关系（4f613300）

原版隔离运行核对 UITeamMemberItemBaseInfo 动态绑定的表情与士气。战术页悬停可查情绪原因、近期活动及耐力等影响，点成员表情可定位其队内关系。首发与替补复用队伍页的同一套提示。首轮画面能看到关系图后方透出的战术文字和 BP 按钮，已在打开时隐藏战术页并禁止其接收输入。关闭后保留当前系列赛与阵容，刷新成员信息。

[本轮记录](unity6-pregame-mood.sha256)保留原版对照、问题图及 Visual 输入 126acfa3d6756526 的 12 段简英 720p、1080p 通过记录（747 次指针操作，527 张图）。MobaBenchNext 四段选择第二位首发，核对关闭前后的资金、比分和首发，再查看替补并换人进入下一局。另八段见[队员耐力](unity6-team-mood.md)。04:01 预览包未包含本次变动。

12 月 30 日。UI30 的对照范围从一局结算后的准备页到下一局开赛。两种语言各跑 1280×720、1920×1080。原版与新档人员不同，对照的是控件、状态变化和返回关系。

## 迁移修正

- 原 UITeamMember 为 470×875 的独立窗。战术和 BP 共用相对右边栏的摆放方式，留出指令栏，换人时先收起原候选列表。候补资料能滚到能力底部，再进入英雄池。
- 原 UIMemberHeroPool 点击职业卡只展示共用技巧。此前迁移版同时过滤了网格，看完卡片就找不到其他位置的英雄。现在只在选择角色筛选时改变列表，仍符合条件的英雄保持选中。编辑器核对六类与英雄理解值。
- 原版对照涵盖战术、候选、能力、共用技巧、英雄、独立筛选、指令、BP 资料和优先级。原版 BP 样本走 AddPick。首选快捷方式、十人滚动和局间草稿读档另外核验，不据此主张原版有相同快捷操作。

## 可复核的路径

输入 `eeaf55736cc02e51`。Teams 构建、Main 的 MobaSpectate 通过。隔离 Win64 `Review-30-1100/Standalone` 通过 8 段、276 次指针操作、184 张截图。

1. MobaBenchNext 进入晋级赛，首局结束后查看替补、能力和英雄池。核对展开职业卡不减少英雄、点英雄收起职业卡、按职业筛选再还原。打开首发菜单取消，再换下上单。首局参赛人保持不变。
2. 修改打野指令和后期分路，真实另存，关闭存档窗返回草稿后放弃。进入 BP 查看新首发、能力、英雄和优先级，设首选，逐层返回，打完下一局并查看录像。
3. MobaTacticResumeNext 重启读取上一步另存的副本。恢复待编辑状态，应用指令与分路并检查首发。另经报价签满十人，打开辅助位列表，滚到末位并将替补换上，复核首局记录。

## 对照与边界

原版隔离目录为 NativeUI/Test 下 ChineseTacticsB30、EnglishTacticsB30、ChineseTacticsB301080、EnglishTacticsC301080 及同两语言两尺寸的 BPProfile30。首轮原版切页过快、一次缺少返回图，重取后入选。开发探针曾找错英雄池层级、另存后没有先关闭存档窗，两轮均未计通过。[校验清单](unity6-manager-tactics.sha256)包含两套输入、成功日志与截图，以及四份早期排查日志。存档不入库。

本条覆盖准备界面，战斗规则、赛季和普通存档目录仍按各自验收项处理。10:35 预览包早于这批修改。
