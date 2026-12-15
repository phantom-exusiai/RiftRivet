# RiftRivet · PICO 4 系列开发版

## 启动

使用 Unity 6000.7.0f1，安装 Android Build Support、SDK、NDK 和 OpenJDK。当前工作区已经准备好 SDK。新检出工程在第一次打开前，从根目录运行以下命令。

```powershell
./Tools/Prepare-Pico.ps1
```

脚本锁定 [PICO Unity Integration SDK 3.4.0](https://github.com/Pico-Developer/PICO-Unity-Integration-SDK/tree/release_3.4.0) 的 e0740bf3 提交，在项目内嵌包中更新空间音频编辑器的对象标识接口。Unity 6000.7 编译原始包时会拒绝 GetInstanceID。不要将本机 SDK 直接提交到仓库。XR Interaction Toolkit 使用 3.7.0，XR Management 使用 6.0.0。

打开 Assets/Scenes/RivetHangar.unity。Windows 编辑器可直接 Play，在 Game 视图操作。完整流程和截图见 [玩法与画面复核](玩法与画面复核.md)。Android 构建先切换到 Android 平台，执行「RiftRivet → PICO 4 → 配置 XR」，再选「构建 APK」。输出路径为 Builds/Pico/RiftRivet.apk。目标为 ARM64、IL2CPP、Vulkan、Multiview、Android Activity，最低 API 29。只启用 Android PXR Loader，保留桌面键鼠路径。

连接已经开启 USB 调试并授权的测试机后，在 Android SDK 的 adb 可用的终端执行以下命令。安装保留同签名版本的数据。

```powershell
adb devices -l
adb install -r Builds/Pico/RiftRivet.apk
adb shell monkey -p com.riftrivet.voyage 1
```

## 操作

- **桌面定位**　打开手势追踪，将双手张开，平放在真实桌面上，掌心间距 15–72 cm，高差控制在 3.5 cm 内，稳定 1.2 秒。控制器模式使用两支手柄的追踪位置，松开侧握键。定位取两手中点高度，不扫描房间，不建立跨会话锚点。桌面模式跳过此步，使用原版船坞插画。PICO 基地显示真实桌面，面板和部件保留在三维空间中。
- **组装**　用捏合、扳机或鼠标左键选择部件，拖到挂位松开，也可选择后再次确认。金色圆点标记已装部件，青色加号标记空位。在桌面端拖动中央空白区域转船，滚轮或加减键调整大小。左侧目录以颜色区分品质，右侧分段条显示动力承载。中央放船体，外围为通用位。选中已装部件后可旋转、移动或拆下。点击取消、按手柄副键或鼠标右键取消。动力上限为总推力乘 24 MU。出发时须有船体、驾驶舱、动力和至少一种作战装备。
- **成长**　第一次启动取旧档默认装配，保留旧槽记录供兼容，不再显示蓝图库。旧矿料余额作为金币。每日巡逻为击破一艘敌舰，按 UTC 04:00 换日。金币提升船体或单件装备的局内强化效果和次数上限。技能树可翻页查看全部 40 件。四次扩建把通用位从 6 个增加到 22 个。
- **驾驶**　双手靠近雷达左右两侧，双拳推进，双手张开制动并倒车，绕球转向，上下移动调俯仰。控制器也可用左摇杆纵轴和右摇杆。桌面用 W、S、A、D 和上下方向键。界面提供推进、制动、停车和对准信标。白、绿、蓝、橙、紫对应浅滩、潮汐、风暴、断层、深渊。青色对应跃迁。首航白点在前方 26 米，进入 8 米范围自动驻停，点选确认。若需离开，先松开推进再倒车。跃迁只更换星域，不结算。
- **作战**　点选舱外敌舰或雷达目标，也可按切换目标。自动开火可关闭，长按空白区域或空格手动开火。脉冲消耗 35 能量，键盘快捷键 Q。胜利后启动撤离。战斗中提前撤离会受攻击打断。完成一波后可强化当前装备，装备达到上限后以即时补给补位。临时换装和强化都不会写入永久装配。
- **舒适设置**　可在航行或作战时切换分段和连续转向，调整背景运动、仪表跟随及灵敏度。失去追踪或休眠将停止驾驶，取消悬挂操作并中止撤离。恢复后主动确认继续。在基地可重新定位桌面。

## 验证方法

「RiftRivet → PICO 4 → 验证驾驶舱交互」会在当前 RivetHangar 场景自动进入 Play Mode，以临时档完成一次操作回放并退出，结果在 Library/CommanderPlay.txt。切勿在测试中移动鼠标抢占输入焦点。

「RiftRivet → PICO 4 → 验证共享规则」在一次性目录创建档案并自动清理，结果写入 Library/CommanderChecks.txt。版本和实测结论见 [第三部分任务清单](../openspec/changes/deliver-target-headset-adaptation/tasks.md)。

目标为 72 Hz。真机需记录机型、系统版本、构建签名、质量档、刷新率和输入方式。依次覆盖十件以上装配、十艘以上敌舰和最终波首领。连续保持场景，预热 10 秒后采集 60 秒。用 adb logcat 查看 RiftRivet 输出的 CPU/GPU 样本数、p95 和相对 13.89 ms 差值。缺失时间戳、窗口不足或样本不完整时另用设备分析工具复测，不据此判定通过。另对照相同初始档与种子分别验证成功与战败，核对技能清理、库存、金币、任务和重复结算。

界面字库由 Noto Sans SC 中等字重裁剪而来，授权见 [OFL](RivetConsole-OFL.txt)。新增文案时需保证字形覆盖。
