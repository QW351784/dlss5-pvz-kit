DLSS5 引擎桥接试验版 v2.0.0-alpha（融合版 4.2 / Unity 2022.3.62 IL2CPP 64 位）
====================================================================

这是什么
--------
把原先靠“光流猜运动”的 DLSS5 外挂链路，升级为“游戏引擎内取真数据”：
1) BepInEx 插件枚举 SpriteRenderer，读取真实 Transform 位移、层级顺序；
2) 每帧写出 RGBA32F 引导缓冲（RG=真实屏幕像素运动矢量，B=反向 Z 分层深度，A=可信度/UI 遮罩）；
3) engine-bridge.addon64 把引导缓冲绑定到 DLSS5_Feed.fx 的 ENGINE_GUIDE 语义；
4) DLSS5_Feed.fx 新增 DLSS5_MV_PROVIDER=6（引擎桥接），跳过光流校验/细化，直接使用真运动矢量与深度；
5) 帧生成沿用驱动级 NVIDIA Smooth Motion（DX11 下在 NVIDIA App/驱动开启；这是 RTX 40 系目前最接近官方补帧的路线，不是官方 DLSS 5 多帧生成）。

当前范围
--------
- 仅适配：植物大战僵尸融合版 4.2（PlantsVsZombiesRH.exe，Unity 2022.3.62f1c1，IL2CPP 64 位）。
- 其他改版（重制版 Godot、经典 32 位 PopCap 框架）暂未打包，协议和思路相同，后续单独做。
- 试验版：尚未在 Windows + RTX 4060 实机验证，先跑通日志与画质再扩大范围。

前置
----
1. 先安装 v1.5.0 主包（一键安装-DLSS5到植物大战僵尸改版.bat），确保 ReShade + Feeder + OptiScaler + 神经渲染链路已经能工作。
2. 关闭游戏。

安装
----
把“一键安装-引擎桥接-融合版4.2.bat”拖到融合版目录/PlantsVsZombiesRH.exe 上，或把目录拖到 bat 上：
- 安装 BepInEx 6 IL2CPP be.794（若已有则保留原配置）；
- 放置离线 Unity 2022.3.62 基础库到 BepInEx\unity-libs\2022.3.62.zip；
- 复制 DLSS5EngineBridge.dll 到 BepInEx\plugins\；
- 复制 engine-bridge.addon64 到游戏根目录；
- 复制带 provider 6 的 DLSS5_Feed.fx 到 reshade-shaders\Shaders\（原版会备份为 .before-enginebridge）；
- 修改 ReShadePreset.ini：DLSS5_MV_PROVIDER=6，保留 DLSS5_Feed 与 DLSS5_Feed_Restore 的顺序。

首次启动
--------
第一次会由 BepInEx 生成 interop 程序集（约 10-30 秒），随后才加载插件；不要急着杀进程。
成功后检查两个日志：
- BepInEx\LogOutput.log：应出现 “Engine guide mapping ready: 960x540 RGBA32F” 和 “DLSS5 Engine Bridge plugin loaded”。
- 游戏根目录 engine-bridge.log：应出现 “guide texture created 960x540 RGBA32F”。
- ReShade 里 DLSS5_Feed 的 Motion vector provider 应显示 “Engine bridge (true motion vectors + depth)”。

可调项
------
- BepInEx\config\com.qw351784.dlss5.enginebridge.fusion.cfg：
  ResolutionScale（默认 0.5，引导图分辨率；降到 0.25 更省 CPU，升到 1.0 最精确）
  MaskUiLayer（默认 true，把 layer 5 的 UI 精灵标成不可信，交给 DLSS 当前帧/恢复技术处理）
  MotionScale（默认 1.0，仅调试用）
- 要回退光流：运行“关闭引擎桥接-恢复光流.bat”，或把 ReShadePreset.ini 里 DLSS5_MV_PROVIDER 改成 5。

已知边界
--------
- 仅处理 SpriteRenderer；粒子、Shader 特效、非 SpriteRenderer 的 Spine 网格暂未纳入（会按静态背景运动 0 处理，可能拖影）。
- 背景默认按静止世界（0 运动、远深度）填充；若改版有卷轴/镜头移动，背景不会自动跟随，需要后续加相机层运动。
- UI 只按 layer 5 识别；若某些 HUD 不在 layer 5，会进入世界层，可看 Restore / Debug 视图中调整。
- 这不是官方 DLSS 5 SDK，也没有官方模型权重；它只是尽量复刻“引擎输出真运动/深度 -> 神经渲染管线”的同构流程。

日志发我
--------
把 BepInEx\LogOutput.log 和 engine-bridge.log 发回来，就能继续修正坐标/层级/遮罩。
