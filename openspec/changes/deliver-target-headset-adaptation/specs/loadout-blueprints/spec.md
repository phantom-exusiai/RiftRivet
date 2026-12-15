## REMOVED Requirements

### Requirement: 五槽方案管理

**Reason** 《修改方案》取消蓝图管理，改为直接编辑一艘当前舰。
**Migration** 首次进入从旧档默认槽复制装配。保留原始槽数据，后续只更新当前舰。

### Requirement: 蓝图视角

**Reason** 基地没有独立蓝图库。
**Migration** 在组装台旋转整船。

## MODIFIED Requirements

### Requirement: 所有权校验与缺件修复

出发 SHALL 核对当前装配实物数、部件有效性、基础组件和总动力。多套方案及解锁标志不参与库存占用。

#### Scenario: 共享引用

- **WHEN** 再次选择库存仅一件且已经安装的部件
- **THEN** 可移动或拆下该实物，不能额外安装第二件。

#### Scenario: 失效蓝图

- **WHEN** 玩家用缺少实物的旧档进入并尝试出发
- **THEN** 显示缺件原因并允许替换或拆除，修复前不能出发。
