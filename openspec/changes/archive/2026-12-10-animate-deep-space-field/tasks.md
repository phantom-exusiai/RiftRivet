## Implementation
- [x] 1.1 实现星光闪烁与分层视差。
- [x] 1.2 为矿脉和掉落物添加缓慢自转。
- [x] 1.3 在 Unity Game 视图验证并归档。

Unity Game 视图采集 31 帧。固定视角下，620 粒子星层在 1.1 秒间隔的独立采样中有 124 个像素变亮、76 个变暗（蓝通道差值超过 10）。矿脉转动约 41°，掉落晶体转动约 32°，矿脉位置不变。连续画面保存在 Library/SalvageConsoleReview/DeepSpace。
