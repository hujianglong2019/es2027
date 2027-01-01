# 杯赛、奖励和退役表实屏复核

## 1 月 1 日　报名与放弃前确认

`ddf8f1be`。对照 UIEmailContentCup.Confirm 和 ConfirmCallback，在勾选杯赛后点报名或放弃，先用原 Title/dialog 显示赛事名单。取消后保留选择及滚动位置，确认后才处理原信。空选择或纯通知按原路径处理。

Review-01-1405 简中 720p 第 30 图后，点第 5 行只命中 Registration Choices。原 Select 的 Image 被禁用，仅右端约 49 像素接收点击。改用 283 逻辑单位的透明热区，问号和赛事图标仍可独立操作。保留原实点及等待时序。

Review-01-1407，`ed4349124a769654`。MobaDraw、FpsDraw 双语双尺寸共 8 段，456 次指针、264 图。隔离编辑器 CupMail、CityCupRegistration 同输入通过。见 EntrySkip、EntryConfirm 和 EntryDrawn。[清单含首次失败](unity6-cup-entry-confirm.sha256)。

## 1 月 1 日　报名预览及未入围的满员签表

- `6007fdbd`。按 UIEmailContentCup:67 → UIEmailContentCupSignUpItem.Register → UIEmailContentCupSignUpDetail，接回问号和悬停详情。移开收起，拖动和滚轮仍给原列表，点击图标能查赛程。简英重读时保留选择，不提前报名。501 的一、二、三至四名奖金分别为 30,000、18,000、6,000。隔离 Editor 的 CupMail 输入 `81c69a25717feddb`，[12 张原尺寸图与文件](unity6-cup-mail-pointer.sha256)。
- `6cfe4118`。原 EMGame:1622–1670、EMEmail:604–616 和 UIEmailContentCupSignUpItem:54–72 在报名信开启、赛事已满且没有资格时仍能看分组和赛程。恢复锁定行，允许空选择确认一次。未结算、未开启的世界赛和关闭邮件时不发信。旧档无该记录时不补造。
- 第一次样本只结算 AI，缺玩家春季赛，重读被赛季校验拒绝。修正样本，保留完整校验。CupMail 在 `9901eea78e4d937f` 通过，核对 MOBA 10 队和 FPS 8 队、夏季归属、待回与确认后重载。registration-locked-moba-zh 和 registration-locked-fps-en 见[14 图及文件清单](unity6-cup-qualification-mail.sha256)。这两次为隔离编辑器 Play Mode。

2026-12-29，在隔离目录对照原版运行程序和 Unity 6 Win64。根目录为 `Program/ESCUnity6/Builds/Session-20261226/`，见[逐项 SHA-256](unity6-cup-mail-decider.sha256)。截图和日志留在本机，旧存档、自建场景及原始日志不入库。下列已验限于列出的路径，尚未对外发布。

## 当天的比赛与来信

| 路径 | 原版实屏 | Unity 6 开发版实点及差异 |
| --- | --- | --- |
| UI28 经理 FPS 半决赛，杯赛子页 | NativeUI/Test 下四份 *FpsLabSemiA*，注入同场景。CupLocked 锁约，CupSelection、CupChanged 解锁后换到第二份合同。 | FpsCupDecider 打到 1 比 1 的决胜图，显示锁约及两份战报。补回原 UICenter 顶栏、关闭按钮。关掉重开，地图、比分、赞助选择保持。加宽比赛日英文标题，保留战报、奖金和详情扩展。 |
| UI33 经理杯赛结算 | 四份非 FPS 的 *CupMailC*，以已写入当季名次的上海杯冠军生成次日信，原版显示 60,000 奖金、275,000 赞助和 40 积分。 | WorldEntry 打开跨年经理档，查上次参赛、两本明细、回原信。按旧信的报价编号展示两笔以内赞助和各自实收，未知来源保留金额。两行指向同一笔合并入账。CupClaims 模拟当天两笔未领，实点确认、下一封、返回，恢复档核对只入账已确认的 58,000 和 20 分，保留原手动档。 |
| UI56 经理赛季退役名单 | *CupMailC* 的 RetirementOriginal，包括四份 FPS 对照。原版样本注入五名退役者，核位置、风格、国旗和表头。 | FPS-save 后 ClubHistory 进入退役表，滚动、排序及返回。四进程同一批 111 名退役人员的国籍顺序一致，参见[跨进程核查](unity6-home-history.md)。 |

原版和迁移版均覆盖简中、英文，1280×720、1920×1080。使用原版场景与相同操作对照，不要求不同联赛、赞助商、赛季或人数的金额与名单相等。保留真实队名和玩家起名。原版个别标题截断、资源键外露、隔离副本的发送人缩略图异常不照搬。UI33 只覆盖经理秘书信，不推及选手信。迁移版保留可读性调整、合计、连续确认及查账操作。

## 版本边界

- Visual 与 ProbeQA 的输入为 `9a454a74c1bdaee4`。Review-29-1007/Standalone 有 18 次独立进程、309 次指针操作和 76 张截图。CupMail、CupSponsorBusiness、Claims、FpsMatchMail 通过。
- 首次 CityCupRegistration 在上海同日四场暂存选禁时无法再进日历，失败日志也列入清单。修正为允许在首页重新进入暂存场次，仍禁止在选禁界面上叠开页面。合入故事档指令后 Teams 输入 `7522f24678c66608` 重跑 CityCupRegistration 和 Tutorial 均通过。上述 Win64 截图早于最后这处修正，不能替代新包冒烟和全量回归。

## 2026-12-29 世界赛详情复验修正

此前 Review-29-1007 的 WorldGroups 画面被缩进邮箱左侧列。原脚本只检验打开、返回和数据，撤回该图的视觉通过结论。改为从俱乐部全屏杯赛窗口查看原版概况及赛程。以 [Review-29-1543 双语双尺寸实测](unity6-cup-schedule.md) 的 WorldOverview、WorldTeam、WorldGroups、WorldBracket 为准。
