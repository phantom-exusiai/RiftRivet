## 1. 驾驶舱与装配
- [x] 1.1 实现实物分类、切页和已装选择，补充库存、空类和分页回归。
- [x] 1.2 实现立体按键、侧台和全息基座，检查按键命中、基座与舰船的独立性。
- [x] 1.3 同步左右手和手柄姿势，验证模拟动作及追踪丢失隐藏。

## 2. 离港与集成
- [x] 2.1 实现空间星门和穿越星流，检查离港交接及后续跃迁。
- [x] 2.2 通过 Unity MCP 运行编辑器和 Play Mode 回归，复核画面，记录验证范围与严格校验结果。

## 2026-12-16 验证记录

- 在 Unity 6000.7.0f1 的 RivetHangar 场景通过绑定项目的 riftrivet_unity MCP 运行[共享规则检查](acceptance/CommanderChecks.txt)和[驾驶舱回放](acceptance/CommanderPlay.txt)。回放完成，92 条 PASS，退出 Play Mode 并清理临时档案。
- 目录覆盖初始 12 件、无库存及缺记录、护盾跨类、翻页、拆装与重读。立体按键覆盖倾角、缩放后的近场命中、行程、按住和禁用。以模拟关节与手柄检查指尖、弯曲和单手丢失。验证点火、星门纵深、驾驶、战斗撤离与再次跃迁，结算只写入一次。
- Game 视图 1473 × 894 复核装配、模拟双手、出发及穿越。修正了基座与底栏重叠、中央提示角度和星流断线。运行驾驶舱回放可在 Temp 重现 BridgeLayout、BridgeHands、BridgeLaunch、BridgeTransit 截图。
- 编译通过。Unity 编辑器报告 BridgeSurface、PilotHand、AssemblyPlinth、StellarPassage 均受支持且无着色器错误。通过 `openspec validate refine-spatial-hangar --strict`。
- 此轮未打包。PICO 透视下手部对齐、实际触达距离、双目穿越和 72 Hz 帧耗待设备验收，手柄姿态为按键与模拟量驱动的近似动作。
