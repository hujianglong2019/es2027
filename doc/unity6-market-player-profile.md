# 转会和自由市场的选手资料

## 1 月 2 日　UI166 移出筛选列表

原版 `UITransferMarket.cs` 61–62、588–633 注册移出事件。`e441e103` 在条件和能力两组恢复该行为。指针仍在列表矩形内、沿子项移动时继续展开。移到空白处收起，保留已选条件。换组时延迟到达的移出事件不能合掉新组。尚未移入时保留点外侧先收起这一步。

[08:33 专项](unity6-market-pointer-exit.sha256)对应 `b51a08982f8c04e2`。MOBA 和 FPS 各简中、英文 720p、1080p，8 段共 1,544 次指针操作和 764 张图，含[收起后的 MOBA](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0833/Standalone/Screens/PlayerMarketMenuDismissed-zh-1280x720.png)和[FPS](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0833/Standalone/Screens/FpsMarketMenuDismissed-zh-1280x720.png)。

## 1 月 2 日　转会筛选与积分榜下一层

UI164、UI165，`7a76a4aa`。两轮 Win64 见 [08:20](unity6-market-menu-registered-team.sha256)（13 段、1,229 次指针、616 张图）和 [08:22](unity6-sponsor-star-language.sha256)（16 段、880 次指针、475 张图，含赞助和财务）。合计覆盖 MOBA、FPS，简中与英文，1280×720 和 1920×1080。普通版见 [08:23](unity6-jan02-preview.md)。

- 原版 UITransferMarket.cs 第 61–62、588–633 行让条件与能力列表互斥，移出相应列表就收起。08:06 [两层列表重叠](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0806/screens/s28.jpg)。08:23 可以直接换列表，点外面首次只收起，避免直接选人或展开下层联赛。对比[能力列表](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s18.jpg)、[第一次点击](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s19.jpg)、[第二次点击](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s20.jpg)和[保留的 120 名结果](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s32.jpg)。本条验证互斥、点击和保留选择。移出即收起另行验证。
- 原版 UICompetitionDetail 的 Home/TeamRank/Rank/RankItem/clubicon/name 经 UIClubIcon 给队名绑定点击。读档中的查看窗口需要带上经理的当天和保存回调，独立查看时沿用该联赛截止日。08:06 [第十名 Double BB 误报未注册](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0806/screens/s33.jpg)。同一六月档重验[韩国联赛 132 场](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s24.jpg) → [第十名](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s25.jpg) → [Soft](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s26.jpg) → [返回原联赛](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s28.jpg)。另从[个人榜](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s29.jpg)查看 [NBK- 与 Skulls](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0823/screens/s30.jpg)，退回仍选中 Soft。
- 专项核对 [MOBA 跨级](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/MobaClosedDomesticTeam-zh-1920x1080.png)、[FPS 海外](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/FpsClosedWorldTeam-en-1280x720.png)、[完赛后的海外战队](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0822/Standalone/Screens/FpsTableEndOverseasTeam-en-1920x1080.png)和[菜单收起](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0820/Standalone/Screens/PlayerMarketMenuDismissed-zh-1280x720.png)。

## 1 月 2 日　联赛赛果和赛季积分

UI161，`7637b5e0`。低级别首季的两个上级联赛在升降级模块单独保存。查看已注册球员时按联赛、赛季、日期和原始主客队槽位读这些数据及海外赛果，与战队近期战绩共用比分。记录不完整时标“已记录赛果”并留空排名，不在查看时补赛。联盟中的每个人只计该组已记录的 KDA。尚有一处从该页面继续点排名的战队名称会失败，见 08:06 桌面记录。

[08:04 校验](unity6-division-recorded-games.sha256)含 12 段、693 次指针、298 图。MOBA 和 FPS 各测简中、英文两尺寸，从本队待打升降级赛时进入目标球员。核对 12 支队、22 轮、132 场总数、末轮 6 场主客场和比分及击杀榜首。返回后继续原升降级赛。另验闭窗、冬季资格赛。海外样本在检查前完成赛程，另用普通包复测真实六月档。

[甲级积分与击杀](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0804/Standalone/Screens/MobaTableEndHigherLeague-zh-1280x720.png) · [中国区末轮](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0804/Standalone/Screens/MobaTableEndHigherSchedule-zh-1280x720.png) · [亚洲 FPS](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0804/Standalone/Screens/FpsTableEndHigherLeague-en-1920x1080.png) · [欧洲 FPS 个人榜](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0804/Standalone/Screens/FpsTableEndOverseasStat-en-1920x1080.png)。

## 1 月 2 日　按本季注册打开对手联赛

UI160，`bdb6f23a`。对照 UITeamMemberItemBaseinfo 的联赛名称和 UITMPTextSelector 的赛事详情跳转。转会、对手战队等入口复用 player_information 的 competition/Name，补上联赛名称按钮。点击时按现队注册确定联赛和当季赛程。其他地区及非开局级别沿用其自己的配置，避免按玩家能选择的开局列表找错联赛。查阅时冻结下层，退出恢复原行和卷动位置，无新增报价。

[07:56 校验](unity6-player-registered-league.sha256)共 14 段、1,029 次指针、551 图。闭窗的 MOBA、FPS 各四组组合。打开[中国甲级选手](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0756/Standalone/Screens/MobaClosedDomesticPlayer-zh-1280x720.png)、[韩国顶级联赛](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0756/Standalone/Screens/MobaClosedWorldLeague-zh-1280x720.png)、[欧洲 FPS 赛程](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0756/Standalone/Screens/FpsClosedWorldSchedule-en-1280x720.png)、[亚洲 FPS 规则](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0756/Standalone/Screens/FpsClosedDomesticAbout-en-1920x1080.png)。逐行比对排名队名和完整轮次参赛队。另验开窗报价、身份编辑、转会历史和活动信。以上样本在首轮开赛前，已赛数据另验。

## 1 月 2 日　在队球员的现合同

`7888d01e`。原版 UITeamMemberItemContractSelf 的 contractDetail 感应区控制八行详情。迁移的资料页原先只留薪资和到期日。复用原 UIContractTransfer 的 351×285 合同表，悬停查看现约开始、到期、月薪、签字费、转会挂牌价、违约金、胜场和联赛夺冠奖励。切换选手或移出时收起，避免上一人的信息残留。

以当前合同生效日取数。待生效的续约不提前替换原签字费，正式生效后用对应签约的账簿收据。历史档没有凭据的费用显示“未记录”。转会项按 EMTeamMemberTransfer 的挂牌标价，撤牌保留，转入前的买断支出不作本队新标价。没有改存档格式。

[MOBA 简中](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0518/Standalone/Screens/MobaTrainingContractDetails0-zh-1280x720.png) · [FPS 英文](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0518/Standalone/Screens/FpsTrainingContractDetails1-en-1920x1080.png)。两项目训练侧栏各验简英、720p 和 1080p。MOBA 另核原签、续约待生效与转正、挂牌与撤牌。原版同类队员卡 8 组 64 项。字段依据原脚本第 331–339 行。Staff `1a23291f716ebb00` 通过 8 段、392 次指针、252 图。[331 项校验](unity6-current-player-contract.sha256)相对 Builds/Session-20261226。

## 1 月 2 日　目标行数和未知评分

[零了解度复测](unity6-scout-desk.md)恢复每条目标，未知的星级、条件和难度各自遮住。不再把零了解度当成没有目标。空列表文案以 [L237](unity6-localization-review.md) 为准。

2026-12-31 承接[行内考察](unity6-world-market.md)。从经理转会进入自由市场、挂牌和未挂牌资料。下列原版证据来自隔离原版程序，Unity 6 证据来自独立产品名的 Win64 测试包。原程序用固定样本设置了解程度，Unity 6 用实际指针操作。校验表路径均相对本机 `Program/ESCUnity6/Builds/Session-20261226`。只提交代码、报告和摘要。

## 总览、状态与战队要求

- 原版 `NativeUI/Test/*ScoutedA31*`，MOBA 和 FPS 各简中、英文 × 1280×720、1920×1080，共 8 组、80 图。看 `PartialSide`、`Bottom`、`Half` 和 `Scout`。了解度 33% 时关系不可查，战队要求仍可见。到 50% 关系可查。特性和体力按各自的 50% 和 30% 判定。
- 复用原版资料面板和五处折叠，展示队员状态、体力、特性、关系和战队要求，保留合同日期与离队倒计时。早期输入 `09554da0121318d1` 的中性表情显示白块，箭头误用绿色上升。输入 `b081fda9b8bc283b` 修复表情后箭头仍是绿色。改用与本队相同的中性水平箭头，逐图比对。
- `e9b452a`、输入 `3fa0a4e790bbd739`，`Review-31-0108/Standalone` 的 MobaFreeScout、PlayerMarket、FpsFreeScout、FpsMarket 各简英两档共 16 段、744 次指针、432 图。复看 1080p 发现战队要求的折叠标题可能只剩箭头。本轮不计该标题通过。见[证据清单](unity6-market-overview.sha256)，含两张修复前对照。

## 能力、经验与英雄池

- 原版 `NativeUI/Test/*ScoutedB31*` 同样 8 组、104 图。对比 `Hidden`、`Partial` 和 `Full` 的 `Abilities` 与 `End`。了解度为 0、0.335、1。原版 `UITeamMemberItemAttribute` 的五项都已知时才画完整雷达，均显示经验。原版未开启 FPS 地图池。
- 选手的能力区间和雷达共用考察结果。零了解时用“未知”或“Unknown”替代原版占位文本。MOBA 外队资料按原版 `UITeamMemberHeroPool` 的可见范围打开只读英雄池，点英雄查详情再返回，隐藏使用记录不泄露，不覆写本队偏好。FPS 不显示 MOBA 入口。
- `f6411ac`、输入 `74cb3c1d7cb89b5a`，`Review-31-0113/Standalone` 同四条入口各简英两档，共 16 段、844 次指针、488 图。看 `MobaFreeScoutHiddenChart`、`MobaFreeScoutPartialChart`、`PlayerMarketListedChart`、`FpsMarketKnownChart` 和 `MobaFreeScoutPartialPool`、`MobaFreeScoutPartialHero`。见[证据清单](unity6-market-abilities.sha256)。

这些步骤覆盖市场资料的局部操作。独立谈判、签约后的全赛季、普通包人工听音等继续按[清单](unity6-offline-checklist.md)验收。

## 直接编辑市场中的选手

- 原版 `UITeamMemberItemBaseinfo.ShowEditPanel`、`UITeamMemberEdit.Open` 从资料打开编辑。自由选手只有 1 个槽位。原版 `NativeUI/Test/*ScoutedC31*` 在两项目简英两档共 8 组、80 图，见 `FreeEditor`、`Cancelled`、`BeforeApply`、`Applied`。
- `ddbfaa9`，输入 `e479fc9e5b57221e`。从自由市场和转会的本队、自由、挂牌、未挂牌及关窗在约资料打开编辑，取消后复开、改昵称、选头像、确认。确认后按编号定位刷新后的选手，保留当前列表、页码和收藏。简英均使用原版编辑窗口。关窗时仍不能报价。已签进本队的自由选手沿用同一编号，检查点只记录一次，已失效的市场条目不复活。
- `Review-31-0131/Standalone` 的 PlayerMarket、MobaFreeScout、MobaClosed 走英文 1080p，FpsMarket、FpsFreeScout、FpsClosed 走简中 720p。共 6 段、327 次指针、184 图。编辑后从隔离的恢复档重新构造联赛，核对姓名、头像、了解度或报价归属。额外在内存副本上对可负担的自由选手改名换头像、序列化还原、签约、再次序列化还原，核对同一编号转为本队唯一队员且原候选消失。没有对普通用户存档做操作。见[原版、两次失败和复验清单](unity6-market-edit.sha256)。
- `Review-31-0121` 把未加载的海外联赛当成缺人。改为按记录中的联赛先还原该区名单，再检查卖方、联赛、队员。样本对应联赛 215，队伍 5006，队员 700600。`Review-31-0127` 已能还原，测试却把年龄排序第 2 页的未挂牌选手限定在挂牌表中查找。画面明确为未挂牌，改为分别核对首个挂牌的原卖方、未挂牌的直接报价和页码，两者必须同时保留。
- 复看 `FpsMarketOwnChanged` 发现本队头像旁仍显示 MOBA 徽记。另有转会资料的项目文字和潜力百分比需要按原版修订。此批不计这两项通过。

## 潜力目标、位置与图标

- `528a857`，输入 `65d2f967fd0f7935`。01:44 普通包、`Review-31-0144` 和 `Review-31-0145` 的输入清单逐字节一致。两个隔离包分别跑 9 段和 15 段市场操作。合计 24 段、1,308 次指针、792 图。六条入口在简中、英语各 1280×720 和 1920×1080 全通过，含本页前述编辑、跨区恢复、关窗、1080p 标题和能力页。见[校验清单](unity6-market-potential.sha256)，含原版和修改前后对照。
- `NativeUI/Test/*ScoutedD31*` 的原版两项目简英两档 8 组、96 图。使用两项目标 245、385 和原始条件 210006、230004 的临时资料，原版与 Unity 6 均打开同样的 0%、9%、10%、50%、100% 样本。分别对照 `Goals0` 至 `Goals100`。当前星级要求总了解度大于零。目标星级按潜力了解度 10% 解锁。条件说明按潜力了解度乘条数后向下取整。即使目标星级已知，条件仍可未知。没有目标时显示“无潜力”。原版 `UITeamMemberEvaluation`、`UITeamMemberEvaluationItem` 与 `EMTeamMemberInvestigate` 是这三条判定的依据。对照数据只在测试用临时对象生效。
- `NativeUI/Test/*ScoutedE31*` 原版三位置样本另有 8 组、80 图。原版 `UIMultilayerTag` 将两个副位置都摆到主位置右侧约 114 单位处，实图只看得到两个位置。迁移版主位置固定，第二、三位置分列右、左，鼠标移开后恢复原堆叠。首版 `Review-31-0140` 展开后左边露出半截联赛文字，深色底上的文字难读。最终版在悬停时隐藏被盖的联赛和首发文字，提亮两侧底色，退出时恢复。见 `ExpandedRoles` 与 `CollapsedRoles`。用界面射线命中位置标签后派发指针进入和移出。
- 本队与外队均取本项目徽记，核对 FPS 枪械与 MOBA 图标。外队有所属联赛的资料改用本地化名称。自由市场生成的无队选手若没有可核实的原联赛，保留“自由选手”身份。此处仍与部分旧档样本中出现的联赛名字不同。
