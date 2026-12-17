## Context

50 首录音占 192.5 MiB。游戏按无扩展名路径访问资源，工程已有初始化脚本。

## Goals / Non-Goals

**Goals:**
控制提交体积，保留原有曲目、资源 GUID 与离线功能。

**Non-Goals:**
不重写历史，不更改本次已交付的 APK。

## Decisions

- 在现有准备流程中按 SHA-256 清单恢复公开录音，保留导入设置，避免依赖远端 Git LFS 配额。
- 使用 Ogg Vorbis 压缩 PCM，保留采样率、声道和原有 BGM，避免对有损 BGM 重复转码。

## Risks / Trade-offs

新检出需联网或拷贝已验证的曲库。每次准备检查哈希，构建前检查缺失录音与流式设置。
