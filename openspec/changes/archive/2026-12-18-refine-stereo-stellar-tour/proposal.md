## Why

PICO 航行时左右眼画面难以融合，平面观测图在靠近时缺少景深。驾驶员还需要同时识别多个可交互目标及其距离。

## What Changes

- 核对 Android XR 加载与双眼渲染，修复航行中可能导致单眼缺失、错位与闪烁的路径。
- 用三维模型、粒子和程序材质重建六类观测点及十五星域的天体、星云与星空。
- 在舱外目标旁持续显示中文名称与游戏内距离，保留导航、讲解与门的确认流程。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `stellar-tour` 增加双眼渲染、立体天体和空间标注要求。

## Impact

涉及 CommanderBridge、URP 着色器、PICO 配置检查及 Unity 回归。沿用现有存档、资源标识和依赖。
