# CAT 320 PC 操作练习场

独立的 Unity 3D URP 工程。在平地练习履带行走、上车回转和作业装置。原 Blender 电影资产保留在 [Digger_6.3_astra](https://github.com/Bobcatsoap/Digger_6.3_astra)，本工程不依赖它，也不包含原始 .blend。

## 打开

1. 克隆或下载仓库。在 Unity Hub 里将仓库根目录添加为项目，使用 **Unity 6000.7.0f1 LTS**。
2. 用编辑器打开 **Assets/Scenes/PracticeYard.unity**，按 **Play**。首次打开需正常导入 URP、模板依赖及模型，机器和练习场在运行时构建，不需要手动拖连接线。
3. 如需制作 Windows 独立程序，先在 Unity Hub 安装 **Windows Build Support (Mono)**，再选 **Digger PC → Build Windows x64**。目标 **Builds/Windows/Digger-PC.exe**。运行时保留 EXE 旁的 Data 目录及 DLL。

| 按键 | 操作 |
|---|---|
| **W / S**，**A / D** | 前进 / 后退，左 / 右转；原地左右履带相反转动 |
| **Q / E** | 上车左 / 右回转 |
| **R / F** | 抬起 / 降下动臂 |
| **T / G** | 收回 / 伸出斗杆 |
| **Y / H** | 收斗 / 卸斗 |
| **右键拖动**，**滚轮** | 看向周围；外部视角可缩放 |
| **V** | 驾驶室 / 外部视角 |
| **Space / Shift** | 制动 / 低速模式 |
| **Backspace** | 重置机器和练习 |
| **Esc / F1 / F3 / M** | 暂停 / 键位 / 帧率与面数 / 静音 |

练习目标：先停到标出的泊车区，再把铲斗移到目标圈上方约 0.7 米并保持一秒。不做任务也可以自由操作。

## 模型与操作

- 履带、上车、驾驶室、动臂、斗杆、铲斗、两件斗连杆和四组油缸分件。作业装置用原毫米级模型的销轴中心，5.70 m 动臂、2.90 m 斗杆。
- 每侧 49 片履带按节距滚动，支持左右差速。斗连杆实时解闭合铰链；油缸筒和等长活塞杆沿真实连接点跟随，软管按两端装配节点弯曲。
- 铲斗包络限制穿地，限制上车前方与铲斗重合，行走在练习场范围内；有作业行程限位。不是液压压力、整机载荷、侧翻、履带抓地、真实土体挖掘和机手安全训练模型。
- 模型资源在 **Assets/Resources/Cat320/Machine.dcat**。随项目提供的导入器会生成 17 个**原生 Unity Mesh 子资产**，可在 Inspector 展开查看；不是一整台锁死的高模。场景由原生资源和 C# 组装，公制，+Z 前、+Y 上、+X 右。
- 使用原尺寸模型、原贴花、针对实时渲染的独立材质和减面。机器视图约 **76.6 万三角面（含 98 片履带，不含环境与液压动态附加网格）**。保留电影材质和高模的原 Blender 工程未被改写。

## 验证

- Unity 6000.7 自带 Roslyn 按 C# 9，引用同一安装版本的引擎 API，完成运行时和编辑器代码的编译检查。
- 对真实模型的硬点运行 **42,000 步**运动学测试。核对正反方向、地面净空、H 连杆闭合、履带前后与反向转动、低速、制动、练习目标可达性。
- **Digger PC → Validate Imported Rig** 可在 Editor 比对源模型和导入网格统计；**Digger PC → Play Smoke Checks** 针对实际场景验证启动、移动、回转、作业装置和重置。详见 [验证说明](Docs/Verification.md)。
- 云机的本地 Unity 许可客户端未能连接，**未在这里完成 Unity Play Mode 实机测试，也未生成 Windows EXE**。不把离线编译或运动学测试当作运行验证，不报告未测的 1440p 帧率。

模型为独立制作的近似，不是厂商 CAD。CAT、Caterpillar 和相关标识归各自权利人所有。本项目与厂商无隶属关系。碎石色图来自 [Poly Haven · Sandy Gravel](https://polyhaven.com/a/sandy_gravel)，采用 [CC0](https://polyhaven.com/license)；机器贴花由原模型项目生成。未加入联网账户、对战、付费或 VR。
