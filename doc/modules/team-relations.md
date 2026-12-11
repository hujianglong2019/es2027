# 队内关系与团建

从底栏查看队员关系与士气，选择基础或教练解锁的活动、组织者和参与者。活动按期更新关系或士气。获得的士气变化进入正赛能力计算。

## 核对与验收

- Steam Build 3483620 的 `UIStaffCoachTeamBuilding` 按原教练专长表展示项目。移植 `UIStaffDetail.prefab` 的 `teambuilding` 和 `TeamBuildingPanel`，复用原活动图标、列表、信息浮层和详情字段。
- 从队内关系点「安排团建」打开原 `UITeamBuilding.prefab`。每页三个活动卡，选定后依次使用独立的发起者和参与者两排，支持换人、分页、滚动和取消。忙碌、关系和观望条件按已有队内状态校验。原版配置标价在确认和结算中未形成实际支出。
- 已有的进行中列表显示预定结束日。日进在原活动时长结束后结算并产生对应的 1100／1101／1102 结果。计划、按顺序的参与名单与结果已读和确认状态沿用 v1 存档。
- Unity 入口 LegacyOpeningTeamRelationsCoreValidation.Run、LegacyOpeningTeamRelationsViewValidation.Run。
- P05 待接人物对话和观望事件触发。已有合法观望状态可进行情绪调解。
