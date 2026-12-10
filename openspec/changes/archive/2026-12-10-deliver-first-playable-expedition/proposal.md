## Why

先用桌面键鼠完成从组船到返回基地的第一趟远征，验证装配取舍、战斗手感以及撤离和战败的代价。这次试玩决定接下来如何扩充首发部件与关卡。

## What Changes

- 从三类灰盒部件开始验证接口，再扩为十二件原型和三套可试飞构型。
- 支持五槽本地蓝图、实物库存与出征预检，让组好的船进入同一个可玩虫洞。
- 完成三类敌人、阶段型 Boss、技能三选一、临时武器和可打断撤离，打通成功与战败两种结算。

## Capabilities

### New Capabilities

- `desktop-socket-assembly` — A1 桌面飞船拼装验证。
- `ship-assembly-workbench` — A2 组装台与整船属性。
- `loadout-blueprints` — A3 部件库存、蓝图与出征检查。
- `wormhole-combat` — A4 首个虫洞战斗切片。
- `expedition-modifiers` — A5 远征技能与临时武器。
- `expedition-settlement` — A6 撤离、深入与战败结算。

### Modified Capabilities

## Impact

起点是 Unity 示例工程。交付键鼠可玩的垂直切片及首次试玩记录，覆盖装配、库存、存档、战斗和结算。下一部分可复用同一套稳定部件 ID、装配结果、远征状态和结算明细。

执行口令为“执行第一部分”。本部分的全部实施和验收任务集中在 [tasks.md](tasks.md)。总体顺序与策划依据见项目内的 `openspec/roadmap.md`。
