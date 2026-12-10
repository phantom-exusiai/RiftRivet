# ship-assembly-workbench Specification

## Purpose

让玩家在基地用十二件原型部件拼出用途不同的飞船，边调整位置边检查轮廓、安全预算和属性，并在实际飞行或射击中体验装配取舍。

## Requirements

### Requirement: 编辑与预览

组装台 SHALL 提供规定的十二件原型、步进旋转、受限位移、拆卸、撤销、整船旋转预览与部件高亮。

#### Scenario: 三套构型

- **WHEN** 玩家使用原型目录分别组装三套合法配置并旋转查看
- **THEN** 至少三种构型的轮廓和属性均有可辨差异，选中部件时可定位到船上对应外形。

#### Scenario: 撤销移动

- **WHEN** 玩家移动或旋转已装部件并撤销
- **THEN** 部件局部变换、受占连接位和属性显示一起恢复。

### Requirement: 装配属性与预算

系统 SHALL 展示 HP、ATK、DEF、SPD、TURN、ENERGY、REGEN、RANGE、CARGO、WEIGHT，检查重量、能量及重心安全范围，并让试飞和射击使用同一组有效属性。

#### Scenario: 换装比较

- **WHEN** 玩家在同一船架上分别更换引擎、武器和装甲，保持其他条件相同
- **THEN** 对应的面板值按配置变化，测速、转向、射击范围或承伤结果与对应数值一致。

#### Scenario: 超出预算

- **WHEN** 玩家构造超出配置重量或能量预算的装配并检查出征就绪状态
- **THEN** 界面指出超出的预算及数值，配置无法作为有效出征装配。偏心构型的转向保持在设定安全范围内。

### Requirement: Workbench catalog categories
装配台 SHALL 提供固定分类入口，支持查看全部部件及各类部件。

#### Scenario: Start an empty blueprint
- **WHEN** 玩家在装配台载入没有船体的方案
- **THEN** 目录直接显示船体列表顶部，玩家可以选择船体进行装配

#### Scenario: Switch category
- **WHEN** 玩家选择另一个部件分类
- **THEN** 目录从顶部展示该分类的部件，双用途部件可从任一适用分类找到

#### Scenario: Locate sockets by category
- **WHEN** 玩家选中具体类别且尚未选择部件
- **THEN** 船上标出该类部件对应的接口，并区分可装与受限位置；进入部件预览后显示具体部件的装配提示

### Requirement: 装配时说明实物可用量
工作台 SHALL 在选件和落位时核对当前船的可用件数，使用部件名称、中文槽名和明确单位说明结果。

#### Scenario: 选择已经用完的部件
- **WHEN** 本船已装数量达到拥有数量且玩家尝试再装一件
- **THEN** 工作台立即说明部件名称、数量、已装位置和解决办法，保持原装配；移动原件可复用该件

#### Scenario: 旧蓝图缺少实物
- **WHEN** 载入缺件方案
- **THEN** 保留方案，按部件名显示所需、拥有及缺少件数和相关安装位置
