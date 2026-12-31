# 战队名单、教练、情绪与士气

12 月 30 日，代码 `2ece7b2`，输入 `1fe141b83f4bf4ea`。适用 MOBA 和 FPS 的经理主页战队入口。

## 玩家操作

- 悬停本队头像旁的表情，显示实际心情、续约顾虑和比赛影响。悬停箭头，显示当前士气与影响。移出、关页和换人时隐藏原提示。
- 点击表情进入对应成员的队内关系，返回原名单。打开本队资料后可点下一行直接切换，关闭时保持滚动位置。教练资料和积分榜并排。
- 对手和已离队人员沿用[对手资料与解约](unity6-rival-and-release.md)的权限。不因新增本队操作放开对手关系或合同按钮。

## 双项目画面对照

原版和 Win64 简中、英文 720p、1080p，共八组。[405 份校验记录](unity6-team-mood.sha256)以本机 `Program/ESCUnity6/Builds/Session-20261226` 为根，含一次构建日志。

| 路线 | 范围 | 记录 |
| --- | --- | --- |
| 原版 Club | 战队、编辑、资料、能力、MOBA 英雄池、教练、招募、日历和返回 | 8 份日志、68 张图。中文 MOBA 720p 取 ChineseClubMoba30B |
| 原版 Mood | 情绪、士气、从表情进入成员和返回 | 8 份日志、32 张图 |
| 隔离 Win64 Review-30-0731 | MobaIdentity、FpsIdentity，包括教练与本队切换、情绪、士气、对手、改名和重载 | 8 份日志、432 次指针操作、280 张图 |

原版首次运行缺隔离存档子目录，第二次误把教练资料按选手页判断，均未计入。原版战队招募、日历与编辑另见[战队实测](unity6-manager-roster.md)。这批实屏仍有整屏遮暗与战队框居中偏差，后续修订需另取画面。未以本组替代所有续约、团建与关系分支的验证。

## 07:52 修订复验

- 版本 `e8e18d6`、输入 `c61bb369cba193c6`。[构建与实屏](unity6-dec30-0752.sha256)的 Review-30-0752/Standalone 下，MobaIdentity 和 FpsIdentity 各四组，共 8 段、464 次指针、304 张图。原版沿用上表八组。原版和 Win64 简中、英文 720p、1080p 均有对照。
- 按原版 UICenter 偏移战队框，主页资金和导航保持可见，仅基地模糊。打开本队选手、教练或对手时给侧栏留出空间，退出恢复滚动和位置。720p 核对主面板左上角约为 (225, 77)。对照 ClubHome、ClubCoach 与 CoachSide、Mood、Morale、MoodMember、LineupBack 和 TeamReturn。
- 在本队重新进入招募页与 42 格日历，返回同一战队，编辑后的昵称仍在。对照 ClubMarket、ClubCalendar 与 TeamMarket、TeamCalendar。队徽、人员和赛程来自各自的开档数据，表头保留短译。专题范围不含逐赛季全量转会和谈判规则。

## 12 月 31 日，按队员分别答复薪资和出场诉求

`7c29cd9` 以发生顺序列出同一队员的诉求。选一项答复后，原队员仍选中，其他诉求继续可用。调解完成只处理最早还在观望的一项。薪资变化和日程推进按原状态读回，普通团建重复推进不重复收费。

`Review-31-0012`，Ledger 输入 `1e49abcc47e3e0d8`，MobaTeam 和 FpsTeam 简英 720p 和 1080p 共 8 段、312 次指针、184 张图。MOBA 使用实际赛果和受控成长样本，核对 TwoConcerns、SalaryReply、OneConcern、AnsweredLineup 及存读。FPS 核对普通团建。首次测试对话仍逐字打出时点到背景，此次等待答复可见再点。[196 项清单](unity6-team-concerns.sha256)相对 `Program/ESCUnity6/Builds/Session-20261226`。自然同日触发和全部回复组合未穷举。

## 12 月 31 日，FPS 月度出场和薪资

- `c0724e5c`。原版 EMCompetitionMatch 中的 EMMatch.SimMatch 在整个系列赛结束才调用 EMTeam.EndMatch，队伍和当时的前五名各记一次。EMEventManager.Continue 对全队检查成员事件，CfgEvent 的 MemberLowAppearance 限每月 1 日且入队满 30 天，MemberSalaryLow 限每月抽查时工资不超过预期的 60%。没有按项目排除 FPS。
- 此前 FPS 可以答复测试数据中的诉求，实际月度检查却跳过 FPS。现在取已完赛的决定局，FPS 优先用战报、其次取录像中的五人输入。无比赛或末图资料不足的月份不以现阵容代替。薪资复核、承诺、调解与 MOBA 共用逻辑。
- Win64 Review-31-1058，Main 输入 `e0ff2b1df6d365bd`。FpsTeam 与 MobaTeam 简英 720p、1080p，8 段、460 次指针、304 图。真实签约、二月赛果、三月一日前后、未让约定首发出场产生诉求。给该队员受控能力成长，再由月度检查触发加薪。普通薪资折叠测试仍含独立注入。未把这当作无干预赛季或同日触发。
- 画面 TwoConcerns → AnsweredSalary1 → Mediation → AnsweredLineup0 → BothWaiting → AnsweredSalary0，确认待处理顺序、单独答复、拒收过期按钮、回原人、两种处理分支、12 天调解延期、保存后延续和工资只记一次。回复提示已核实际比例、截止日和另一项未处理诉求。
- [校验记录](unity6-fps-playing-time.sha256)相对本机 Program/ESCUnity6/Builds/Session-20261226。Review-31-1047 缺月度加薪、编辑器最初用字段读取候选人，均未计通过。修正后 Ledger 输入 `8a5e7e5f9ea06fde` 的 Appearance、Salary 通过，含无比赛、仅录像读回、缺名单三种 FPS 边界。
