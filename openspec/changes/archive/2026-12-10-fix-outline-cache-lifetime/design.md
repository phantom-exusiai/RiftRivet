## Context
控制台堆栈指向 FlightArt.Outfit 读取已销毁网格的 subMeshCount，项目禁用了进入 Play Mode 时的域重载。
## Decisions
- 运行初始化时清理旧映射，查找时使用 Unity 对象有效性判断，重建后覆盖已有键。
