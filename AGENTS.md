# RiftRivet 开发约定

- 收到“执行第一部分”“执行第二部分”或“执行第三部分”时，按 [执行路线图](openspec/roadmap.md) 直接实施对应的整个 OpenSpec 变更。该部分的 `tasks.md` 是唯一进度清单，依次完成实施、验证和归档。重复口令从已记录的进度续做，已归档的部分返回交付记录。

- 功能开发先查看 `openspec list` 和相关的 `openspec/specs/`。用 `$openspec-propose` 记录目标、可观察的行为和任务，再用 `$openspec-apply-change` 实现。需求未定时先用 `$openspec-explore`。
- 实施期间在对应变更的 `tasks.md` 更新实际进度。运行 `openspec validate <change-id> --strict`，并按场景进行 Edit Mode、Play Mode 或编辑器验证。记录验证结果后用 `$openspec-archive-change` 归档。
- Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准，包依赖以 `Packages/manifest.json` 和锁文件为准。移动或重命名资源时一并移动其 .meta，保留 GUID。
- 编辑器操作使用绑定本项目的 `riftrivet_unity` MCP。使用前确认目标项目路径；本机连接配置位于 `.codex/config.toml`。
- 场景、预制体和运行时创建的 GameObject 使用英文技术名称；玩家可见的本地化文案和自定义蓝图名称独立保存。
- 日常界面预览使用 Unity Game 视图和 Play Mode。为发布或独立端验收打包后，清理本次产生的临时副本、日志和测试档案。
