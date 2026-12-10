## ADDED Requirements
### Requirement: 连续出征回归
桌面验收 SHALL 在同一档案中验证七个连续航次的出发与结算。
#### Scenario: 成功返航后战败
- **WHEN** 成功返航后再次按回车出征、拾取真实掉落的矿料并被敌舰击毁
- **THEN** 验收检查该战败记录中的拾取量，并能继续执行后续航次。
