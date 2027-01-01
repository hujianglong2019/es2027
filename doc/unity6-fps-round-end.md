# FPS 判胜瞬间的暂停和恢复

## 1 月 1 日　从投掷与 C4 记录返回观战

`a2b00da0`。15:22 普通版中，看落点或安包时，列表关闭后鼠标下方突然出现队员或装备，可能覆盖所选选手。现在保持事件的定位，指针真实移动后恢复姓名、装备、技能和采购悬停，直接点击仍可固定。首次验证在画布更新前检查了装备。改在更新后的同一位置测命中，并检查横移一个像素。

[16:23 同源隔离测试](unity6-fps-replay-focus.sha256) `992a2f7a6921f064`，FpsCupDecider 简英双尺寸，另两组 FpsPeriods、两组 FpsArchive，8 段、778 次指针、366 图。普通包实际鼠标复测另计。

## 1 月 1 日　战术到点后架枪

`e79de2fa`。从 MoveTactic.cs:78–81、104–107 取原战术瞄点，并保留 CSPlayerCondition.CanAttack 的可见性和距离条件。1,420 条动作逐项核对，Dust2、Cache、Mirage、Train、Inferno 分别有 114、71、65、48、59 个瞄点。4 处瞄点与站位相同，沿用原方向。等待时显示瞄准方向，交战和离开掩体后按当前动作恢复。保留历史录像原有朝向及摘要。

[五图实测](unity6-fps-tactical-aim.sha256) Review-01-1435 `29d98cb57b6fb92a`，FpsPeriods 简英双尺寸及 FpsMatch 英文 1080p、FpsOpening 中文 720p，6 段、603 次指针、243 图。Dust2 中核对 31 条等待 2–20 步的动作。Editor 的 FpsPresentation 旧检查把走位当成交火偏移，保留首次失败记录。仅改验证后 `5cc356b8b2c1ccf8` 下 FpsPresentation、Replay 均通过，保留方向、坐标、交火与脱战归位断言。

## 1 月 1 日　实战和录像中的连续走位

`f51d77a8`。CSGame.cs:307、CSPlayer.cs:220 → CSPlayerMoveAndRender.cs:89–104，CSGameManager.cs:59、570。按每步 0.25 秒和当前倍速移动非交火的存活选手，姓名、点选位置、跟看圈及 C4 进度一起移动。跨多步只衔接最后两步，暂停、换边和主动跳转保持当前状态。模拟胜负及存档不变。

Review-01-1420，`e2f1f21dbc3e24bf`。FpsPeriods 简英 720p、1080p，实点暂停和二倍速，核 0、25%、50%、75% 的位移以及跟看位置。FpsMatch 英文 720p、FpsOpening 简中 1080p 均按真实交火状态核对画面，不把过渡帧偏移算作交火。6 段通过，563 次指针、223 图。见 FpsPeriodsMidStep、FpsPeriodsReplayMidStep16 和[清单](unity6-fps-animated-movement.sha256)。

## 1 月 1 日　暂停后跨页查旧事件

`1ad88d25`。原 CSUIGameLogger.Update 在暂停后允许查看较早事件。滚轮到边界或拖动后松手可跨页，继续观战后回到最新记录。Review-01-1254 的 FpsPeriods 从 29 页上滚到 28，回到 29，再拖动到 28。EarlierPlays 保留 28/29、跟看选手与战局。简英 720p 和 1080p 共 4 段，304 次指针、104 图。输入 `30c24cf21c125d56`。[清单](unity6-fps-previous-plays.sha256)。

## 从名单跟看一名选手（2027 年 1 月 1 日）

按原 `CSUIPlayerInfo.PlayerSeleted` 与 `PlayerUnSeleted` 的交互，鼠标移过名单后离开，行框与地图标记继续跟随这名选手。悬停地图上的另一人可暂时查看，离开后回到先前那位。点击固定优先，再次点击取消。第 16 回合回看单独保存选择，不影响实况。

提交 `ee8de206`。Review-01-1228，Visual 输入 `331d14e7ff91ea3c`。FpsPeriods 简中和英文分别在 1280×720、1920×1080 通过，4 段有 304 次指针、100 图，核看 Hover、Follow、ReplayHover16、ReplayFollow16。[108 项校验](unity6-fps-follow.sha256)，相对 `Program/ESCUnity6/Builds/Session-20261226`。

## 2027 年 1 月 1 日 地图安拆包进度

`c71df8e2`。依据原版 InstallC4、DefuseC4 和 CSGame，红条为安包，绿条为拆包。安包、带钳拆包、无钳拆包分别在第 3、5、10 步满条，下一步才提交结果。只读当前动作，不重算比赛。

Review-01-1209 英文 720p 有条无字。修正后 Review-01-1212 的 Visual 输入 `f7a7842d4337c50e`，FpsPeriods 简英、720p 和 1080p 四段共 280 次指针、84 图，含满条未结算和拆除或爆炸后的胜负反馈。Editor FpsPresentation 另核时序。未将实图推定为两种工具都出现。[94 项校验](unity6-bomb-progress.sha256)含修正前一图，路径相对 `Program/ESCUnity6/Builds/Session-20261226`。

2027 年 1 月 1 日，`caaad896`。原版 CSGameManager.GameSim 在胜负判定后等待一秒再进入回合结算。旧版只在 C4 动画期间停留。现在实况允许在这个窗口暂停并选人，恢复后只触发一次回合复盘或预约的局间采购。倍速不压缩等待。胜方提示不拦截点击。快进整场和录像沿用原路径，未变更模拟或弹道。

隔离 Win64 `Review-01-1153`，输入 `4dabdd33593a06f4`，6 段、562 次指针、260 图。[270 项摘要](unity6-fps-round-end.sha256)相对 Builds/Session-20261226。

- FpsPeriods 简中 1080p、英文 720p，固定生成阵容，常规打至 15 比 15，经历换边、加时和终局。由测试按分段时间推进，判胜累计 0.875 秒仍在战场，满 1 秒进入回合复盘。加时最后一局暂停输入 6 秒不结算。逐类保留全灭、爆炸和拆弹；未在本场抽到超时。对比局间与重播换边画面。
- FpsOpening 简中 1080p 和英文 720p，FpsMatch 简中 720p 和英文 1080p。四倍速实况实点暂停，查看并取消固定选手，保持判胜提示和预约，恢复转入商店。不是面向所有 CPU 的性能测试。
