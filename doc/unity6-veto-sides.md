# FPS 选图、刀局和首回合

## 1 月 1 日　禁选时可读五张图名

对照 UIFPSBanPickMapSelectingItem.Show 与旧卡片，图名随地图绑定，原版 name 与 Ban/Pick 的纵坐标仅差 0.9。实屏上按钮把五张图名盖住。7a6cae0b 将候选缩略图由 150 调到 136，独立一行放原名，保留禁选按钮范围和上方选中图。

[2158 Visual](unity6-fps-veto-names.sha256) 输入 7cdd4676c3a9ee2c，FpsMatch 两种语言及两档分辨率，共 4 段、508 次指针、240 图。核对 FpsMatchVeto、VetoRating、Selection，逐张检查完整字符、边界、按钮、战术对比与后续实点。

12 月 30 日 07:52 版 `e8e18d6`，输入 `c61bb369cba193c6`。入口为经理 FPS 日历 → 联赛首战 → 备战 → 开始比赛。UI46 覆盖首场 BO1，其他对局组合另验。

## 还原与扩展

- 选图界面清除透出的主页和车场，双方首发按赛前士气显示角度、颜色。悬停我方选手显示能力与潜力，移出收起。
- 原版成员按钮禁用。沿用现有扩展，仅本队可调整首发。比较两个位置的能力、错位影响和赢球奖金，取消保持阵容，确认后更新阵容及强度。再次换回，仍停在原来的禁选轮次。
- 禁一图，保留进度并返回备战，再进首战核对禁图标记。战术对比可分别切换双方阵营，关闭后返回。锁图再备战，直接进入该图刀局。
- 刀局实屏显示选定地图和两支队伍的模糊背景。恢复被透明初始值隐藏的彩色选边图标。战术对比既可返回也可预选。换边清掉旧战术，保留首轮设置选项。

## 复核

原版和 Win64 简中、英文 720p、1080p，四组均核对。[409 份校验记录](unity6-veto-sides.sha256)相对本机 `Program/ESCUnity6/Builds/Session-20261226`，含构建日志及下列文件。

| 目录 | 内容 | 结果 |
| --- | --- | --- |
| NativeUI/Test 下的 ChineseFpsLabVeto30、EnglishFpsLabVeto30 及对应 1080 目录 | Veto、VetoStats、VetoOtherSide、VetoRestored、Knife、Sides、DaggerStats、DaggerReturn | 4 份日志、32 张图 |
| Review-30-0752/Standalone 下的 FpsOpening | 选边、手选、取消、重选、首回合设置和确认，核对预选 ID、实战战术名和对手自动战术，继续到第二回合采购单 | 4 段、300 次指针、184 张图 |
| 同目录 FpsMatch | NightWatch88 和 CrossRoad99 长昵称，错位与换回、取消预选、自动开局，日志两队战术各一次，采购核对到收据 | 4 段、288 次指针、180 张图 |

截图位于对应目录的 Screens 或原版目录本身。查 VetoRating、VetoLineup、VetoExchange、VetoApplied、Paused、Comparison、SideSwitch、DaggerPlan、OpeningPlan、Headings 和 ShopReceipt。原版与迁移版队伍、刀局胜负可不同，新增换人和首局预选按实际交互复核。战术专名保留原缩写，界面提示按所选语言显示。
