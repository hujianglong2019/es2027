# 研发技巧、禁选回流与比赛（12 月 30 日）

## 如何操作

禁选完成后点“返回俱乐部”。训练的技巧研发与邮件内的“查看研发”都会进入原版训练页。在选手的技能列表中，绿色为当前装备，橙色为预选。点击另一张适用卡片，再点带英雄名的“装备”。返回收件箱，关信并继续比赛。单击卡片只预选。无可用禁选时，从同一位置进入“技巧对比”。没有匹配的英雄、阵容已变或比赛正在进行时，不允许改动本局选择。

## 对照与差异

原版 UITeamTacticsDevelopSkill 展示两列技能，UIHeroSkillItem 绑定 UISkillDetailHint，悬停时弹出 UISKillDetail。恢复技能、克制与被克制、剩余隐藏次数和移出收起。容量数值原来在提示框内，移到原进度条右侧常显。预选与确认装备属于迁移版的俱乐部扩展，按钮复用原版遗忘按钮，保留原训练页、原选手和卡片位置。对比页仍使用适配布局。

- 通用技能没有唯一的英雄熟练度。未指定英雄时按原版星级显示基础效果，并提示选择适用英雄。指定英雄后按本局熟练度与士气显示。中英文双效果长文本按高度撑开，克制行一起下移。原版效果描述与战斗逻辑不一致时，数值与时间按现有比赛计算显示。
- 原版路径相对 `Program/ESCUnity6/Builds/Session-20261226`。NativeUI/Test 下 ChineseSkillA、EnglishSkillA 及各自的 1080 后缀目录保存 Skills、Hint、Exit。原版 3483620 的四组来自隔离副本，只作为开局悬停参照。正常退出和音频不在该对照内。
- Win64 代码 `43e7f29`，输入 `d5831460fc6432f6`。Review-30-0246/Standalone/Screens 下 MobaResultSkill1、MobaResultSkill3、MobaResultForgetHint 与 MobaSkillsHint 对应通用、专属、遗忘及禁选后预览。MobaSkillsSelected、Equipped、Resumed、Finish、Replay 和 NextGame 对应选择、确认、返回、过场、录像及下一局。每个节点有简中和英文的 1280×720 与 1920×1080。原版和新版的选手、语言内容与随机阵容可以不同。
- MobaResult、MobaSkills 共 8 组、248 次指针操作、176 张图。MobaSkills 通过标题载入真实杯赛的隔离样本，禁选后在测试副本按当局英雄准备一份研发成果，使用正常邮件与学习逻辑。核对恢复档中的英雄、技能序号、比赛输入、真实结算、回放与下一局。本项没有验证自然等待数日恰好在禁选后完成研发。
- 第一轮恢复通用技巧基础值时遗漏了禁选的选英雄提示，MobaSpectate 指出该问题。修正后输入 `7501cd7ed3634658` 的 MobaSpectate、MobaResearch 均过。旧截图只代表各自构建。SHA-256 见[本机证据](unity6-equipped-skills.sha256)。

申请、教练与遗忘另见[原版研发页](unity6-moba-research-native.md)，满容量替换见[成果邮件](unity6-research-mail.md)。仍需核对附加对比和放弃界面，以及换人时的所有失效组合。

## 12 月 31 日，满容量时换装新技巧

`6af5f7e` 已随 `a01d3e6` 集成。现可在满容量的研发项目内选定要忘记的技巧，核对影响，取消保留旧项或确认学习。确认后列表定位到新技巧，可装备并回到本场。覆盖中途取消、替换已装备项、存读恢复和真实比赛结果。

- `Review-30-2352`，Visual 输入 `bbea6a223fd46868`。MobaSkills、MobaResult 各过简英 720p 和 1080p，共 8 段、328 次指针、204 图。抽看四组 ReplaceWarning 和 ReplacementEquipped。容量边界使用测试准备的研发成果，未计作自然完成的赛季。
- 第一轮测试机未带齐杯赛样本。按已验证样本补齐并核对哈希后重跑。失败日志与测试启动器一并计入 [217 项清单](unity6-moba-replacement.sha256)，相对 `Program/ESCUnity6/Builds/Session-20261226`。
