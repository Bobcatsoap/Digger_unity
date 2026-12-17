# 验证与构建

## 已完成的离线检查

云工作环境先完成了 Unity 6000.7.0f1 LTS 编辑器和 Windows Mono 模块的官方安装验收，再用相同编辑器附带的 Roslyn 和 UnityEngine / UnityEditor 引用编译所有运行时代码和导入/编辑器代码。这验证 C# 语法和引用 API，不启动 Unity，不验证渲染器、材质变体和场景序列化的现场加载。

在原工程材质、装配件不改的前提下，复制原 Blender 文件并校对 SHA-256，生成独立的 17 个运动网格、关节数据、98 片履带和机器贴花。导出校验检查归档能完整解压，三角索引和材质引用齐全，数值有限，源铰链尺寸匹配。导出工具需 Blender 4.5 及工作副本，**使用项目本身时不需要 Blender**。

数值测试直接执行用于 Unity 的同一份 C# 运动学代码，共检查 42,000 步模拟；工作环境恢复后以同一份 C# 源码和重导出资源复测，168,022 项检查通过。包含单独检查动臂、斗杆、铲斗的正负方向，基于完整铲斗网格轮廓求地面净空，H 连杆长度误差、行程限制、前进/后退、履带在原地反向、制动、低速和目标可达性。训练目标用实际硬点搜索可达姿态，再从初始姿态连续移动，验证最终在验收范围。

可选复现（有 .NET 10 SDK）：

    dotnet run --project Tests/RigChecks.csproj -- Assets/Resources/Cat320/Rig.json

可选检查网格（Python 和 NumPy）：

    python Tools/read_dcat.py Assets/Resources/Cat320

## 真正的 Unity 验收

1. 打开 Unity 项目，保证 Unity Hub 本机许可证可用且编辑器导入成功。
2. 从菜单运行 **Digger PC → Validate Imported Rig**。Console 应显示 17 个网格、4 根油缸、16 段活动软管、98 片履带。
3. 从菜单运行 **Digger PC → Play Smoke Checks**。实际场景导入后自动进 Play Mode 验证行走、回转、铲斗和重置；成功写入 CAT320_PLAY_SMOKE_OK。
4. 进 Play Mode 人工测试正反向组合、按住右键转视角、滚轮移动、V 驾驶视角、暂停和重置。完成泊车、工具定位两项练习并观察低头视野。
5. 选择 **Digger PC → Build Windows x64**。在目标机器启动 EXE，分别用 1080p 和 1440p 运行。用 Profiler 检查主线程/渲染线程、阴影、Draw Call 和 VRAM 后再决定是否做更多 LOD。

当前未完成的实机验证：这台云 Linux 主机未能连接 Unity 许可 IPC，Unity 包管理器也报告系统网络接口权限错误；宿主未执行实际 Unity 项目 Play Mode、URP 渲染或 Windows 出包。离线测试不代替这些步骤。


## 实时网格离线复核图

以下仅为对 **Unity 导出用实时网格**的 Blender 离线预览，用于观察关节随动、贴花与驾驶位视线，**不是 Unity 运行截图**。

[停放姿态](01_RealtimeAsset_Parked.jpg) · [转台与作业装置](02_RealtimeAsset_Working.jpg) · [驾驶位](03_RealtimeAsset_Cab.jpg)
