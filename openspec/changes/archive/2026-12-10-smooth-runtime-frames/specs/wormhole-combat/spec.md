## ADDED Requirements
### Requirement: 分帧准备遭遇
游戏 SHALL 在虫洞遮挡期间分帧生成出征和深入层的敌群，待敌舰与资源就绪后揭开遮罩。
#### Scenario: 分帧进入战斗
- **WHEN** 玩家出征或继续深入
- **THEN** 在遮罩下完成该层敌舰和资源的生成，玩家恢复操作时看到完整遭遇。
