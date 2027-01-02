# 经理 FPS 研发 · 12 月 28 日

## 1 月 2 日　研发换图及项目中途查人

5522cbec 按 UIFPSMapKnowledgeResearch、UIFPSSkillResearch、UITeamTacticsDevelopSkillFps 的点击顺序恢复换图回二星、换材料重选首项技巧和可用教练、切人清地图筛选。材料不够时隐藏失效教练和摘要，研发中不能再次派工。简英存读 3 段 113 次输入、24 图，输入 `24752706da4d98a7`。[不足时的空状态](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1351/Standalone/Screens/FpsResearchSkillShortfall-zh-1280x720.png) · [34 项校验](unity6-jan02-research-switch.sha256)。此部分已入 14:12 普通版。

5acebaa2 后续接回 UITeamTacticsDevelopFps 的 Item/Doing/Member 和 Coach。点头像或姓名开资料，点卡片中部仍开项目。教练续约返回不改左侧选人。地图项目没有教练，到期待领时查人不自动领取。原赛后材料掉落只在编辑器打开，本次未引入。[选手](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1412/Standalone/Screens/FpsResearchProjectPlayer-zh-1280x720.png) · [教练](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1412/Standalone/Screens/FpsResearchProjectCoach-en-1920x1080.png) · [到期待领](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1412/Standalone/Screens/FpsResearchProjectReady-zh-1280x720.png)。输入 `7adce1cc1d42efe2` 独立保存和简英重载 3 段 143 次输入、30 图，[40 项校验](unity6-jan02-research-projects.sha256)。查看项目成员晚于 14:12 包。

## 1 月 2 日　从完成信批量腾出地图容量

`78b4206d` 补回满容量从邮件领取时的多选与全选，确认前核对库存，取消不扣，单项对比仍只替换一个。45/45 时全选后取消，再[选两份确认](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1315/Standalone/Screens/FpsResultConfirmMapPair-zh-1280x720.png)并领取一份，读回一级 43 份、二级 1 份，共 44/45，原信不能再领。

FpsResult 简英各 720p、1080p，FpsDiscard 简中 720p 与英文 1080p，共 6 段、358 次指针输入、174 图。[清单](unity6-jan02-fps-map-mail.sha256)。晚于 13:14 包。

## 1 月 2 日　从对比页腾出容量

`c59bbf66` 沿实际入口查到两个分支。直接从完成信腾出容量已用 UIFpsSkillForget，从研发总览点项目进入对比，再点领取仍会打开自制列表。后一条也改用 UIFpsSkillForget 的选手、地图、技巧、分节和确认区。

- 达到 45 份的地图理解按原版一份一张卡。点击另一张会改变选择，只扣当前选中项。超过上限的存量保留按组计算，避免遗漏第 45 份以外的内容。
- 技巧卡保留地图图案、技巧和进度条，另列等级、占用、领取后的用量与 AK47 加成变化。跨页保留选择，取消确认保留草稿，关掉替换页清除草稿。分页、兑换和额外的用量预测属于移植扩展。
- [Win64 专项](unity6-fps-research-exchange.sha256)输入 cee536f225db9c9d。FpsDiscard 简中、英文各 720p 与 1080p，地图 45 → 44 加 1 份二星，技巧次页选中、回翻、取消、确认与重读。FpsResult 另验原完成信入口，简中 720p 和英文 1080p。共 6 段、314 次指针、136 图。满库存用独立测试队伍构造，未改正式比赛产出，超上限旧档未实测。
- [Training](unity6-training-jan02.sha256) 输入 da9fc392c04200ee 同时含商店、MOBA 排名和 FPS 研发改动。原料、耗时、教练、两种地图材料择一、跨页选技巧、取消、换取及读档通过。Editor 使用 -noaudio。三份清单基准目录均为 Builds/Session-20261226。

## 1 月 1 日　教练在申请页显示自己的资料

选教练时同步显示该教练，关资料不撤销选择，回选手区恢复选手。[实机证据和仍待核对的范围](unity6-ui-secondary-pages.md)。

基础训练中点 FPS 研发，先显示地图熟练度、队员、地图与技巧理解、已学技巧和进行中项目。点项目查看本人详情，从邮件进入保留领取和腾出容量流程。保留「研发对比」作为额外入口。

## 还原与修订

- 转换 UITeamTacticsDevelopFps、UIMapKnowledgeResearchFps、UIFpsMapSkillResearch、UIFpsSkillForget。原资源的磁贴、选择框、竖向滚动、地图、进度条、教练、选手资料和筛选都接入现有存档。FPS 研发会与 MOBA 一样收起首页建议并虚化背景，关闭恢复训练。两种模式共用分节表单。
- 地图理解收取指定地图低一星 15 份，7 天。技巧页依次选择已有地图理解、技巧和教练。11 组各五级。原版脚本过滤地图时没有同步删除计数列表的首项，实际收取一份同图同星地图理解、星级数份 M4 理解、二的星级次方份探身理解。以二星为例，实际消耗分别为 1、2、4。保留原程序扣法，未改成只看配置表。
- 遗忘时地图理解按份，其他理解按整组，已学技巧按下标。确认前复核数量和技能快照，整批失败不改动。点击相同技巧的第二张地图不会误删第一张。二次确认可取消。
- 地图熟练度按队员在该图已学最高技巧等级计算，联赛均值按队伍平均。原版综合栏传入五图之和并沿用五星刻度，且把本队总值也传给平均线。现分别使用五图均值及联赛均值，避免溢出。容量条按每格十点显示，部分格按剩余比例裁切。
- 参考 EMCompetitionMatch 的 FPS 理解产出。原代码只在 UNITY_EDITOR 下循环 100 次，未向新开的正式存档发放这批材料。库存不足时显示空态和原因。旧档能否逐一带入这些字段应按导入样本另验。

## 证据与边界

输入 3797dc9157c91402。Training、MobaResearch、Communication 三组通过。常规构建、隔离测试构建和三组 Play Mode 的输入清单相同。测试版存档为独立产品名，新建经理再分进程重载，FPS 研发使用另建的内存阵容补入指定材料。简中及英文各跑 1280×720、1920×1080，实点地图筛选、错图与错星、立项、重复提交防护、查看项目、无材料、选技巧与教练、遗忘取消与确认。另验证被改变的库存不允许部分扣除，快照恢复后保留两个项目和正确的同名技巧。MOBA 四组重跑覆盖共用表单。

[84 张图片的 SHA-256](unity6-fps-research-native.sha256) 相对本机 Program/ESCUnity6/Builds/Session-20261226。24 张原版参考在 NativeUI/Test 的四个 FpsLab 目录，使用隔离原包直接打开预制体。Review-28-1632/Standalone/Screens 有 36 张 FPS 新界面、24 张共用表单的 MOBA 复验图。首轮实点通过后从图片发现模糊、首页建议、容量条以及英文标题问题，已在本轮重新截图。首个混合批次先保存 FPS 再点「继续」尝试加载 MOBA，命中了最新的 FPS 槽。这里按各项目先存后读顺序重新独立执行。

原版入口通过隔离调用确认。历史结果和腾容量仍有适配版对话框，长名单、多教练及所有旧档导入未全覆盖。此项不等于完整桌面验收。
