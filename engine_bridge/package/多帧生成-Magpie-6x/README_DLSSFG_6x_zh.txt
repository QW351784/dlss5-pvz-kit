DLSSFG 6x 实验模块 for 植物大战僵尸融合版 4.2（Magpie Experimental v0.7.1 放宽上限构建）
==============================================================================

一句话：这是把开源 Magpie Experimental v0.7.1 的 DLSS 多帧生成应用层上限从 4x
放宽到 6x 的专用构建：每两帧真实画面之间尝试生成 5 张中间帧（6 倍输出），外加
它自带的 2x/3x/4x/5x 倍率。不改游戏、不改 jar/exe、不写显卡驱动，和引擎桥接 /
DLSS5_Feed / Restore 照常叠加。

它改了什么（和官方 v2.6 包的区别）
------------------------------------------------------------------------------
- Magpie 源码（GPLv3，来源 https://github.com/SAOG0721/Magpie 的 v0.7.1-experimental）：
  1) DlssgSm86Policy.h：最大生成帧 3 -> 5（倍率上限 4x -> 6x），有效倍率 clamp 2..6；
  2) DlssgSm86/native.ini 与 forward.ini：MaxGeneratedFrames=3 -> 5；
  3) DLSSFrameGenerator.cpp：生成帧槽位/互操作禁止插帧缓冲/诊断数组从 3 张扩到 5 张
     （6x 需要 5 个生成帧槽），日志 ceiling=6x；
  4) Renderer.cpp：multiplier 解析 clamp 2..6；
  5) PassThroughFrames.h：共享纹理槽 MAX_SLOTS 6 -> 8，给 6x 输出（6 个/真实帧）留余量；
  6) DLSS_FrameGeneration.hlsl 参数 MAX 4 -> 6，中英文效果目录文案改为 2x-6x。
- 修改后的完整源码、补丁说明和 CI 工作流：
  https://github.com/QW351784/magpie-dlssfg-6x
- 内置的 DLSSG 兼容后端仍是 sdli1995/dlssg_for_sm86 0.4.0（NVIDIA NGX DLSSG 310.9.16，
  NVIDIA 签名运行库 nvngx_dlssg.dll；社区代理 version.dll + sm86_backend.dll + fg_kernels.dll）。
  它的固有能力上限是 5 张生成帧；本补丁把 Magpie 的 INI 和代码上限同步放开到 5 张。
- 本 6x 专用 Magpie 只编译启用了 DLSS Frame Generation 原生后端（外加全部着色器效果，
  如 Anime4K/Sharpen 等）；DLSSNR / XeSSFG / FSR3FG / RTX Video 原生后端不在这个专用
  构建里。要这些功能或更稳的 3x/4x，继续用 v2.6 的“多帧生成-Magpie”官方完整包。

它不是官方 DLSS 5 的 6x
------------------------------------------------------------------------------
NVIDIA 官方 DLSS 5 的 6x 多帧生成要求 RTX 50 系独占硬件和游戏自身接入 Streamline /
DLSS-G；融合版 4.2 是 Unity 2022.3.62 IL2CPP 2D DX11 游戏，没有这些接口。本模块是
“外部捕获窗口 + 开源兼容 DLSSG 后端 + 放宽 Magpie 上限”的社区 6x 实验路线，和官方
画面/延迟表现不会一致；它的价值是能在不改游戏的情况下真的尝试 6x 多帧。

能不能真的跑到 6x，取决于两件事
------------------------------------------------------------------------------
1) 后端通过 NGX 报告的 MultiFrameCountMax 必须 >= 5；
2) 游戏窗口基础帧率要 >= 目标刷新率 / 6（例如 240Hz 屏 6x 需要约 40 个真实画面/秒）。
Magpie 日志会写明实际值，搜 “DLSSFG capabilities” 和 “DLSSFG capacity”：
  - 成功标志：reportedGenerated=5、requested=6x、effective=6x、active=6x、ceiling=6x；
  - 若写 effective=4x / active=4x：说明后端只报了 3 张生成帧，补丁退回到它支持的上限；
    请把日志发给豆包继续看（不是 6x 生效）。
本构建在 GitHub Actions（Windows + MSVC）编译通过；云主机是 Linux 无 Windows GPU，
没有在真机 RTX 4060 上做实机画面验收——这点必须先说清楚。

系统 / 硬件要求
------------------------------------------------------------------------------
- Windows 10/11 x64。
- NVIDIA RTX 40 系为主（RTX 4060 Laptop 8GB 可试）；RTX 50 系原生；RTX 20/30 走
  兼容后端但 6x 未验证；非 NVIDIA 显卡不能用 DLSSFG。
- 游戏用无边框窗口或窗口化，不要独占全屏；捕获窗口选 PlantsVsZombiesRH.exe。
- 6x 每帧要生成 5 张中间帧，GPU 开销和显存占用比 3x/4x 更高；4060 8GB 如果画面卡顿、
  显存爆或 Magpie 报错，先用 v2.6 的 3x/4x 预设，或降低游戏分辨率/画质。
- 6x 的输入延迟也会比 3x/4x 高（基础帧率被 FrameRate_Filter 压到刷新率/6）；点击频率
  慢的 PvZ 一般能接受，但快速拖拽/瞄准类游戏不适合。

安装与使用（5 步）
------------------------------------------------------------------------------
方式 A（推荐，一键脚本，完全离线）：
1) 把整个压缩包完整解压到普通文件夹（不要在压缩包里直接双击）。
2) 关掉游戏；若开着 Smooth Motion / Lossless Scaling / 旧 Magpie，先全部退出。
   本模块自带完整 6x Magpie 运行文件（约 61MB），不需要再下载 582MB 官方包。
3) 双击 “多帧生成-Magpie-6x\安装DLSSFG-6x补丁.bat”：
   - 校验内置 Magpie.exe / resources.pri / DLSSFG 效果文件 / 两份 INI 的 SHA256；
   - 复制到 %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x（独立目录，不覆盖 v2.6 的
     MagpieExperimental，不改游戏目录、不改驱动）；
   - 复制 6x 预设 JSON 到安装目录 presets\，询问是否立即启动 Magpie-6x。
4) 启动 Magpie-6x 后，左侧“效果组”页 -> 顶部“导入” -> 选：
   %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x\presets\PvZ_DLSSFG_6x_预设合集.json
   会多出 7 个 “PvZ DLSSFG 6x - ...Hz (基础...)” 预设。
5) 回主页：
   - 捕获来源选游戏窗口 PlantsVsZombiesRH.exe（先让游戏进无边框窗口，别最小化）；
   - 效果组按屏幕刷新率选下表的 6x 预设；
   - “帧率与刷新” -> 同步模式选“VSync（锁定刷新率）”（有 G-Sync 可试 VRR）；
   - 点开始缩放/按缩放快捷键。正常时 Magpie 浮窗输出接近 基础帧率 × 6。
   - 换预设/改倍率后，停止再重新开始缩放（或浮窗“保存并重启”）才生效。

6x 预设对照表（基础帧率 = 刷新率 / 6）
------------------------------------------------------------------------------
预设名                                   基础帧率   倍率   目标输出
PvZ DLSSFG 6x - 120Hz (基础20)            20        6x     120
PvZ DLSSFG 6x - 144Hz (基础24)            24        6x     144
PvZ DLSSFG 6x - 165Hz (基础27.5)          27.5      6x     165
PvZ DLSSFG 6x - 180Hz (基础30)            30        6x     180
PvZ DLSSFG 6x - 240Hz (基础40)            40        6x     240
PvZ DLSSFG 6x - 300Hz (基础50)            50        6x     300
PvZ DLSSFG 6x - 360Hz (基础60)            60        6x     360

怎么选：
- 先看你的屏幕刷新率，选同名 6x 预设；屏幕 144Hz 就选 6x - 144Hz (基础24)。
- 如果游戏本身锁 30 新画面/秒：6x 实际最多 30 × 6 = 180，240Hz 也到不了 240；先在
  游戏/驱动里解除锁帧，或干脆选 6x - 180Hz 并接受 180。
- 如果只想要 5x：可在 Magpie 效果参数里把 multiplier 从 6 改 5 重新开始缩放（同样
  需要后端 reportedGenerated>=4；日志 active=5x 才算生效）。
- 如果 6x 太吃力：回 v2.6 官方包的 3x/4x 预设；或者 6x 目录也能直接选 2x/3x/4x/5x
  （在效果参数里把倍率改小），但 6x 专用构建不包含 XeSSFG 备选后端。
- 4060 8GB 笔记本：建议先从 6x - 144Hz 或 180Hz 试，确认输出帧率接近目标且不卡顿再上 240Hz。

验证与排障
------------------------------------------------------------------------------
- 看 Magpie 日志（安装目录或 %LOCALAPPDATA%\Magpie 下日志）：搜 “DLSSFG capabilities:”
  和 “DLSSFG capacity:”。active=6x 才是真 6x；active=4x 表示后端只报 3 张生成帧。
- 浮窗输出帧率：6x - 240Hz 正常接近 240；如果只有 120/160，说明后端退化或基础帧率不足。
- 画面全黑/捕获不到：游戏切无边框窗口，捕获选窗口不是显示器；关掉独占全屏；只在独显上跑。
- 画面重影/鬼影：6x 中间帧更多，快速运动边缘更容易有伪影；可改 renderPreset=0 自动，
  或降倍率到 4x/3x 对比。
- 启动报错/闪退：确认没有同时开两个 Magpie；先退出旧 Magpie 再开这个；日志发给豆包。
- 想回到 v2.6 官方 Magpie：直接双击 v2.6 的启动器即可，两个目录互不覆盖；或卸载 6x。

卸载
------------------------------------------------------------------------------
双击“卸载DLSSFG-6x补丁.bat”：只删除 %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x，
不动游戏目录、不动驱动、不动 v2.6 官方 MagpieExperimental 目录和用户配置。

来源与许可
------------------------------------------------------------------------------
- Magpie Experimental v0.7.1：SAOG0721/Magpie，GPLv3；本包是修改版，完整对应源码和补丁
  说明在 https://github.com/QW351784/magpie-dlssfg-6x 。
- dlssg_for_sm86 0.4.0 兼容包（version.dll / sm86_backend.dll / fg_kernels.dll /
  nvngx_dlssg.dll 310.9.16 / LICENSE.md / THIRD_PARTY_NOTICES.txt）：保留原包文件与声明。
- NVIDIA DLSS SDK 310.9.16 许可：安装目录内 NVIDIA-DLSS-LICENSE.txt；NVAPI 许可：
  NVIDIA-NVAPI-LICENSE.txt（构建时由上游脚本复制）。
- 本包不包含游戏文件，不修改游戏，不绕过任何游戏正版校验；只做窗口捕获后的外部分辨率/补帧。
