# Unity 6 离线迁移与复验清单

2026-12-26 22:07 接手基线为 `development/unity6-jun24` 的 `10dd1ad` 加本地改动。22:00 批次编译通过。当时最新试玩包为 12 月 19 日 17:49，早于这些改动。核查范围见[离线计划](unity6-offline-migration-plan.md)。平台发行、云存档、平台成就、模组与联网另列。保留原版未开放的第二、三章及 FPS 路线编辑器的原状态。

## 1 月 2 日　剩余工作及依据

以 14:58 的 `fd4a16f0` 普通版及后续分项为参照，18 项中 7 项有主路径或专项通过记录，10 项仍有迁移或复验工作，A18 为最终整包验收。以下按主要阻塞原因归类，同一项只计一次。各项工作量不同，不能据此计算代码完成率。

| 主要原因 | 清单 | 目前能做到 | 下一步和通过条件 |
| --- | --- | --- | --- |
| 缺代码与原档 | A01 经理旧档 | 单伤有转换测试，施工与开课当日在发行程序生成副本回读 | [原版导入](unity6-original-import.md)仍只支持部分状态。取训练中途、在疗、跨版本副本，逐项确认余额、停课及到期处理。原版 EMTeamMemberInjury.cs 142、157 两次都要求无身心伤病，未找到正常流程同时双伤的依据，沿用拒绝异常双伤记录。 |
| 缺代码与原档 | A02 故事旧档 | 43 份可恢复，另 6 份按预期拦截 | [发薪周末](unity6-story-free-time.md)和[动态](unity6-career-social.md)含构造副本。已核资格赛前 8 个时段，继续核对 4 月 10 日及原版电脑的自然保存落点。保持原文件只读。 |
| 缺组合样本 | A06 MOBA | [次局换人与草稿、赛中指令暂停重启](unity6-manager-tactics.md)和[统计重启](unity6-moba-charts.md)已验 | [局间撤回与两档士气](unity6-manager-draft-detail.md)分项通过，补同一场伤病与低士气的连续对局。 |
| 缺组合样本 | A07 生涯战棋 | [五职责及实战](unity6-career-chess-duty.md)与护盾已有专项 | 以真实启用的技巧、天赋及对局查触发、叠加和全流程。原版未配表分支不计为玩家功能。 |
| 缺组合样本 | A11 杯赛 | 两项目有[日历和晋级](unity6-cup-schedule.md)记录 | 用实际届次串联同日比赛、资格、锁约、奖金和重载。 |
| 需跨流程复验 | A12 人员合同 | [转会资料、跨联赛和两组筛选](unity6-market-player-profile.md)已验 | 拒绝再谈、球探回报、补强签约和续约后重开，费用和工资只结算一次。 |
| 需跨流程复验 | A13 队内管理 | [职员资料和人员互动](unity6-staff-profiles.md)有专项 | 将关系、情绪、合同、退休、分析师和集训接在同一生涯复查。 |
| 需跨流程复验 | A14 训练设施 | [原训练页](unity6-training-native.md)及两项目研发已有实屏 | 复核伤病、教练、遗忘后领取、施工完工及跨月欠费恢复。 |
| 需跨流程复验 | A15 经营邮件 | 已查[原反馈合同及回单](unity6-jan02-preview.md)、付款及重开 | 在同一包串联两项目、跨日、自动确认、语言回切，核对账簿和收款不重复。 |
| 需逐屏复验 | A17 简英 | [修订报告](unity6-localization-review.md)已有 255 条 | 在新触及的窗口查长名、图标提示、动态文本、切回及实际布局。条目数不代表覆盖率。 |
| 待同包验收 | A18 Windows | [1 月 1 日 13 套](unity6-jan01-regression.md)首轮过 11 套，另 2 套分别修正复跑 | 固定同一输入完成集中回归，普通包解压、重启、原档、录像、冠军路径、双语和两种分辨率按证据核对。测试静音，声音听感单列。全部通过前不打试玩标签。 |

主路径或专项已通过的 7 项为 A03–A05、A08–A10、A16。已登记 167 条 UI 逐项记录，仍可出现遗漏。原反馈的签约款详情与原版对照分开记录，新增联查入口不当作原版独立页面。平台发行、云存档、平台成就、模组、联网及远程服务均未计入。

## 功能和可玩流程

“部分”表示已有可用路径并已查到缺口或仍需核对原版细节。“待复验”表示有现存实现或旧证据，需用本轮输入重新验证。记录中没有以文件数量、通过编译或单个脚本的运行情况估算迁移百分比。

| 编号 | 状态 | 内容 | 还要完成或验证的操作 |
| --- | --- | --- | --- |
| A01 | 部分可续玩 | Unity 5 经理档 | [在建休息室和首日课程](unity6-original-import.md)两项目四份发行版受控档已验，含原版空秘书。 [单伤治疗](unity6-original-import.md)可续接原付款标记。用内存变体覆盖已付与未付，待自然在疗档。 [在训计划](unity6-original-import.md)用两份副本的内存变体验过接手和到期。 12 月 29 日 ManagerImport 同版 3/3、ManagerSeasons 跨年排名、阵容与重开通过。 [三份经理副本可接续](unity6-original-seasons.md)。独立副本 → 名单、合同、联赛、赛程、资产与财务、研发、知识、杯赛、邮件、赛果 → 保存新槽 → 重开并继续。早期 FPS 强起已接入，其他版本与未覆盖字段需核实。原文件不得改动。 |
| A02 | 未完成 | Unity 5 故事档 | [16:16 桌面](unity6-jan02-preview.md)从经理入口接续到次日，发现故事菜单漏识别副本。 [4 月 10 日宿舍](unity6-career-scene-resume.md)已跑原版晨训结算、导入、11 日晨训和 15 日 FFG 前。 [首次资格赛前](unity6-story-free-time.md)补 8 个时段，实战晋级及首薪后读回。 [存读档焦点](unity6-story-save-prompts.md)已补，原档覆盖另查。 [首个发薪周末](unity6-story-free-time.md)及[原帖与降级](unity6-career-social.md)，39 份中恢复 35 份，含构造样本。 [面馆与快餐](unity6-story-free-time.md)晚间旧档、天梯和次日失效。 [4 月 18 日起的自由时段](unity6-story-free-time.md)可续，新增日期用变体核对。 12 月 29 日 Import 核对含 5 场实战。31 份中 30 份可续，1 份模组档按范围保留只读。 [白天落点](unity6-career-scene-resume.md)11 处，范围内 30 份可续，另 1 份启用模组仅预览，白天赠礼和体力恢复已改。 [晚间落点](unity6-career-scene-resume.md)已覆盖六处，隔离旧剧情 19 份可续，另 1 份启用模组仅预览。 独立副本 → 剧情节点、人物、技能、道具、日历、阵容及比赛状态 → 保存新槽 → 重开继续。接手时 A01、A02 只有预览。已验证开场、四个赛前晚间和一份含库存、技巧与已购计划的[普通晚间](unity6-story-free-time.md)。其他剧情、邀约、训练中、比赛中及更多状态仍待补齐。 |
| A03 | 固定样本通过 | FPS 原版规则 | V19 的六场固定比赛共 152 回合、112,550 行逐步记录全部一致。[固定样本](unity6-fps-v18.md)和[新增的经理阵容](unity6-fps-manager.md)分别统计。 |
| A04 | 五图样本通过 | FPS 赛前及地图 | [赛前续约](unity6-fps-match-day.md)取消、提交、看新合同后回原人。 [UI118](unity6-veto-sides.md)实测禁选时的图名和操作。 赛前双方及历史对阵已过[简英点击和返回专项](unity6-club-links.md)。 [五图 357 处战术瞄点](unity6-fps-round-end.md)。 [FPS 备战赞助](unity6-youth-cup-intro.md)修复空白入口，双语双尺寸实点返回。 [青年赛开场](unity6-youth-cup-intro.md)首日播放、已禁地图与轮次重读通过。 [赛前、战术、禁选和末位换人](unity6-fps-match-day.md)补齐两名长昵称与决胜图，16 段 Win64。 [选图和刀局](unity6-veto-sides.md)四种语言尺寸组合，双方对比、首发互换及自动、手选开局都通过。 [锁图后双方首发加载页](unity6-manager-match-loading.md)已恢复，刀局在加载关闭后计时。 [原版赛前顺序](unity6-fps-match-day.md)已验简英两种尺寸的首场。 [自然阵容与变体](unity6-fps-manager.md)五场共 104 回合。士气、错位、技巧、刀局和开赛阵营已对照，战术升级、禁选、签约替补和换人已做独立功能验证。手动指令和其他组合另验。 |
| A05 | 同包主路径通过 | FPS 赛中及录像 | [商店右键及中键拖动](unity6-fps-match-day.md)两种语言已过。 [暂停落点](unity6-fps-observer.md)修正投掷层，普通版确认单回合加时标题。 [UI140](unity6-fps-observer.md)回看加载中取消保留当前回合和固定选手。 [派枪拖放范围](unity6-fps-shop.md)补近缝交接。 [FPS 采购](unity6-fps-shop.md)已验拖回库存、重发不再扣款和超额提示。 [UI126 回合 MVP 和逐人交火](unity6-fps-observer.md)简英实测。 [UI112 倍速实况](unity6-fps-observer.md)修复 X2–4 特效和采购清单复开。 六项经济指令悬停见[UI97–102](unity6-ui-restoration.md)。 按 L 慢放与恢复，现场及回放已跑[简英专项](unity6-fps-observer.md)，普通版物理键待验。 [FPS 赛前首发资料](unity6-ui-secondary-pages.md)保存、切页、重开还原及刀局采购共六段。 [采购改付及选人](unity6-fps-shop.md)六组。 [局间换人与战报](unity6-ui-secondary-pages.md)四组合。 [投掷与安拆定位](unity6-fps-round-end.md)八段。 [两图回放声画与误悬停](unity6-jun24-candidate.md)。 [同包 14 段](unity6-fps-shop.md)含重复读回。 [自定义采购直达与下一局复位](unity6-fps-shop.md)。 [架枪与脱战](unity6-fps-round-end.md)。 [FPS 连续位移](unity6-fps-round-end.md)六段。 [普通版双图历史及十人数据](unity6-jun24-candidate.md)已复查，烟雾与爆炸重叠，见回听记录。 [同轮代购](unity6-fps-shop.md)和[暂停跨页](unity6-fps-round-end.md)各四段。 [名单跟看与点击固定](unity6-fps-round-end.md)实况和回看四段。 [安拆包进度与百分比](unity6-fps-round-end.md)四段及编辑器时序检查。 [判胜停留与复盘](unity6-fps-round-end.md)双语六段通过。 [闲置枪改付、实战和录像](unity6-fps-shop.md)六段通过。 [四类返回及换边收据](unity6-fps-observer.md)简英双尺寸，含筛选、页码、回看时跟随队友、保留原购买人与回到第一图。 [十人HUD和决胜图](unity6-fps-match-day.md)纵向实测覆盖加时、开局、两图回看和第三图结算。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [赛后点名](unity6-match-result-mail.md)资料切换、返回原位和个人理解区在两项目均有实机记录。 [赛果邮件](unity6-match-result-mail.md)新旧存档决胜图、六名出场者和一次结算通过。 [FPS 决胜图换人](unity6-fps-match-day.md)两图查阅、局间调整、十人名单的奖金差额和换回通过。 [比赛当时的队名队徽](unity6-match-archive.md)改名换徽后存读、战报、回放已测。 [安包计时与三轮加时](unity6-fps-observer.md)四组 Win64 均打完 47 回合，实点回看第 16、31、37、43 回合。 [FPS 观战标记](unity6-fps-observer.md)补转向和交火，五图与局间采购通过。 [两图 MVP 与换人](unity6-fps-match-day.md)历史只读、个人交火投掷往返、换位再还原 4 组通过。 [FPS 小屏采购和账单](unity6-fps-shop.md)已核简英三档实点、转交与扣款。 [半场回看和切队跟随](unity6-fps-shop.md)编辑器实点，Win64 回看开局。 [采购人跟随和回看开局](unity6-fps-shop.md)简英两档实测，支出表为扩展页。 [实况、局间复购与倒计时](unity6-fps-shop.md)同源 8 段通过。 [FPS 采购](unity6-fps-shop.md)简英两档从重置、转交和代购进入第 2 回合，实况收据核对付款人与余额。 [实况标记与战术日志](unity6-fps-observer.md)完成同场显示与双语两档桌面复核。 补测 2 场友谊赛、22 场联赛和 110 条背景赛果通过。 [FPS 预约](unity6-fps-match-day.md)已验半起、预约商店与结算后返回。 [历史页](unity6-match-archive.md)已验 FPS 分图列表、仅赛果、回放和原样返回。 V1–V19 的固定回放、经济预设、派枪及代购、护甲与投掷物和赛中战术页通过。局间补差、暂停与换边、加时、撤销、重开、逐图和历史只读已在 1512 覆盖。完整普通版另按 F2 验收。 |
| A06 | 部分通过 | MOBA 实战 | [关闭图表续播及旧档](unity6-moba-charts.md)已复验。 [备战、局间资料和 BP 合同](unity6-manager-draft-detail.md)已核。 [终局五人](unity6-health-center.md)、[BP 返回](unity6-manager-draft-detail.md)和[观战提示](unity6-localization-review.md)已验。 [次局禁选](unity6-manager-draft-detail.md)双边士气和已付治疗组合已验，治疗为受控样本。 [伤病换人、士气建议](unity6-manager-draft-detail.md)补 BO1 和受控 BO3。 [禁选选手资料](unity6-manager-draft-detail.md)支持双侧独立筛选和同路对比。 [09:35 普通版](unity6-manager-tactics.md)验证 01:18 指令草稿、应用一次和 03:57 图表重启。 [09:21 局间重启](unity6-manager-tactics.md)已覆盖次局草稿、放弃确认和应用后读回。 [UI150](unity6-moba-charts.md)原版经济领先详情和同分钟竖线。 [手动撤退](unity6-moba-series.md)失败后实战及回看都能查原始概率。 [赛后心情](unity6-moba-series.md)按当局阵容查看。 [次回合和杯赛局间战报](unity6-club-links.md)双语双尺寸。 [经理 BP](unity6-manager-draft-detail.md)翻看已禁对象后可继续确认原目标。 [UI116 赛前十名首发](unity6-cup-preparation.md)覆盖本方换人、对手侦察和局间返回。 经理实战英雄悬停见 [UI105](unity6-club-links.md)。 MOBA 赛前及排名队名已过[简英点击和返回专项](unity6-club-links.md)。 [实际助攻](unity6-moba-series.md)两组 Editor 和六段 Win64。 [观战图标避让](unity6-moba-series.md)双语与回放八段。 [消耗动画和换技](unity6-moba-series.md) 9 段。 [分路与阵营色](unity6-career-live.md)。 [回城读条和瞬移](unity6-moba-series.md)。 [实战及录像移动](unity6-moba-series.md)。 [英雄定位与装备、强势期](unity6-moba-series.md)八段。 [兵线定位](unity6-moba-series.md)实测四倍速停表及原地图警示。 [MOBA 实况和回放击杀提示](unity6-manager-detail-actions.md)四段。 [青年赛片头](unity6-youth-cup-intro.md)先播后进入禁选、读回已选阵容不重复。 [禁选指南、换人提示和回俱乐部改名](unity6-manager-tactics.md)双语双尺寸 16 段通过。 [战术页情绪、士气与队内关系返回](unity6-manager-tactics.md)简英四段通过。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [赛后点名](unity6-match-result-mail.md)资料切换、返回原位和个人理解区在两项目均有实机记录。 [赛果邮件](unity6-match-result-mail.md)五局旧档查第五局、理解增量及一次结算通过。 [交锋熟练度与局内等级](unity6-moba-series.md)恢复两套标注，实机四段和编辑器两项通过。 [十位长名与三种命中](unity6-moba-series.md)四套实屏，MobaSpectate、MobaDetails 通过。 [交锋按命中更新](unity6-moba-series.md)实机四组与编辑器重播、暂停读档已过。 [比赛当时的队名队徽](unity6-match-archive.md)改名换徽后存读、战报、回放已测。 [交锋长说明](unity6-moba-series.md)已核首尾滚动和换人复位，实机 4 组。 [禁选、建议及交换候选悬停](unity6-manager-draft-detail.md)随杯赛简英双尺寸通过。 [手动交锋与撤退](unity6-moba-series.md)简英双尺寸成功和失败路径。 [满容量替换、取消与装备](unity6-equipped-skills.md)简英两档实测。 [局间战术和换人](unity6-manager-tactics.md)双语两尺寸，含另存重启与满队十人换人。 [战报与第五局](unity6-world-mvp.md)14 段同源实测，含两次 2560×1080。 [经理选禁交换](unity6-manager-draft-detail.md)及[观战、战术和终场图表](unity6-moba-charts.md)双语两档共 40 段。 [经理禁选详情](unity6-manager-draft-detail.md)恢复双方首发、熟练度与定位筛选、搭配和技巧。 [禁选后比赛加载页](unity6-manager-match-loading.md)核对两边首发与进度。 [跨局与交锋](unity6-moba-series.md)包含杯赛 BO3 换人、手动和自动 BP、逐击、观战和回放。WorldCup2018 另有 BO5 完整五局读取样本。[当局装备](unity6-equipped-skills.md)经返回俱乐部、学习、确认、继续、结算、重播再到下一局。[已付治疗、士气与局间撤回再换](unity6-manager-draft-detail.md)简英已过。实际受伤和治疗由独立用例覆盖，尚缺同档自然发生后的整场操作。 |
| A07 | 部分 | 选手生涯战棋 | [嗜血奇术与基础穿透](unity6-chess-feedback.md)已核作用对象、升级顺序和旧战斗重放。 [乱嚎哭碰撞](unity6-chess-feedback.md)按两个 Windows 资源包修正魔攻符号。 [实战叠加](unity6-chess-feedback.md)已核坦克反击、辅助减甲、射手追击和恢复。 [行动交接](unity6-chess-feedback.md)补转移、撤回及重开。 [UI148](unity6-ladder-goals.md)晚间天梯战果可结束训练并过夜，普通版重开次日事件。 [盾吸收全部伤害](unity6-chess-feedback.md)复现两层盾破一层、生命不减和黄色 0。 [战棋头像回落](unity6-chess-feedback.md)常规、低画质均核实保留 20 点。 [赛前返回和换人](unity6-career-swap.md)复验。 [天梯存档占用](unity6-ladder-goals.md)实测重选和结算重试。 [视角按钮与悬停说明](unity6-chess-feedback.md)简英双尺寸实测。 [UI124 攻击气泡](unity6-chess-feedback.md)按头像投影避让。 [多人行动及暴击](unity6-chess-feedback.md)简英四档复验。 [UI114](unity6-chess-feedback.md)修复头像误走与行动镜头遮挡。 [伤害、盾和旧备战](unity6-chess-feedback.md)通过新开及旧 LG 两线。 天梯与禁选池卡的英雄资料见[UI97–102](unity6-ui-restoration.md)。 待机返还按压力修正后的整数判断计算，见[新旧规则和实战续读](unity6-chess-feedback.md)。 [四向镜头和技能提示](unity6-chess-feedback.md)简英四段。 [装备天赋悬停与搭档交换](unity6-ui-secondary-pages.md)四组合。 [赛前、战果及图鉴](unity6-ui-secondary-pages.md)补核。 [战果参战者](unity6-ui-secondary-pages.md)六段。 [普攻技巧和血条](unity6-chess-feedback.md)四段。 [爆发标记、基础倍率与退出](unity6-chess-feedback.md)同包五段。 [顶部受击标记](unity6-chess-feedback.md)。 [自动突刺目标修复与旧规则重放](unity6-ladder-goals.md)。 [遭遇战前后地图走位](unity6-career-chess-duty.md)。 [团战开场七档](unity6-chess-feedback.md)四段。 [移动锁、角色卡热区、五项攻击前技巧](unity6-chess-feedback.md)共十段。 [头像选取、提示、行动条](unity6-chess-feedback.md)针对冠军局实测问题回归六段。 [自动行动时查看资料及血量避让](unity6-chess-feedback.md)5 段。 [战棋决胜塔弹](unity6-chess-feedback.md)双语及低画质五段。 [选点和作用域](unity6-chess-feedback.md)三项手动天赋对齐，含跨语言重启共 7 段。 [两项转移状态和蓝塔致死](unity6-chess-feedback.md)隔离实机四段通过。 [遭遇不可用后的返回和重开](unity6-career-swap.md)四段通过，异常条件由隔离版模拟。 [防御塔攻击](unity6-chess-feedback.md)蓄力、飞行、扣血与重开简英四段通过。 [长昵称天梯和领奖](unity6-ladder-goals.md)、[完整决赛与战报](unity6-career-live.md)通过。 [单人及十人资料](unity6-chess-feedback.md)两档画质实测通过，不含物理按键和人工听音。 [原版选中箭头](unity6-chess-feedback.md)恢复四枚箭头和移出动画，普通及低画质 8 段已验。 1 月 1 日 [战果返回和资料切换](unity6-chess-feedback.md)在 12 段 Win64 和 3 套专项完成。 [战棋低画质](unity6-chess-feedback.md)实时阴影关闭再核塔、护盾与施法范围，实机共 12 段。 [辅助回防和前排拦截](unity6-career-chess-duty.md)两侧、两版共 12 个补充场景，720 场覆盖及旧天梯重播通过。 [击杀预判](unity6-career-chess-duty.md)护盾、关系天赋、精神保留和旧版回放通过，天梯手操和续战实机已核。 [新旧六战](unity6-career-live.md)新规则六场实战夺冠与回退，旧规则六场及早期 LG 重放通过。 [城市决赛](unity6-career-live.md)完整手操两场、自动九场，37 条指令逐场核单次结算。 [十人地形与路线](unity6-chess-feedback.md)恢复原施法双圈和路径指示，简英双档 12 段通过。 [选中框、攻击图标和额外效果](unity6-chess-feedback.md)切局及读档复测通过。 [技能反馈](unity6-chess-feedback.md)恢复蓄力和回位时长，作用时点分开，简英两档通过。 [撤退](unity6-chess-feedback.md)先记战果、再播存活进攻方退场。天梯和战棋界面专项及简英两档实机通过。 [临时属性、塔伤与旧战斗](unity6-chess-feedback.md)已核减防生效和到期、资料变化、旧天梯重建和两场训练赛。 [天梯完整英雄池](unity6-chess-feedback.md)接回选手本人技巧，已验两层返回和读档后撤销。 [战果和十人入场](unity6-chess-feedback.md)满员双队两档实点，补缺失头像回退。 [天赋联动技巧、敌友选人与回合重置](unity6-chess-feedback.md)四组及五项专项通过。 [30 名英雄按发行配置校正](unity6-career-hero-balance.md)。旧局按开赛版本续玩，战棋及训练赛定向验证 10 项。 [普通攻击和天赋空槽](unity6-chess-feedback.md)已核旧版 901 实际系数和双语两档实屏。 [战棋教学](unity6-chess-feedback.md)支持首次、重看与完成记忆，补回红蓝标记和行动箭头。 [行动者、悬停、技能与视角](unity6-chess-feedback.md)双语双尺寸通过。 [头顶状态条](unity6-chess-feedback.md)显示前四个有效状态，护盾到期与连携解除已测。 [天梯](unity6-ladder-goals.md)自动对局结算、英雄详情及读回后仅领一次通过。 [生涯比赛地图和战术](unity6-career-live.md)补上即时调整、图表、战报与五分钟冷却。 [首场训练赛](unity6-career-swap.md)改用正式版士气、压力上限，交换后进入遭遇和快速战棋。 [五职责和连续实战](unity6-career-chess-duty.md)已过，旧版已备战存档按旧规则继续。仍需按实际参战组合复核其他技能、被动与护盾和完整流程。 |
| A08 | 首章主线通过 | 第一章 | [教练当面问候](unity6-career-scene-resume.md)与按句推进已过两个晚间样本。 [日程对手](unity6-career-schedule.md)、[赵峰邀约](unity6-career-invitations.md)、[卢明网吧续读](unity6-career-scene-resume.md)中英通过。 [UI167 晨训](unity6-career-schedule.md)恢复首日黑场及行动值反馈。 [UI158](unity6-career-member-heroes.md)早期队友状态复用实战上限。 [UI154](unity6-career-member-heroes.md)队伍不再阻断左右切页，详情内可换人。  [6 月晨练](unity6-training-merchant.md)解锁费、当日粉丝消耗和午间重开分开核对。 [UI149](unity6-training-merchant.md)晨练压力、行动值、德的数值提示与继续。 [训练赛预约](unity6-career-schedule.md)成功后先看原版旁白，再选择对手。 [交换英雄](unity6-career-swap.md)点空白处关闭，回到原技巧或原名单。 [首晚训练赛后的疲劳旁白](unity6-career-schedule.md)已确认到次晨。 [4 月 10 日午晚](unity6-career-schedule.md)补回赵峰原字幕与训练室，保留项目四句午间提示。 [晨训](unity6-career-schedule.md)12、13 日回到中午，普通及特殊计划分别显示 40、90。 [4 月 11 日三选与经验](unity6-career-schedule.md)三条分支实点并读回。 [空货架和售罄](unity6-city-shops.md)按原版收起详情。 [餐馆重选和返回订单](unity6-city-shops.md)已核买卖与赠送。 [UI125 七处队员说明](unity6-career-member-heroes.md)实测。 [队员与可侦察对手技巧](unity6-club-links.md)简英双档。 [LG 15–9、领奖重开与回退](unity6-jun24-candidate.md)六个节点与前版一致。 [新规则 LG 11 次遭遇、重开与回退](unity6-ladder-goals.md)。 [城市票选的道具凭证](unity6-city-activities.md)。 [天赋效果](unity6-career-exploration.md)及[比赛移动](unity6-career-chess-duty.md)。 [三场直播成功条件、旧档和选项](unity6-career-interview-final.md)及[状态头衔](unity6-career-exploration.md)。 [邀约键盘操作](unity6-story-appointments.md)八段。 [直播姓名和对白](unity6-career-interview-final.md)补三场六处，六月双尺寸双语实点。 [双尺寸旧档和直播、15–9 夺冠与重开回退](unity6-jun24-candidate.md)已实测，署名和棋盘需复验。 [结局选项](unity6-career-interview-final.md)十段，[晨练提示](unity6-career-exploration.md)六段。 [生涯战后复活读秒](unity6-career-live.md)，四段和普通包复核。 [赛前双方资料与上限](unity6-friendly-scout.md)初验 17 段，修正后再验 13 段。 [友谊赛看人](unity6-friendly-scout.md)8 段包含旧阵容与发行阵容。 [训练室教学背景和指引](unity6-research-lesson.md)补验 8 段。 [旧开局技巧教学](unity6-research-lesson.md)恢复原版两组引导和实际选择。 [遭遇不可用后的返回和重开](unity6-career-swap.md)四段通过，异常条件由隔离版模拟。 [邀请到训练室](unity6-chapter-opening.md)开场、收幕、淡入和转场中点击已实测。 [决赛长战报](unity6-career-live.md)两种战术共 8 段，回看后继续。 [返回标题与选人确认音](unity6-chapter-opening.md)修复，已核对混音输出。 [当前战棋规则下的决赛](unity6-career-live.md)实战胜负、奖励、失败剧情及读档重试双语双尺寸通过。 [训练与结算](unity6-training-merchant.md)压力边界、英雄熟练度、跨级进度和读档通过，含四场城市决赛实战。 [六处导师](unity6-city-activities.md)已核 33 课、39 份方案、拒绝与重访读档，每月分别构造样本。 [训练商人](unity6-training-merchant.md)两店已复验焦点、取消、单次扣除及解锁读档。 [23:16 版采访和决赛](unity6-career-interview-final.md)双语两档 12 段通过，使用受控赛果。 [回防规则后再走决赛](unity6-career-chess-duty.md)新旧备战三个入口、败局重试与冠军回退通过。 [禁选五项技巧](unity6-career-bp-rows.md)已实测选择最后一项并重开定位，含替补单项。 [训练商人](unity6-training-merchant.md)解锁与使用分账，四月、六月边界及五月常规实测。 [四至六月导师](unity6-city-activities.md)任一职业与双职业门槛、缺项、成对回执和同日读回通过，33 组尚未逐个自然领取。 [禁选与夜间备战](unity6-career-bp-rows.md)通过 12 段，手动和两种自动模式切换保留剩余时间。 [日程与宿舍](unity6-career-schedule.md)简英双档 16 段，核队伍、设置、社交、回原地及跨日。 [生涯选项与比赛准备音效](unity6-chapter-opening.md)已恢复并验静音、次数和分支，听感另计。 [生涯赛前偏好](unity6-career-bp-rows.md)六人名单、五处换人、下场沿用和六场复跑通过。 [新旧六战](unity6-career-live.md)新规则六场实战夺冠与回退，旧规则六场及早期 LG 重放通过。 [4 月扩容](unity6-career-research-pool.md)从训练赛夹具正常获得 4 级奖励、学满六项后遗忘一项。 [五月导师](unity6-city-activities.md)购物广场、影院、健身馆领取与拒绝，实测次日晨训消耗。 [LG 决赛](unity6-career-live.md)赛前档至胜利剧情与归档通过，败局另计。 [晚间天梯](unity6-ladder-goals.md)已过全队、只控本人和自动三路，未代替正式赛。 [天梯与研发](unity6-career-research-pool.md)补齐攻击和附加效果各自的作用对象，实测确认扣费及读回。 [九步教学](unity6-career-guide.md)两条路线简英双档完成，逐张核实教学框有实际像素。 [夜间训练赛](unity6-career-draft-clock.md)实点教练到禁选，计时和手动接管 8 段通过。 [开场与报到](unity6-chapter-opening.md)答应、拒绝各四组，手动副本和自动档分开核验。 [训练赛中改战术](unity6-career-live.md)字幕、战术草稿与两类退出实测，声音未人工听验。 [晚间研发](unity6-career-research-pool.md)恢复办公室背景和职业重置，已领奖励直达、资料翻页、回执与管理简英两档通过。 [战前选手与团战](unity6-career-swap.md)补齐集结到选手资料的通路，撤退、快速与十人棋盘双语两档已验。 [教练栏与详情装备一致、长列表定位](unity6-career-bp-rows.md)编辑器和双语双档专项通过。 [禁选确认](unity6-career-bp-rows.md)接回原版下一步，含未确认读档、回车处理和注册长度昵称。简英两档 8 段，编辑器 3 套通过。 [外出地图、跨区进店和教练备战](unity6-career-exploration.md)原版同场核对简英两档。 [三店和读书会](unity6-city-shops.md)简英两档对照，含导入午间边界。 [UI59 赛场和酒吧](unity6-city-activities.md)四五月实机 48 段，含导入午间、重复领奖拦截和余额边界。 [生涯邀约](unity6-career-invitations.md)婉拒、续看、应邀和到场交谈通过。 [图鉴、关系和升级回执](unity6-career-catalog.md)四组实屏通过。 [选手英雄池和技巧管理](unity6-career-member-heroes.md)四组 Win64 实测通过。 [书店取消和社交手机](unity6-career-social.md)修复，午间与晚间各四段通过。 [采访、压力与 LG 结局](unity6-career-interview-final.md)采访和决赛胜负双语实测，回退赛前不重复结算。 [宿舍日程和电脑保存](unity6-dorm-pc.md)16 段通过，含素质条、独立减压、重号与满槽。 [蓝方五人技巧、天梯返回及防御塔人物卡](unity6-career-bp-rows.md)对照原版选框，补齐回归。 [冠军路线](unity6-dec29-champion.md)原六场输入、读回和回退，另含四月独立路线。 [首场训练赛](unity6-career-first-scrim.md)修复 4 月 9 日至 10 日日程和自定义 BP。 20261229 修复拒绝被迫报名，恢复首夜电脑、床与首张训练室地图。详见 [开场](unity6-chapter-opening.md)。 20261229 章节解锁、档卡、退出分层和跨进程重开通过，见 [章节实测](unity6-chapter-slots.md)。 [自由活动](unity6-career-exploration.md)直达地点并推进时段，16 组桌面通过。 [英雄池和技巧](unity6-career-research-pool.md)四组实机覆盖按理解排序、扣费回读、查看与取消。 [地图与剧情手机](unity6-career-social.md)覆盖进出和奖励回读。 [Gaint 到 LG 及冠军回退](unity6-career-chess-duty.md)已过。继续按同包追踪以下交互和画面。 首发与替补、训练、预约、自由活动开放日、图鉴、人物关系、手机、研发、天梯、职业考试、工资采访、正式赛败局、重试、放弃及 6 月 24 日冠军结局。 |
| A09 | 专项通过 | 开档 | [高级开档](unity6-league-competition.md)MOBA 十个起点、世界赛和 FPS 八个起点。 [月初签表](unity6-cup-schedule.md)含两项目 Advance 四段。 [翻日提示音](unity6-monthly-finance.md)两项目均核过暂停继续至比赛日，已完成日各一次。 [首页推进条](unity6-manager-calendar-advance.md)恢复暂停，双项目试到首场友谊赛。 Manager 在修正历史列表后 160 组通过。原输入含 FPS 进阶开档、MOBA 10 组及独立世界赛。 58 个国家和地区映射，MOBA 五赛区、FPS 四赛区，乙／甲／超级与三种财政，建队、阵容、首次比赛、降级和晋级后重开。 |
| A10 | 专项通过 | 跨季 | [六月邀约及后续工资](unity6-manager-calendar-advance.md)整套联赛回归通过。 [日历简称及同日赛程](unity6-calendar-meeting.md)可查表和两队成员，已验五场结果切换至未来比赛。 [UI152 赛季总结](unity6-league-competition.md)已接晋降级队、个人荣誉和正文滚动，补足无个人统计的旧赛季。  [UI127 个人榜](unity6-league-competition.md)保留原成绩，查选手按现队。 [五年及 2024→2025](unity6-league-competition.md)两项目，海外多轮另计。 [902 信回看原联赛](unity6-league-competition.md)含升降级边界。 [冠军直升](unity6-league-competition.md)双项目八段，另核附加赛不触发。 [联赛规则](unity6-league-competition.md)补齐两期转会日期与三级联赛附加赛名次，升级后 2018 春季通过。 [联赛附加赛读档](unity6-league-competition.md)简英两档双项目，春季升与未升、冬季留与降。 [直升后保级](unity6-league-competition.md)跨季重载、末轮及 11 月待赛校验通过。 [五月积分榜到附加赛](unity6-league-competition.md)双项目八组，受控常规赛胜负。 [退役补位及 FPS 夏季附加赛](unity6-league-competition.md)两项编辑器复核通过。 [升降级赛程](unity6-league-competition.md)开季三档已验，编辑器另核赛末玩家与电脑附加赛及跨年读回。 [日历交锋](unity6-calendar-meeting.md)已验简英双尺寸和 MOBA 多条历史，未验完整跨年。 [经理日历和禁选修订](unity6-manager-calendar-advance.md)后 MOBA 四季重载、冬窗、升降级、附加赛与世界赛结果通过，输入 `a2c5f503c0a0e3d9`。 [经理五年](unity6-dec29-champion.md)双项目 2017–2021、附加赛和退役空位通过。 [日历交锋](unity6-calendar-meeting.md)已区分当前系列赛与此前结果。 [经理档历史比赛](unity6-match-archive.md)两项目实测，未代替跨年操作。 旧档跨年、海外多赛季、春夏窗口、赛程、附加赛、AI 买卖与退役、冬窗补位、俱乐部历史与排名、历史录像。 |
| A11 | 局部通过 | 杯赛 | [独木桥杯即时榜](unity6-cup-schedule.md)实际三场验首场战报和末场获奖名次。 [1004 游轮挑战赛](unity6-fps-match-day.md)固定比分串联锁约、同日赛程、重载、领奖。 [FPS 赛前看本届](unity6-fps-match-day.md)已验。 [UI133](unity6-cup-schedule.md)未抽签双方、日期和局制已复核。 [UI117](unity6-cup-schedule.md)覆盖荣耀杯和上海站名次奖励。 世界赛公告前三名可查当届队伍并回到原信，见 [UI103](unity6-club-links.md)。 杯赛分组、签表和冠军队名已过[简英点击和返回专项](unity6-club-links.md)。 [签表看当期阵容、跨年再报](unity6-cup-schedule.md)。 [月初报名及递补](unity6-cup-schedule.md)五项和 12 段。 [报名复核](unity6-cup-mail-decider.md)两组编辑器及八段。 [冠军之路](unity6-cup-schedule.md)78 项名称和联跳，另验[满员锁定与预览](unity6-cup-mail-decider.md)。 [青年赛首日](unity6-youth-cup-intro.md)双项目各简英，含回标题。 [双项目通关页](unity6-world-ending.md)在颁奖日出现，继续与回标题重读均只领一次。 [冠军首发奖励](unity6-champion.md)覆盖独立发信、选择、确认、放弃与读回。世界赛两冠实推和原奖金领取复测通过。 [赛果邮件](unity6-match-result-mail.md)杯赛决胜图与世界赛第五局的信用币、净额复核。 [同日杯赛](unity6-calendar-meeting.md)两项目签表往返、战报与备战通过，上海杯同钟点多场和选禁读回已验。 [世界赛官方和秘书信、分组与淘汰赛战报](unity6-cup-schedule.md)已验，含 2 比 2 半决赛回看和赛前只读录像。 [杯赛备战](unity6-cup-preparation.md)已验赞助选择、锁定、战报与四页签。 两项目报名、邀请、同日多场、世界赛资格、抽签、晋级、锁约、末次合同和多届重签、奖金到账与查账。FPS 已有 39 项杯赛接入记录，须覆盖实际届次及重载。 |
| A12 | 部分 | 人员与合同 | [双项目赛前解约及补位](unity6-transfer-screens.md)已核。 [赛前挂牌再撤销](unity6-transfer-screens.md)已在两项目核对价格、阵容和合同。 [MOBA 三处合同入口](unity6-manager-draft-detail.md)已核次局换人后查看。 [FPS 赛前替补续约](unity6-fps-match-day.md)不更改本场首发。 [续约中查看俱乐部并返回](unity6-transfer-screens.md)两项目、两入口、两语言通过。 [签约核费](unity6-transfer-screens.md)已验取消、15 日再谈和球探信签入。 [自由签约与续约](unity6-transfer-screens.md)补回已报选项评价及悬停说明。 [UI166](unity6-market-player-profile.md)两组筛选移出列表收起并保留草稿。 [UI164–165](unity6-market-player-profile.md)菜单防重叠和海外队伍下钻。 [UI160–161](unity6-market-player-profile.md)跨区选手资料、已赛比分和排名。 [UI157](unity6-club-links.md)从联赛总结和活动资料查所属联赛。 [UI155、156](unity6-club-links.md)本队选手的当季联赛可逐页查看，晋级后历史按原赛事。  [普通版点队徽及透底修复](unity6-scout-desk.md)已在新输入核对遮挡。 [UI146](unity6-scout-desk.md)点队徽查对手阵容和成员，返回保留两列位置。 [UI144](unity6-transfer-screens.md)球员位置进资料，对手返回保留筛选。 [UI142](unity6-transfer-screens.md)同步原版条件控件，[UI143](unity6-market-player-profile.md)八行现约和生效日。 [UI141](unity6-transfer-screens.md)两项目满员比较及取消，普通版替补转正、读档保留原合同。 [UI139 签前阵容与合同](unity6-transfer-screens.md)补回球员、菜单、到期日及位置预选。 [UI138](unity6-transfer-screens.md)指定首发已恢复选手卡和实际位置行。 [球探派单与自由市场](unity6-scout-desk.md)零了解度保留目标行，未知条件、难度与星级不泄露。 [报价侧栏、按要求补强和球探条宽](unity6-transfer-screens.md)已核。 [满员查看和灰色按钮原因](unity6-transfer-screens.md)已核三入口与关窗限制。 [月薪好感差额](unity6-transfer-screens.md)按档显示。 [冬季转会信](unity6-transfer-screens.md)已从实际 2019 年主页核对确认、市场和过期保护。 [UI123 关系图英雄池](unity6-transfer-screens.md)补齐队员详情。 [UI120 转会历史](unity6-transfer-screens.md)可查已售选手现队资料。 [UI115 球探卡](unity6-scout-desk.md)已按本人资料和任务实测。 [选卡查分析师再派单](unity6-club-links.md)覆盖搜寻、考察。 自由市场姓名查分析师及转会表卖方见[UI97–102](unity6-ui-restoration.md)。 职工与转会双方已过[简英点击和返回专项](unity6-club-links.md)。 [续签前后查阅](unity6-transfer-screens.md)两项目实屏返回不重复收费。 [已签合同及管理名单](unity6-transfer-screens.md)两版 24 段。 [405 到队信](unity6-transfer-screens.md)两版共 22 段，合同正文重开。 [合同到期与退役信查人](unity6-transfer-screens.md)八段。 [卖方队伍回查](unity6-transfer-screens.md)十段。 [保留原合同与返回来源](unity6-transfer-screens.md)。 [两项目续约取消等待](unity6-transfer-screens.md)及扣款复核 16 段。 [转会空岗直达职员中心](unity6-analyst-slots.md)八段。 [两处教练、分析师空位进入招聘](unity6-staff-profiles.md)双项目 16 段。 [应聘者资料编辑和签约](unity6-staff-profiles.md)覆盖教练、分析师，双项目 10 段。 [市场交易长测](unity6-transfer-screens.md)两次市场界面、三次双项目挂牌筛选购买及重新读档均通过。 [由比较转到原版合同](unity6-transfer-screens.md)双项目实测已过，保留阵容选槽。 [筛选与合同](unity6-transfer-screens.md)双项目双语双尺寸 32 段，另核签约和解约，比较回填单列。 [三批考察报告](unity6-scout-desk.md)与活动名额分开，打开最早目标、关注和重读通过。 [12 月 31 日派单至次年报告](unity6-scout-desk.md)原分析师续约、进度、名额和报告双项目实机重读。 [球探派单和改名签约](unity6-scout-desk.md)修复收据重放，双项目两种语言两档实机通过。 [考察退役](unity6-scout-desk.md)跨年签约、退役和释放名额、主动撤单及换队均复核。 [从关系图完成续约](unity6-team-building.md)已验拒绝、重谈、签字、读档与返回原人。 [职员解锁信](unity6-staff-unlock.md)可看资料、进人员中心、取消和确认地区招聘。 [旧信资料](unity6-match-result-mail.md)已测自由、转队、退役与现役回信。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [签约前关系页](unity6-scout-desk.md)两项目核实了解门槛、候选人及队员切换、满员名单与心情栏。 [五位分析师长名单](unity6-analyst-desk.md)独立滚动，取消一列另一列不动，查人和原档回读通过。 [MOBA 跨季考察与退役](unity6-scout-desk.md)编辑器检查派单后和退役后两次读档。 [合同要求和实绩](unity6-team-mood.md)本队首发与替补悬停、两个月份和读档，原版与 Win64 简中、英文 720p、1080p。 [退役至四人、签人再读回](unity6-league-competition.md)已核注册顺序与空位恢复。 [考察中转会](unity6-scout-desk.md)已验挂牌、交割读回、现卖家报价、抢先买入与名额释放。 [长名单](unity6-scout-desk.md)实测 MOBA、FPS 滚动选人、关注和回到首队，8 段通过。 [考察位](unity6-analyst-slots.md)在球探与人员中心复用，16 段及转会窗口专项通过。 [分析师任务](unity6-analyst-desk.md)双项目简英两档。三项考察同时搜寻，取消中排后读回。 [01:44 市场资料](unity6-market-player-profile.md)覆盖考察潜力、三位置和图标，1080p 标题已修。简英两档 24 段通过。 [市场编辑、关窗和跨区读档](unity6-market-player-profile.md)首轮 6 段通过，含 1080p 标题修复。 [考察总览和能力](unity6-market-player-profile.md)简英两档，含只读英雄池。1080p 战队要求标题需单独复验。 [队员总览战队要求和零胜场排名修正](unity6-player-claims.md)两项目简英双尺寸通过。 [市场行内考察](unity6-world-market.md)开窗与关窗 16 段已验。 [截止日专项](unity6-scout-letter.md)两类经理通过。 [球探信和市场](unity6-scout-letter.md)覆盖考察、合同及签约后的返回。 [撤牌原窗](unity6-endorsement-return.md)已核挂牌、撤牌和返回代言选人。 [12 月 30 日市场与挂牌回归](unity6-dec30-transfer.sha256)输入 `0312b2280537b06b`，双项目挂牌筛选、成交和重载通过，未覆盖稍后修改。 [对手与解约](unity6-rival-and-release.md)改名后的挂牌成交、离队、历史账单与回签边界已测。 [自由选手身价栏](unity6-free-agent-scout.md)恢复考察，实测派单、进度、禁重、停止与重载。 [全员市场](unity6-world-market.md)开局 2,400／1,920，窗内外可见和可签限制已分开。 [双项目转会与续约](unity6-dec29-renewal.sha256)补测通过，续约不再按缩放时间阻塞对话。 挂牌、未挂牌、自由市场、关注筛选、球探同联赛及跨赛区、资料往返、签约、续约、拒绝再谈、替补补强、工资与费用只结算一次。 |
| A13 | 部分 | 队内管理 | [团建满员查资料和换人](unity6-team-building.md)四组通过。 [考察满额](unity6-free-agent-scout.md)已验转派、取消和防止第四项。 [教练、分析师满员](unity6-staff-profiles.md)原弹窗已补。 [分析师赛区和任务折叠](unity6-staff-profiles.md)已恢复。 [职员合同还价](unity6-staff-profiles.md)三个菜单显示已试选项反馈。 [UI111 团建人选](unity6-ui-secondary-pages.md)可检查资料后回原草稿。 [推进时看主客队](unity6-club-links.md)回原进度。 集训邀请查队伍见[UI97–102](unity6-ui-restoration.md)。 主页下一场队名已过[简英点击和返回专项](unity6-club-links.md)。 [从集训和商谈查关系](unity6-club-communication.md)十二段。 [未签员工原卡编辑](unity6-staff-profiles.md)核过撤销和切换目标。 [冠军兴奋](unity6-league-competition.md)首发替补、观望缩时、不满阻断和读回。 [团建头像、改名和五人卡](unity6-manager-detail-actions.md)双项目八段。 [队伍与个人耐力提示](unity6-team-mood.md)两项目八段通过。[战术页情绪、士气与队内关系返回](unity6-manager-tactics.md)简英四段通过。 [十人长名与双诉求](unity6-team-building.md)含正常赛季生成、加薪及出场分别重谈、结算和读档。 [团建](unity6-team-building.md)十人、活动四段、重选与关系颜色、忙碌和跨页导航均复核，无干预双诉求另验。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [赛后点名](unity6-match-result-mail.md)资料切换、返回原位和个人理解区在两项目均有实机记录。 [赛果邮件](unity6-match-result-mail.md)按实际出场合并成长、士气与表情。 [签约前关系页](unity6-scout-desk.md)两项目核实了解门槛、候选人及队员切换、满员名单与心情栏。 [MOBA 跨季考察与退役](unity6-scout-desk.md)编辑器检查派单后和退役后两次读档。 [合同要求和实绩](unity6-team-mood.md)本队首发与替补悬停、两个月份和读档，原版与 Win64 简中、英文 720p、1080p。 [FPS 出场与加薪月度触发](unity6-team-mood.md)双项目 8 组，实战记录与受控成长、独立答复和延期读回通过。 [交流和商谈](unity6-club-communication.md)增补简英原版与 Win64 实屏。 [商谈](unity6-club-communication.md)五类资源结算、重读及改人后仍不能超额接受。 [集训结算和商谈](unity6-hero-understanding.md)恢复原英雄理解悬浮资料。 [关系图选手侧栏](unity6-team-building.md)跨 MOBA 与 FPS 双语双档核对选人和续约取消。 [十人关系图](unity6-team-building.md)实测补满、重开、滚轮与切人。 [首页观望](unity6-club-reference.md)只显示首个仍在观望的事件，避免误用其他期限。 [队员总览战队要求和零胜场排名修正](unity6-player-claims.md)两项目简英双尺寸通过。 [原版任务框、训练侧栏达标领取和确认](unity6-potential.md)简英两档通过。 [双诉求](unity6-team-mood.md)和[双突破](unity6-potential.md)覆盖受控同日样本。 [三类团建结果信](unity6-activity-letters.md)已核真实结算和确认读回。 [战队主页](unity6-team-mood.md)修复整屏遮暗与资料遮挡，双项目招募、日历返回核对编辑结果。 [双项目名单](unity6-team-mood.md)简英两档情绪、士气、关系跳转、教练与本队资料切换通过。 [战队资料](unity6-rival-and-release.md)联赛对手名册、关注、查看报价、编辑自由选手与名单返回通过。 [经理队员资料](unity6-player-editor.md)双项目训练和研发可改姓名、国籍、头像。十人替补换首发后重开通过。 [在职资料、分析师任务与招聘谈判](unity6-staff-profiles.md)补 16 组简英 Win64，覆盖拒绝、调整、接受和读档。 [人员中心和两类城市招聘](unity6-staff-roster.md)已核双项目双语两种尺寸。 [队员英雄池与教练侧栏](unity6-manager-roster.md)已过四种组合。 队内关系、情绪、分项再谈、团建、按要求补强、教练和职员合同、退休、分析师任务、交流商谈、3／5／7 天集训及选英雄。 |
| A14 | 局部通过 | 训练与设施 | [伤病对照](unity6-health-center.md)核对 200 项数值，已移除多扣的比赛能力。 [终局消耗](unity6-health-center.md)和[原档同步施工与在训](unity6-original-import.md)已验。 [FPS 研发换图、项目成员](unity6-fps-research-native.md)已验简英与到期待领。 [邮件多选](unity6-fps-research-native.md)已验容量及防重领。 [两项目训练比较和五项说明](unity6-training-native.md)已验。 [FPS 研发对比与替换](unity6-fps-research-native.md)、[MOBA 并列排名](unity6-moba-research-native.md)已验。 已核[同一伤病治疗一次](unity6-original-import.md)和恢复解锁。 [UI113 生涯研发悬停](unity6-career-research-pool.md)覆盖候选和目标。 [UI109、110](unity6-ui-secondary-pages.md)研发比较卡和悬停。 首页建设建议队名与建议卡分开点击，见 [UI104](unity6-club-links.md)。 [结业与计划复核](unity6-ui-secondary-pages.md)两项目八段。 [选教练显示资料](unity6-ui-secondary-pages.md)四次重开。 [不足时看报价、补足、施工](unity6-facility-rooms.md)。 [训练中的教练和学员](unity6-training-native.md)双项目二十段。 [201 设施完工信](unity6-facility-rooms.md)分项目保存和确认，覆盖两种语言与两档分辨率。 [全队训练报告](unity6-training-table.md)恢复五项能力、五人和十人滚动、逐人资料、查看明细与训练计划。 [研发满容量与放弃](unity6-research-mail.md)双项目三类弹窗及 MOBA 学习后装备简英双档已验。 [合作集训选目标](unity6-club-communication.md)补职业资料与切换实屏。 [熟练度变化](unity6-hero-understanding.md)两侧头像可查搭配，MOBA 和 FPS 同版 8 段。 [研发成果](unity6-hero-understanding.md)可查看星级基础效果、克制与材料英雄。 [十人名单](unity6-health-center.md)双项目各四组实测跨页查看、取消、只扣末位一笔与防重复付费，另复核两段双伤员。 [两位教练的指导效果](unity6-training-native.md)按是否选中区分当前人数和预估，确认及重读已验。 [训练报告、三人共用教练、原版停止弹窗与计划悬停](unity6-training-native.md)中英文双档实测，满潜力增加原因提示，名单三位置可查。 [满员集训选人及离队记录](unity6-club-communication.md)简英双尺寸通过。 [原版任务框、训练侧栏达标领取和确认](unity6-potential.md)简英两档通过。 [原版伤病信、发信人侧栏和调整训练](unity6-health-center.md)双项目简英两档过。 [原版研发完成信](unity6-research-mail.md)覆盖熟练度、容量不足、取消、确认替换、查看本人与回到原信。 专项训练、教练增益、伤病与治疗、研发、遗忘后领取、新手引导、建造与完工、月维护费、资金不足与恢复。 |
| A15 | 待复验 | 经营与邮件 | [原版开局到账、流水和原信](unity6-jan02-preview.md)普通版已验证。 [流水分收支](unity6-campaign-ledger.md)恢复原列表，已验同日两笔同额回单及返回。 [月薪来信与流水回单](unity6-title-payroll.md)已验。 [08:23](unity6-jan02-preview.md)已复验小窗拖动、赞助收款和领奖重启。 [UI162](unity6-sponsor-brands.md)读赞助星级和[UI163](unity6-league-competition.md)点邮件轨道翻页通过。 [UI159](unity6-league-competition.md)专项双向拖动通过，普通窗口拖动仍待验。 [07:45 实机](unity6-jan02-preview.md)重走联赛合同和赛季最佳，滚轮有效，小窗口滑块待增强。 [UI153](unity6-ui-secondary-pages.md)奖金回单查前三名和选手、流水四列及相邻两笔；[UI152](unity6-league-competition.md)联赛邮件原滚动条。  [UI151](unity6-sponsor-payments.md)代言期款点头像查人，历史换人按原合同定位。 [UI147](unity6-sponsor-payments.md)从产品期款重签或取消，回到同一条流水。 [UI145](unity6-sponsor-payments.md)代言人资料、同位重签和原主解约后查看旧回执，余额不变。 [05:04](unity6-jan02-preview.md)赞助签约 $50,000、重进 $350,000 未重复入账。 [03:31 版](unity6-jan02-preview.md)实签湖秀科技及重载只入账一次，复查相似的代言、宣传、工资等二级明细。 [UI134](unity6-sponsor-payments.md)恢复两处商业说明和两处赛前、赛程说明。 [普通版湖秀科技单笔及重开](unity6-sponsor-payments.md)和两季续约已验。 [赛前收款查账](unity6-club-links.md)遮挡、退回和一次入账均通过。 [UI132](unity6-monthly-finance.md)单列全部流水的控件和路径。 [流水直接切季](unity6-monthly-finance.md)覆盖归档奖金回到收支、切季、回到总览。 [23:44 普通包](unity6-jun24-candidate.md)简中实领晋级奖后重开，英文实领续季款并查春夏流水。 赛前、赛后信查球队见[UI97–102](unity6-ui-restoration.md)。 欢迎信、MOBA 本轮及赛季结果队名已过[简英点击和返回专项](unity6-club-links.md)。 [流水和六类回单](unity6-ui-secondary-pages.md)两项编辑器和 32 段 Win64。 [续约原信返回及防重扣](unity6-transfer-screens.md)。 [902 信回看原联赛](unity6-league-competition.md)含升降级边界。 [未入围世界赛](unity6-cup-mail-decider.md)可查分组、确认并重开。 [商谈收付选手资料](unity6-manager-detail-actions.md)覆盖商谈和集训共十一段。 [201 设施完工信](unity6-facility-rooms.md)分项目保存和确认，覆盖两种语言与两档分辨率。 [职员解锁信](unity6-staff-unlock.md)可看资料、进人员中心、取消和确认地区招聘。 [旧信资料](unity6-match-result-mail.md)已测自由、转队、退役与现役回信。 [404 训练报告](unity6-training-table.md)已核对原版与双语双尺寸，兼容缺阵容的旧信。 [冠军信和研发者头像](unity6-champion.md)已验，覆盖简英双尺寸。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [赛后点名](unity6-match-result-mail.md)资料切换、返回原位和个人理解区在两项目均有实机记录。 [赛果邮件](unity6-match-result-mail.md)恢复原版分区、滚动折叠、收支和领奖防重。 [结算音效](unity6-monthly-finance.md)工资与奖金同一笔，赞助按实际领取逐笔播放，回查不重复。 [晋级附加赛](unity6-fps-match-day.md)签约款和晋级奖分别实点，重复领与重开余额已核。 [原版伤病信、发信人侧栏和调整训练](unity6-health-center.md)双项目简英两档过。 [俱乐部三封原版信](unity6-club-letters.md)已验详情、暂缓、拒绝与逐人集训奖励。 [收款](unity6-sponsor-payments.md)与[财务回单](unity6-title-payroll.md)简英两档各 4 组、共 36 段，另验 Finance 和 LeagueSponsorBusiness。 [经营与代言](unity6-endorsement-return.md)核对 204 合并领取、同笔明细与重载。 [月账和季报](unity6-monthly-finance.md)、[公关推广](unity6-campaign-ledger.md)合计 28 段实测。 [暂停与继续](unity6-manager-calendar-advance.md)实测待办邮件关窗后仍需回复，处理完可继续。 [六份联赛报价](unity6-league-quotes.md)双语两尺寸完成滚轮、签约与回执定位。 [公关、投资与代言](unity6-business-actions.md)新增 16 组桌面验证、4 组补测和 Finance 专项。 [资金状况和回单](unity6-dec29-finance.md)工资覆盖六个边界、主页颜色、两项目实机查账。 财务首轮在旧样本的负数其他收入处失败，修正输入并增查 3 类双语记账，Finance 通过。 杯赛及联赛赞助、投资代言、公关、签约款、成绩奖金、回单、邮件开关和自动确认、跨日领取、账簿及语言切换防重入账。 |
| A16 | 关键操作通过 | 菜单和本地存档 | [原档确认层与滚动预览](unity6-manager-save-card.md)简英桌面通过。 [三模式默认接口存读档](unity6-standalone-validation.md)六次启动和关窗均正常。 [另存、备份、坏档返回及自动保存](unity6-manager-save-card.md)三项复验。 [标题未开放入口](unity6-title-settings.md)及设置切换四段。 [独立试玩目录](unity6-preview-profile.md)配置与普通包启动验证。 [手动保存进度](unity6-world-ending.md)覆盖快速保存、另存、覆盖与通关重试。 [存档内历史](unity6-match-archive.md)改名换徽后存读、旧样本只读复测。 [经理暂停、恢复与存档返回](unity6-manager-save-card.md)双项目简英双尺寸已过。 [外部文件变化](unity6-manager-save-card.md)后拦截过期选择并刷新，简英双项目两档 8 段通过。 [早期导入档重存](unity6-career-invitations.md)及到场位置跨进程通过。 [生涯设置](unity6-career-settings.md)读档、返回及退出取消通过。 [经理和选手加载](unity6-profile-load.md)13 段，手动读档、继续、重开、加载遮挡。 [选手生涯载入、覆盖和删除确认](unity6-story-save-prompts.md)简英两档，含占用保护和外部改档防误删。 [原版经理存档信息卡](unity6-manager-save-card.md)标题与局内，双项目简英两档通过。 [标题设置](unity6-title-settings.md)取消确认、语言货币和日期双向重启已过。 标题、经理和故事 Loading、自动存档、手动存档、覆盖、删除、旧单档、多槽、损坏恢复、设置确认／取消、日期和货币、语言重启保留。 |
| A17 | 部分 | 简英 | [L255](unity6-localization-review.md)修正训练室问候。 [L254](unity6-localization-review.md)更正伤病说明。 [L252、L253](unity6-localization-review.md)修正战棋增益对象、基础穿透与赵峰邀约。 [L251](unity6-localization-review.md)实赛录像的五项能力及悬停说明。 [L250](unity6-localization-review.md)同日赛程计数已验。 [旧档英文动态](unity6-career-social.md)沿用外出表 23 条，实屏覆盖正负变化。 [L249](unity6-localization-review.md)星级单复数与普通包双语提示。 [L248](unity6-localization-review.md)名次与场均、赛季评分。  [L246](unity6-localization-review.md)天梯继续或过夜、晨练属性。 [L241](unity6-localization-review.md)区分载入回合和核对整场录像。 [L239–240](unity6-localization-review.md)撤退失败、签约日期和训练赛量词。 [L238](unity6-localization-review.md)修正突破手换行和取消提示。 [L237](unity6-localization-review.md)修正零了解度和没有目标的区别。 [L234](unity6-localization-review.md)已核解锁条件和满员提示。 [L233](unity6-localization-review.md)说明三种搜寻倾向。 [L232 赞助时间](unity6-localization-review.md)核过两种分辨率。 L231 已核两种行动值。 [地图位置缩写](unity6-localization-review.md)已复核。 [冬季通知时限](unity6-localization-review.md)已对照。 [L221](unity6-localization-review.md)复核雷达说明和精神、压力数值。 [L219](unity6-localization-review.md)修正转会日期截断和禁选遮字。 [L218](unity6-localization-review.md)区分材料与领取对象。 L217 半强起说明见[UI97–102](unity6-ui-restoration.md)。 L216 当前战队日期已过[简英点击和返回专项](unity6-club-links.md)。 [L215](unity6-localization-review.md)合同约定、生效日和首发身份。 L214 到队信 Mail 和 Transfer。 L212–213 训练净变化和研发键名已记录。 L211 说明往届签表查队时的日期。 L210 补齐爆发效果的适用范围。 L207–209 关系说明、金额口径和凭证编号已记录。 L203–206 直播、模式名、状态及开场提示。 L201–202 英雄资料与语言校验。 L200 直播工作人员姓名、台词与底板，含英语误测修正。 L197–199 结局按钮、冠军之路英文标题和未入围提示。 L194–196 名单跟看、生涯复活读秒和战棋自动行动者资料。 L192–193 首场资料数值和 FPS 安拆包百分比。 L191 经理击杀提示及卡片文字。 L190 友谊赛位置与等级恢复。 L189 教练名与训练室赛程双语复验。 L188 复验 FPS 杯赛赞助快捷按钮。 [L186–187](unity6-localization-review.md)两项冠军通关和手动保存的简英文案及画面已核对。 [L185](unity6-localization-review.md)研发教学已验两种语言双向重启。 [L184](unity6-localization-review.md)统一单杀与团战术语，补全仅作标记的说明。 [L183](unity6-localization-review.md)禁选提示与指南已核。 [L182](unity6-localization-review.md)耐力、情绪和士气简英两档已核。 [L181](unity6-localization-review.md)区分 FPS 四个返回目标。 [L180](unity6-localization-review.md)全联赛与国籍原版对照，修订四处英文和三项简中。 [L179](unity6-localization-review.md)区分考察报告日期与活动剩余天数。 [L178](unity6-localization-review.md)区别潜力未知、暂无目标与可训练。 [L177](unity6-localization-review.md)退役时优先说明报价受限和派单风险。 [L176](unity6-localization-review.md)团建页签、操作和状态。 [L175](unity6-localization-review.md)修正英文晨练压力和英雄卡等级，双语各两档复验。 [六处导师的双语现场](unity6-city-activities.md)和 L174 门槛修订已归档。 [赛前球探和团建资料](unity6-mail-players.md)两项目双语、双尺寸复核，保留原信与待办。 [赛后点名](unity6-match-result-mail.md)资料切换、返回原位和个人理解区在两项目均有实机记录。 [赛果邮件](unity6-match-result-mail.md)修正英文短按钮和历史记录缺口提示。 [签约前关系页](unity6-scout-desk.md)两项目核实了解门槛、候选人及队员切换、满员名单与心情栏。 [L164](unity6-localization-review.md)交锋熟练度沿用禁选六档，独立显示局内等级。 [L163](unity6-localization-review.md)区分当前位置与装备动作，含长名和双侧详情。 [L162](unity6-localization-review.md)晨训行动力和购买后粉丝单复数。 [L161](unity6-localization-review.md)导师缺项与次晨训练收支简英双尺寸核对。 [L160](unity6-localization-review.md)区分合同金额、换人差额和胜后净额。 [L159](unity6-localization-review.md)修正初级用户工资加成空值和日程快捷键提示。 [L158](unity6-localization-review.md)修正原版英文缺正文和取消误放弃风险，复核三类容量提示与损失。 [L157](unity6-localization-review.md)联赛名称、积分、转会窗口和晋级保级规则双语双档已验。 [L156](unity6-localization-review.md)区分晋级与保级结果，联赛胜场与回合分分开。 [L155](unity6-localization-review.md)技巧满额与遗忘的序号、效果及不可退还提示。 [L154](unity6-localization-review.md)区分合同要求、实际出场、没有比赛和资料缺失。 [L153](unity6-localization-review.md)比赛历史修订原版内部语言键。 [L152](unity6-localization-review.md)出场承诺的真实比例和期限已核简英双尺寸。 [L151](unity6-localization-review.md)原版英文影院中英混杂，补齐问候、奖励与消耗说明。 [L150](unity6-localization-review.md)修正青年杯英文截断和同日赛制。 [L149](unity6-localization-review.md)记录原版天梯英文歧义与新版控制范围。 [L148 技巧说明](unity6-localization-review.md)恢复目标、距离和公式，修订防御译文，9 类攻击与 38 条效果复核。 [L147](unity6-localization-review.md)补回逐行缺额，修复改人名单长昵称截断。 [L146](unity6-localization-review.md)修正英文英雄理解卡残留中文、截断及简中说明字号。 [L145](unity6-localization-review.md)教练提示与操作按钮名称一致，修正代词及缩字。 [L144](unity6-localization-review.md)开场提示、姓名着色与分步点击实屏。 [L143](unity6-localization-review.md)明确放弃的是战术调整，避免二次取消歧义。 [L142](unity6-localization-review.md)区分空任务、无分析师和两类取消。 [L141](unity6-localization-review.md)单人 MVP 用 Starter，名单保留 Starters。 [L137](unity6-localization-review.md)原版 1 days 维持修订为 1 day。 [L135–L136](unity6-localization-review.md)修订能力作用、突破上限、停止费用、FPS 位置及进行中计划字段。 [L134 禁选确认](unity6-localization-review.md)双语两档通过。 [L133 考察潜力和位置](unity6-localization-review.md)两项目简英两档实测。 [L132 市场编辑与标题](unity6-localization-review.md)首轮简英实测。 [L131 考察未知值](unity6-localization-review.md)简英两档实测。 [L130 战队要求实际门槛](unity6-localization-review.md)简英两档实测。 [L129 突破任务动作与进度](unity6-localization-review.md)简英两档实测。 [L128 伤病邮件](unity6-localization-review.md)原版按键和正文修订。 [L127 经理存档变化和异常提示](unity6-localization-review.md)已实测重新选择。 [邀约手机](unity6-career-invitations.md)核对 97 条消息，见 L126。 [关系篇名和法穿数值](unity6-localization-review.md)补 L125。 [英雄池术语](unity6-localization-review.md)补 L124。 [生涯导航、餐食、动态日期](unity6-localization-review.md)补 L121–L123。 [L117](unity6-localization-review.md) 904 和 905 已领状态与明细入口已复核。 [L115–L116](unity6-localization-review.md) 代言长名、挂牌限制及原版键名。 [L114](unity6-localization-review.md) 对照选禁和逐局卡片长名。 [L111–L113](unity6-localization-review.md) 财政信、科目及宣传天数。 [L109–L110](unity6-localization-review.md)赛后姓名、问题、压力和转场日期。 [L107–L108](unity6-localization-review.md)两类加载提示和锁定章节简介。 [L105–L106](unity6-localization-review.md)宿舍对话和素质名简英修订。 [L103–L104](unity6-localization-review.md)采购提示与本队士气已补，语言索引同步。 [L102](unity6-localization-review.md)修订未解锁体力、解约后资料和旧账显示。 [招聘邮件提醒、金额可见性](unity6-staff-roster.md)已核。 功能新增文字和动态数据、变量、单复数、日期、缺字、截断、混语和回切。[L005 两组赞助品牌](unity6-sponsor-brands.md)已实屏对照，[L003 对线效果](unity6-localization-review.md)经原版 675 组收益和 20 组辅助验证。继续核长名、悬停和回切。 |
| A18 | 待验 | 最终包 | [16:16 版](unity6-jan02-preview.md)解压比对和一条故事路径通过，存在载入入口缺口。 [14:58 版](unity6-jan02-preview.md)原档转新槽、训练和施工重启、赞助明细和完工运营已验。 [14:12 版](unity6-jan02-preview.md)半决赛第二局进日历、查队员、返回与重启通过。 [13:14 版](unity6-jan02-preview.md)五行回单及重启已验。 [12:02 普通版](unity6-jan02-preview.md)标题和两类读档已验，另有同输入 FPS 决胜局。 [09:35](unity6-jan02-preview.md)修复战术页重叠，4 次桌面和 11 段专项已验。 [09:21](unity6-jan02-preview.md)手机与原档确认已修复，局间草稿重启通过。 [09:02](unity6-jan02-preview.md)7 次桌面、10 段专项，手机和读档弹窗待修。 [08:23](unity6-jan02-preview.md)清洁解压和 5 次桌面通过，仍待整包验收。 [08:06](unity6-jan02-preview.md)闭窗名单和已升级财务档复查，记录三项差异。 [07:45](unity6-jan02-preview.md)独立四次桌面验证，未打标签。 [07:01 与 07:22](unity6-jan02-preview.md)分别检查跨季到账、重启防重领和实际键鼠。  [06:41](unity6-jan02-preview.md)同输入 52 段和普通程序 3 次，代言、同档查合同与跨进程球探。  [06:04](unity6-jan02-preview.md)同源 40 段、普通包 7 次，含湖秀科技同笔和天梯隔日重开。 [05:31 同输入](unity6-jan02-preview.md)通过 32 段，826 张图。 [05:31 普通版](unity6-jan02-preview.md)实际签约、读回、筛选和暂停投掷物，默认 D3D11 退出 4 次。 [05:04 普通版](unity6-jan02-preview.md)3 次启动退出正常，实际换人读档、第 8 加时定位。 [04:37 普通程序](unity6-jan02-preview.md)两次默认 D3D11 启动、关窗、赞助与首发重开。旧 04:27 默认 D3D12 曾关窗异常。 [03:31 版](unity6-jan02-preview.md)同源 33 段及另 14 段财务复查，普通版实签、重开和报价返回。零音量，听感与签收未结。 [02:01 版](unity6-jan02-preview.md)同源 24 段，普通版 4 次启动和 50 张窗口图。未验听感。 [01:24 版](unity6-jan02-preview.md)18 段，普通包实测赞助、代言和宣传。 [01:06 版](unity6-jan02-preview.md)同源 22 段，普通包重启复现赛前切商务透底。 [00:32 版](unity6-jan02-preview.md)干净解压 150 项、同源 21 段，待最终桌面验收。 [23:44 版](unity6-jan01-preview.md)干净解压 150 项，41 段同输入测试，另验三模式跨进程读档和静音。 [23:28 版](unity6-jan01-preview.md)解压 150 件一致，同输入另建测试包 33 段通过。 [22:06](unity6-jan01-preview.md)解压 150 件和同输入 27 段，[六次桌面启动](unity6-jun24-candidate.md)重开、冠军回退及双图画面通过，听感和后续修正另验。 [21:06](unity6-jan01-preview.md)解压 150 件和同输入 27 段，B6 和 F2 另验。 [19:20](unity6-jan01-preview.md)解压 150 项和同源 27 段，普通版未复验。 [18:48 版](unity6-jan01-preview.md)核 150 项和同源 27 段，普通版未复验。 [16:26 普通包](unity6-jan01-preview.md)核 150 件，同源 27 段。普通版实测中断。 [15:22 普通版](unity6-jun24-candidate.md)完成六次启动，仍见观战图和定位问题。 [15:22 联测包](unity6-jan01-preview.md)同源 27 段，普通版桌面另计。 [14:50 联测包 27 段通过](unity6-jan01-preview.md)，后续专项另计。 [13:57 普通包](unity6-jan01-preview.md)同源 27 段，[直播专项](unity6-jun24-candidate.md)复现英文裁切，未放行。 [13:41 联测版](unity6-jan01-preview.md)150 件一致，27 段。后续修复需另包。 [12:43 桌面证据](unity6-jan01-desktop-1243.sha256)已归档，直播与棋盘待同包回测。 [12:43 普通包](unity6-jan01-preview.md)150 件解压一致，同源隔离联测 27 段。 [12:14 普通包](unity6-jan01-preview.md)150 件逐一解压通过，同源隔离版 27 段。 [11:16 普通包](unity6-jan01-preview.md)149 个文件解压逐项通过，同源隔离版 23 段，通关、手动保存与教学已计入。 [10:24 普通版](unity6-jan01-preview.md)解压核对 149 项，同源隔离主线 15 段及战棋四段通过。 [04:01 普通版](unity6-jan01-preview.md)解压 149 个文件逐一核对，隔离同源主线 15 段通过。 [1 月 1 日 01:24 体验版](unity6-jan01-preview.md)核 149 文件，同源隔离主线 15 段通过。 [23 点回归](unity6-dec31-regression.md)13 套完成，基于 22:50 源码。 [23:16 版](unity6-dec31-preview.md)普通包清单和隔离主线 15 段通过。 [22:50 版](unity6-dec31-preview.md)普通包清单和隔离主线 15 段通过。 [12 月 31 日 17:21 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 16:30 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 15:20 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 15:12 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 14:01 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 13:07 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 12:17 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 11:11 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 10:41 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 09:41 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离 15 段、611 次指针、79 图。 [12 月 31 日 08:45 版](unity6-dec31-preview.md)普通版 149 文件、ZIP 核对通过，同源隔离主线 15 段、79 图。 [12 月 31 日 08:03 版](unity6-dec31-preview.md)149 个文件及 ZIP 校验通过，同源隔离 15 段、79 图。 [12 月 31 日 07:22 版](unity6-dec31-preview.md)普通版 149 个文件已核，同源隔离 15 段、79 图通过。 [12 月 31 日 06:31 版](unity6-dec31-preview.md)普通版 149 个文件、同源隔离 15 段 79 图通过。 [12 月 31 日 05:59 版](unity6-dec31-preview.md)普通版 149 个文件、同源隔离 15 段通过。 [12 月 31 日 05:22 版](unity6-dec31-preview.md)普通版核过 149 文件，隔离同源 15 段通过。 [12 月 31 日 04:28 版](unity6-dec31-preview.md)普通版核对 149 文件，隔离同源 15 段通过。 [12 月 31 日 03:52 版](unity6-dec31-preview.md)普通 ZIP 解压核对 149 文件，同源隔离主线 15 段通过。 [12 月 31 日 03:00 版](unity6-dec31-preview.md)同源隔离 27 段已过，未做长档和人工视听总验。 [02:29 版](unity6-dec31-preview.md) 24dd03e 普通包 149 文件同 ZIP，同源 15 段主线与 4 段研发通过。 [12 月 31 日 00:27 普通包](unity6-dec31-preview.md)及 ZIP 核 149 文件。同源隔离主线和外出 23 段、另 4 段战棋。 [12 月 30 日 23 点集中回归](unity6-dec30-regression.md)对应 0a8d1ce，9 套首轮通过、4 套仅修订测试后通过。后续普通包及验收另计。 [22:54 普通包](unity6-dec30-preview.md)和 ZIP 149 项一致，同源隔离版 23 段、813 次指针、193 张图通过。 [15:29 版](unity6-dec30-preview.md)包含早期重存和邀约修复，同源 23 段及邀约 12 段通过。 [15:10 版](unity6-dec30-preview.md)包含战棋与外出图鉴，ZIP 149 个文件，隔离 27 段通过。 [14:41 版](unity6-dec30-preview.md)已含手机滚动和英雄池，ZIP 149 个文件，隔离 23 段。 [14:10 预览](unity6-dec30-preview.md)已验 149 个文件和 25 段，快速滚动修正待下版。 [13:18 普通包](unity6-dec30-preview.md)独立解压逐项核 149 个文件，同源隔离 25 段通过。 [11:54 普通包](unity6-dec30-preview.md)干净解压 149 文件，隔离 20 段和修订测试后主线 15 段分开计。 [10:35 普通包](unity6-dec30-preview.md)同源隔离版 70 段通过，常规 ZIP 干净解压核对 149 个文件。 [09:03 阶段包](unity6-dec30-preview.md)56 段同源隔离流程通过，普通 ZIP 已核 149 个文件。 用同一版源码构建 Windows x64，ZIP 干净解压、逐文件比对，独立档重启、历史档和录像、两种语言、两种分辨率、冠军路线与退回。按证据决定是否打试玩标签。 |

## 13 项集中回归

[1 月 1 日 23:00 集中回归](unity6-jan01-regression.md)于 23:41 完成，13 套中 11 套首轮通过。Manager 修助攻名单事件比较、Cups 修日历入口后分别复跑通过。三个输入已留摘要。

[12 月 31 日集中回归](unity6-dec31-regression.md)首轮通过 10 套，另 3 套修订测试后通过。1 月 1 日的改动和同包复验分开记录。

12 月 30 日 23:00 以当晚 22:54 阶段包为基准，首轮通过 9 套，另 4 套更新旧测试后通过。[当晚 18 次执行及输入差异](unity6-dec30-regression.md)。下表保留上一轮历史，之后的集成代码单列专项。
12 月 30 日 00:00 补测完成。13 项均有通过记录，分属首轮与三个修复输入，尚无修正后整版一次全过记录。[补测和剩余事项](unity6-dec29-assessment.md)。

2026-12-29 23:00 按 22:54 包的 4198 项输入 `dca3e55e8a60763c` 并行复验，首轮 10 项通过、3 项失败。修复版另列，首轮结果保留。[本轮日志和输入摘要](unity6-dec29-night.sha256)包括失败项及三项旧档补测、一次冠军路线失败，路径相对 `Program/ESCUnity6/Builds/Session-20261226`。[前次记录](../Program/ESCUnity6/Builds/Relay-20261220-230001/summary.md)。

| 专项 | 12 月 20 日 | 12 月 29 日首轮 | 核对点 |
| --- | --- | --- | --- |
| Cups | 失败 | 通过 | FPS 城市杯、MOBA 报名、同日赛、分图战报和赞助锁定。 |
| Presentation | 失败 | 通过 | FPS 赛前 Next 按钮真实命中、换人、采购、战报 |
| Trace | 失败 | 通过 | Mirage 同为 16 比 4，第 1245 步结束，12,450 行和 20 回合逐条一致。 |
| Manager | 失败 | 失败 | 首场友谊赛历史列表缺赛事类型。修正后另测 160 组通过。 |
| Finance | 失败 | 失败 | 测试将 OtherIncome 写成负数，导致账本拒绝。更正样本后补测通过。 |
| Career | 失败 | 通过 | 训练准备、读档、地图事件、战棋及返回训练。完整冠军路线单列。 |
| Transfers | 失败 | 失败 | 续约协商打开后等待回复按钮超时。[双项目复验](unity6-dec29-assessment.md)于次日 00:00 通过。 |
| Replay | 通过 | 通过 | 旧版与本版录像。Mirage 16 比 13，第 1681 步结束。 |
| Frontend | 通过 | 通过 | 标题建队、资料加载及回退 |
| Saves | 通过 | 通过 | 槽位与损坏处理，不能据此宣称原版档已转换 |
| Chess | 通过 | 通过 | 天赋专项，另核全流程战棋和中途重载 |
| Staff | 通过 | 通过 | 职员合同、生命周期和界面 |
| Spectator | 通过 | 通过 | MOBA 观战、战术、时间线和读档 |

## 界面逐项清单

1 月 2 日逐行统计 167 条，已验 167。每条只覆盖列明的入口、版本与证据。[二级页面复核](unity6-ui-secondary-pages.md)单列玩家反馈后重开的分支。原有截图仅能证明当时点过的状态，不能据此推算整游迁移率。状态定义见[界面还原记录](unity6-ui-restoration.md)。

| 编号 | 领域 | 状态 | 玩家入口 |
| --- | --- | --- | --- |
| UI01 | 经营 | 已验 | 主页经营角标或邮箱 → 杯赛赞助信 → 商业经营 → 原信 |
| UI02 | 经营 | 已验 | 杯赛报价 → 查看和签约 |
| UI03 | 经营 | 已验 | 商业经营 → 在签签约款、续季款明细、成绩奖金或联赛赞助 → 报价、在原信比较、收款、原信、按入账日查流水、返回原款，邮箱 → 赞助 → 领取 → 本合同明细 |
| UI04 | 人员 | 已验 | 转会 → 挂牌转会或未挂牌转会 → 联赛、国籍与地区筛选 → 资料与对比、派单或查报告 → 预选 → 核对合同与费用 → 成交或返回 |
| UI05 | 人员 | 已验 | 转会 → 自由市场 → 比较选手并带回排序或合同定位 → 联赛冠军奖 → 拒绝后调整条款 → 签约或续约 → 查看合同 → 调整阵容 → 比较 → 返回或确认，到期续约 → 处理诉求 → 再报价。球员列表或合同续约 → 解约 → 队友提醒 → 费用 → 返回或补签 |
| UI06 | 人员 | 已验 | 球探选人、挂牌、未挂牌或自由选手 → 资料与关系 → 派单、查报告 → 报价或返回 |
| UI07 | 人员 | 已验 | 俱乐部 → 交流 → 商谈或集训 → 详情与选英雄 → 返回 |
| UI08 | FPS / 经营 | 已验 | 日历 → 单场交锋、当日备战、战报 |
| UI09 | FPS / 经营 | 已验 | 报名信、世界赛新闻、日历或赛前 → 赛事详情 → 总览、赛程、战报、返回 |
| UI10 | 人员 | 已验 | 选手情绪或续约 → 队内关系 → 成员 → 分项再谈、按要求补强、团建或返回 |
| UI11 | FPS | 已验 | 训练及研发邮件 → 选手总览 → 地图或技巧申请 → 完成 → 领取或腾出容量 → 返回原信 |
| UI12 | MOBA | 已验 | 训练 → 英雄技巧和教练 → 申请 → 完成信 → 学习或替换 → 总览 → 本局装备 |
| UI13 | 人员 | 已验 | 专项训练 → 能力变化或选人和计划 → 选手资料 → 能力及英雄池 → 比较教练 → 选定或取消 → 开始训练 |
| UI14 | 经营 | 已验 | 选手状态 → 伤员资料 → 能力、英雄池 → 治疗或返回 |
| UI15 | MOBA | 已验 | 战报 → MVP → 逐局详细数据 → 姓名 → 当前资料、英雄池或球探关注 → 按出场看录像 → 返回、终场经济与伤害 → 下一局 |
| UI16 | 生涯 | 已验 | 餐厅 → 商店 → 背包 → 使用 → 选人 → 确认 → 结果 → 返回 |
| UI17 | 生涯 | 已验 | 自由活动 → 神秘人 → 训练计划、出售、背包 → 次日晨练排序 → 选人、资料、撤选 → 领取奖励。晚间天梯共用选人 |
| UI18 | 生涯 | 已验 | 日程或自由活动 → 社交 → 原地返回，外出和 NPC 对话 → 手机 → 继续 |
| UI19 | FPS | 已验 | 赛前 → 附加赛排名与赞助、总览查人、战术整卡查人、预览换位影响、调整首发、替补选位、胜场奖金预估、回看历史交锋 |
| UI20 | 经营 | 已验 | 资金 → 当前财务 → 工资或维护费账单 → 原信确认及返回。赛季财务 → 选择赛季 → 收支科目 → 流水 → 工资、维护费、投资与代言、合同或战队回单 |
| UI21 | 经营 | 已验 | 赞助总览或联赛页 → 公关推广 → 在投平台、投放记录 → 联赛签约、202 或支出回单再投 → 返回 |
| UI22 | 经营 | 已验 | 杯赛赞助或经营 → 投资代言 → 期款明细 → 204 → 查账或再次安排 → 返回本届赞助或期款，空位 → 代言人 → 合同续约或撤牌 → 资料 → 返回确认 |
| UI23 | FPS | 已验 | 回合战术 → 对比选用、自动选战术、按战术备货或自定义 → 上局采购 → 再次购买或转交 → 核对采购 → 从投掷记录补购或按开局补齐或从捡枪与交枪分配保留枪械或普通分配、换付款人，超预算护甲 → 改付并买甲 → 重置、库存滚动与返回战术 |
| UI24 | 经营 | 已验 | 设置 → 邮件及自动确认 |
| UI25 | 生涯 | 已验 | 比赛遭遇 → 点选手查英雄 → 对比 → 撤退、快速结算或进入战棋 |
| UI26 | 生涯 | 已验 | 晚间天梯目标 → 自动对局或比赛遭遇 → 快速结算或手操 → 战果 → 参战详情 → 返回比赛或查看积分、回查已领档位 |
| UI27 | 生涯 | 已验 | 战棋 → 右键棋子、塔行动条、预计目标或参战详情或当前行动者 → 英雄资料 → 选手资料、英雄池、比赛天赋、战斗效果、翻人、换队 → 选目标或继续 |
| UI28 | FPS | 已验 | 经理比赛日 → 杯赛 → 赞助与分图战报 |
| UI29 | MOBA | 已验 | 经理观战 → 统计筛选或经济曲线 → 重开继续查看 → 战术暂停 → 调整指令与分路 → 放弃确认 → 重开继续编辑或放弃 → 战报与录像 |
| UI30 | MOBA | 已验 | 局间战术 → 换人比较 → 替补 → 能力 → 英雄池更多 → 类别 → 英雄 → 返回 → 首发换人 → 战术详情 → 游戏另存为 → 选槽、重开 → 应用或放弃 → BP → 选手资料 → 英雄池技巧 → 设为首选 → 逐层返回 |
| UI31 | FPS | 已验 | 经理比赛 → 局间回看与沿用战术或赛后录像 → 点击金额查采购、悬停装备、定位、点击固定、查看技巧与翻页、回合记录 → 战术与采购、预览预设或选人查交火、击杀详情、C4 记录、投掷记录 → 携带与投掷、回看开局、首次落点或捡枪与交枪 → 回看 → 分配保留枪械、固定到实况或返回比赛或战报 |
| UI32 | MOBA | 已验 | 局间 BP → 详情 → 双方首发阵容 → 禁用槽、预选英雄、切位置对比双方 → 完成选禁后点选交换英雄 → 选手建议 → 查看全部技巧 → 悬停、筛选克制技巧 → 装备 → 返回 |
| UI33 | 经营 | 已验 | 邮箱 → 比赛 → 杯赛结算 → 上次参赛 → 返回原信 → 下一封 → 返回 |
| UI34 | 生涯 | 已验 | 禁选中切模式或回车自动完成 → 职责，手动 BP → 教练建议、全部英雄或禁选详情 → 双池预选、查资料、确认或返回，职责、天赋或战术 → BP → 蓝方本局技巧或全部技巧 → 英雄搭配 → 交换英雄 → 取消或选队友 → 返回，天赋 → 预览 → 换英雄并装备，完成后禁选详情 → 双方选手、英雄池、英雄资料 → 蓝方技巧 → 装备并返回，悬停英雄看资料 |
| UI35 | 生涯 | 已验 | 外出 → 状态查看本人、我的战队选卡、查看详情或查看对手 → 翻人、英雄池、比赛天赋 → 本队食品或返回原地点。外出 → 设置 → 载入、返回主界面、退出或系统设置。选手详情 → 英雄行 → 该选手的英雄池 → 英雄详情或本人技巧管理 |
| UI36 | FPS | 已验 | 赛后、邮件或交锋记录 → 分图战报 → 晋级奖金、个人花费、采购、回看开局、命中率、查人、交火或个人投掷 → 携带与投掷 → 返回 |
| UI37 | 生涯 | 已验 | 中午自由时间 → 选手宿舍 → 电脑 → 放松到晚上，或保存游戏 → 选槽、确认或取消 → 返回宿舍 |
| UI38 | MOBA / FPS | 已验 | 日历 → 积分榜 → 前后轮、战报或备战、赛程选轮、个人榜、关于 → 日历 |
| UI39 | 生涯 | 已验 | 外出 → 地点 → 所在区域 → 城市 → 跨区返回或点图进入餐厅、训练室 → 教练备战 → 原地点 |
| UI40 | MOBA | 已验 | 杯赛备战 → 赛事详情或赞助 → 局间战报 → 返回 → 战术与 BP |
| UI41 | 人员 / 经营 | 已验 | 当前财务或邮箱 → 财政 → 工资及冠军奖、维护费 → 确认、重开、流水回单 |
| UI42 | 生涯 | 已验 | 外出 → 全部英雄 → 职业、技巧克制或详情 → 翻页、搭配头像 → 逐层返回，切关系 → 天赋 → 适用英雄 → 效果、等级或金币加成，悬停英雄看资料 |
| UI43 | 经营 | 已验 | 经营、财务或赞助信 ↔ 战队赛季结果 → 领取联赛奖金、查流水、回原赞助款 |
| UI44 | 生涯 | 已验 | 外出 → 关系 → 人物、奖励 → 前往地点 → 交谈升级 → 回执重开、继续 |
| UI45 | MOBA | 已验 | 局间换人 → BP → 观战切手动交锋 → 看对位与固定选手 → 预选、重开、执行 → 固定分项效果、前后翻击与暂停重开 → 快速结束或回看交锋 → 交锋结果 → 固定头像或开场效果 → 重开或继续 → 战报录像 → 交锋回看 → 切换、翻击、返回或定位 |
| UI46 | FPS | 已验 | 赛前 → 选图 → 悬停星级、点我方首发 → 预览、确认或取消 → 继续禁选、战术对比 → 刀局选边 → 战术对比预选或返回 → 首局设置 |
| UI47 | 生涯 | 已验 | 晚间教练或天梯已领 → 研发 → 筛职业、右键英雄、翻页及返回 → 等级、悬停类型及灰色效果、换类型、预览、研发、确认 |
| UI48 | 人员 | 已验 | 经理主页队徽 → 本队和联赛对手 → 成员、教练、赛程、编辑 |
| UI49 | 开档 | 已验 | 经理档继续 → 加载画面 → 主页，标题 → 选手生涯 → 章节 → 继续 |
| UI50 | 生涯 | 已验 | 正式赛剧情 → 选项对话 → 压力变化 → 日历 |
| UI51 | 经营 | 已验 | 经理首页 → 建议 → 分析师、训练、研究及建设 |
| UI52 | 经营 | 已验 | 经理首页 → 训练室队员 → 基地及训练室升级 → 读档 |
| UI53 | 人员 | 已验 | 经理首页 → 突破对话 → 接受 → 建议 → 选手资料 → 未来潜力 → 达标 → 完成任务 → 确认 |
| UI54 | 经营 | 已验 | 建设建议或工具按钮 → 基地 → 房间详情 → 报价、取消或确认 → 施工 → 康复中心 |
| UI55 | 经营 | 已验 | 主页 → 赞助信 → 商业经营 → 后退、前进、关闭和换页 |
| UI56 | 经营 | 已验 | 赛季邮件 → 退役表 → 位置、风格、国旗和排序 |
| UI57 | 生涯 | 已验 | 自由活动 → 来信 → 查看消息 → 应邀 → 到场交谈 |
| UI58 | 生涯 | 已验 | 自由活动 → 训练室、网吧等 → 领取方案 → 晨训 |
| UI59 | 生涯 | 已验 | 城市赛场 → 报名和查榜、深夜酒吧 → 酒保 |
| UI60 | 生涯 | 已验 | 宿舍 → 床铺、电脑 → 论坛、放松和保存 |
| UI61 | 生涯 | 已验 | 美食街 → 餐厅点餐、购物广场 → 读书会 |
| UI62 | 生涯 | 已验 | 首场训练赛 → 地图、战报 → 统计与经济 → 战术暂停 → 换分路、继续编辑、确定或放弃 |
| UI63 | 生涯 | 已验 | 邀请、接听、答应或拒绝 → 首夜 → 训练室地图 → 登记战队 |
| UI64 | 生涯 | 已验 | 4 月 9 日建队 → 自由时间 → 训练对手 → 阵容换人 → BP 设置 → 禁用与选用六槽 → 保存并读回 |
| UI65 | MOBA / FPS | 已验 | 经理日历 → 历史 → 年份、赛事、仅有录像 → 选择、翻页 → 赛果或录像 → 返回 |
| UI66 | 标题 | 已验 | 标题 → 设置 → 游戏、视频、声音 → 预览语言 → 取消或保存 → 重启 |
| UI67 | 人员 | 已验 | 人员中心 → 秘书入口 → 职员改名与换头像 → 取消、应用、重读 → 城市招聘教练和分析师 → 费用确认、委托倒计时 |
| UI68 | 人员 | 已验 | 人员中心 → 在任教练和分析师资料 → 续约条件、解雇 → 搜寻与多项考察、撤回 → 岗位空缺后编辑 |
| UI69 | 人员 | 已验 | 招聘结果信 → 头像资料或谈判 → 拒绝、改价、签约 → 读档与结束招聘 |
| UI70 | 人员 | 已验 | 经理训练 → 选手资料 → 编辑 → 取消或切换队员 → 确认、返回与读档 |
| UI71 | 开档 | 已验 | 经理读档、暂停另存为和读档 → 选择或切换 → 俱乐部、联赛、资金、日期 → 取消或载入 |
| UI72 | 生涯 | 已验 | 选手生涯读档或电脑存档 → 已有档 → 删除提示 → 取消、冲突或确认 → 空列表与返回 |
| UI73 | 人员 | 已验 | 自由市场 → 身价栏考察 → 选择分析师 → 派单或返回 → 资料查进度 → 保留或停止 |
| UI74 | 比赛 | 已验 | 经理完成 MOBA 禁选或 FPS 锁图 → 载入比赛 → 双方首发、提示与进度 → 实况或刀局 |
| UI75 | 经营 | 已验 | 经理继续 → 日期条与近期友谊赛 → 暂停结算当日 → 必回邮件或主页 → 恢复到赛前 |
| UI76 | 人员 | 已验 | 伤病信 → 选手总览 → 战队要求 → 折叠或展开 → 能力 → 返回 |
| UI77 | 经营 | 已验 | 赛后邮件 → 分局战报 → 成长、士气、粉丝、信用币与收支 → 确认结算 |
| UI78 | 经营 | 已验 | 赛前分析 → 五名预测首发 → 关系、身份、派考察 → 回信确认 |
| UI79 | 经营 | 已验 | 团建结果信 → 发起人、参加者 → 返回确认并读档 |
| UI80 | 经营 | 已验 | 冠军信 → 选择首发 → 选手资料 → 奖励或放弃 → 已结算重开 |
| UI81 | 经营 | 已验 | MOBA 与 FPS 研发完成信 → 领取前后查看实际研发者 → 返回信件 |
| UI82 | 经营 | 已验 | 全队训练报告 → 五项能力、逐人资料与结训明细 → 确认或训练计划 |
| UI83 | 人员 | 已验 | 解锁信 → 现任职员或新席位 → 地区招聘 → 取消或确认费用 → 回信 |
| UI84 | 经营 | 已验 | 建设信 → 逐项查看等级、设施效果与媒体悬停 → 确认 → 建设管理 |
| UI85 | 生涯 | 已验 | 早期训练结算 → 点教练和开发技巧 → 选英雄、等级、类型、效果 → 预览返回 |
| UI86 | 经营 | 已验 | 世界总决赛冠军 → 继续经营或存档并回标题 → 重读领奖 |
| UI87 | 经营 | 已验 | 暂停快速保存 → 另存和确认覆盖 → 保存反馈 |
| UI88 | 经营 | 已验 | 中国青年电子竞技大赛首日 → 片头 → 禁选或选图 → 暂停并读回 |
| UI89 | 经营 | 已验 | 首页奖杯 → 冠军之路 → 按级别筛选 → 查看赛事详情 → 返回 |
| UI90 | 人员 | 已验 | 转会签入 → 新选手加入 → 编辑和取消 → 收起、重开并查本人合同 |
| UI91 | 人员 | 已验 | 在队资料 → 查看现合同或已续签的新合同 → 合同管理 → 返回 |
| UI92 | 经营 | 已验 | 联赛即时排名、赛季信和杯赛对阵 → 点队名 → 看选手 → 回榜单 |
| UI93 | 经营 | 已验 | 月历或主页下一场 → 对手 → 返回原月或原选手 |
| UI94 | 人员 | 已验 | 在队职工资料或历史转会两侧 → 看所属队伍 → 回到原记录 |
| UI95 | 经营 | 已验 | 赛前双方和历史比赛 → 名字查阵容、比分看战报 → 返回 |
| UI96 | 经营 | 已验 | 欢迎信、MOBA 本轮排名、战队赛季结果 → 队名 → 返回原信 |
| UI97 | 人员 | 已验 | 自由市场在职分析师姓名 → 资料 → 任务 → 关闭 → 搜寻与空位招聘 |
| UI98 | 生涯 | 已验 | 禁选、优先选用或天梯 → 移入英雄 → 详情、移除与重新选择 |
| UI99 | 经营 | 已验 | 赛前分析信右侧对手、分局战报双方 → 看球队与成员 → 返回待确认的原信 |
| UI100 | FPS | 已验 | 战术页六种经济指令 → 悬停说明 → 预约、撤回及配装 |
| UI101 | 人员 | 已验 | 集训邀请 → 正文发起方 → 阵容与成员 → 回到邀请 |
| UI102 | 人员 | 已验 | 转会合同 → 左上卖方队名或资料侧栏 → 队伍 → 返回原报价 |
| UI103 | 经营 | 已验 | 世界赛公告 → 前三名队名 → 对应战队及选手 → 保留原信与已领奖金 |
| UI104 | 经营 | 已验 | 经理首页 → 建设建议中的队名 → 本队 → 返回再点建议卡片 |
| UI105 | 比赛 | 已验 | 经理 MOBA 实战 → 悬停双方出场英雄 → 查看资料 |
| UI106 | 经营 | 已验 | 日历推进 → 主客队 → 队伍资料 → 返回继续 |
| UI107 | 经营 | 已验 | 搜寻或考察 → 分析师卡片 → 本人资料 → 派单 |
| UI108 | 生涯 | 已验 | 生涯队员、可侦察对手 → 悬停技巧 → 效果 |
| UI109 | MOBA | 已验 | 技巧研发 → 项目比较 → 切英雄预览 → 悬停已学卡 → 返回原成果 |
| UI110 | FPS | 已验 | 选手研发 → 比较地图需求与原成果 → 翻阅、放弃或返回领取 |
| UI111 | 经营 | 已验 | 团建 → 组织者或参加者卡片 → 选手资料、关系或编辑 → 原草稿 |
| UI112 | FPS | 已验 | 实况或回看 → X2–4 交火、投掷和 C4 → 切速或跳转 |
| UI113 | 生涯 | 已验 | 研发 → 列表和已选格悬停 → 详情、换职业或清空 |
| UI114 | 生涯 | 已验 | 战棋 → 头像与地格重合 → 查看或选格 → 前排出手 |
| UI115 | 人员 | 已验 | 对手考察 → 在任分析师或考察对象 → 合同、任务或本人资料 → 返回 |
| UI116 | MOBA | 已验 | 赛前双方首发 → 查本人、英雄池、侦察或更换 → 返回原对阵 |
| UI117 | 经营 | 已验 | 总览或赛程 → 名次奖励 → 对照赛事、名次和积分 → 返回 |
| UI118 | FPS | 已验 | 禁选 → 五图名称、强度和按钮 → 选图或禁用 |
| UI119 | 生涯 | 已验 | 队员英雄池 → 指向候选英雄 → 右键资料、换职业或排序 |
| UI120 | 人员 | 已验 | 转会历史 → 已售选手 → 现队资料与能力 → 关闭和切换市场 |
| UI121 | 经营 | 已验 | 日历 → 世界赛 → 组别、名次和对阵 → 战队和选手 → 原组别 |
| UI122 | 生涯 | 已验 | 午间或晚间 → 状态 → 五项属性与本级可用进度 |
| UI123 | 人员 | 已验 | 自由市场 → 关系预测 → 本队队员能力 → 英雄池更多 → 返回、切人 |
| UI124 | 生涯 | 已验 | 战棋 → 选择挨在一起的前排和后排 → 转镜头查看提示 → 出手 |
| UI125 | 生涯 | 已验 | 本队或赛前对手 → 队员能力 → 雷达、精神和压力说明 → 切人 |
| UI126 | FPS | 已验 | 回合记录 → 当局 MVP → 个人交火 → 返回原页和回放 |
| UI127 | MOBA / FPS | 已验 | 积分榜 → 前五及助攻榜 → 选手 → 现队资料与返回 |
| UI128 | MOBA | 已验 | 训练 → 技巧研发 → 悬停总榜或位置柱 → 查看名次、固定与关闭 |
| UI129 | MOBA | 已验 | 赛前概况 → 交手记录 → 只读战报 → 返回及杯赛赞助 |
| UI130 | 人员 | 已验 | 冬窗到信 → 确认 → 重读 → 转会中心 → 下期再读旧信 |
| UI131 | 生涯 | 已验 | 4 月 11 日晨训 → 三项对白 → 本人或队友获得经验 → 确认后读回 |
| UI132 | 经营 | 已验 | 全部流水 → 奖金回单 → 回到账簿切季 → 同季总览 |
| UI133 | 经营 | 已验 | 冠军之路 → 赛事详情 → 未抽签轮次、对阵、返回 |
| UI134 | 经营 | 已验 | 商业 → 杯赛和联赛吸引力，赛前 → 赞助问号 → 合同 → 返回，签表 → 赛制说明 |
| UI135 | 生涯 | 已验 | 4 月 10 日晨训结束 → 午间赵峰 → 宿舍小睡 → 晚间赵峰 → 天梯目标 |
| UI136 | 人员 | 已验 | 挂牌和未挂牌 → 比较后回报价 → 预选 → 核对 → 返回或成交，球探报告直达报价 |
| UI137 | 生涯 | 已验 | 4 月 10 日晚赵峰 → 选训练赛 → 确认结果 → 疲劳旁白 → 4 月 11 日 |
| UI138 | 人员 | 已验 | 自由市场签约 → 安排首发 → 选人比较 → 取消或换人 |
| UI139 | 人员 | 已验 | 自由市场 → 选手资料 → 阵容与合同 → 修改月薪 → 预选首发 → 改回替补 |
| UI140 | FPS | 已验 | 局间选半场 → 回看第 16 局 → 查看双方与加载进度 → 取消后保留当前回合和固定选手 → 重试成功 |
| UI141 | 人员 | 已验 | 合同续约 → 调整当前阵容 → 满员确认末位替补 → 比较返回，挂牌转会 → 预选首发 → 改回替补 |
| UI142 | 人员 | 已验 | 高级筛选 → 编辑年龄 → 无效条件保留勾选 → 停用 → 加条件、换序、删除和取消 |
| UI143 | 人员 | 已验 | 训练 → 在队选手资料 → 悬停现合同 → 切人更新八项 → 移开收起 |
| UI144 | 人员 | 已验 | 自由市场 → 位置提示与资料 → 筛选排序 → 查看对手 → 返回保留筛选和选中项 |
| UI145 | 经营 | 已验 | 代言方案或产品投资报告 → 点原代言人 → 现役资料或离队只读资料 → 回到同一笔期款 |
| UI146 | 人员 | 已验 | 自由市场 → 查看对手 → 联赛末队 → 点队徽 → 球队资料与队员 → 返回保留考察目标 |
| UI147 | 经营 | 已验 | 赛季财务 → 投资与代言 → 已到账回单 → 指定一项再次安排，取消或换人确认后回原回单 |
| UI148 | 生涯 | 已验 | 晚间天梯战果 → 结算扣除与压力 → 再来一局或结束今天 → 次日晨间剧情 |
| UI149 | 生涯 | 已验 | 晨间选择导师或商店计划 → 核对支出 → 确认社会属性变化 → 升级与后续训练 |
| UI150 | MOBA | 已验 | 杯赛直播或终场 → 经济 → 移到领先点读双方差额及同分钟事件，滚轮收起 |
| UI151 | 经营 | 已验 | 投资与代言 → 期款明细 → 点头像或昵称 → 在队资料或离队只读资料 → 回到同一笔 |
| UI152 | 经营 | 已验 | 赛季总结 → 晋降级队名、赛季之星或最佳五人 → 资料 → 原信 |
| UI153 | 经营 | 已验 | 赛季流水 → 已过期的战队回单 → 前三名队名 → 队员 → 原回单 |
| UI154 | 生涯 | 已验 | 自由活动 → 状态 → 队伍 → 英雄 → 返回队伍 → 选人及资料 |
| UI155 | 人员 | 已验 | 战队 → 本队选手资料 → 联赛 → 当季四页 → 原人 |
| UI156 | 人员 | 已验 | 升级后战队页 → 历史战绩 → 逐场还原当时所属联赛和图标 |
| UI157 | 人员 | 已验 | 总结邮件和活动来信 → 选手 → 所在联赛 → 原人 |
| UI158 | 生涯 | 已验 | 初始队伍 → 选手详情和食物预览 → 真实状态上限 |
| UI159 | 经营 | 已验 | 联赛邮件 → 滑块两侧拖到报告 → 返回页首 |
| UI160 | 人员 | 已验 | 闭窗名单 → 对手 → 跨级与外国联赛 → 返回原人 |
| UI161 | 人员 | 已验 | 春季已赛 → 对手资料 → 跨级和海外积分、比分及个人榜 → 返回 |
| UI162 | 经营 | 已验 | 赞助吸引力、候选与合同 → 悬停星条 → 点星条选候选 |
| UI163 | 经营 | 已验 | 联赛邮件 → 点滑块前后轨道 → 读完并回顶 |
| UI164 | 人员 | 已验 | 转会条件、选手能力互切 → 点联赛框收起 → 再点展开、保留草稿 |
| UI165 | 人员 | 已验 | 跨级和海外积分榜 → 队名 → 当天队员 → 原联赛和选手 |
| UI166 | 人员 | 已验 | 转会条件和能力列表 → 选项间移动 → 移出列表 → 保留筛选条件 |
| UI167 | 生涯 | 已验 | 4 月 10 日晨训 → 黑场 → 结算行动值 → 午间教练 |

## 简英逐项清单

每项均需在两种语言下复测，已有局部断言见[简英报告](unity6-localization-review.md)。新增文字按实际功能归档，保留旧文字、修改依据与未核实事项。

| 编号 | 复核范围 |
| --- | --- |
| L001 | 自由签约与续约的单赛季合同 |
| L002 | 签约费用、续约提醒与实际阵容 |
| L003 | MOBA 局间阵容、局数、续赛、胜场奖金、士气与逐局战报 |
| L004 | 生涯战棋交战前对比、视角、选招、塔区、清场、参战详情、英雄与选手资料、英雄池、比赛天赋、金币加成、战斗效果、撤退与战果 |
| L005 | 杯赛赞助报价、次数与领奖 |
| L006 | FPS 观战技巧、回合安排、采购、撤回、分图备战、成长、换人与胜场奖金 |
| L007 | 球探搜寻、自由签约与挂牌选手往返 |
| L008 | 联赛赞助签约、续季与查账 |
| L009 | 设施报价、完工与每月维护费 |
| L010 | 投资代言、期款与合并入账 |
| L011 | 专项训练、近期结果与结业信 |
| L012 | 公关投放报价、好感变化、原信与账目 |
| L013 | 生涯手动禁选、交换英雄、赛前天赋、熟练度与英雄理解 |
| L014 | 杯赛选报、奖励与回执 |
| L015 | 生涯餐厅和训练计划商店、背包使用、选人和晨练结算 |
| L016 | 生涯社交手机与外出动态 |
| L017 | 赛季收支、比赛净额与回单返回 |
| L018 | 生涯外出地图、状态、本队、对手、全部英雄和人物关系 |
| L019 | 生涯宿舍电脑保存、返回与放松 |
| L020 | 联赛轮次、胜率与系列赛入口 |
| L021 | 交流、商谈改选接收人、集训目标、队内关系图与团建卡片 |
| L022 | 分析师双栏任务、关注与留在报价页、原版故事档导入及不兼容说明 |
| L023 | 球队主页、联赛排名表头、编辑确认和取消、职员合同队徽、邮件选项与城市名称 |
| L024 | 地区原值与翻译、跨国籍修改及筛选 |
| L025 | 日历友谊赛赛制与时间行 |
| L026 | 杯赛与联赛的续约资格、教练和国籍要求 |
| L027 | 原版经理档的联赛名称 |
| L028 | 原版经理档接续和历史战绩 |
| L029 | 杯赛报名、秘书通知和官方开闭幕信件 |
| L030 | FPS 赛前及系列赛换人的体力和士气 |
| L031 | 商务标题与英文截字 |
| L032 | 邮件自动确认标题截断 |
| L033 | 选手详情及潜力挑战 |
| L034 | 基地与房间 |
| L035 | 经理训练与克制说明 |
| L036 | 经理 MOBA 技巧研发 |
| L037 | FPS 地图与技巧研发 |
| L038 | 天梯撤退和午间对白 |
| L039 | 选手外出及状态 |
| L040 | 经理旧档与 FPS 战报 |
| L041 | FPS 退役表与位置 |
| L042 | 比赛日与经理杯赛结算 |
| L043 | 第一章手机消息 |
| L044 | 导师与训练方案 |
| L045 | 票选与酒保 |
| L046 | 赵峰的 100 道判断题 |
| L047 | 宿舍电脑与人物姓名条 |
| L048 | 餐厅和书店 |
| L049 | 转会名单范围和身价单位 |
| L050 | 自由选手意向与考察信息 |
| L051 | 战棋反馈和无法进入遭遇 |
| L052 | 续约要求与首发约定 |
| L053 | 考察与合同地区 |
| L054 | 交流与合作集训 |
| L055 | 队内情绪与薪资再谈 |
| L056 | 赛事阶段、成绩与资格 |
| L057 | 赛前裁字与世界赛资格 |
| L058 | MOBA 观战位置和交锋切换 |
| L059 | MOBA 战报中的昵称、国名和表头 |
| L060 | 生涯商店的提示与效果 |
| L061 | 区分商品、计划和扣费 |
| L062 | 选手状态名单 |
| L063 | 联赛积分规则和个人榜 |
| L064 | 生涯备战与遭遇 |
| L065 | 生涯社交手机 |
| L066 | 生涯战术暂停与分路 |
| L067 | FPS 赛前准备与选手资料 |
| L068 | 英雄理解、研发与遗忘 |
| L069 | 生涯时段和队员资料 |
| L070 | 选手生涯的入口说明 |
| L071 | 邀请分支与首夜减压 |
| L072 | 队员资料、标题与经营窗口 |
| L073 | 首次训练赛、战棋操作 |
| L074 | 禁选后的分路标签 |
| L075 | 历史赛果和回放 |
| L076 | FPS 下一回合预约 |
| L077 | 日历交锋 |
| L078 | 历史比赛类型及账本切换语言 |
| L079 | 天梯标题绘制、返回键和奖励提示 |
| L080 | 资金状况、工资月数与维护费口径 |
| L081 | 设置语言预览、放弃确认与后台运行 |
| L082 | 转会市场的范围与交互 |
| L083 | 商务页的单位、项目名和余额 |
| L084 | 招聘结果邮件和扣款 |
| L085 | 职员续约和谈判 |
| L086 | 招聘邮件、回复和签约结果 |
| L087 | 研发报告正文和实际材料 |
| L088 | 周日和更早邮件的范围 |
| L089 | 通用技巧、容量读数与过场 |
| L090 | 战棋属性与技能说明 |
| L091 | 首战教学 |
| L092 | 基础伤害与未装备天赋 |
| L093 | FPS 战术和交枪日志 |
| L094 | 联赛赞助好感加成 |
| L095 | 队员编辑 |
| L096 | 存档地区与联赛名 |
| L097 | 生涯删除确认 |
| L098 | 自由选手考察入口 |
| L099 | 经理比赛载入提示 |
| L100 | 经理日期条 |
| L101 | 经理禁选定位和技巧 |
| L102 | 对手体力与离队后姓名 |
| L103 | FPS 商店与代购 |
| L104 | 本队情绪和士气 |
| L105 | 宿舍电脑选项 |
| L106 | 素质增长和压力 |
| L107 | 两类加载提示 |
| L108 | 锁定的章节卡 |
| L109 | 赛后对白、人物与俱乐部名 |
| L110 | 采访问题、压力上限与日历 |
| L111 | 财政邮件按钮 |
| L112 | 季报科目与空行 |
| L113 | 公关周期及币种 |
| L114 | 经理选禁和战报里的长名 |
| L115 | 代言人昵称与挂牌限制 |
| L116 | 挂牌价格和撤牌确认 |
| L117 | 赞助信领取状态与入口 |
| L118 | 球探信的了解程度和合同状态 |
| L119 | 集训邀请、商谈与逐人奖励 |
| L120 | 团建结果和情绪调解 |
| L121 | 生涯设置 |
| L122 | 餐厅商品和使用回执 |
| L123 | 手机动态和日期 |
| L124 | 选手英雄池和技巧管理 |
| L125 | 关系篇名与英雄属性 |
| L126 | 生涯邀约手机与到场地点 |
| L127 | 经理存档变化及读写错误 |
| L128 | 伤病邮件和调整训练 |
| L129 | 突破任务与领取 |
| L130 | 战队要求和实际达标条件 |
| L131 | 考察资料中未知的能力 |
| L132 | 战队要求标题和市场编辑入口 |
| L133 | 考察潜力与位置 |
| L134 | 禁选确认和生涯次日 |
| L135 | 训练报告、共享教练与潜力上限 |
| L136 | 训练中的位置与计划 |
| L137 | 建议卡剩余时间与事件提示 |
| L138 | 生涯共用底栏的返回按钮 |
| L139 | 康复条件和建设目标 |
| L140 | FPS 采购同前缀长昵称 |
| L141 | FPS 战报的首发身份 |
| L142 | 搜寻与考察的任务状态 |
| L143 | 生涯战术暂停的放弃提示 |
| L144 | 生涯开场短信与对白 |
| L145 | 首次训练赛赛前教学 |
| L146 | 商谈与研发邮件的英雄理解 |
| L147 | 商谈资源不足 |
| L148 | 生涯研发的目标、范围与效果 |
| L149 | 天梯对白和指挥方式 |
| L150 | 杯赛日期格和同日多场 |
| L151 | 影院和健身馆导师 |
| L152 | 出场承诺的期限与目标 |
| L153 | 比赛历史 |
| L154 | 出场率与轮换 |
| L155 | 技巧容量与确认遗忘 |
| L156 | 区分参赛资格、赛后结果和回合分 |
| L157 | 联赛赛制和转会时间 |
| L158 | 研发成果与容量不足 |
| L159 | 生涯日程与初级用户工资加成 |
| L160 | 下一图换人费用 |
| L161 | 生涯导师拒绝与领取 |
| L162 | 购买后余额与晨训条件 |
| L163 | 生涯禁选已装备项 |
| L164 | 交锋英雄熟练度 |
| L165 | 签约前关系与心情 |
| L166 | 赛果邮件 |
| L167 | 个人理解和历史记录 |
| L168 | 赛前分析和对手资料 |
| L169 | 夺冠奖励的单位和确认结果 |
| L170 | 训练报告的两种变化 |
| L171 | 职员解锁信的岗位和费用 |
| L172 | 完工信的等级和维护费 |
| L173 | 训练商人商品名与单位 |
| L174 | 导师重访与书店技巧格 |
| L175 | 英雄熟练度和训练门槛 |
| L176 | 团建选人与标题 |
| L177 | 考察中退役 |
| L178 | 选手潜力和考察资料 |
| L179 | 考察历史 |
| L180 | 转会筛选的联赛和国籍 |
| L181 | FPS 录像返回目标 |
| L182 | 查看耐力、情绪和士气 |
| L183 | 经理禁选提示和克制指南 |
| L184 | 战棋转移标记和出招提示 |
| L185 | 技巧研发教学 |
| L186 | 世界冠军通关页 |
| L187 | 管理生涯保存提示 |
| L188 | FPS 杯赛赞助快捷按钮 |
| L189 | 旧教学训练室教练名、返回和赛事 |
| L190 | 友谊赛对手位置和等级 |
| L191 | MOBA 击杀提示与团建头像姓名 |
| L192 | 首场双方选手的精神与压力上限 |
| L193 | 安拆包百分比在英文小窗口为空 |
| L194 | FPS 跟看与固定 |
| L195 | 生涯左右复活数字 |
| L196 | 自动行动时的当前角色和血量 |
| L197 | 结局页由操作决定按钮名 |
| L198 | 冠军之路英文标题截断 |
| L199 | 未入围和未选中分开表达 |
| L200 | 直播开场及收场的台词误用姓名 |
| L201 | 禁选与实战中的英雄评语 |
| L202 | 实拍语言与运行参数保持一致 |
| L203 | 英文直播推荐等级不再截断 |
| L204 | 选手注册和经理模式 |
| L205 | 状态页对手及工资加成的归属 |
| L206 | 战棋开局强弱 |
| L207 | 关系天赋数值说明 |
| L208 | 续约期间的金额口径 |
| L209 | 六月的报名表物品编号 |
| L210 | 爆发效果与战棋倍率 |
| L211 | 杯赛签表中的球队日期 |
| L212 | 训练结果与净变化 |
| L213 | 原版研发页的未翻译键名 |
| L214 | 到队、离队和退役来信 |
| L215 | 查阅已签条款 |
| L216 | 历史比赛与当前阵容 |
| L217 | 经济局和半强起 |
| L218 | FPS 研发材料和领取对象 |
| L219 | 交易日期与候选地图名 |
| L220 | 生涯状态的五项属性 |
| L221 | 队员雷达和精神、压力说明 |
| L222 | 禁选中查看已锁定的英雄 |
| L223 | 分配装备时的拖放说明 |
| L224 | 战棋视角和缩放提示 |
| L225 | 研发替换时的容量说明 |
| L226 | 没有商品时的商店标题 |
| L227 | 天梯写入失败后的去向 |
| L228 | 交手记录与未结束系列赛 |
| L229 | 冬季转会信的时限 |
| L230 | MOBA 小地图的位置缩写 |
| L231 | 晨训行动值跟随计划 |
| L232 | 赞助吸引力和选择时间 |
| L233 | 分析师的赛区知识和类型 |
| L234 | 协商限制与分析师席位条件 |
| L235 | 4 月 10 日教练的午间提醒和晚间天梯目标 |
| L236 | 球探转会报价和补强条件 |
| L237 | 未知潜力与没有目标 |
| L238 | 位置和交换英雄的取消提示 |
| L239 | 撤退失败与报价日期 |
| L240 | 约训练赛后选择对手 |
| L241 | 回看和录像核对 |
| L242 | 先看位置再签约，签约后再换人 |
| L243 | 已签现约与挂牌费 |
| L244 | 位置筛选和单局加时标题 |
| L245 | 区分点队徽和选择考察目标 |
| L246 | 分清再练一局和结束今天 |
| L247 | 分开训练消耗和解锁费 |
| L248 | 联赛赛季总结的名次、场均和赛季评分 |
| L249 | 赞助星级按显示值区分英文单复数 |

## 本次推进
- 12 月 29 日 18:08　A10、UI38、L063 [原版联赛四页与个人榜](unity6-league-competition.md)，简英 720p / 1080p 两项目共 8 组通过。
- 12 月 29 日 17:40 [交锋双方选手评级与零侦察隐藏](unity6-moba-series.md)四组桌面与编辑器专项通过。
- 12 月 29 日 17:27 [选手状态与康复中心](unity6-health-center.md)双模式八组通过。
- 12 月 29 日 17:21 [世界赛与两季联赛](unity6-moba-series.md)编辑器长测通过，含第三、第四季重开。
- 12 月 29 日 17:14 [训练商人、按次费用与晨练奖励](unity6-training-merchant.md)简英两档及手机赴约、送餐隔离实点通过。
- 12 月 29 日 16:47 [生涯商店与背包](unity6-city-shops.md)已实点库存、确认取消、买卖、送餐和独立重开。

| 时间 | 范围 | 已做 | 待验证 |
| --- | --- | --- | --- |
| 12 月 26 日 22:30 | A13、UI07、UI10、L021 | 五个原版窗口经原始资源哈希校验转换。交流和队内关系从简化界面改为局部还原。商谈可更换接收经验和英雄理解的人选，集训按实际阵容和英雄表加载，关系图可从头像切换中心，团建进度可查看成员。五组脚本复编通过。 | Communication、ClubSocial、TeamRelationsView 的运行、商谈保存重开、原版实屏对照和简英两种窗口尺寸均待验。 |
| 12 月 26 日 22:41 | A01、A02、A16 | 安全解析 v05 的内联键值与战术数组差异。副本试读共 9 份，6 份故事、2 份经理可读取摘要，早期经理格式尚有差异。新增 4 月 8 日晚特定开场状态的独立导入槽，确认时重新核对来源，重复导入保留新进度。 | 实际导入、推进日期、重开及坏档保护需跑 Import。后续故事节点和经理档不可续玩。 |
| 12 月 26 日 22:48 | A12、A13、UI06、L022 | 原版 UITransfers 的 Task 双栏、分析师卡片、每人三个任务位、搜寻与报告进度。关注后保留同一份报告供继续报价。 | 可见区、实际点击、取消回退、转会与合同签约、过期和换人后刷新。 |
| 12 月 26 日 22:55 | A15、A17、UI01～03、L005 | 28 对简英名称逐一匹配发行版语言表，105 份杯赛报价中 40 份的展示品牌与合同赞助商编号不同。名称按原版实际显示键匹配图标，保留合同规则。6 个转换面板的 11 项外部图集引用均可解析，脚本编译五组通过。 | 品牌专项、赞助邮件和结算、实屏与原版对照。 |
| 12 月 26 日 23:00 | 13 组夜间回归 | 冻结输入 8f8358bbda3a0875。7 组通过，分别为 Replay、Manager、Frontend、Saves、Chess、Staff、Spectator。 | 6 组失败，分别为 Cups、Presentation、Trace、Finance、Career、Transfers。修订后单项结果另列，不能覆盖原始批次。 |
| 12 月 26 日 23:20 | A01、A02、A08、A12、A13、A15、A18 | Import 通过，6 份故事副本中 1 份开场可导入、推进和重开，其余 5 份安全拒绝，原始副本未改变。Brands、Communication、Relations、RelationsPlay、Social、CupSponsorBusiness、LeagueSponsorBusiness 各自通过。隔离包 6a91fe521d343b5f 完成 MOBA、FPS、故事保存与跨进程读取，薪资、直播、失利和重试通过。 | 夺冠旧样本实际为红方胜。四组简英、720p 与 1080p 共 36 张管理页截图，报价名称和图标已对应。分析师姓名与空位重叠、关系图过小，修订后待复拍。未做原版逐屏核验。 |
| 12 月 26 日 23:26 | A03、A05 | 按原版行为树并行推进到点等待和交火，V17 原始输入对照通过当前分段阈值，连续一致 302 行，随机调用 80/80。五图结算与存档回放通过，V16 和更早的历史回放保留原规则。新比赛采用 V17。 | 原版 Mirage 16 比 4，Unity 6 为 16 比 11。首次位置差在第 31 步，血量在第 34 步。回放专项的独立阵容不作原版同局对照。 |
| 12 月 26 日 23:36 | A03、A05 | 候选 V18 修正改目标时已排入的下一格，原版对照连续一致 342 条，首次血量差异第 35 步、位置差异第 37 步。 | 仍有分歧，原版 16 比 4，候选 16 比 7。未改默认或旧录像版本。 |
| 12 月 27 日 00:01 | A08、A12、A13、UI48、L023 | d3af839f5faa53e4 通过 Career。隔离包 Review-2351 用鼠标路径生成 14 个页面 × 简英 × 720p 和 1080p 共 56 张图。MOBA、FPS、故事保存和跨进程重开通过。 | 实屏发现职员窗口只占右上角、合同队徽错误、排名表头错列。已修源码，需重拍。薪资路线有一次点击失败。 |
| 12 月 27 日 00:05 | A07、A08、A18 | 0604a8f44ded2a1a 固定输入通过 Route。FFG、CrazyPink、KingBilil、ACGame、IBOX、LG 依次在 600、898、741、655、654、594 步获胜，包含败局重试、6 月 24 日冠军和回退。 | 新决赛前独立存档需在 Windows 包核对 11 次交锋、胜负、奖金、重试和重开。 |
| 12 月 28 日 10:08 | A05、A11、A12、A15 | 28cfe15c89b3f793 在隔离工程通过 Presentation、Cups。覆盖 FPS 技能栏、多图重载、赞助锁约、两届世界赛、续约通知确认和奖励防重。Finance 在 43d9fbcaac4a2d3b 通过，Transfers 在 943d3a3922573372 通过，联赛赞助邮件在 bd391b92f01465e3 通过。 | 各项使用不同快照，仍需统一批次。 |
| 12 月 28 日 10:14 | A07、A08、A16、A18 | Review-28-0955 的 MOBA、FPS 与故事保存重开、薪资、直播、败局及重试通过。Review-28-1009 使用新 LG 夹具，594 步、11 次交锋，6 月 24 日夺冠，读回和重试余额为 20,500 和 20,000，称号撤销正常。新建角色、重开、退出通过。 | 首包回退检查的固定旧余额失败，新检查从赛前输入求基数，仍严格验证增减 500。最终版本须整体复跑。 |
| 12 月 28 日 10:21 | A09、A12、A13、A17、UI48、L024 | 3e067f81f232e64f 通过 TeamEdits、Tutorial、Frontend。70a89a2727ba4dad 通过含英雄池的 Tutorial 和 OriginalFrontend。Review-28-1017 在中英 720p 共 40 张图，覆盖战队编辑取消、侧栏、完整英雄池、自由市场→挂牌→任务→战队及赛程往返。 | 韩国赛区继续游戏曾在 14 秒等待下失败，60 秒内复跑通过。诊断保留加载和联赛状态。新版日历和 1080p 待重拍。 |
| 12 月 28 日 10:32 | A05、A08、A09、A12、A18 | 0dd720df4ceed440 通过 Tutorial、Manager、Cups、FpsMatchMail。Review-28-1022 的 18 次 Win64 启动全部通过，含 FPS 和 MOBA 的保存与继续、故事分支、薪资、直播、败局重试、夺冠、回退、新角色、重开及退出。 | 独立测试产品，尚未执行正式包干净解压测试。 |
| 12 月 28 日 10:33 | A12、A13、A16、A17、UI08、UI48、L025 | 6b8ccbeb497f4796 的 Review-28-1026 含 1 次保存和 4 次重载，中英文各 720p、1080p 共 88 张实屏。已看 720p 的中文当月、下月、积分榜与英文联赛。 | 赛季中战报、杯赛与多赛事同日仍需补验。 |
| 12 月 28 日 10:44 | A12、A14 | a222383dde98f166 的 ListedTransferFilters、Training 通过。 | Research 和 MatchMail 曾受到之前语言设置的影响，Practice 在房间读档时失败。 |
| 12 月 28 日 10:54 | A08、A14、A15、UI37 | 9c0386816049a6b8 固定并恢复语言后通过 Research、MatchMail。a35e96ae6b1005c9 通过 Practice。压力测试只改首场回单，独立帧实点宿舍电脑、存档和覆盖，晚间天梯结算后能返回友谊赛。 | 待在完整统一批次后复验独立包。 |
| 12 月 28 日 11:00 | A03、A04、A05 | 99412672397b6b76 的 Matrix 和 Presentation 通过。90fe44960337b074 的 Replay 通过，V18 经理录像为 16 比 1、1,164 步，旧版摘要保持不变。e4e1334f9c239515 增加新录像摘要断言并复跑 Matrix，12 份 CSV 与原版逐字节一致。 | 生成对照阵容沿用原版模板，经理自然阵容与玩家指令按 A04 和 A05 另列。 |
| 12 月 28 日 11:00 | UI01–UI50 | 静态检查分开查源码定位与预制体层级。补录两个入口和 11 个控件。定位异常及未归类控件均为 0。 | 45 项局部、5 项待实屏，原版与新版双分辨率仍需核对。 |
| 12 月 28 日 11:05 | A03、A08、A16、A18 | [常规包与检查证据](unity6-dec28-preview.md)。Win64 压缩包解压比对 149 项一致。检查包 18 项通过，采集 88 张图。 | 2017 夏、2018 春的升级开档校验卡在日历。需复验跨季及桌面验收。 |
| 12 月 28 日 11:34 | A03、A05、A08、A11、A13、A14、A16 | 5b148ea 已推送。e4e1334f9c239515 通过 FpsPresentation、PracticeSettlement、CityCupRegistration、MobaResearch、PlayerTraining、ClubSocial。157bc9b27aa24157 通过 CareerMenu。中英预览检查当前地区和开档地区，本地键仍按旧格式保存。 | 5b148ea 是离线阶段提交，未打标签。 |
| 12 月 28 日 11:34 | A09、A10、A15 | f9cfa2e2fe25feb0 通过 2017 夏、2018 春、2018 超级联赛升级开档。7f4d487819c6bb8b 通过 LeagueSponsorMail。41da2cfa6b0a60e7 通过 2020 春季。 | 2019 冬窗跨赛区卖方核对已修，冬窗购买复验通过。2019 春末和夏季季后赛读档、世界赛仍在复验。 |
| 12 月 28 日 11:34 | A10、A11、A12、A17 | 41da2cfa6b0a60e7 及 e80ebbb13ca084a7 通过 Claims。按原版结赛日、等级、指定杯赛和联赛表判断续约资格，含 12 个月边界。后者增加 L026 双语检查。 | 需要检查 FPS 续约和读档、多届赛事、其他角色要求实屏。 |
| 12 月 28 日 11:49 | A10、A11 | 3d994bce607e4bca 通过 WorldCup2018，d7c1060e85d58698 通过 Spring2019。1e0357f052359505 通过 WorldCup2019、WorldCup2020。41da2cfa6b0a60e7 通过 Summer2020、Spring2021。 | 原健康邮件在最后比赛日阻断推进，确认后才到赛季结算。世界赛按新赛季的实际赛区对象复核 35 个卖方。2021 年以后含奖金的月末、后续多赛季仍需复验。 |
| 12 月 28 日 11:49 | A10、A12、A15 | dcd61502aef32217 通过 Summer2019、Claims，56af402ab48db518 通过加入损坏签约数据拒载的 Claims。 | 2019 夏季读档同笔续约支出相差 89，已改按签约日能力重算。对账未放宽。AI 后备选手逾期成交按原交割日入队。详见[人员迁移记录](modules/personnel.md)。 |
| 12 月 28 日 12:01 | A02、A07、A08、A16 | c634ca34995489be 通过 Import。6 份原版副本含 5 份可续玩、1 份含模组拒绝导入。4 月 8 日推进次晨，4 月 28 日、5 月 26 日、6 月 9 日和 6 月 23 日四份赛前档均进入次日正式赛，实际败局后重试。 | [导入范围和验证](unity6-original-import.md)。未取得任意节点全覆盖。 |
| 12 月 28 日 12:01 | A01、A16、A17 | 40e8810d9f99963b 通过 CareerMenu。两种联赛键都能在菜单切换中英文，见 L027。实档解析已能读取全部三份经理副本的摘要、日期和资金。 | 经理档不能因可预览算作可续玩。 |
| 12 月 28 日 12:01 | A10、A11 | 6356ad27f999782d 通过 Summer2021。0ba62d268af1ce06 通过 WorldCup2021。c0b1a7abac094462 通过 Spring2022。 | 世界赛核对两次工资支付、赛季冠军奖金和上一届冠军。2022 年以后跨日竞价交割仍在复核。 |
| 12 月 28 日 12:15 | A10、A11、A12 | 40e8810d9f99963b 通过 Summer2022、Spring2023、Summer2023。f1678b03c741f459 通过 WorldCup2022、WorldCup2023。 | 隔离快进赛季时先履行跨月未交割的 AI 后备合同，保留原到期日。此前 2022 世界赛的跨月失败已复验。 |
| 12 月 28 日 12:15 | A04、A05、A11、A12、A13、A17 | f1678b03c741f459 通过 MobaResearch、PlayerTraining、ClubSocial、FpsPresentation、CityCupRegistration。902d3d5cd6830540 通过 FpsMatchMail。 | 邮件验收原来检查中文美元字样，未固定语言和币种。现临时固定并恢复偏好，分别断言比分、确认状态、金额、信用币、统计入口和无录像时隐藏。 |
| 12 月 28 日 12:15 | A07、A08 | c634ca34995489be 通过 Route，新开档冠军线覆盖败局重试、五胜和冠军后读档，LG 终局 17 比 8、594 tick，资金 20,000 到 20,500。 | 与原版故事档导入后通关分开判定。 |
| 12 月 28 日 12:31 | A01、A11、A12、A16、A17 | 53e6128064c422bc 通过 ManagerImport。2017 年 MOBA 和 FPS 两份原档保留在岗职员、合同、友谊赛和报名，独立槽接续后分别完成 2 月 9 日三场杯赛、2 月 3 日一场联赛，再读档无重复。 | [接续范围](unity6-original-import.md)。当前仅部分恢复，2018 年跨级别档仍为预览。 |
| 12 月 28 日 13:06 | A10 | c139be1a30b9398d 通过 Career2024。44 场常规赛、748 场 AI 比赛、两次附加赛、世界赛资格及 2025 年元旦存读档。跨年测试按退役或离队后的缺口签约补员。 | 其余年份和连续实玩仍需分别检查。 |
| 12 月 28 日 13:06 | A01、A11、A15、A17、UI33 | d3af4821510f4126 通过 CupMail、CityCupRegistration。acfdccbf4a880086 通过 ManagerImport、CupSponsorBusiness、LeagueSponsorBusiness。1f1289bceed644bc 通过双语 CupMail，见[画面和复查条件](unity6-ui-restoration.md#2026-12-28-杯赛邮件)。 | 导入分组见[旧档转换](unity6-original-import.md)。桌面点击和同版集中回归待验。UI07、UI10 按已接入的原版子面板同步为局部。 |
| 12 月 28 日 13:20 | A05、A08、A15、A16、A18 | 1f1289bceed644bc 常规 Win64 包解压复核 149 个文件，37b889faf89eedc8 在修订检查后 18 次启动通过，88 张画面。d3af4821510f4126 的 LeagueSponsorMail 也通过。 | [包和核验范围](unity6-dec28-preview.md)。原版画面对照、常规版同版操作和集中回归待验。 |
| 12 月 28 日 13:21 | A01、A13、A14 | b53b3126f03b59fb 通过 ManagerImport，两份旧经理档恢复身心状态、基础士气、训练周月年对照值和可用理解点。已接续一场 FPS 和三场 MOBA 再读档。 | [旧档边界](unity6-original-import.md)。2018 年版本的重建和核对未完成。 |
| 12 月 28 日 13:43 | A03、A04、A05、A13、A17 | 7611c58016a22a87 通过 FpsRoster、Presentation、RelationsPlay、Replay。经理五场的 20 份原版输出和五份输入逐字节一致。5ceffaa30e91cb09 仅更新逐步检查，Matrix 固定六场的 12 份结果一致。 | [V19 修订及复现](unity6-fps-manager.md)，合计 256 回合、193,530 行。旧截图和录像测试不替代新版整包实测。 |
| 12 月 28 日 14:20 | A13、A14、A15、A17 | 731efbb4dede4ea6 通过 LeagueSponsorMail 和 Finance。9ffee1353d704947 独立客户端首次保存及四组重开都通过，留存 112 张截图。 | [原版 40 张参考图与商务、首页建议检查](unity6-club-reference.md)。尚需复验签约回流、其余界面和实景人物。 |
| 12 月 28 日 14:45 | A13、A14、A15、A16、A17、A18 | 5187f0a949074800 简英各两档 Win64 实点，首页人员动作与两页邮件设置通过。OriginalFrontend 通过。常规包 149 文件解压核对一致。 | [14:42 包](unity6-dec28-preview.md) · [原版四组画面与新版证据](unity6-club-reference.md)。原始 UI 清单补入 UI52，升级后实屏另验。 |
| 12 月 28 日 15:08 | A01、A13、A14、A17 | 潜力挑战接入经理日程、出场小局、杯赛、对话、详情和重开。双阶段、拒绝和固定提升通过，简英双分辨率实点。 | [验证说明](unity6-potential.md) · [L033](unity6-localization-review.md) |
| 12 月 28 日 15:35 | A13、A14、A15、A17 | 94095ca0cad55374 的维护费、治疗、引导、基地升级和四组 Win64 经营实点通过。原版九页重建，七笔康复前置及本体工程按预估完工。 | [建设与升级](unity6-facility-rooms.md) · [L034](unity6-localization-review.md) |
| 12 月 28 日 15:59 | A13、A14、A17、A18 | 27f958c4ef085592 还原经理训练主界面及计划卡，训练、引导与简英两档 Win64 通过。常规版本地解压核对 149 个文件。 | [训练](unity6-training-native.md) · [15:55 预览](unity6-dec28-preview.md) · [L035](unity6-localization-review.md) |
| 12 月 28 日 16:16 | A13、A14、A17 | 18fa38e4ba201b3b 恢复经理 MOBA 研发总览、单目标申请、批量遗忘。研发、杯赛和简英两档独立包通过。 | [研发](unity6-moba-research-native.md) · [L036](unity6-localization-review.md) |
| 12 月 28 日 16:37 | A13、A14、A17、A18 | 3797dc9157c91402 还原 FPS 研发四个面板及批量遗忘。训练、MOBA 研发、沟通与两个项目的简英独立包均通过。 | [研发](unity6-fps-research-native.md) · [16:34 常规包](unity6-dec28-preview.md) · [L037](unity6-localization-review.md) |
| 12 月 28 日 17:24 | A07、A08、A17 | 按原版映射落实五种战棋职责，兼容旧版已备战的天梯和正式赛。720 场自动对战、48 对重放、连续生涯夺冠与 15 个独立进程分批通过。 | [实战和证据](unity6-career-chess-duty.md) · [L038](unity6-localization-review.md) |
| 12 月 28 日 20:34 | A08、A17、A18 | 还原生涯外出、时间、原图地点、访客、导航和底栏。8 组独立进程，16 张原版参照、96 张新版，5 个专项通过。 | [外出](unity6-career-exploration.md) · [20:28 常规包](unity6-dec28-preview.md) · [L039](unity6-localization-review.md) |
| 12 月 28 日 21:02 | A05、A08、A14、A15、A16、A17、A18 | 20:25 版两模式中英双分辨率 8 次复核，20:48 版英文环境、多槽及剧情 17 次复核。分版本归档 308 张实屏。 | [独立进程和清单](unity6-dec28-desktop.md) |
| 12 月 28 日 21:49 | A01、A05、A10、A11、A15、A17 | 已接续一份真实跨季档，三份经理档导入后比赛和重读通过，包含 FPS 强起指令和重读录像。世界赛、往届和账簿 4 组 Win64 通过。 | [范围及证据](unity6-original-seasons.md) |
| 12 月 28 日 21:56 | A05、A11、A14、A15、A17 | 4f7e9d9994461646 四条经理入口、503a668437c1e9cc 分图复测，原版 40 张、Unity 6 共 88 张。补齐签约后、原信及替补训练室对照。 | [实屏](unity6-dec28-club.md) · [L040](unity6-localization-review.md) |
| 12 月 28 日 22:03 | A05、A08、A09、A16、A18 | bd479ee5d052fe82 开档 160 组、同源隔离包 15 次进程和 415 次控件命中，常规 ZIP 解压逐项核对 149 个文件。 | [21:56 版](unity6-dec28-preview.md) |
| 12 月 28 日 22:39 | A06、A10、A11、A15 | 50b7b43da7f6e847 完整 MOBA 跨季和世界赛通过。另有两份本地测试构建，状态分开记录。开发及接力均暂停。 | [断点与证据](unity6-dec28-checkpoint.md) |
| 12 月 29 日 09:48 | A01、A09、A15、UI55、UI56、L041 | 已恢复。10abf0c15e3e570a 的 160 组开档、3 份经理旧档、13 次 Win64 进程通过。4 次重开核对 111 人的国籍顺序一致。 | [主界面导航及退役表](unity6-home-history.md)，退役表原版同期对照待补。 |
| 12 月 29 日 09:53 | A02、A08、A16 | 0ebec0173a5485e2 的 Import、PResearch、PAbilityAllocation、PMayAcGame 和 PCalendar 通过。6 份故事副本可继续，包含原版构造的周五晚间到周六商店。 | [故事档自由活动](unity6-story-free-time.md)，早期、途中状态和常规包另验。 |
| 12 月 29 日 10:13 | A02、A07、A08 | 教练关系与邀约、团队指令及自定义分路接续。6ddc7a79f153112f 通过五项，9 份故事样本 8 份续玩、5 份实战。 | [条件、证据及限制](unity6-story-free-time.md)，不含模组。 |
| 12 月 29 日 10:17 | A01、A05、A09、A15、UI28、UI33、UI56、L042 | FPS 赛前关闭、杯赛信赞助与退役表对照。18 进程 309 次点击。修正上海杯暂存选禁后日历入口，重跑四场及教程通过。 | [对照与快照边界](unity6-cup-mail-decider.md) |
| 12 月 29 日 10:37 | A02、A08、A17、UI57、L043 | 新接 9 位角色的日程邀约，10 份旧档可续玩。Career、Import 通过。IceSword 赴约路径简英两档 Win64 实点通过。 | [原版对照及在场卡片缺口](unity6-story-appointments.md) |
| 12 月 29 日 10:44 | A05、A08、A16、A18 | 85fd110 常规版 149 文件校验，同源隔离版 15 进程 595 次命中，含 LG 败胜及回退、Mirage 和 Train。 | [阶段包证据](unity6-dec29-preview.md)，未录制常规版系统音频。 |
| 12 月 29 日 11:08 | A02、A08、A17、UI58、UI59 | 导师 33 组 39 方案、城市票选、酒吧和对应原版人物卡。14 份旧故事样本可续玩 13，5 场实战。简英两档 28 次进程、304 次点击。 | [分版验收记录](unity6-city-activities.md)，问答、宿舍、长对话及余下月份待查。 |
| 12 月 29 日 11:16 | A08、A17、UI58、L046 | 训练室赵峰 100 道双语判断题，四档奖励、逐题读档和拒绝过期答案通过。 | [实点记录](unity6-city-activities.md)，12 进程 148 次点击，含跨进程续答。 |
| 12 月 29 日 11:27 | A08、A17、UI60、L047 | 宿舍午睡、电脑保存、论坛与人物立绘。日历和采访通过，简英双尺寸 24 次隔离实点。 | [常规 Win64 与证据](unity6-dec29-preview.md) |
| 12 月 29 日 11:39 | A08、UI16、UI61、L048 | 餐厅与外出对白、用餐结算、书店读档问题恢复。 | [简英双尺寸 12 次](unity6-city-shops.md) |
| 12 月 29 日 12:22 | A12、A17、UI04–06、UI55、L049 | [主页直达、自由市场、挂牌转会和条件行](unity6-transfer-screens.md)。简英双分辨率 13 次启动、426 次点击、164 图。[12:22 阶段包](unity6-dec29-preview.md) 已核对 149 文件。签约详情和对手页仍需还原。 |
| 12 月 29 日 12:49 | A12、A17、UI05–06、L050 | [自由选手七项条款与考察侧栏](unity6-transfer-screens.md#1249-自由选手合同与侧栏)。16 次隔离启动、492 次点击、260 图，拒价重开及签约扣款通过。续约和签后安排仍待还原。 |
| 12 月 29 日 13:16 | A07、A08、A12、A17、UI27、L051 | [战棋走位、命中、技能与资料](unity6-chess-feedback.md)。7 项同源检查及实机简英双尺寸通过。[常规包](unity6-dec29-preview.md)含新自由合同页。12:22 转会长测另过。 |
| 12 月 29 日 13:59 | A12、A13、A17、UI04–06、L052 | [续约、带合同报价及签后换人](unity6-transfer-screens.md)的 720p 实点通过。保留完整跨区回归、长地区和双分辨率复核。 |
| 12 月 29 日 14:11 | A12、A13、A17、UI04–06、L053 | [球探侧栏、报价与签后调整](unity6-transfer-screens.md)通过 24 次隔离实机。已归档[常规包](unity6-dec29-preview.md)，保留编辑器长测和最终同版复核。 |
| 12 月 29 日 14:33 | A13、A17、UI07、L054 | [商谈和合作集训](unity6-club-communication.md)补齐沿用方案、接收人、成交及拒绝回执、角色筛选命中和只读进度卡。两项编辑器专项与简英双尺寸 Win64 已过。 |
| 12 月 29 日 14:46 | A13、A17、UI10、L055 | [队内关系与团建](unity6-team-building.md)三项编辑器专项与简英双尺寸共 8 次 Win64 通过。[阶段包](unity6-dec29-preview.md)已含俱乐部交流。 |
| 12 月 29 日 15:00 | A12、UI05、UI06 | [挂牌与筛选长测](unity6-transfer-screens.md)复跑 43 分钟通过，较 14:11 版仅修正编辑器定位。 |
| 12 月 29 日 15:19 | A06、A11、UI09 | [原版赛程、分组、淘汰和页签](unity6-cup-schedule.md) 18 次实点，含 MOBA 两种系列赛、赞助跨页与转会。 |
| 12 月 29 日 15:43 | A06、A11、UI09 | [世界赛原版详情复验](unity6-cup-schedule.md)，纠正原来窄窗误判，覆盖真实旧档、往返和半决赛签位。 |
| 12 月 29 日 15:55 | A06、UI09 | [阶段包和换人复验](unity6-dec29-preview.md)，BO3 局间换人、位置修正和两局战报。 |
| 12 月 29 日 16:09 | A06、UI45 | [两组跨季回归与手动交锋](unity6-moba-series.md)，交锋、暂停、逐击和重播中英双分辨率实点。 |
| 12 月 29 日 16:36 | A06、A17、UI15 | [同源新包](unity6-dec29-preview.md)，战报首页原版化。12 进程覆盖 BO3 和 BO5、换人和交锋、录像、双语。 |

## 其他专项和验收口径

[编辑器专项入口清单](unity6-validation-index.md)逐个列出接手时实际存在的无参 Run 类入口，包含 13 项之外的对照、历史夹具、早期年份及专项测试。需要先核对各入口的前置数据、是否进入 Play Mode、是否写入用户目录和退出方式。入口存在不代表已执行，夹具过时或原版输入缺失也需单列。

- 桌面证据参照 [上一版流程](unity6-jun24-candidate.md)和[跨进程验收](unity6-standalone-validation.md)，不沿用旧版通过状态。
- 原版实测、资源引用、源码静查、编辑器运行、Win64 交互分别记录。扫描器候选和告警可能来自动态名称、容器或索引缺项。
- 旧版离线进度见[原计划](unity6-offline-migration-plan.md)。可复用的阶段结果在此追加，未验证项不自动销账。
