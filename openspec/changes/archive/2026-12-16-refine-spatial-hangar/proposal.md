## Why

实机中玩家进入驾驶舱后看不到手，装配按键与飞船缺乏空间参照，未获得部件占满列表。离港时机械门框与穿梭画面衔接生硬。

## What Changes

- 从定位到返航显示双手动作，追踪失效时独立隐藏。
- 使用带行程的立体按钮、内倾侧台和全息装配基座。
- 按分类浏览拥有的实物，保留在舰部件的编辑入口。
- 出发时飞向蓝白吸积环，穿越时星流加速，保留原流程。

## Capabilities

### New Capabilities
- `spatial-hangar` 规定驾驶舱手部表现、空间操作台和离港演出。

### Modified Capabilities
- `ship-assembly-workbench` 规定当前舰的实物筛选与分类。

## Impact

涉及 CommanderBridge、BridgeInput、BridgePanel、CommanderTransit、URP 资源和编辑器回归。沿用当前 PICO 与 XR 包、存档和出征规则，独立于尚在真机验收的第三部分。
