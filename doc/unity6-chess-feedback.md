# 生涯战棋表现与参战资料

2026-12-29，`7d4a467`，输入 `cb83a2d7934cdf4d`。对应 A07、A08、A17、UI27、L051。[13:16 试玩版](unity6-dec29-preview.md) · [本机校验索引](unity6-chess-feedback.sha256)。

## 操作

- 移动沿实际寻路经过的格子播放。撤销立即回原位，血条和右键选人跟随头像。相邻的树木不再挡住可点头像。队名移到行动条下方，危险区说明出现时让位。选目标提示与待机、撤销分开。
- 点“参战详情”查看我方第一位英雄。点当前人物图标看正在行动的英雄。右键看光标指向的人物。三种入口打开 `UICareerChampion` 战斗页，支持基础属性、换队、查看选手、返回。原来的双列对照单列为“战场总览”，仍可查战斗效果、等级、金币和撤离要求。
- 区分无法加载战斗数据与暂不支持的规则。停止后保留返回生涯及赛前存档，关闭暂停和倍速。结算保存失败仍能重试，错误不记作胜场。

## 来源及取舍

`Migration/Validation/convert_career_chess_feedback.py` 接收原工程 Assets 目录。先按 `ArtAssetIndex.csv` 比对来源和 meta。仅提取 `Resources/Sim/MobaWarChess.prefab` 中 Hit、MagicChargeBlue、Die_Blue、Die_Red、BulletBlue、BulletRed 和材质纹理依赖，移除旧脚本。另取克制图标与原运行时确认的七条短音效。加 `--write` 生成，不加时逐文件核对 61 项。

原版 `EMMobaWarChessRoleRender.PlayAttack` 向目标前进半格再返回。塔弹按 `FireAndWait` 的蓄力与飞行比例播放。为了跟上每 0.35 秒一次的自动行动，在展示层缩短动画，保留原有指令、存档、随机序列和行动时钟。快进、换局、隐藏后重开不补播上一条命中。范围技能逐个记下真实受击者、属性类型和吸收量，沿用原版护盾相等时的特殊分支。

`EMMobaWarChessPopText` 的世界偏移 2、上浮 60、淡入淡出 1 秒、同格间隔 0.35 秒。普通命中与技能伤害沿用黄、紫，塔伤白色。克制时显示原图标。塔伤为 87.72 的实测例飘字显示 87，底部保留小数。当前为 Unity UI 字体，尚未逐项对齐所有被动、持续增减益和原版镜头节奏。

## 本机复核

- 由同一输入运行 CareerLive、ChessView、ChessCombat、ChessBoard、ChessTalents、PracticeFull、PracticeStart，均通过。覆盖原训练赛准备、地图第 50 步遭遇、战棋再回地图、首发和替补结算、护盾、队伍切换和错误提示。五职责 Duties 另在此前 `d01615d7f4b16e79` 通过。
- 隔离包 `Review-29-1316` 的 `ChessFX`，中英文各 1280×720、1920×1080，4 次启动、60 次指针操作、48 图。实点移动、右键、战斗与基础页、换队、撤销、施放、暂停返回。另跑自动命中、阵亡、塔弹与快进，核对 6 组材质和 7 条音效。4 份运行日志都记录了音源已播放。未录制系统声音，尚未评价实际听感。
- 抽查 720p 英文当前英雄、中文我方首位。此前 `Review-29-1312` 抽查了蓄力和塔伤，`Review-29-1306` 对照修正遮挡和按钮位置。全套截图未逐张做像素比对。
- 索引相对 `Program/ESCUnity6/Builds/Session-20261226`。其中 Teams 的 ListedTransferFilters 属于 12:22 转会版，详见[转会记录](unity6-transfer-screens.md)。常规包未使用玩家存档启动。仍需全量及同版最终桌面验收。

## 12 月 30 日　棋子头顶状态

- 对照原版 `EMMobaWarChessHeroHud.OnBuffChanged` 和 `UICareerChampionBattleBuff`，从 `Sim/MobaWarChess` 还原四槽状态条。前四个生效的战斗状态按顺序出现，保留增益和减益边框。护盾、双抗、限制行动及重置行动按原图标对应，完整列表可在参战详情查看。击败搭档后连携加成及图标一起撤下，不改变存档。
- `55b1ffd`，源指纹 `c6ad76722e56ce48`。相同输入隔离通过 ChessTalents、ChessCombat、ChessBoard、Duties、ChessView。Win64 ChessFX 简英各 720p 和 1080p 通过，68 次点击、64 张截图。第一轮发现血量与状态行相交，改按文本上沿留空，并检查护盾生效、到期撤下、图标分隔和鼠标穿透。抽看英文 720p 护盾画面。转换器核对 63 个文件一致。
- [本轮 76 项证据索引](unity6-chess-effects30.sha256)相对同一 Session 目录。没有把声音播放状态当作扬声器听感验收。尚需检查左右信息窗及技能提示窗。
