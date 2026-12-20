DLSS5 引擎桥接 + DLSS 多帧生成（最高 6x，v2.7.0-beta）（融合版 4.2 / Unity 2022.3.62 IL2CPP 64 位）
================================================================================

这版新增：DLSSFG 6x 实验模块（Magpie v0.7.1 应用层上限 4x -> 6x 的本地构建）
-------------------------------------------------------------------------------
0) 想要 6x：双击 “多帧生成-Magpie-6x\安装DLSSFG-6x补丁.bat”。
   内置的是从 Magpie Experimental v0.7.1 源码放宽上限后重新编译的专用 6x 构建（约 61MB，
   完全离线，不用下载 582MB 官方包），安装到
   %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x（独立目录，不覆盖 v2.6 官方
   MagpieExperimental，不改游戏/驱动）。补丁把源码里人为的 4x 上限（DlssgSm86Policy 3 张
   生成帧、ini MaxGeneratedFrames=3、Renderer/UI multiplier max=4）同步放宽到 6x/5 张生成帧；
   对应 GPLv3 源码在 https://github.com/QW351784/magpie-dlssfg-6x 。
   6x 专用 Magpie 只含 DLSSFG 原生后端 + 着色器效果；DLSSNR/XeSSFG/FSR3FG/RTX Video
   原生后端请继续用 v2.6 的官方完整包。6x 预设带 7 个：DLSSFG 6x 对应
   120/144/165/180/240/300/360Hz（基础=刷新率/6，如 240Hz 基础40）。
   能不能真 6x 看日志：DLSSFG capabilities/capacity 里 requested=6x effective=6x active=6x
   且 ceiling=6x；若 active=4x 说明后端只报 3 张生成帧，会退回 4x。云主机无 Windows GPU，
   本构建已在 GitHub Actions 编译通过，但未做真机 RTX 4060 画面验收。
   6x 每帧多生成 2 张中间帧，4060 8GB 若吃力或嫌延迟高，继续用 v2.6 的 3x/4x 预设。
   详细步骤/表/排障看 “多帧生成-Magpie-6x\README_DLSSFG_6x_zh.txt”。

v2.6 已有：真·DLSS 多帧生成（DLSSFG 2x/3x/4x，不再是只能 2x 的 Smooth Motion）
-------------------------------------------------------------------------------
1) 入口：双击 “多帧生成-Magpie\安装多帧生成-DLSS5-MFG.bat”。
   脚本从 Magpie 官方 GitHub Release 下载 Magpie Experimental v0.7.1（社区维护，内置
   DLSSFG / DLSSNR 等原生效果），校验 SHA256 后解压到
   %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental，不改游戏目录。
2) 为什么这能多帧：Magpie Experimental 内置 DLSSFG\DLSS_FrameGeneration，自带
   dlssg_sm86 兼容运行库（NVIDIA DLSSG 310.9.16 模型）；RTX 40 系（SM 8.9）走 NewerPtx
   路由，最高生成 3 张中间帧 = 4x；RTX 50 系原生支持。外部捕获游戏窗口后补帧，
   不要求游戏接入 DLSS / Streamline，所以融合版 4.2 也能用。
3) 三种倍率：v2.6 官方包合集带 13 个预设：DLSSFG 2x/3x/4x（按 120/144/165/180/240Hz 分基础帧率）
   + XeSSFG 3x/4x 备选；v2.7 主合集额外并入 7 个 DLSSFG 6x 预设（共 20 个）。例：144Hz 选 3x 基础48（48 -> 144）或 4x 基础36（36 -> 144）；
   165Hz 选 3x 基础55 / 4x 基础41；240Hz 选 4x 基础60（60 -> 240）。
4) 真多帧 vs Smooth Motion：Smooth Motion 是驱动级 2x，保留用于 120Hz 或不想开外部捕获；
   两者不要同时开。用多帧前先关游戏，运行 “关闭插帧-NVIDIA-SmoothMotion.bat”。
5) 和现有链路的关系：游戏内 ReShade + DLSS5_Feed/Restore + 引擎桥接照旧；Magpie 只负责
   捕获窗口 -> DLSSFG 多帧 -> 全屏输出。不要同一组里再叠第二个补帧或 DLSSNR。
6) 详细步骤、预设表、故障排查：看 “多帧生成-Magpie\README_多帧生成_zh.txt”。
   导入方法：Magpie 左侧“效果组”页 -> 顶部“导入” -> 选安装目录 presets 下的
   PvZ_DLSS5_MFG_预设合集.json；主页选 PlantsVsZombiesRH.exe 窗口，游戏用无边框窗口。

v2.5 已有：NVIDIA Smooth Motion AI 插帧（2x，驱动级）
--------------------------------------------------
1) 怎么插帧：用 NVIDIA 驱动自带的 AI 模型，在最终交换链的每两帧之间推断出 1 帧（2x），
   不改游戏文件、不改 jar/exe，和引擎桥接 / DLSS5_Feed / Restore 叠加使用。
2) 为什么不做在 ReShade 插件里：ReShade addon 只能改当前帧，不能安全地向交换链额外呈现一帧；
   自己写 Present 钩子只能做画面混合（重影明显），效果和代价都不如驱动级 AI 插帧。
   所以这里接入的是 NVIDIA 官方 Smooth Motion，RTX 4060 笔记本可直接用。
3) 使用条件：
   - NVIDIA GeForce RTX 40 系或 RTX 50 系（RTX 4060 Laptop 支持；30 系及以下不支持）。
   - RTX 40 系驱动 >= 581.08；RTX 50 系驱动 >= 571.86（建议直接用 NVIDIA App 更新到最新）。
   - 游戏是 DirectX 11（融合版 4.2 是 DX11）；笔记本请确保游戏跑在独显上。
   - 开关前先关闭游戏，改完重启游戏才生效。

一键开启 / 关闭 / 验证（新增 5 个 bat）
--------------------------------------
开启：先关游戏，双击 “开启插帧-NVIDIA-SmoothMotion.bat”，UAC 点“是”。
  脚本会：检测显卡和驱动版本 -> 用内置 NVIDIA Profile Inspector v3.0.2.1 写入
  PlantsVsZombiesRH.exe 的 NVIDIA 配置（Enable=On，API=DX11）-> 回读配置校验 -> 打印 [OK]。
  如果自动写入被别的同名配置占用，脚本会给出 NVIDIA App 手动兜底步骤。
关闭：双击 “关闭插帧-NVIDIA-SmoothMotion.bat”，重启游戏。
状态：双击 “检查插帧状态.bat”，显示显卡/驱动/配置名/插帧开关/API/调试彩条。
验证：双击 “插帧调试条-显示.bat” 后进游戏，AI 生成的帧上会出现彩色条，看到即生效；
      看完双击 “插帧调试条-关闭.bat” 关掉彩条（不影响插帧）。
手动兜底：NVIDIA App -> 图形 -> 程序设置 -> 添加 PlantsVsZombiesRH.exe ->
      驱动程序设置 -> “平滑运动 / Smooth Motion” 打开。
      或管理员运行 files\npi\nvidiaProfileInspector.exe，选该游戏配置：
      Smooth Motion - Enable = On，Smooth Motion - Enabled APIs = Allow DX11，Apply changes。

效果建议
--------
- 屏幕刷新率调到最高。Smooth Motion 是 2x：120Hz 屏在游戏里锁 60 帧可稳定 60 -> 120；
  144Hz 屏可试 72 或锁 60；不锁帧也能插，但高刷新余量越大越稳。
- 它是驱动根据前后两帧推断的，不读取本插件的引擎运动矢量；PvZ 2D 场景简单，实际观感接近
  原生 2x 帧生成，但细文字/HUD 可能有极轻微重影，输入延迟会比不插帧多一点。
- 如果有重影、菜单抖动、操作发飘，直接运行关闭 bat；不要同时再叠 Lossless Scaling 等其它插帧。
- Vulkan 改版（Godot 重制版等）不要开 Smooth Motion，会和 Feeder 的深度/效果链冲突。
- 非 RTX 40/50 显卡：用 Lossless Scaling LSFG 3（付费，本包不含）；AMD 用 AMDNR 的 Frame Generation。

v2.4 已有的效果 + 功能（本版保留，二进文件不变）
----------------------------------------------
效果：
1) 深度从 6 位升到 14 位（R16_UNORM，16384 级）：重叠精灵/层级深度分离更细；协议 v4，引导 6 B/px（1080p 12.4MB / 4K 49.8MB）。
2) 精灵 alpha 剪影缓存 2x + 双线性采样：轮廓边缘更准、透明边更少锯齿。
3) 同一 sortingOrder 的精灵加入 Y 轴排序 tie-break + instanceId 稳定顺序，重叠覆盖顺序更稳。
功能：
4) 动态 MeshRenderer 安全区：移动中的 Mesh 区域自动偏置当前帧；停下后恢复可信静态。
5) 可配置 UI 层：BepInEx 配置 UiLayers（默认 "5"，可写 "5,13"），保留 sortingLayer "UI" 和 Canvas 识别。
6) 动态特效开关 MarkDynamicEffects；动态 Mesh 开关 MarkMovingMeshes。
7) HUD alpha=0.5 写入 DLSS5_Hud -> Restore 专门 HUD 细节保护；alpha=0 动态区当前帧偏置 + 硬件深度回退；
   静止帧零上传 + 32x32 脏块局部重绘；RG16F 运动 + R16 信息双纹理引导（共 6 B/px）。

v2.1 原有功能
-------------
1) 精灵轮廓遮罩：从 Sprite 贴图 alpha 生成剪影，不再整块矩形写入。
2) 逐像素运动矢量：平移/旋转/缩放/翻转按“上一帧矩阵 -> 当前帧矩阵”逐像素计算；相机位移时背景和精灵都有矢量。
3) 层级深度：按 sortingLayer + sortingOrder + Z 排序（UI 不参与世界深度归一化）。
4) UI 识别：layer 5 + sortingLayer "UI" + Canvas 父级。
5) 动态特效安全处理：ParticleSystemRenderer / LineRenderer / TrailRenderer 区域标记未知/动态，偏置当前帧；深度回退硬件深度。
6) 引导图默认 1:1 屏幕分辨率；配置可降到 0.5 省 CPU/带宽。
7) shader provider 6 可信度分流：A=1 世界精灵/静态背景用引擎真矢量与深度；A=0.5 HUD 和 A=0 动态区强制当前帧偏置。

安装引擎桥接
------------
前置：先安装 v1.5.0 主包（ReShade + Feeder + OptiScaler 链路已工作），并关闭游戏。
把融合版 4.2 目录（或 PlantsVsZombiesRH.exe）拖到“一键安装-引擎桥接-融合版4.2.bat”上：
- 安装/保留 BepInEx 6 IL2CPP be.794；
- 放置 Unity 2022.3.62 离线基础库；
- 复制 DLSS5EngineBridge.dll 到 BepInEx\plugins\；
- 复制 engine-bridge.addon64 到游戏根目录；
- 复制 provider 6 版 DLSS5_Feed.fx 到 reshade-shaders\Shaders\（原版备份为 .before-enginebridge）；
- ReShadePreset.ini 设 DLSS5_MV_PROVIDER=6，并保证 DLSS5_Feed_Restore 在 DLSS5_Feed 之后。

首次启动会由 BepInEx 生成 interop（约 10-30 秒）。成功后检查：
- BepInEx\LogOutput.log：应出现 “Engine guide mapping ready (capacity 4K RG16F+R16, v2.4)” 和 “DLSS5 Engine Bridge plugin loaded v2.4.0”。
- 游戏目录 engine-bridge.log：应出现 “guide textures created ... RG16F ... + R16 ...”。
- ReShade 的 Motion vector provider 应显示 “Engine bridge (true motion vectors + depth)”。

可调项（BepInEx\config\com.qw351784.dlss5.enginebridge.fusion.cfg）
-----------------------------------------------------------------
ResolutionScale：默认 1.0（最精确）；降到 0.5 明显省 CPU/带宽，边缘略粗。
UseSpriteAlphaMask：默认 true；贴图不可读时自动退回四边形。
MaskUiLayer：默认 true；HUD 偏置当前帧并交给 Restore 保细节。
MotionScale：默认 1.0，仅调试用。

文件清单（v2.7 新增）
多帧生成-Magpie-6x\安装DLSSFG-6x补丁.bat   离线安装 6x 专用 Magpie 到独立目录并校验 SHA256
多帧生成-Magpie-6x\启动Magpie-6x.bat        启动 6x 专用 Magpie
多帧生成-Magpie-6x\卸载DLSSFG-6x补丁.bat    只删除 MagpieExperimental6x 目录
多帧生成-Magpie-6x\app\                    内置 6x 专用 Magpie 构建（Magpie.exe/resources.pri/effects/runtimes）
多帧生成-Magpie-6x\PvZ_DLSSFG_6x_预设合集.json  7 个 DLSSFG 6x 预设
多帧生成-Magpie-6x\README_DLSSFG_6x_zh.txt  6x 用法/预设表/排障/来源许可

文件清单（v2.6 新增）
---------------------
多帧生成-Magpie\安装多帧生成-DLSS5-MFG.bat   一键下载/校验/安装 Magpie Experimental + 复制预设
多帧生成-Magpie\启动Magpie多帧生成.bat       已安装后一键启动
多帧生成-Magpie\卸载多帧生成-Magpie.bat      删除下载的 Magpie Experimental（不改游戏/驱动）
多帧生成-Magpie\Install-MultiFrame.ps1、Uninstall-MultiFrame.ps1   脚本本体
多帧生成-Magpie\PvZ_DLSS5_MFG_预设合集.json  13 个 DLSSFG/XeSSFG 2x-4x 预设
多帧生成-Magpie\README_多帧生成_zh.txt       用法/预设表/排障/来源许可

文件清单（v2.5）
----------------
开启插帧-NVIDIA-SmoothMotion.bat    一键开启 Smooth Motion 2x AI 插帧
关闭插帧-NVIDIA-SmoothMotion.bat    一键关闭
检查插帧状态.bat                    查看显卡/驱动/开关/调试条状态
插帧调试条-显示.bat / 插帧调试条-关闭.bat   验证插帧是否生效
Enable-SmoothMotion.ps1、Disable-SmoothMotion.ps1、Check-SmoothMotion.ps1、
Set-SmoothMotionBars.ps1、SmoothMotion-Common.ps1   脚本本体
files\npi\                          NVIDIA Profile Inspector v3.0.2.1（MIT，用于写/读驱动配置）

仍然存在的边界
--------------
- 只处理 SpriteRenderer + 特效包围盒；Spine 网格、自定义 Shader 网格没有真实矢量，会按动态未知区偏置当前帧。
- 深度是 2D 画家排序层级，不是硬件 Z-buffer；同 sortingOrder 内的细微遮挡仍靠光流/历史验证。
- 相机背景矢量是 2D 平移近似；大幅旋转/透视相机变化会有偏差。
- Smooth Motion 是驱动级 2x 插帧；DLSSFG 是真多帧（2x-4x），两者不要同时开。RTX 40 系最高 4x
  （每两帧补 3 帧）；官方 DLSS 5 的 6x 多帧是 RTX 50 独占且要求游戏接入 Streamline，2D 改版不满足。
- 多帧靠 Magpie Experimental 外部捕获窗口实现，游戏需要无边框窗口；HUD/快速运动边缘可能有轻微重影，
  输入采样仍按基础帧率（例如 4x-144 基础 36）。4060 8GB 建议先 3x，4x 更适合 240Hz 屏/有余量时。
- 仍只适配融合版 4.2；其他改版需各自接引擎数据源。
- 不是 NVIDIA 官方 DLSS 5 SDK，不含官方模型权重；目标是消除明显拖影/边缘糊/HUD 烂并补上接近官方的
  多帧流畅度（RTX 40 在 4x 以内的最佳社区路线）。
- 本包在云主机上制作并做源码/配置/脚本校验，未在真机 RTX 4060 上做画面验收；若 DLSSFG 初始化失败，
  先换合集里的 XeSSFG 3x/4x 预设，并把 Magpie 主页诊断/日志发给豆包。

问题反馈
--------
发 BepInEx\LogOutput.log、engine-bridge.log、以及“检查插帧状态.bat”的输出，并说明用的是哪个改版/分辨率。