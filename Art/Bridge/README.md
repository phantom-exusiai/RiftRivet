# RiftRivet 驾驶舱

## 编辑和导出

用 Blender 5.2.6 LTS 打开 [FlightDeck.blend](FlightDeck.blend)。默认显示小型飞船。在大纲视图中切换 CabinTier0 至 CabinTier4 集合的视口可见性，每次仅显示一档。每档包含十组可编辑几何，覆盖顶架、前窗、仪表台、舱壁、地板和气闸门。实体视图使用 Enamel 顶点色。仪表盘的动态刻度由 Unity 生成。

从项目根目录运行以下命令可由 [flight_deck.py](flight_deck.py) 重新生成 .blend 及五个米制 FBX。脚本会覆盖生成物。保留手工美术修改时，先另存源文件并将修改同步到脚本。

```powershell
& 'D:/Apps/Blender Foundation/Blender 5.2/blender.exe' --background --factory-startup --python-exit-code 1 --python Art/Bridge/flight_deck.py
```

## Unity 约定

- 导出目录为 Assets/RiftRivet/Resources/Cabins。保留已有 .meta 文件以沿用 GUID、比例和导入选项。FBX 每档合并为一个子网格，禁用材质、动画、法线、切线、碰撞器、可读副本。Blender 中朝向为负 Y，Unity 中为正 Z，驾驶员眼位在原点。
- Enamel 存储 sRGB 顶点色。Blender 用短距离射线将接触阴影烘焙到顶点。UV0 的 U 值以 0、4、8 为中心，分别对应静态表面、航速和航向。FlightCabin 在顶点阶段解码，并仅在表盘区域计算动态刻度。
- 驾驶舱在基地按当前等级异步请求。飞行时共用一个 MeshRenderer 和一个不透明材质，关闭投影、受影、探针和运动矢量。不额外加载贴图和实时灯光。

| 船型 | 网格 | Unity 顶点 | 三角形 |
| --- | --- | ---: | ---: |
| 小型飞船 | CabinTier0 | 14579 | 7926 |
| 护卫舰 | CabinTier1 | 14796 | 8040 |
| 巡洋舰 | CabinTier2 | 15662 | 8512 |
| 战列舰 | CabinTier3 | 15712 | 8538 |
| 超级星舰 | CabinTier4 | 16958 | 9220 |

编辑器导入的顶点步长为 24 字节。按 16 位索引估算，最大一档的顶点和索引数据合计约 451 KiB。该数值不含驱动、材质和其他场景对象的内存。

## 验收

在 RivetHangar 运行共享规则、双眼着色器检查与驾驶舱交互回放。核对五档前窗区域和雷达净空、操作面板、仪表、战斗目标及座舱切换。头显性能应在实机上结合战斗高峰和快速转头时的 CPU、GPU 帧时间复核。
