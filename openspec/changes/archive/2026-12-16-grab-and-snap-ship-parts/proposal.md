## Why

现有装配需要先选目录或挂位，近场捏合仍可能命中远处射线目标。参考视频中玩家可直接拿起实体、转动并在目标上松手，希望把同样的动作带到飞船组装台。

## What Changes

- 按当前分类和页码摆放可抓取的三维样件，支持直接从舰上移件。
- 左右手近场捏合或握取，部件跟手移动和转动，进入挂位范围时对齐，松手安装。
- 放偏、取消、丢追踪时还原，保留射线与桌面入口。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `spatial-hangar` 增加空间装配台近场实物抓放与吸附。

## Impact

涉及 BridgeInput、CommanderBridge、装配回放与 PICO 操作说明。复用现有库存、挂位、部件模型和校验，存档格式保持不变。
