# FPS 判胜瞬间的暂停和恢复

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
