# 转会和自由市场的选手资料

2026-12-31 承接[行内考察](unity6-world-market.md)。从经理转会进入自由市场、挂牌和未挂牌资料。下列原版证据来自隔离原版程序，Unity 6 证据来自独立产品名的 Win64 测试包。原程序用固定样本设置了解程度，Unity 6 用实际指针操作。校验表路径均相对本机 `Program/ESCUnity6/Builds/Session-20261226`。只提交代码、报告和摘要。

## 总览、状态与战队要求

- 原版 `NativeUI/Test/*ScoutedA31*`，MOBA 和 FPS 各简中、英文 × 1280×720、1920×1080，共 8 组、80 图。看 `PartialSide`、`Bottom`、`Half` 和 `Scout`。了解度 33% 时关系不可查，战队要求仍可见。到 50% 关系可查。特性和体力按各自的 50% 和 30% 判定。
- 复用原版资料面板和五处折叠，展示队员状态、体力、特性、关系和战队要求，保留合同日期与离队倒计时。早期输入 `09554da0121318d1` 的中性表情显示白块，箭头误用绿色上升。输入 `b081fda9b8bc283b` 修复表情后箭头仍是绿色。改用与本队相同的中性水平箭头，逐图比对。
- `e9b452a`、输入 `3fa0a4e790bbd739`，`Review-31-0108/Standalone` 的 MobaFreeScout、PlayerMarket、FpsFreeScout、FpsMarket 各简英两档共 16 段、744 次指针、432 图。复看 1080p 发现战队要求的折叠标题可能只剩箭头。本轮不计该标题通过。见[证据清单](unity6-market-overview.sha256)，含两张修复前对照。

## 能力、经验与英雄池

- 原版 `NativeUI/Test/*ScoutedB31*` 同样 8 组、104 图。对比 `Hidden`、`Partial` 和 `Full` 的 `Abilities` 与 `End`。了解度为 0、0.335、1。原版 `UITeamMemberItemAttribute` 的五项都已知时才画完整雷达，均显示经验。原版未开启 FPS 地图池。
- 选手的能力区间和雷达共用考察结果。零了解时用“未知”或“Unknown”替代原版占位文本。MOBA 外队资料按原版 `UITeamMemberHeroPool` 的可见范围打开只读英雄池，点英雄查详情再返回，隐藏使用记录不泄露，不覆写本队偏好。FPS 不显示 MOBA 入口。
- `f6411ac`、输入 `74cb3c1d7cb89b5a`，`Review-31-0113/Standalone` 同四条入口各简英两档，共 16 段、844 次指针、488 图。看 `MobaFreeScoutHiddenChart`、`MobaFreeScoutPartialChart`、`PlayerMarketListedChart`、`FpsMarketKnownChart` 和 `MobaFreeScoutPartialPool`、`MobaFreeScoutPartialHero`。见[证据清单](unity6-market-abilities.sha256)。

这些步骤覆盖市场资料的局部操作。独立谈判、签约后的全赛季、普通包人工听音等继续按[清单](unity6-offline-checklist.md)验收。
