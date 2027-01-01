# 原版队名点击和返回

## 1 月 2 日　从联赛邮件打开选手当季联赛

UI157，`318887fa`。07:22 普通版能点最佳五人的 TuGuX，但[点联赛后仍停在个人页](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0722/screens/s09.jpg)。原 UITeamMemberItemBaseinfo 给当前联赛名加链接，由 UITMPTextSelector 打开 UICompetitionDetail。补齐从总结信、队伍活动和训练侧栏进入资料的绑定。按当前注册判定，不给无注册的历史人物添加本队入口。

[简中最佳五人](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0735/Standalone/Screens/MobaTableEndDigestBestLeague-zh-1280x720.png) · [英文单项获得者](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0735/Standalone/Screens/MobaTableEndDigestPlayerLeague-en-1920x1080.png) · [MOBA 活动](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0735/Standalone/Screens/MobaActivityMoraleLeague-zh-1280x720.png) · [FPS 活动](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0735/Standalone/Screens/FpsActivityMoraleLeague-en-1920x1080.png)。[07:35 校验](unity6-league-via-mail-player.sha256)共 10 段、482 次指针、281 图。另在 [07:45 普通版](unity6-jan02-preview.md)从原名单第四人复验。其他级别和海外的转会侧栏单独处理。

## 1 月 2 日　本队选手的当季联赛与晋级前的历史战绩

UI155。原 UITeamMember 的 person/competition/Name 在 UITeamMemberItemBaseinfo 中使用当前赛季编号，UITMPTextSelector 进入 UICompetitionDetail。开档 UITeamInit 标签未开射线。保留开档行为，补上经理战队页的选择、查看及返回。`f857e87b`，[07:17 校验](unity6-member-league-panel.sha256)为 MOBA 和 FPS 简英各两种尺寸，共 8 段、616 次指针、388 图。切换后[点本队成员](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0717/Standalone/Screens/MobaIdentityMemberLeagueSwitch-zh-1280x720.png)，再看[英文 FPS 联赛](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0717/Standalone/Screens/FpsIdentityMemberLeague-en-1920x1080.png)。验证四页、遮罩、原名单、选手、滚动、时间和余额。[07:22 普通版](unity6-jan02-preview.md)补验晋级后七月从 mini 进入当季。

UI156。原 UITeamHome、UICalenderDayMatchItem、UICompetitionIcon 按单场赛事生成历史。07:22 的[升甲后战队页](../Program/ESCUnity6/Builds/Session-20261226/Desktop-02-0722/screens/u05.jpg)把春季乙级也画成了甲级。`9aa2070e` 沿用当时的赛事编号和图标。自己的联赛按实际比赛编号，其他队按赛季编号，友谊赛无赛事图标，杯赛取该届杯标和底板。

[07:32 校验](unity6-team-history-competitions.sha256)，6 段、202 次指针、81 图。TransferHistory 中 7 月 31 日升甲重开，核对当期页头和全部 22 条原春季乙级记录。[简中](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0732/Standalone/Screens/TransferHistoryPromotedTeam-zh-1280x720.png)和[英文](../Program/ESCUnity6/Builds/Session-20261226/Review-02-0732/Standalone/Screens/TransferHistoryPromotedTeam-en-1920x1080.png)均复验。另过转会历史、次年冬窗分支及两项联赛结算。友谊赛和杯赛图标需独立取证。

## 1 月 2 日　从半决赛收款、查流水再回来

`0adf7ba6`。Review-02-0120 的 Payment、Paid 仍有下层备战透影。原因是离开商务后提前恢复了赛前画布。现在场上阵容保留，展示、按钮和射线随最上层的商务、签表、邮件或财务页一起切换，最后一层关闭时恢复先前状态。复核了杯赛详情、签表以及两类赞助入口。

Review-02-0157，输入 `089d29f28473271e`。MobaSponsorNext 从半决赛第二局进入杯赛赞助，打开代言期款信，领取 1,000，查流水，关财务回到已付原信，再回赞助和赛前。检查每一步的画布、可点性、战绩、所选赞助及余额。四种简中、英文与 720p、1080p 组合一致。加 MobaCupReports、FpsYouth、MobaDraw、FpsDraw 各一次，共 8 段、516 次指针操作、283 张图。[295 项校验](unity6-match-receipt-return.sha256)。普通版另验。

## 1 月 2 日　商务层与赛前页

`1936b46a`。从 MOBA 概况或杯赛、FPS 赛前打开商务时，临时隐藏赛前画布并停用输入，保留首发、对局与步骤。检查赞助、代言、公关、回到赞助、收款信及退出。没有用重开备战替代原路返回。FPS 晋级附加赛的独立赞助窗口也接入相同处理，该分支另计。

Win64 输入 `35d9095d8e2ea781`，MobaCupReports、FpsYouth 简英两档各 4 段，MobaSponsorNext 英文 720p 和简中 1080p，各页检查遮挡和点击状态。共 10 段 320 次指针操作、176 张图。[190 项校验](unity6-sponsor-pregame-cover.sha256)。[普通版同档对照](unity6-jan02-preview.md)另验实屏。

## 1 月 2 日　MOBA 赛前交手记录和杯赛赞助

UI129，代码 `b37c6b5e`。取自原项目 UIPerGameOverviewMoba 的 PastRecord/PastRecord/Item。转换器补入原版五栏和两行排版。保留最近 50 场常规赛再按对手筛选的规则。未结束的系列赛另列已完成的逐局记录，以当前局结束时的累计比分为准。标题行显示日期、赛事或局次、胜负和查看战报。次行显示两队以及赛制和比分。点整行进只读战报。右下赞助快捷入口用赛前原版 BtnAdjust，保留了迁移版直达赞助的操作。

[292 项校验](unity6-moba-meetings.sha256)。Review-02-0048 输入 `1588e4596fedbd9e`，Win64 MobaTable 和 MobaCupReports 简英各 720p、1080p，8 段，392 次指针，276 张图。MobaTable 从已保存的首回合进入同对手次回合准备页。MobaCupReports 从标题读入半决赛第 2 局前的存档，点概况、读上一局、返回、开关赞助。检查六项文本可见、只读、列表位置、余额和局数。MobaSpectate 在此输入通过，另有首轮 `32fa2ca17fd44e12` 的 Cups。首轮发现英文联赛名与赛制挤在一起，现把 BO 移至比分栏。原 BP 检查更正见[经理禁选](unity6-manager-draft-detail.md)。

## 1 月 1 日　转会合同卖方兼容性复验

UI102 初版能在合同中点卖方，但连接按钮时改了 Team/clubicon/name 的节点名，原有合同验证按路径读名时找不到节点。现在保留原名并在现有节点接入卖方，原合同字段断言不变。[同一输入 b7f8a437ab182462](unity6-terms-seller-path.sha256) 的 Editor TransferScreens 和 2055 Ledger 两项目市场与球探转会交叉简英双档共 8 段、684 次指针、352 图通过。查卖方、看球员、退回合同和原市场均保留原操作。

## 1 月 1 日　比赛、推进与名单

- UI105　UIMobaSimMain 的 PlayerInfo 下 champion 及 MobaUIPlayerInfo 112–115 使用 HeroIconDetail2、UIHeroMember。经理实战双方十个头像绑定同一份英雄资料，检查暂停时的 BlueHero、RedHero、统计与战术遮挡及选人。[2045 Visual](unity6-moba-live-hero.sha256) a31a6318599d6e13 的 MobaCup、MobaCupNext 简英各双档，另 MobaChartsNext 简中 1080p、英文 720p，共 10 段、817 次指针、603 图。录像复用控件，未单验该悬停。
- UI106　UINextDayItemMatch.ShowMatch、UIClubIcon 对应推进日期条。看队伍时不提交日期，回到原进度，停下后仅结算一次，优先处理必回赞助信。[2053 Finance](unity6-day-teams.sha256) 4bcb62bc8956e699 的 MobaAdvance、FpsAdvance 简英双档共 8 段、128 次指针、40 图。720p 看客队 UpcomingAway，1080p 看主队 UpcomingHome。初测固定等待 0.38 秒偶遇日历仍在退出，改为等对象销毁、至多 4 秒，仍检查仅过一天、一个检查点。
- UI107　UIObserverTaskPanel 及 Seek、Investigate 的 Select 和 ShowStaffDetail 同卡绑定。手选分析师时打开本人资料，自动选中不弹。派单、取消、合同编辑与解约沿用职工操作，返回刷新可选名单。[2052 Staff](unity6-scout-card-staff.sha256) 9860c19707a9b147 的两项目 StaffUnlock 简英双档，另 MobaStaff、FpsStaff、MobaScoutMail、FpsScoutMail 交叉语言与分辨率，共 12 段、742 次指针、293 图。
- UI108　UICareerTeamMember 的 Skill/Hint 与 UIHeroSkillItem.Show 绑定 UICareerSkillHint。己方和可侦察的对手只显示当前可见的已学技巧效果，保留滚动、切人和点击查英雄池。[2059 Career](unity6-career-roster-skill.sha256) 2caa36fe1b7803a5 的 CareerRoster 简英双档 4 段、176 次指针、108 图，见 CareerRosterScoutSkill 与 CareerRosterSkillHint。

## 1 月 1 日　正式杯赛公告和经理建议

- [2041 Cups](unity6-cup-podium-club.sha256)，`9c49a223a846c042`。UIEmailContentCupOfficialEnd 78 绑定领奖队伍。公告保留发信时的名称、徽标和最佳五人，点击前三名按举办年、赛事、完赛签表查对应俱乐部，未按当前队名字面匹配。MOBA 与 FPS 全球总决赛另存并读回均跑简英双档，再验继续经营、自动或手动领款，共 12 段、258 次指针、142 图。WorldPodium、WorldPlace1–3、WorldPodiumBack 验证原信位置、状态及奖金只领一次。地区杯采用原有当届名次计算，未另计入本次全球赛实点。
- [2043 Staff](unity6-advice-club.sha256)，`92bffb71e6ef2713`。UIGameAdviseClub.Show 将建议中的队名交给 UIClubIcon。现在点击经理首页该名字进入本队，卡片其余位置仍是建设或招人。MobaClubMail 和 FpsClubMail 各简英双档，另 MOBA 新存重载、赞助、管理与建议。共 10 段、366 次指针、170 图。点建设卡队名并返回，无建设、扣款或日期变化。

## 1 月 1 日　20:24 试玩之后的队名和人员操作

普通包 20:24 不含本节。每项标明所用隔离版本和阶段。四组均为 Win64 简中、英文各 1280×720 和 1920×1080。

| 位置与原版依据 | 本次核对和通过范围 |
|---|---|
| UITransfers 的 UIStaffHead.ShowStaffDetail | [2026 Staff](unity6-market-adviser.sha256) `e05d518c9fd3d10a`，MobaStaffUnlock、FpsStaffUnlock 各四组。姓名打开在职分析师本人、合同和任务，独立搜寻、空位招聘、排序和资金保持。8 段、384 次指针、136 图。 |
| 赛前分析对手与分局赛果的队名 | [2031 Cups](unity6-receipt-club.sha256) `629297ce0e57947f`。原 UIEmailContentPreGameAnelyze 38 的右侧独立队名曾被隐藏，UIClubMatchResultItem 24–25 绑定双方队名。恢复这些入口，历史信按记录的球队 ID 和当时队名显示。MobaAnalysis、FpsAnalysis、FpsCupDecider、MobaWorldDecider 各四组，三图和五局赛后信均点首末两行。16 段、1168 次指针、600 图，返回滚动、待领、余额和信用币不变。 |
| 原 UIEmailContentTrainRequest 51 的集训邀请队名 | [2035 Staff](unity6-camp-club.sha256) `41984000b23b8cae`，TrainMail 四组，TradeMail、CampEndMail 各两组。正文队名查发起方，发件人和原来隐藏的交易控件保持原行为。8 段、112 次指针、60 图。 |
| 原 UIContractTransfer 176 的左上卖方与右侧选手资料 | [2036 Teams](unity6-terms-seller.sha256) `81bdb4ef07f92c65`，PlayerMarket、FpsMarket、MobaScoutMove、FpsScoutMove 各四组。点两处卖方检查名单与转会后新东家，保留报价、能否购买、资金和积分。16 段、1368 次指针、704 图。 |

## 1 月 1 日　从赛事、邮件和人员页看战队

原版 `UIClubIcon.ShowIcon(EMClub)` 第 71 行写出 ai_club，`UITMPTextSelector` 第 127–131 行打开俱乐部。38 份旧预制件能找到 181 个相关实例，包括重复单元格和停用模板。以下仅记录可达、有队伍标识且实际点过的路径。检查时把名字、比分和队徽分开，保留相邻按钮的行为。开发模式下才显示的列表不计正式入口。

可识别队伍用同一战队页，标题为“当前战队 / Current team”和当前日期。历史对手按身份查今天的阵容。不可识别或已注销不跳成本队。点击选手能查看资料，查阅不进入签约流程。返回保留上层选取、分页或滚动。邮件在后台保持打开，不允许点击透明信件，回到原信前不刷新列表、不自动领取。检查未读数、合同和余额。主菜单退出原页面会收起下面的队伍详情。

| 入口 | 专项和输入 | 结果及证据 |
|---|---|---|
| 即时积分榜、902 赛季信 → 详情 → 队名 | 1953 Teams `294e4672b4ed2764`，MobaTable、FpsTable、MobaTableEnd 各四组，另两组抽签 | [14 段、834 次指针、494 图](unity6-standing-club.sha256)，RankedOpponent、DigestCurrentTeam |
| 杯赛小组、赛程、签表和冠军 | 1958 Cups `8a539795f19ebc77`，MobaDraw、FpsDraw 各四组，另四组世界赛新闻、战报 | [12 段、666 次指针、358 图](unity6-cup-club.sha256)，PoolClub、BracketClub，比分仍开战报 |
| 月历唯一对手 → 阵容 → 返回原月 | 1957 Staff `84b53d283c30802b`，MobaArchive、FpsArchive 各四组 | [8 段、184 次指针、88 图](unity6-calendar-team.sha256)，多场和已赛分支保留原有操作 |
| 主页下一场 → 对手 → 返回原选手 | 2001 Finance `f26b45f722e7ffe2`，MobaIdentity、FpsIdentity 各四组，再查档案和排名 | [12 段、723 次指针、470 图](unity6-next-opponent.sha256)，NextOpponent |
| 在队教练、球探资料 → 所属俱乐部 | 2004 ProbeQA `74c5c8f9ea0ffc12`，MobaStaff、FpsStaff 各四组，另两组招聘 | [10 段、816 次指针、363 图](unity6-staff-club.sha256)，返回原职工 |
| 赛前双方、赛前历史对阵 | 2005 Ledger `4f8a2e74bc319e44`，MobaSponsorNext、FpsMatch 各四组 | [8 段、704 次指针、368 图](unity6-pregame-club.sha256)，OwnTeam、RivalTeam |
| FPS 杯赛历史，MOBA 对阵和赛前回归 | 2015 Main `b4764dd01e1df3ca`，FpsCupDecider、MobaSponsorNext 各四组，另两组 FpsMatch | [10 段、1101 次指针、559 图](unity6-pregame-club-records.sha256)，RecordOwnTeam、RecordRivalTeam。战报等到真实列表可用再点击 |
| 转会历史 → 买入、卖出双方，切换赛季 | 2019 复用 Staff `2ccf912d5ba37a01`，TransferHistory 四组 | [4 段、68 次指针、24 图](unity6-transfer-club.sha256)，IncomingClub、OutgoingClub。卖走首发后从球探进入自由市场再查历史 |
| 欢迎信友谊赛、MOBA 本轮排名、赛季冠亚军 | 2020 Cups `4857e9759f65a92d`，MobaClubMail、FpsClubMail 各四组，另两组 MobaTableEnd | [10 段、218 次指针、118 图](unity6-letters-club.sha256)，Letter、Team、Return 三态。复验办公室模糊和来信位置 |

四组为 Win64 简中及英文分别 1280×720、1920×1080。记录的时间编号为本机专项目录 Review-01-HHmm，清单相对 Builds/Session-20261226。同一功能的不同输入用于核对变更范围，段数不折算整体迁移率。未将其他预制件中的相似队名、纯装饰图、不可达调试分支或未点过的组合登记为通过。
