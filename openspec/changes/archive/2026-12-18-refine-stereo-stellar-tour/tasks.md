## 1. XR 航行

- [x] 1.1 核对 PICO 绑定、相机、位姿和特效的双眼投影，添加配置检查与运行时诊断，验证着色器路径。

## 2. 星域和标注

- [x] 2.1 以共享网格和程序粒子替换六类观测平面，检查模型深度、粒子分布和动画。
- [x] 2.2 重建十五星域的星空、星云和天体，检查主题切换与航行材质无天体贴图依赖。
- [x] 2.3 添加跟随目标的中文名称和距离，检查接近、选中、离场和原有交互。

## 3. 回归

- [x] 3.1 运行 Unity 检查及 OpenSpec 严格校验，记录结果和真机验证边界。

## 2026-12-18 验证记录

- 当前工程为 Unity 6000.7.0f1、URP 17.7.0。通过绑定 RiftRivet 的 Unity MCP 确认 RivetHangar、Android 与 PICO Multiview。实际绑定为 Assets/XR/PicoSettings.asset。保留双眼相机，优先使用双眼中心姿态。移动端使用 1.0 渲染比例与 2× MSAA。
- 「验证双眼着色器」检查启动加载、PXR Loader、Vulkan 和 Multiview。通过 22 个着色器的 Multiview 与 Instancing 编译，包含额外两种描边组合，共 46 个变体。[共享规则检查](acceptance/CommanderChecks.txt)通过。
- [Play Mode 回放](acceptance/CommanderPlay.txt)通过 202 项检查，末行 COMPLETE。检查多个标注、点选 44 m 标注启动导航、六个目标的网格厚度、15 m 停船标注与离线讲解，以及战斗隐藏、跃迁与结算。先前回放中断后已用独立测试档完整重跑并清理。最终控制台无错误。
- Game 视图 1473 × 894 复核航行与观测。调整仪表避让、文字轮廓、粒子亮度、近距大小和自动观测取景。十五个星域共用五种远景布局，使用各自色彩与方位。星云、虫洞、观测点使用程序网格、着色器和粒子，原图资源保留。
- openspec validate refine-stereo-stellar-tour --strict 通过。未构建 APK。adb 未发现连接设备，未验证 PICO 实机两眼融合、实际视图数和帧时间。详见[真机验证方法](../../../Docs/PICO4.md)。
