# 球探考察的俱乐部与选手长名单

## 入口及对照

经理 → 转会 → 球探考察。原版转会选手列表的 `TeamMember/Scroll View` 使用遮罩、纵向滚动条和每条 60 的高度。原版[分析师任务](unity6-analyst-desk.md)和[三个考察位](unity6-analyst-slots.md)有各自的入口。按联赛浏览俱乐部、选人和跟踪任务的三栏总览是迁移版扩展。

- 原来两份名单分别按队数和人数均分空间，人数越多，行高越小。本轮直接实例化转会页的滚动容器和滑块。两栏独立滚动，选手、国旗与关注开关共用同一份内容。
- 关注未选中的末行不改变当前资料和滚动位置。跨队定位和从考察位打开人员时，选中行自动回到可见范围。原有玩家编号定位和离队后选择仍由原逻辑处理。
- 这次未改原版交易价格、技能、球员生成、转会窗口与存档格式。

## 验证范围

`af42931c` 输入 `725d28dd7b53305b`，MarketRoster 通过。隔离 Win64 `Review-31-0730` 中的 PlayerMarket 与 FpsMarket 实走简英 × 1280×720、1920×1080，共 8 段、992 次指针、536 张图，计数涵盖整条市场路线。对照 Screens 中各项目的 Rivals、RivalLast、SlotsFull、SlotConfirm、SlotsAfter。

- 滚轮经真实命中的行向下滚动，选末队，滚到最后一名选手。对其关注、恢复关注状态，检查未跳到队长，再点末名打开匹配的资料卡。验证姓名与关注控件纵向对齐，回首队可见第一名选手。
- 这些样本包含首发和替补。超长自定义名与其他季节的数据不从本次 Win64 的结果外推。跨赛区与升降级另查 ListedTransferFilters。
- [549 项校验表](unity6-scout-desk.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`。

## 12 月 31 日　赛区和合同补测

同一输入 `725d28dd7b53305b` 的 ListedTransferFilters 在 Play Mode 跑完 MOBA 和 FPS 的名单、球探、跨赛区接洽、自由选手与预签、宣传、空缺及续约检查。挂牌筛选、购买与重读通过。Tutorial 另核经营赞助、训练研发、报告及已完成引导读回。属于流程检查，桌面范围沿用上文。

[源文件清单和两份日志校验](unity6-scout-divisions.sha256)相对 Program/ESCUnity6/Builds/Session-20261226。
