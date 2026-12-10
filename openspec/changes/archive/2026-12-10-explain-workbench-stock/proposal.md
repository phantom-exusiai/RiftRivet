## Why
玩家拖放部件后才发现当前方案所需的实物数超过持有量，而提示用内部编号代替部件名。玩家无法据此辨认缺少什么、哪些槽位已占用以及如何修复。

## What Changes
装配目录显示可用数量，选件和提交时核对库存。旧方案保留原装配，用部件名和件数说明如何修复。

## Capabilities
### Modified Capabilities
- `ship-assembly-workbench`：库存与装配实时联动。

## Impact
影响目录、安装座提示、仓库和出征预检。
