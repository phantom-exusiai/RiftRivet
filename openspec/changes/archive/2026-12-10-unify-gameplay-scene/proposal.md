## Why

基地与虫洞目前分开加载。将两套玩法组合在同一场景中，方便在编辑器内共同布置，并统一管理出征和返回的生命周期。

## What Changes

- 基地作为唯一可玩场景，按当前模式切换环境、输入和界面。
- 每次出征创建独立远征，返回基地时回收局内对象。

## Capabilities

### New Capabilities

### Modified Capabilities

- `wormhole-combat` 增加单场景内的往返要求。

## Impact

涉及构建场景列表、基地与远征入口、运行时对象归属和现有编辑器验收。
