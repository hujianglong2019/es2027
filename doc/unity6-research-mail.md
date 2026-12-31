# 原版研发成果邮件与领取（12 月 30 日）

从收件箱的选手分类打开完成信。信内可直接学习或领取。容量不足时，按钮变为“腾出容量”。“查看研发”打开该选手的原版研发总览，待处理的项目卡可以查看研发对比、学习或放弃。关闭总览或从信中打开的遗忘窗口后回到原信。离队选手保留历史，禁止把另一位队员的详情当成当事人。

## 对照范围

在隔离的原版副本里，用原邮件管理器投递两种 MOBA 成果和两种 FPS 成果，经过收件箱选信并滚动到底。对照原版 Email_Content 的 Content_PlayerResearchFinished 和 Content_PlayerResearchFinishedFPS，复用信纸、分区、头像、图标、星级、单项与多项熟练度、材料栏。简中和英文各测 1280×720 与 1920×1080。每一组合保留四幅正文图和日志，共 32 图和 8 份日志。原版用构造好的完成数据，不能证明原版自然推进或退出无异常。

迁移版在独立 Win64 测试目录准备研发项目，走完成、存档、继续、选信、操作与读档。每种项目三个结果。两种语言与两种分辨率交叉覆盖，共八组。检查正文可见字数、成果状态、选手选中、项目卡、遗忘前后库存和重载后的重复领取保护。

- MOBA 通用技巧带来多名英雄的熟练度变化，专属技巧覆盖单英雄变化及不提升。容量不足时，用同名技巧的多份库存验证取消、过期列表拒绝与确认。只遗忘选中份数，同时学习新技巧。
- FPS 直接领地图理解、在 45 份已满时换一份、满技巧容量时遗忘再学。报告按实际消耗显示同图理解、M4 与探身理解。地图提升记录完成时的前后值。
- 用户取消时不损失成果。放弃在对比页单独确认。新档在项目完成时保存变化，后续遗忘不改写邮件。旧档缺少这组数值时不推算历史变化。原版字段外露与星期分组差异见[语言记录](unity6-localization-review.md) L087、L088。

## 复核

Win64 测试与 MobaResearch、PlayerTraining 使用同一输入 `b5545b16b78c18f2`。独立的 MailboxTimeline 使用 `9e436bdb8c04fe04`，验证周日、下周一及跨月历史记录。摘要见 [SHA-256](unity6-research-mail.sha256)，相对路径从 Program/ESCUnity6/Builds/Session-20261226 起算，原图、日志与测试档留在本机。复建时在隔离检验版执行 MobaResult 与 FpsResult，检查每个项目的 Letter、Progress、Materials、Pending、Collected、Overview 与 Home 节点。

原版申请页另见 [MOBA](unity6-moba-research-native.md) 和 [FPS](unity6-fps-research-native.md)。额外的研发对比、放弃确认仍使用适配布局。本次没有覆盖 MOBA 当局装备、选手转会后所有历史邮件、常规包的完整鼠标操作及全部旧档来源。UI11、UI12 保持局部通过。

## 12 月 31 日复核 · 满容量、放弃和装备

源码 `bdce41f7`。两个项目都沿用原研发总览、完成信和遗忘窗口。点待领取的卡片可对比，MOBA 展示基础效果，FPS 可以前后查看同一选手的历史卡。查看记录不会再次结算。对比与放弃说明沿用原卡片、标题、模糊底和确认框，是为区分后果增加的适配内容。

- 直接从完成信领取或进入对比页。容量不足时先按地图、FPS 技巧、MOBA 技巧各自的单位说明缺口，确认后选择遗忘项。取消仍可从原信领取。
- 放弃单独确认，标明选手、项目及损失，涉及英雄理解时列出实际消耗。取消不会丢成果。确认后不能重复领取。原版对话框的文字与分支差异见 [L158](unity6-localization-review.md)。
- 旧 `Train/UITraining.prefab` 的研发入口绑定 SkillAdd 和 OpenResearch。`UITeamTacticsDevelopResearch.Show` 读取 researchesNew，ResearchNew.IsSkillResearch 为真，旧理解研发发信路径也已停用。核对原版 ResearchBase 实屏后，训练页保留技巧申请、英雄理解数值和实际消耗，未把旧理解研发脚本当成单独的可用按钮。

证据位于 `Program/ESCUnity6/Builds/Session-20261226`，下列各流程均含简中、英文的 1280×720 和 1920×1080。

- [原版](unity6-research-overflow-original.sha256)在 NativeUI/Test 下以 Chinese 或 English 开头，目录为 Overflow31 或 FpsLabOverflow31，高清目录另加 1080。隔离副本构造满容量，八组 72 图，检查 Result、Overflow、Cancelled 和 Forget。代表界面分支，不计自然养成。
- [Win64 完成信](unity6-research-confirm.sha256)来自 Review-31-1254/Standalone，指纹 `2f64bec8900a4332`。MobaResult、FpsResult、MobaDiscard、FpsDiscard 共 16 段 440 次指针操作、316 图，含 Compare、Capacity、Choose、Confirm、Collected、Warning、History 等状态。同源 MobaResearch、PlayerTraining 编辑器专项通过。
- [本局装备](unity6-research-equipped.sha256)同一隔离包 MobaSkills 四段 216 次指针操作、116 图，复核选手学习、满容量替换、装备带入、录像和下一局。
- 申请入口另见 [FPS 原版对照](unity6-fps-research-native.md)、[MOBA 原版对照](unity6-moba-research-native.md)，技巧装备见[操作记录](unity6-equipped-skills.md)。

## 13:07 版 · 从训练进入研发

`a6793675`、输入 `75d6bb0c4500c63d`，在 `Review-31-1307/Standalone/Screens` 查看文件名末尾为 `-{zh或en}-{1280x720或1920x1080}.png` 的截图。八段读档流程合计 569 次指针操作、169 图，含其余管理、训练和建议操作，主线记录重叠的两段不重复计数。[日志与图索引](unity6-research-entry.sha256)

| 入口 | NativeUI/Test 原版，Chinese 或 English 前缀，高清目录加 1080 | Win64 隔离包 |
| --- | --- | --- |
| 训练 → 技巧研发 → 选手、英雄、技巧与教练 → 遗忘 | Research 目录的 ResearchBase、ResearchNew、ResearchHero、ResearchForget | TrainingResearchOverview、TrainingResearchNew、TrainingResearchSelector、TrainingResearchHero、TrainingResearchCoach、TrainingResearchForget |
| 训练 → 研发 → 地图、技巧、教练与遗忘 | FpsLab 目录的 TacticsDevelopFPS、FPSMapKnowledgeResearch、FPSMapSkillResearch、FPSMapSkillForget | FpsResearchHome、FpsResearchMap、FpsResearchSkill、FpsResearchCoach、FpsResearchActive、FpsResearchForget |

两种语言与两档分辨率均复核原版选择区、右侧人员、底部动作、取消与学习。未见挡点击、关键文案裁切或错误扣费。原版直接调起 FPS 预制体时有内部文本键，沿用 [L037 的处理](unity6-localization-review.md)。申请、成果与本局装备分别按上述版本及受控状态核验，不代表在同一自然赛季中走完全部组合。
