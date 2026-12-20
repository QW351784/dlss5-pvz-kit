# DLSS 5 植物大战僵尸改版试验包

给植物大战僵尸 2D 改版（融合版 / 杂交版 / 杂交重制版 / 新指导版等）尝试注入 DLSS 5 神经渲染的社区试验包。

## 包含内容

- `DLSS5-Feeder` v2.0.0 + 官方安装脚本
- ReShade 6.8 Add-on
- OptiScaler DLSS-NR v0.8.93
- `nvngx_dlssnr.dll` 310.9.16（RTX 20/30/40 修补路线；RTX 50 原生可用）
- `nvngx_dlss.dll` 310.9.1
- dgVoodoo2 2.87.8（32 位 / D3D9 改版路线）
- AMD 显卡独立方案：`AMDNR-Launcher-0.3.5.144.exe`（RX 9000 / 7000，RX 6000 试验）
- Magpie v0.13.0 便携版（免费 2D 画面放大）
- 低负载自动预设：`Passes=1`、`WorkingScale=0.45` + 外围压缩（约 16% 模型像素工作量）、`work_resolution=100`
- 五档预设切换：`切换DLSS5负载预设.bat`（画质 0.67 / 均衡 0.50 / 低负载 0.45+压缩 / 极致 0.40+压缩 / 稳定优先）
- `稳定优先.bat`：0.50 无压缩 + `hold_strength=0.5` + `Style=1` + `Intensity=0.9` + 锐化 0.40，减少闪烁/更自然（约 25% 负载）
- 功能开关与低负载说明：`功能开关与低负载说明.txt`
- 开启效果优化：Feeder `preset=5`（2D/HUD 最佳预设）+ `work_upscale=1` 轻量 RCAS 锐化 `work_sharpness=0.35`
- 默认启用 `DLSS5_Feed_Restore`（排在 `DLSS5_Feed` 下方）：恢复文字/HUD 原始细节（静止 14px 文本锐度 0.84→0.99），并消除 30fps 游戏在 60Hz 下的重复帧抖动

## 功能开关与调节

- **DLSS 5 神经渲染**：游戏内按 `Alt+C` 打开 Feeder 菜单开关；`dlss5-feed.cfg` 里 `enabled=1/0` 也能硬关。
- **AI 超分 / 放大**：`Insert` 打开 OptiScaler 菜单选后端；2D 画面更推荐随包 Magpie（`Win+Shift+A` 开关，卡通/2D 选 Anime4K）。Lossless Scaling 为付费工具，本包不含。
- **AI 插帧**：RTX 40/50 推荐新版多帧生成（v2.6 真 DLSSFG 2x/3x/4x，`多帧生成-Magpie`；v2.7.0-beta 新增本地放宽上限的 6x 实验模块 `多帧生成-Magpie-6x`，最多 6x=5 张生成帧）；Smooth Motion 仍保留作 2x 方案；AMD 用 AMDNR（按 `End` 呼出叠加层，Frame Generation 2x~6x）；通用付费方案是自备 Lossless Scaling 开 LSFG。两种 NVIDIA 插帧不要同时开。
- **低负载配方**：`OptiScaler.ini` 的 `[DlssNr]` 默认 `Passes=1`、`WorkingScale=0.45`、`SpatialCompression=true`（80/90 布局）、`Transfer=1`、`FinishedPicture=false`、`DeferredDLSS=false`、`ResidualAcrossRR=false`；模型像素工作量约满配的 16%。`dlss5-feed.cfg` 保持 `work_resolution=100`、`work_upscale=1`、`work_sharpness=0.35`、`preset=5`。
- **开启效果优化**：默认启用 `DLSS5_Feed_Restore`（ReShadePreset.ini 中排在 `DLSS5_Feed` 后），恢复文字/HUD 细节并消除 30fps@60Hz 抖动；`preset=5` 是 2D/HUD 最佳 DLSS 预设（Feeder README 实测静态 14px 文字锐度 0.84→0.99，滚动文字误差 1.6→0.32）；`work_upscale=1` 在 100% 工作分辨率时只跑 RCAS 锐化；还嫌软把 `work_sharpness` 提到 0.5，想更自然在 OptiScaler 设 `Style=1`/`Intensity=0.9`；静止 UI 轻闪可加 `hold_strength=0.5`。
- **五档预设**：`切换DLSS5负载预设.bat` 选 1 画质（0.67，约 45%）、2 均衡（0.50，约 25%）、3 低负载（0.45+压缩，约 16%，默认）、4 极致低负载（0.40+压缩，约 13%）、5 稳定优先（0.50 无压缩 + hold 0.5 + Style 1/Intensity 0.9 + 锐化 0.40，约 25%，少闪烁）。
- **插帧**：NVIDIA 40 系可在 NVIDIA App / Profile Inspector 给游戏开 Smooth Motion（DX11/DX12；Vulkan 如 Godot 重制版必须关掉），延迟通常比 Lossless Scaling 低；AMD 用 AMDNR Frame Generation。
- **全部一起开**：建议只叠“DLSS 5 + 超分”或“DLSS 5 + 2x 插帧”，帧率锁 60；别在 RTX 4060 笔记本上三项全拉满。

## 使用方法

1. 下载并解压 `DLSS5_植物大战僵尸改版_多显卡试验包.zip`。
2. 备份游戏目录和存档。
3. 先把游戏真正的主程序 `.exe` 拖到 `一键安装-DLSS5到植物大战僵尸改版.bat` 上；建议先试融合版，其次杂交版重制版。
4. 进游戏按 `Alt+C` 打开 Feeder 菜单，开启神经渲染；看 `dlss5-feed.log` / `ReShade.log` 是否出现 `feature 18` 和 `evaluation succeeded`。
5. 如果日志报没有可用的深度缓冲，说明该 2D 改版无法喂给 DLSS 5，换版本或放弃。
6. AMD 显卡直接运行 `amd\AMDNR-Launcher-0.3.5.144.exe`，这是独立方案，不要和 Feeder 混装。

## 重要说明

- 官方 DLSS 5 仅支持 RTX 50；RTX 20/30/40 和 AMD 均为社区非官方解锁，可能崩溃、黑屏、糊字、残影。
- DLSS5-Feeder 做的是原生分辨率 DLAA 神经重绘，不是 DLSS 超分，不会提高帧率；画面放大请另配 Lossless Scaling（Anime4K）或 Magpie。
- 仅用于单机改版，不要用于联机或带反作弊的游戏。
- 来源与致谢：
  - https://github.com/jlrouzies-fr/DLSS5-Feeder
  - https://github.com/jlrouzies-fr/OptiScaler-DLSSNR-PreSR-Multipass
  - https://github.com/ShyVortex/dlss-unlocked
  - https://github.com/3zwr1/AMD-NR---OptiScaler
  - https://reshade.me

## 校验

```text
6f61b721d8d2923df0be6cc1c068717d3a3c444e15a2db43b42b09b723e1c199  DLSS5_PvZ_MultiGPU_Kit_v1.5.0.zip
```

## v2.0.0-alpha 引擎桥接试验版（融合版 4.2）
- 新增 `engine_bridge/`：BepInEx 6 IL2CPP 插件读取真实 Sprite 位移与排序层级 -> 共享内存 RGBA32F 引导纹理 -> `engine-bridge.addon64` 绑定 `ENGINE_GUIDE` -> `DLSS5_Feed.fx` 的 `DLSS5_MV_PROVIDER=6` 使用真运动矢量/分层深度。
- 前置：先装 v1.5.0 主包；再拖入融合版 4.2 运行引擎桥接安装 bat。
- 仅适配融合版 4.2（Unity 2022.3.62f1c1）；其他改版后续单独做。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.0.0-alpha.zip`（41MB）；SHA256 `7c6e020dec5b3f13d046a312f54fde32700ef04a66244025d7a3d3cfaf90ccc3`。


## v2.1.0-beta 引擎桥接优化（融合版 4.2）
- 精灵贴图 alpha 剪影遮罩（4x 下采样缓存）+ 默认 1:1 引导图；
- 旋转/缩放/翻转为逐像素真运动矢量，相机平移背景矢量；
- sortingLayer+sortingOrder+Z 层级深度（UI 不压扁世界深度），UI 识别扩展 layer 5 / UI 排序层 / Canvas；
- 粒子/拖尾/线渲染器区域标记动态未知 -> 当前帧偏置 + 硬件深度回退，消除 0 矢量拖影；
- shader provider 6 可信度分流（A=1 世界真数据；A=0.5 HUD；A=0 动态），Restore 保留。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.1.0-beta.zip`。


## v2.2.0-beta 引擎桥接（性能 + 画质）
- 引导缓冲 RGBA32F -> RGBA16F（带宽/共享内存减半），协议 version=2、bpp=8；
- 32x32 脏块局部重绘：静态画面不再全屏重写，无变化帧跳过纹理上传；
- 常驻精灵常量向量打包 64 位半精度一次写入；
- HUD alpha=0.5 写入 DLSS5_Hud，Restore 走专门 HUD 细节保护路径；
- 保留 v2.1 的 alpha 剪影、逐像素旋转缩放矢量、相机背景矢量、层级深度与动态特效安全区。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.2.0-beta.zip`。


## v2.3.0-beta 引擎桥接（进一步降显存）
- 引导协议 v3：RG16F 运动矢量纹理 + R8 信息纹理（6-bit 深度 + 2-bit 状态），共 5 B/px；
- 引导显存：1080p 10.4MB（RGBA16F 为 16.6MB，初版 RGBA32F 为 33.2MB）；4K 41.5MB；
- 共享内存容量 4K 41.5MB；上传带宽再降 37.5%；
- 保留静止帧零上传、32×32 脏块局部重绘、HUD Restore 标记与动态特效当前帧偏置；
- ResolutionScale 设 0.5 可让引导显存再降至 1/4。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.3.0-beta.zip`。


## v2.4.0-beta 引擎桥接（效果 + 功能优化）
- 14 位层级深度（R16 info 平面，协议 v4，6 B/px）：4096→16384 级，重叠分离更细；
- 剪影 alpha 缓存 2x + 双线性采样，边缘更准；
- 同 sortingOrder 加 Y 轴 + instanceId 稳定排序 tie-break；
- 新增移动 MeshRenderer 动态安全区（移动偏置当前帧、停下自动恢复）；
- 新增配置 UiLayers / MarkDynamicEffects / MarkMovingMeshes；
- 保留 HUD Restore 标记、动态区硬件深度回退、脏块局部重绘、静止帧零上传。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.4.0-beta.zip`。


## v2.5.0-beta 引擎桥接 + AI 插帧（Smooth Motion 2x）
- 新增 NVIDIA Smooth Motion 驱动级 AI 2x 插帧一键配置（RTX 40/50 系；融合版 4.2 DX11；不改游戏文件）；
- 内置 NVIDIA Profile Inspector v3.0.2.1（MIT），自动识别/新建 `PlantsVsZombiesRH.exe` 的驱动配置并回读校验；
- 新增 `开启插帧-NVIDIA-SmoothMotion.bat`、`关闭插帧-NVIDIA-SmoothMotion.bat`、`检查插帧状态.bat`；
- 新增 `插帧调试条-显示.bat` / `插帧调试条-关闭.bat`（在 AI 生成帧上画彩条，直观验证插帧生效）；
- 驱动要求：RTX 40 系 >= 581.08，RTX 50 系 >= 571.86；Vulkan 改版需关闭 Smooth Motion；
- 支持/失败时自动给出 NVIDIA App 手动兜底步骤；v2.4 引擎桥接二进制与效果优化全部保留。
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.5.0-beta.zip`。


## v2.7.0-beta DLSSFG 6x 实验模块（Magpie 应用侧上限 4x → 6x）
- 新增 `engine_bridge/package/多帧生成-Magpie-6x/`：从 Magpie Experimental v0.7.1（SAOG0721/Magpie，GPLv3）源码放宽应用层 4x 上限后重新编译的 6x 专用构建，离线安装到 `%LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x`（独立目录，不覆盖 v2.6 官方 MagpieExperimental，不改游戏/驱动）；
- 补丁：`DlssgSm86Policy` 生成帧上限 3→5 / 倍率 4x→6x；`native.ini`、`forward.ini` 的 `MaxGeneratedFrames=3→5`；`DLSSFrameGenerator.cpp` 生成帧槽位/互操作禁止插帧缓冲/诊断数组扩到 5 张生成帧、日志 `ceiling=6x`；`Renderer.cpp` 两处 multiplier 上限 4→6；`PassThroughFrames.h` `MAX_SLOTS` 6→8；`DLSS_FrameGeneration.hlsl` 参数 `MAX 6` 与中英文目录文案 2x–6x；后端仍为 dlssg_for_sm86 0.4.0 / NVIDIA NGX DLSSG 310.9.16（固有能力上限 5 张生成帧）；
- 7 个 6x 预设：120Hz 基础20、144Hz 基础24、165Hz 基础27.5、180Hz 基础30、240Hz 基础40、300Hz 基础50、360Hz 基础60（基础=刷新率/6）；主合集并入后共 20 个预设；
- 验证方式：看日志 `DLSSFG capabilities` / `DLSSFG capacity`，`reportedGenerated=5`、`requested=6x`、`effective=6x`、`active=6x`、`ceiling=6x` 才算真 6x；若后端只报 3 张生成帧会退回 4x（`active=4x`）；
- 6x 专用构建只启用 DLSSFG 原生后端 + 全部着色器效果，不含 DLSSNR/XeSSFG/FSR3FG/RTX Video 原生后端（这些继续用 v2.6 官方完整包）；
- 局限/验证：已在 GitHub Actions（Windows + MSVC）编译通过、策略单测与安装/卸载脚本已本地验证；云主机无 Windows GPU，**未做真机 RTX 4060 的 6x 画面验收**。6x 是否真生效取决于兼容后端是否通过 NGX 报告 `MultiFrameCountMax=5`，以本机日志为准；4060 8GB 显存/延迟吃紧时继续用 v2.6 的 3x/4x；
- 修改版 Magpie 完整源码（GPLv3）：https://github.com/QW351784/magpie-dlssfg-6x ；
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.7.0-beta.zip`、`PvZ_DLSS5_MFG_Presets.json`、`PvZ_DLSSFG_6x_Presets.json`、`README_EngineBridge_zh_v2.7.0-beta.txt`、`README_DLSSFG_6x_zh.txt`。

## v2.6.0-beta 引擎桥接 + 真·DLSS 多帧生成（DLSSFG 2x/3x/4x）
- 新增 `engine_bridge/package/多帧生成-Magpie/`：一键脚本从 Magpie 官方 Release 下载并校验 Magpie Experimental v0.7.1（SHA256 `a043ab5af2629f0f87e7dcf69492789b2af63a4f4881b70f1ea5ad634e6a306c`），解压到 `%LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental`，不改游戏目录/驱动；
- 内置 `DLSSFG\DLSS_FrameGeneration`（dlssg_sm86 兼容运行库，NVIDIA DLSSG 310.9.16，RTX 40 SM 8.9 走 NewerPtx 路由，最高 4x = 生成 3 张中间帧），补上 3x/4x 真多帧，不再局限于 Smooth Motion 2x；
- 13 个导入式预设：DLSSFG 2x/3x/4x 覆盖 120/144/165/180/240Hz 屏（如 144Hz：3x 基础48 / 4x 基础36；240Hz：4x 基础60 → 240），另带 XeSSFG 3x/4x 备选；
- 游戏内 ReShade + DLSS5_Feed/Restore + 引擎桥接不变；Magpie 外部捕获游戏窗口 → DLSSFG 多帧 → 全屏输出；与 Smooth Motion 互斥（先运行关闭 bat）；
- 局限：RTX 40 最高 4x，官方 DLSS 5 的 6x 仍为 RTX 50 独占且要求游戏接入 Streamline；HUD/快速运动可能有轻微重影，4060 8GB 建议先 3x；
- 资产：`DLSS5_PvZ_EngineBridge_Fusion_v2.6.0-beta.zip`、`PvZ_DLSS5_MFG_预设合集.json`。
