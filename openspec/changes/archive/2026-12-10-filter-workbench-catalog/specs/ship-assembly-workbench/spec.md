## ADDED Requirements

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
