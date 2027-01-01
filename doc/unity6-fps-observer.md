# FPS 实况与录像对照

## 1 月 2 日　暂停定位投掷物

`903242f6`。[旧包](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0504/screens/tr27.jpg)只有线、图标和时间。点“看落点”后，跳转时清掉上段效果，仅从当前已核对的投掷事件生成一次原版粒子。暂停时将该项特效单独推进至 0.13 秒的首段可见画面，不推进比赛时间，不触发其他命令与声音，也不额外结算伤害。

Finance `91e43f60b791b72e`。两种语言、两种分辨率各跑杯赛决胜与加时定位。检查被选投掷物只显示一个有效粒子层，渲染可见像素大于 12，返回人名和页码不丢。8 段、1,076 次指针、468 图。[485 项校验](unity6-fps-landing-preview.sha256)相对 Builds/Session-20261226。

05:31 普通版 Train 依次定位 [高爆](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/tr12.jpg)、[烟雾](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/tr14.jpg)、[闪光](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0531/screens/tr16.jpg)，高爆和闪光可清晰辨认，烟雾在暂停初帧较淡。第八个加时下半场只有一局，标题改为“第 76 回合”。点进 39 比 36，返回显示最后一局 40 比 36 的拆包记录。

## 1 月 2 日　回看载入和取消

`9812d577`。04:37 版打开长录像的索引时只显示深色底和“正在核对录像”，见 [tr29](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0437/screens/tr29.jpg)。现在回看早前回合或整理录像索引时，复用原版 UILoadingMatch 的 GameBoard 队徽、两队十名选手、图名和进度条。取消回看使用 UIFpsTeamTacticVS 的原按钮。原版没有完全相同的独立回看等待页面。进度按实际已处理步数推进，不为显示而延长等待。

[350 项校验](unity6-fps-replay-load.sha256)相对 `Builds/Session-20261226`。原版 FpsLabMatchLoad30C 四组 28 图仅作组件参考。Review-02-0454 输入 `3c50e4b4e9f93715`，Win64 FpsPeriods 简中和英文各 720p、1080p，另 FpsCupDecider 简中 720p、英文 1080p，合计 6 段、754 次指针、308 图。FpsPeriodsPrepare16、Cancel16、Replay16 核实从局间回看第 16 局，取消保留原回合与固定选手，不提前结算。重试成功才切换。早前的普通版实屏和本次专项分开记录。

## 1 月 1 日　回合榜查当局 MVP

05ef3fef。[22:06 普通包](unity6-jun24-candidate.md) fps14–15 和 mir13–14 显示了迁移版扩展面板。原 UIFpsSimMain 只有战况文本和回合胜因，GameEndResult 提供赛后统计。保留逐回合及事件表，使用原赛后 Statistics/dk、team1/player1、原对局的两个队徽、CT 与 T 五种胜因图、翻页箭头和结束键配色。回合、击杀、采购、武器、投掷、携带与 C4 日志均复用表头和行样式。它们仍是扩展，不计作原版同名整页。

点黄色 MVP 姓名按当局获胜队和出场位查看本人全图的击杀与阵亡，优先定位到该回合或之后的交火页。返回保留本页和跟随目标。原行空白处仍可定位回合开始。原 CSGame.TickRound 安包后只减 C4，比分栏和控制栏分别显示两个时钟，保留原行为。

[2302 Staff](unity6-fps-round-mvp.sha256) 输入 ed79c7d8bfed196e，FpsCupDecider 四档与 FpsPeriods、FpsArchive 各两档，8 段、898 次指针、408 图。复核 FpsReportRoundList、FpsReportRoundMvp、FpsReportC4Back 和 FpsReportThrowBack。[同输入 FpsPresentation](unity6-fps-round-mvp-editor.sha256) 通过。运行静音。

## 1 月 1 日　倍速交火与采购回退

原版 CSGameManager.BtnSpeed 和 PlaySound 将播放速度与听到的声音分开处理。对照 CSPlayerCombat 的开火和 Throw 的投掷，迁移版修正为 X2、X3、X4 也播放弹道、烟雾、闪光、高爆及 C4 反馈。切换倍速不抹掉仍在进行的效果。跳转、跳过和换局时清掉前一段，不重播跳过的事件。没有调整伤害、经济或比赛结果。

- d2176e55，输入 be7be76fc932ed28。[2131 ProbeQA](unity6-fps-fast-map.sha256) 的 FpsSpareShop 简中、英文各在 1280×720 和 1920×1080 跑一遍，共 388 次指针、104 张图。见 FpsSpareShopFastFight。
- Finance 的 FpsPresentation 覆盖 Train 六处落点、倍速下不生成声音和回到 X1 不补播。第一次运行还发现采购清单首次打开时取不到 CanvasGroup，改用 TryGetComponent 复用或新建。复跑确认返回再打开只有一组，下层不响应，草稿不扣款。应用和验证均静音，本次不作听感结论。

## 1 月 1 日　现场和回放按 L 慢放

原版 SimFPS.unity 75800、76327 和 CSLogManager.Update 34–43。现场按 L 开关 0.1 倍慢放，回放同样可用。沿用用户原速度，2 倍时播放速率为 0.2，再按回到 2，不改比赛结算。暂停或弹窗时拦截。实机测试调用与键盘相同的分发方法，Win64 指针覆盖速度与录像操作，物理 L 键另验。

[1946 Ledger 清单](unity6-fps-slow-motion.sha256) 输入 `1135aa388f0a3cf3`，FpsPeriods 简英各 720p、1080p，另 FpsMatch 简 720p、英 1080p。6 段共 656 次指针、254 图，检查 FpsPeriodsSlow 与 FpsPeriodsReplaySlow16。

## 1 月 1 日　从落点、携带、交枪和 C4 回原记录

`c283adb5`。原版录制和还原边界见下方，以及[原版人物、枪械和选中圈](unity6-fps-observer.sha256)、[原版 MVP 与两队统计](unity6-fps-mvp.sha256)、[安包与换边](unity6-fps-periods.sha256)。投掷、枪械等事件清单是迁移扩展。原先回看事件会关闭列表，底栏可能残留上一轮回看的返回入口。现在播放录像时沿用交火回看的底栏按钮，按入口返回当前事件表，恢复个人或全员筛选、页码及高亮行。携带页浏览的队伍和选手与原投掷者分开记录。局间即时片段保留底下的原面板，不叠加第二个返回键。未改动录像格式和比赛计算。

Win64-Test 输入 `d680b6309386e573`，`Review-01-0356/Standalone/Screens`。简中、英文 1280×720、1920×1080，各跑 FpsCupDecider 一次。4 段、548 次指针、284 图。另有 0354 英文 720p 首轮 66 图。[364 项校验](unity6-fps-return.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。

| 从战报进入 | 实际操作和检查 | 截图名中的关键词 |
| --- | --- | --- |
| MVP 交火、个人投掷 | 取第二页第一项，回看交火或暂停于投掷落点，检查落点物件和返回后第一项时间 | FpsReportFight、Landing |
| 携带与投掷 | 切队，看第 11 回合开局，返回原队员的第二页，再回上层核对原投掷者和时间 | Carried |
| 全部选手 | 从所选人的记录切到所有人，按姓名回看，返回仍是全员。转回回合列表查看枪械接收者和 C4 事件，再退回原 MVP | Throw、Weapons、C4 |
| 花费 | 由第一图金额开回执，检查不可重复购买，翻页、切队，读第 16 回合第一人，选第二人看开局。返回原购买者、金额、地图和命中率单位 | Spending、Orders、OpponentCost、OpponentStart、OpponentBack |

结合[满员换人及完整决胜图](unity6-fps-match-day.md)和[原版及赛果邮件](unity6-match-result-mail.md)，上方各路径不消耗额外赞助次数或提前发奖。UI 的已验范围限于记录的路径，整场逐帧等价和最终普通包回归另计。

12 月 30 日，入口 A05、UI31。03:40 阶段包不含本轮改动。

## 原版和修改

- 隔离发行版 Build 3483620 的 `CSGame/Player` 使用 0.7 的父级缩放，人物为 10，朝向底图再乘 0.25。对照图集和正交相机，`d679c65` 将原来 25 像素的标记调为画布上约 41.3 像素。沿用原版视野光锥、阴影、选中效果与阵亡队色。图标跟随朝向，数字不转。命中区继续独立于视野，死亡后不挡点击。
- `0ce9ad2` 按 `CSGameManager.RecordTactic`、`RecordGiveGun`、`RecordPickUpWeapon`、`RecordPlayKill` 接回队色、斜体、动作时间、双方自动战术以及枪械和爆头图标。自动战术取本回合实际战术名称，已下达指令的队伍保留执行与经济记录。手动命令、回合号、逐人账单和暂停翻页保留。姓名及旧数据作为普通文本处理，未识别的武器回退为名称。
- `Migration/Validation/convert_fps_log.py` 以原版 Assets 路径为参数，默认只核对，显式 `--write` 更新 TMP 资源。读取原版 `Resources/Sprites/fps.asset`，核对原图集引用、38 件商店物品、两把刀、C4 和爆头，共 42 个字形。不新增贴图。
- 原版与 Win64 所选对手、地图和出生站位不同。首帧多人可能占同一格，沿用重叠时逐个选人。未将这个对照记为逐帧位置、所有枪械动效或整场 UI 通过。未更改走位、伤害、回合结算或录像数据。

## 验证

| 版本 | 结果 |
| --- | --- |
| 原版 | NativeUI/Test 中 ChineseFpsLabDirectionA、EnglishFpsLabDirectionA 及各自后缀 1080。启动时明确要求和验证语言。取每组 5、12、19、20、23、27、32、38 秒八张可读图，23 秒尝试通过原玩家栏选中首人。未采用最后一帧 46 秒图。 |
| `cec45047aba975fa` | FpsPresentation 与 Review-30-0402 四组通过，含预赛、禁选、刀局、首回合、战术暂停和第二回合预订。检查光锥方向、图形尺寸、数字、阵亡点击穿透和录像。 |
| `0209d5dfea7b708d` | 增加对战日志后 FpsPresentation 通过。Review-30-0409 首组断言失败，保留失败日志和截图。图上有交枪图标，当前 TextMeshProUGUI 排版后将已解析计数覆盖为零。 |
| `698f6e9ef9acac8c` | 与上一行仅独立 Player 验收脚本不同。Review-30-0412 简中、英文各 720p 和 1080p，共四组 100 次指针操作、64 张图。验证两队自动战术各一条，图标使用原图集，实际网格的四个顶点、透明度和尺寸有效。归档未将早期批次叠加计数。 |

[本机 184 份文件的 SHA-256](unity6-fps-observer.sha256)，相对 Program/ESCUnity6/Builds/Session-20261226。原始日志与图片仅保存在本机。

## 12 月 31 日　转向、交火和阵亡标记

- 原版 `CSPlayerRender` 运行时每步 0.25 秒，方向按五倍角速度插值。CT 和 T 的 Animator 在有可攻击目标时走 `playerCombat1`，不是随机选两条轨迹。隔离原版实测水平位移峰值 0.1999981 和 0.1998759。离开交火后回到原位，死亡后第 200 个渲染帧还能看到图标，第 201 帧隐藏。
- 观战、赛后录像和局间回看按最短角度转动身体及视野，数字直立。交火只读取当前目标的可攻击状态，以原动画的三帧关键值和斜率移动标记，保持选中圈同步。未改射击、寻路、规则号、随机数或录像格式。暂停时保留画面，阵亡标记以实际播放的画面帧计数，变速不乘帧数，换轮或跳转清除旧计时。
- 输入 `47dcddce1972f201`。FpsPresentation 验真交火位移、跨 180° 转向、200/201 边界、跳转、复活及回放。Matrix 复核五张地图含 Mirage 双种子。原版隔离简中 720p 及英文 1080p 两组共 22 图。隔离 Win64 `Review-31-0529` 自动及手动战术两路线，简英双档 8 组、812 次指针与 436 图，核验地图标记、视野、交火、阵亡、次局采购和返回。两版场次与底图存在差异，未作同局逐像素比对。05:22 普通版不含本次变更。[476 项证据](unity6-fps-marker-motion.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　安包计时与多轮加时

原版 CSGame.TickRound 在安包后只扣炸弹时间。CSUIGameScoreBoard 的上表切到炸弹秒数，CSUIGameController 的下表仍显示安包时的回合时间。以往迁移版两处共用炸弹读数。`9105aa4e` 在观战帧保留两份余时，上表随炸弹倒数，下表保持回合余时。没有改变攻防规则、随机数、录像版本或片段回看标签。

- 原版 NativeUI/Test/{Chinese,English}FpsLabClock31{,1080}/ 中的 Before、Planted、Running 以及对应日志，四组从 39 秒到 37 秒。下表简中 720p 保持 01:33，英文 720p 保持 01:18，两组 1080p 均保持 01:32。对局独立，逐组对照变化方式。
- Win64 输入 `2cdd980d1e883e5b`，Review-31-0836/Standalone/Screens/FpsPeriods{页面}-{zh,en}-{1280x720,1920x1080}.png。由真实首场对阵生成双方，阵容种子 17740、1740，比赛种子 38474，按规则推进至 15 比 15，三轮加时后 22 比 25 结束。未注入比分。实点暂停后两表不动，恢复后炸弹继续倒计时。Plant、Running 对应两次读数。
- Reset15、Reset30、Reset33 确认换边或加时和人均 $800，Live16、Live31、Live34 核实际攻防。Final、Overtime、Previous 查看终局记录和常规时间，Replay16、Replay31、Replay37、Replay43 核点开片段、返回同一阶段、保持跟随对方首人。每次离开片段不推进原比赛，终局完成回调只触发一次。本专项覆盖实况中的局间回看，未据此外推到所有赛后存档。
- 简中、英文 1280×720 与 1920×1080 四段通过，272 次实际按钮指针，60 张图。FpsPresentation 在 `686e942ee9c71e58` 通过，随后只改隔离脚本，修正从第三轮加时退到常规时间所需翻页次数。[115 项校验表](unity6-fps-periods.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。

## 12 月 31 日，录像跨回合清除检查

`11822057` 调整编辑器的操作时序。旧检查采样后等一帧才跳转，期间正常播放可能创建新效果，曾在 `c9f2f0a3c583002a` 报错。现在先等布局完成，再等到轨迹生效，在同一帧记录对象数并点击下一回合。分别检查效果池不增长、音源停止、地图不留图形。没有改动播放器或放宽断言。

`dfa4845167ca11ea` 的 FpsPresentation、CityCupRegistration 均通过，含 FPS 的 BO3、邀请赛和世界赛续赛路径。[归档含原失败记录与两次通过的校验值](unity6-fps-replay-seek.sha256)。
