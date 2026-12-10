# RiftRivet 开发约定

- 功能开发先查看 `openspec list` 和相关的 `openspec/specs/`。用 `$openspec-propose` 记录目标、可观察的行为和任务，再用 `$openspec-apply-change` 实现。需求未定时先用 `$openspec-explore`。
- 实施期间在对应变更的 `tasks.md` 更新实际进度。运行 `openspec validate <change-id> --strict`，并按场景进行 Edit Mode、Play Mode 或编辑器验证。记录验证结果后用 `$openspec-archive-change` 归档。
- Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准，包依赖以 `Packages/manifest.json` 和锁文件为准。移动或重命名资源时一并移动其 .meta，保留 GUID。
- 编辑器操作使用绑定本项目的 `riftrivet_unity` MCP。使用前确认目标项目路径；本机连接配置位于 `.codex/config.toml`。
