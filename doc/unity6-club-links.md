# 原版队名点击和返回

## 1 月 1 日　从赛事、邮件和人员页看战队

原版 `UIClubIcon.ShowIcon(EMClub)` 第 71 行写出 ai_club，`UITMPTextSelector` 第 127–131 行打开俱乐部。38 份旧预制件能找到 181 个相关实例，包括重复单元格和停用模板。以下仅记录可达、有队伍标识且实际点过的路径。检查时把名字、比分和队徽分开，保留相邻按钮的行为。开发模式下才显示的列表不计正式入口。

可识别队伍用同一战队页，标题为“当前战队 / Current team”和当前日期。历史对手按身份查今天的阵容。不可识别或已注销不跳成本队。点击选手能查看资料，查阅不进入签约流程。返回保留上层选取、分页或滚动。邮件在后台保持打开，不允许点击透明信件，回到原信前不刷新列表、不自动领取。检查未读数、合同和余额。主菜单退出原页面会收起下面的队伍详情。

| 入口 | 专项和输入 | 结果及证据 |
|---|---|---|
| 即时积分榜、902 赛季信 → 详情 → 队名 | 1953 Teams `294e4672b4ed2764`，MobaTable、FpsTable、MobaTableEnd 各四组，另两组抽签 | [14 段、834 次指针、494 图](unity6-standing-club.sha256)，RankedOpponent、DigestCurrentTeam |
| 杯赛小组、赛程、签表和冠军 | 1958 Cups `8a539795f19ebc77`，MobaDraw、FpsDraw 各四组，另四组世界赛新闻、战报 | [12 段、666 次指针、358 图](unity6-cup-club.sha256)，PoolClub、BracketClub，比分仍开战报 |
| 月历唯一对手 → 阵容 → 返回原月 | 1957 Staff `84b53d283c30802b`，MobaArchive、FpsArchive 各四组 | [8 段、184 次指针、88 图](unity6-calendar-team.sha256)，多场和已赛分支保留原有操作 |
| 主页下一场 → 对手 → 返回原选手 | 2001 Finance `f26b45f722e7ffe2`，MobaIdentity、FpsIdentity 各四组，再查档案和排名 | [12 段、723 次指针、470 图](unity6-next-opponent.sha256)，NextOpponent |
| 在队教练、球探资料 → 所属俱乐部 | 2004 ProbeQA `74c5c8f9ea0ffc12`，MobaStaff、FpsStaff 各四组，另两组招聘 | [10 段、816 次指针、363 图](unity6-staff-club.sha256)，返回原职工 |
| 赛前双方、赛前历史对阵 | 2005 Ledger `4f8a2e74bc319e44`，MobaSponsorNext、FpsMatch 各四组 | [8 段、704 次指针、368 图](unity6-pregame-club.sha256)，OwnTeam、RivalTeam |
| FPS 杯赛历史，MOBA 对阵和赛前回归 | 2015 Main `b4764dd01e1df3ca`，FpsCupDecider、MobaSponsorNext 各四组，另两组 FpsMatch | [10 段、1101 次指针、559 图](unity6-pregame-club-records.sha256)，RecordOwnTeam、RecordRivalTeam。战报等到真实列表可用再点击 |
| 转会历史 → 买入、卖出双方，切换赛季 | 2019 复用 Staff `2ccf912d5ba37a01`，TransferHistory 四组 | [4 段、68 次指针、24 图](unity6-transfer-club.sha256)，IncomingClub、OutgoingClub。卖走首发后从球探进入自由市场再查历史 |
| 欢迎信友谊赛、MOBA 本轮排名、赛季冠亚军 | 2020 Cups `4857e9759f65a92d`，MobaClubMail、FpsClubMail 各四组，另两组 MobaTableEnd | [10 段、218 次指针、118 图](unity6-letters-club.sha256)，Letter、Team、Return 三态。复验办公室模糊和来信位置 |

四组为 Win64 简中及英文分别 1280×720、1920×1080。记录的时间编号为本机专项目录 Review-01-HHmm，清单相对 Builds/Session-20261226。同一功能的不同输入用于核对变更范围，段数不折算整体迁移率。未将其他预制件中的相似队名、纯装饰图、不可达调试分支或未点过的组合登记为通过。
