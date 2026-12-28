# 经理模式引导

全局设置中的「新手引导」提供新档的默认值，建俱乐部时可以覆盖。新经理档分别保存开关和首页、阵容、选手资料、日历、首轮赞助信、职员简介、招聘、球探考察、设施、商业和训练的完成状态。已开启引导的旧档可以查看新增的界面提示。缺少整个引导字段的旧档保持原有游玩状态。

## 已接入的操作

- 第一次进入俱乐部时，秘书使用原提示框与立绘说明首页。点击高亮的俱乐部徽标会打开实际阵容页，返回后继续讲解如何推进一天。
- 第一次进入经理阵容时，提示选手列表并引导打开真实选手资料。资料引导介绍合同与状态，再通过实际能力页签介绍五项属性和星级。
- 第一次打开赛程日历时，原提示依次介绍日历网格和月份导航，最后通过实际关闭按钮完成引导。
- 首个工作日结束后，打开开档次日仍待处理的联赛赞助邀约，会触发秘书的赞助和邮件提示，并引导进入真实日历查赛程。玩家通过邮件原有的合同选项和确定按钮完成签约。开启自动确认时直接使用自动确认流程。
- 首次打开职员中心时，秘书按原版顺序展示六条提示，分别高亮教练区、教练招聘按钮、分析师区和分析师招聘按钮。阅读完毕后可用两个岗位各自的招聘按钮进入方法选择和费用确认。正在招聘时，相应提示高亮招聘进度。旧档若只完成过职员简介，会补看三条招聘提示。
- 首次打开球探考察时，考察提示指明选手、任务按钮和报告位置。选手和任务仍由玩家选择，报告按原配置的考察天数完成。
- MOBA 与 FPS 首次打开设施页时，五条原版提示介绍设施效果、升级入口、报价与维护费。读完后可以点设施行进入真实升级确认。
- MOBA 联赛赞助已签约，且有杯赛赞助报价时，打开经理商业页触发九条提示。提示由杯赛报价和签约入口依次切到投资代言、公关推广，最后停在推广界面。签约及付费仍需玩家确认。
- 首次打开经理训练页时，四条通用提示介绍训练方案、分工、费用与报告。MOBA 随后自动打开英雄研究并展示四条原版提示。FPS 在训练报告提示结束。两项目的「训练报告」均通往实际队务邮箱。
- 暂停菜单的「退出教程」关闭本档的后续引导，完成和退出均随职业进度保存。

## 原版依据与验收

源工程的 `UIGameMain.Open`、`UITeam.Open`、`UITeamMember.Open`、`UICalender.Open`、`UIEmailContentItemSponsor.ShowContent` 和嵌入的 `UITutorialSequence` 决定了入口和提示顺序。Steam 经理阵容和资料共用当前迁移版的阵容页，能力引导使用该页的实际页签。Unity Play Mode 专项 `ESportsClub.Editor.LegacyManagerTutorialValidation.Run` 验证真实指针点击、面板开关、实际签约、完成状态重载和旧档兼容。

原 `UIStaffCenter.Open` 触发的职员教程在 `Assets/Resources/UIPrefabs/Staff/UIStaffCenter.prefab` 中分五步，依次使用 `STAFF.WORD_1` 至 `STAFF.WORD_6`，第一步含两条文案。Unity 6 把这两条文案放在职员中心的连续开场对话中，其余四条对准现有控件。招聘列表复用原预制体内的选择按钮，实点可选中方法并进入对应岗位的费用确认。球探考察提示参考原 `LOGIN_TIP.TIPS16`。原 `EMEmail.SendTutorialSkill` 和 `SendTutorialSearch` 的发信体均已注释，因此沿用原版不发 1400／1401 的行为。

2026-12-14 用 Unity 6000.3.30f1 运行 `LegacyManagerTutorialValidation.Run`。MOBA 和 FPS 均通过六条职员文案的指针验收、四个高亮位置、两个岗位的招聘选择和取消。验收还覆盖旧档补看、完成后不再重复、退出随档保存，以及首页、赞助、赛历和实际球探考察回归。`LegacyOpeningStaffRecruitmentValidation.RunCoach` 和 `Run` 分别通过教练和分析师的发招聘、付款、候选与签约读档。日志和输入哈希位于本机 `Program/ESCUnity6/Builds/OfflineMigration-20261214-StaffTutorial/`。

设施、商业和训练分别按原 `UIFacility.Open`、`UIBusiness.TestTuturial`、`UITraining.Open` 与对应预制体的配置接入。2026-12-14 使用 Unity 6000.3.30f1 运行 `LegacyManagerTutorialValidation.Run`，通过 MOBA 与 FPS 的设施提示和升级确认，以及 MOBA 的赞助触发条件、投资代言与公关切换、训练报告与研究入口、完成状态读档和现有引导回归。`LegacyLeaguePreviewValidation` 的 `RunFacilityUpgrade`、`RunCupSponsorBusiness`、`RunPlayerTraining` 和 `RunMobaResearch` 独立回归均通过。本机日志与输入哈希位于 `Program/ESCUnity6/Builds/OfflineMigration-20261214-OperationsTutorial/`。

原 `UITraining.ShowFPS` 打开基础训练页。`UITraining.prefab` 的 `Step3_FPS` 使用同一条训练报告文案，跳过 MOBA 的研究段。四条 FPS 提示、实际报名与完成状态读档已通过 Play Mode。[FPS 专项训练与验收](player-development.md#fps-专项训练)

转会提示独立预制体 `UITutoriaTransfer.prefab` 保留三个页面的旧本地化键，序列名、步骤文案数组和高亮目标均为空。Steam Build 3483620 的转会界面没有启动该序列的直接调用。开启引导的新档实机进入转会四个页签和两种谈判表单，沿用原版直接打开的流程。[Steam 实机核对](../steam-reference.md#转会提示)
