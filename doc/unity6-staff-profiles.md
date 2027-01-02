# 在职资料、分析师任务和招聘结果

## 1 月 2 日　教练和分析师满员时的招聘

`125ff7fb` 复核 Content_StaffRecruitResult.prefab 同一按钮依次 ShowStaffDetail、SignUpStaff。UIStaffDetailCoach 与 UIStaffDetailObserver 在满岗时只给一个“确定”。现用原 Title/dialog 并按当天在岗人数和已解锁席位拦截，无须进入无法提交的谈判。确定后留在另一名候选人资料，关资料回原招聘信。资金、谈判耐心与在岗名单不变，换人入口保留。

MobaHire、FpsHire 分别覆盖简中 720p 与英文 1080p，4 段 188 次指针输入、86 图，含签满最后一席、满岗提示和后续操作。[教练](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1326/Standalone/Screens/MobaHireFull-zh-1280x720.png)、[分析师](../Program/ESCUnity6/Builds/Session-20261226/Review-02-1326/Standalone/Screens/FpsHireFull-en-1920x1080.png)、[清单](unity6-jan02-staff-full.sha256)。

## 1 月 2 日　分析师的赛区和任务折叠

`c22b3d74`。按原版 UIStaffDetail/Observer/Viewport/Content，给 team_init 的 area/Title 放回原 CupTip 图标，标题旁为原 UITips。各行使用原 hint 和 UIHint，按当前赛区对应的类型说明，切换任务或移出后隐藏。UIStaffDetailObserver 管理任务切换，UIStaffObserverAreaItem 的第 51、62 行依次映射实用型、平衡型和潜力型。搜寻仍由对应赛区和类型的候选配置决定。

原版 area、seek、investigate 的按钮都横跨标题，开场预制体仅 22.7 像素。已按原件恢复宽 441.4 的点击区和右侧箭头。原版隔离实点记录为 243、93、204 收至 33 后恢复。迁移版在搜寻进行中和三项考察进行中分别点标题，展开后检查人员和任务，再实际撤回。

[对照清单](unity6-staff-division-help.sha256) 输入 `79c11951fabc6c31`，原版 ObserverTips02、ObserverFold02 和 FPS 1080p 对应目录共 24 张。Win64 的 MobaStaff、FpsStaff 为简中和英文各 720p、1080p，另有 MobaHire 和 FpsHire，合计 10 段、896 次指针、409 张图。看 ObserverHelp、ObserverType、FoldDivision、FoldSearch、FoldInvestigations。编辑器 Staff 同输入通过，测试均静音。

## 1 月 1 日　职员还价时查看以前的反馈

`c88028b1`。按 UIContractStaff.Update / ShowSmilePosition 第 270–289 行和原 UIContractStaff 的三个下拉模板，展开月薪、期限和违约金时，已试选项旁显示本人的反馈图标，当前值仍有原来的表情。不替未试过的报价作判断。切换候选人和重新打开菜单都按本人重新取记录。

[MobaHire、FpsHire](unity6-staff-offer-choices.sha256)，输入 `915d576e41c6b6e4`，简中和英文 720p、1080p 共八段 352 次指针和 164 张图。首份报价被拒后改看第二人，未试行为空。回到第一人，分别展开三个菜单、改价、确认签约及重开。OfferChoices0–2 可查菜单实屏。

## 从空位进入招聘（2027 年 1 月 1 日）

原 `UITeam.prefab` 的两个教练空位调用 `UITeamCoach.OpenStaffCenter`，职员中心中两个教练和五个分析师空位分别通向对应地区招聘。原入口见 `UIStaffCenter.prefab` 与 `UITransferObserver`。迁移版原先只能通过另一个招聘按钮操作。现在可直接点空位的加号，未解锁的席位保留原锁定说明。委托期间可以看进展，不能重复发布。关闭职员中心后返回先前的战队名单滚动位置。

`36b70c19`。Review-01-1335、输入 `115e5835d1c58e47`。MobaHire、FpsHire、MobaStaff、FpsStaff 各简英 1280×720、1920×1080，共 16 段、968 次指针、452 图。核过费用取消、确认、倒计时、待回邮件、分析师资料与返回路径。TeamVacancy、StaffVacancy、ObserverAfterVacancy 可看名单与中心。[472 条记录](unity6-staff-vacancies.sha256)，相对 Builds/Session-20261226。

## 招聘结果中直接编辑应聘者（2027 年 1 月 1 日）

原 `UIStaffDetailCoach.ShowStaffEditPanel`、`UIStaffDetailObserver.ShowStaffEditPanel` 及两张原卡的编辑按钮均可打开 `UIStaffMemberEdit`。按其 Open 和 LoadInformation 的路径，收到应聘邮件后点击教练或分析师头像，可改当前候选人的姓名、国籍及头像，取消则原样返回。确认后邮件、出价页、拒绝后重谈及签约读回采用同一人。校验目标和来信状态，避免切换候选人后误写，未送达的应聘不可编辑。

提交 `773ac7da`。Review-01-1227，Career 输入 `34fcd07213bc0392`。MobaHire、FpsHire 简英各 720p 与 1080p，外加 MobaStaff 英文 720p、FpsStaff 简中 1080p，10 段共 386 次指针、202 张图。核过印度教练和南非分析师。[216 项本机校验](unity6-applicant-profile.sha256)，相对 `Program/ESCUnity6/Builds/Session-20261226`。

12 月 30 日，UI68、UI69。代码 `befbf3d`、`c2a4349`、`26545d9`。`29dd448` 修复 1080p 分栏标题。前一步的名册、改名与城市委托见 [UI67](unity6-staff-roster.md)。

## 从人员中心进入

- 分别点教练和分析师头像，展开原版职员资料。检查到期日、解雇费用、培养能力、培训项目、考察能力和赛区。续约沿用职员合同版式，开档时未到最后 90 天，仍能看条件，不能提交。
- 分析师任务可打开搜寻、撤回及队员考察。测试了有三项考察时取消和确认，读回已停止的任务。解雇教练后，仍能按本人 ID 进入分析师资料及编辑，避免列表空缺导致串人。
- 教练选取的编辑器回归经由研发申请，实际更换导师，校验熟练度和计划回显。分析师列表以原版滚动区的条目为准。

## 从结果邮件进入

- 双项目各准备一个空缺。MOBA 招教练，FPS 招分析师。测试建档阶段解雇、委托、到期、序列化并加载结果。打开第 302 类邮件后，头像只看资料，招聘按钮再谈合同。未入职者不能编辑、续约或派任务。
- 关信再点“必须回复”，回到原邮件且日期不动。选择低报价被拒，核对耐心、尝试过的条件和重开及读档后的状态。依据该职员喜好调整薪资、年限、解约金，确认接受，检查不能重复签约、资金、读档后的在任名册与剩余候选人，再取消和确认结束招聘。
- 界面点击通过 Win64 进程内的事件系统。岗位、考察任务和候选人来自准备好的独立存档，合同下拉值由脚本赋值。未测所有赛区和职级、每种满编与续约结局、手工键盘输入、不同 DPI。

## 对照和证据

- 原版 3483620 隔离副本 16 组，共 208 张图。NativeUI/Test 中 StaffRosterProfileF 关注资料、任务和报价，StaffHiringB 关注邮件及谈判，中文 FPS 1080p 改用 StaffHiringC 补上首次未落盘的拒绝反馈图。仅推进职员管理器两次制造招聘结果。原版有统计组件初始化报错，由采集器在截图后结束副本，只作为可见界面样本。头像、随机姓名、货币和日期不要求相同。
- 同一 Unity 6 输入 `efba3a78b3877726`，Review-30-0203 下 MobaStaff、FpsStaff、MobaHire、FpsHire 各跑简中、英文及 1280×720、1920×1080，共 16 次进程、832 次指针操作、408 张图。结果文字校验完整字符数。此前发现遮挡、单颗星、拒绝表情、接受提示裁字，均以修订后结果为准。
- 在编辑器内发现邮箱缺少 CanvasGroup 时的对象判断异常。修订输入 `cd0001cb5e1220b1` 通过职员与关系 7 项。在修复签约提示裁字后，输入 `d357fd3d0a5ceb69` 再过 StaffAnalyst、StaffCoach、StaffMail。随后在 1080p 发现四个分栏标题排版后为空，按高度适配并校验可见文字。最终桌面输入包括下一组未挂接的研发邮件资源，未发现空标签提示。
- [SHA-256 清单](unity6-staff-profiles.sha256) 以本机 Program/ESCUnity6/Builds/Session-20261226 为基准。仅提交校验信息。UI 两条的范围限于上述路径。A13 仍有少见分支待补。
