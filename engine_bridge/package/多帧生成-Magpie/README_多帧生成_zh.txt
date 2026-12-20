DLSS5 多帧生成模块（DLSSFG 2x / 3x / 4x）for 植物大战僵尸融合版 4.2
==============================================================================

一句话：这不是 Smooth Motion 的 2x 插帧，而是真正的 DLSS 多帧生成（DLSS Frame Generation）：
在每两帧真实画面之间补 1 / 2 / 3 帧，3x = 180/165/144 目标里的 3 倍，4x = 240/180/165/144 里的 4 倍。
不改游戏文件、不改 jar/exe，和现有引擎桥接 / DLSS5_Feed / Restore 叠加使用。

为什么用 Magpie Experimental + DLSSFG 来补多帧
------------------------------------------------------------------------------
1) NVIDIA 官方 DLSS 5 的 6x 多帧需要 RTX 50 系独占硬件，并且要游戏本身接入 Streamline / DLSS-G；
   融合版 4.2 是 Unity 2022.3.62 IL2CPP 2D 游戏（DX11），没有这些接口，不能直接套官方 6x。
2) 开源 Magpie Experimental v0.7.1（SAOG0721/Magpie）内置 “DLSSFG\DLSS_FrameGeneration” 效果：
   使用随发布包附带的社区兼容运行库（runtimes/dlssg_sm86，来源 sdli1995/dlssg_for_sm86 0.4.0，
   NVIDIA NGX DLSSG 310.9.16 运行库；RTX 40 系 SM 8.9 走 NewerPtx 路由），不依赖游戏自带 DLSS，
   外部捕获游戏窗口后，用 NVIDIA 的 DLSSG 模型在游戏画面之间生成 2~4 倍帧；
   RTX 40 系（含你的 RTX 4060 笔记本）最高 4x（生成 3 张中间帧），RTX 50 系原生支持。
   Magpie 日志明确写 “ceiling=4x”。
3) 同时附带 XeSSFG（Intel XeSS Frame Generation）3x / 4x 兼容路径作备选后端，万一 DLSSFG
   在你的驱动/显卡组合上初始化失败，还能用 XeSSFG 预设获得多帧。

它和 v2.5 的 Smooth Motion 是什么关系
------------------------------------------------------------------------------
- Smooth Motion：NVIDIA 驱动级 AI 插帧，只有 2x（60 -> 120）。保留给 120Hz 屏或不想开外部捕获时用。
- DLSSFG（本模块）：真·多帧生成，3x / 4x，另有 2x 对照预设；输出帧率约为基础帧率 × 倍数。
- 两种插帧只能开一种！用本模块前，先关游戏，双击包里的
  “关闭插帧-NVIDIA-SmoothMotion.bat”，也不要同时开 Lossless Scaling 等其它插帧。
- DLSS5_Feed / 引擎桥接照常留在游戏内（Alt+C 的 Feeder 开关不变）；Magpie 只是外部捕获，
  不修改游戏，ReShade 画面和 HUD 会一起被捕获。

系统 / 硬件要求
------------------------------------------------------------------------------
- Windows 10/11 x64。
- NVIDIA RTX 40 系或 RTX 50 系显卡（RTX 4060 Laptop 可用；RTX 20/30 的 DLSSFG 不支持，可试 XeSSFG 预设）。
- 建议 NVIDIA 驱动用最新版（本模块不写驱动配置，不需要 NVIDIA App 改设置）。
- 游戏用“无边框窗口”或“窗口化”，不要用独占全屏（Magpie 捕获的是窗口画面）。
- 安装需要至少 2.2 GB 空闲磁盘；首次要下载约 582 MB 官方 Magpie Experimental 包（会自动校验 SHA256）。
- 笔记本请确认游戏运行在独显 RTX 4060 上（NVIDIA 控制面板 / 显示设置里选独显）。

安装与使用（5 步）
------------------------------------------------------------------------------
方式 A（推荐，一键脚本）：
1) 先把整个压缩包完整解压到普通文件夹（不要在压缩包里直接双击 bat）。
2) 关掉游戏。如果之前开过 Smooth Motion，先双击包根目录的
   “关闭插帧-NVIDIA-SmoothMotion.bat”，再继续。
3) 双击本目录 “安装多帧生成-DLSS5-MFG.bat”：
   - 自动检测显卡/磁盘；
   - 从 Magpie 官方 GitHub Release 下载 Magpie-Experimental-x64.zip（v0.7.1-experimental）；
   - 用固定 SHA256 校验（a043ab5af2629f0f87e7dcf69492789b2af63a4f4881b70f1ea5ad634e6a306c）；
   - 解压到 %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental；
   - 复制本目录的预设 JSON 到 MagpieExperimental\presets\；
   - 打开预设文件夹，并询问是否立即启动 Magpie。
   如果 GitHub 下载慢/失败：手动下载
   https://github.com/SAOG0721/Magpie/releases/download/v0.7.1-experimental/Magpie-Experimental-x64.zip
   把 zip 放到本 bat 同目录或包根目录，再双击本 bat；脚本会校验后离线安装。
4) 在 Magpie 里导入预设：
   - 左侧点“效果组”页 -> 顶部点“导入” -> 选择：
     %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental\presets\PvZ_DLSS5_MFG_预设合集.json
   - 导入成功后，效果组列表里会多出 13 个 “PvZ DLSSFG ... / PvZ XeSSFG ...” 预设。
5) 回到“主页”：
   - 捕获来源选游戏窗口 PlantsVsZombiesRH.exe（先让游戏进入无边框窗口，窗口不要最小化）；
   - 效果组按屏幕刷新率选下表里的一个；
   - “帧率与刷新” -> 同步模式选“VSync（锁定刷新率）”（屏幕支持 G-Sync 且开了的话可选“可变刷新率”）；
     如果简单模式里没看到同步模式，可先保持默认的 Fast sync（不限速）试，或切到高级模式再选 VSync；
     内容帧率保持“跟随源”即可（预设里的 FrameRate_Filter 已经把基础帧率定好了）；
   - 点开始缩放（或按 Magpie 默认缩放快捷键）；正常时 Magpie 浮窗输出帧率会接近基础帧率 × 倍数。
   - 换预设/改倍率后，需要停止再重新开始缩放（或浮窗里点“保存并重启”）才生效。
   - 预设名里的“基础xx”是 Magpie 限制的基础上限；如果游戏本身只输出 30 个新画面/秒，实际输出会按
     30 × 倍数来（例如 4x 只有 120）。先看浮窗 FPS；不够就先在游戏设置/显卡驱动里解除游戏锁帧。

预设对照表（按屏幕刷新率选）
------------------------------------------------------------------------------
预设名                                   基础帧率   倍率   目标输出
PvZ DLSSFG 2x - 120Hz (基础60)            60        2x     120
PvZ DLSSFG 3x - 120Hz (基础40)            40        3x     120
PvZ DLSSFG 4x - 120Hz (基础30)            30        4x     120
PvZ DLSSFG 3x - 144Hz (基础48)            48        3x     144
PvZ DLSSFG 4x - 144Hz (基础36)            36        4x     144
PvZ DLSSFG 3x - 165Hz (基础55)            55        3x     165
PvZ DLSSFG 4x - 165Hz (基础41)            41        4x     164
PvZ DLSSFG 3x - 180Hz (基础60)            60        3x     180
PvZ DLSSFG 4x - 180Hz (基础45)            45        4x     180
PvZ DLSSFG 4x - 240Hz (基础60)            60        4x     240
PvZ XeSSFG 3x - 165Hz (基础55)            55        3x     165
PvZ XeSSFG 4x - 144Hz (基础36)            36        4x     144
PvZ XeSSFG 4x - 240Hz (基础60)            60        4x     240

怎么选：
- 144Hz 屏：先试 “DLSSFG 3x - 144Hz (基础48)”；想要更多中间帧且显卡有余量，再试 “4x - 144Hz (基础36)”。
- 165Hz 屏：先试 “DLSSFG 3x - 165Hz (基础55)”；4x 版基础 41，延迟会略高。
- 180Hz 屏：3x 基础 60 最稳（60 -> 180）。
- 240Hz 屏：4x 基础 60（60 -> 240），这是最贴近“官方式 4x 多帧”的场景。
- 120Hz 屏：可试 “3x - 120Hz (基础40)”；如果嫌输入延迟，用 “2x - 120Hz (基础60)” 或回去用 Smooth Motion。
- 60Hz 屏：多帧超过屏幕刷新率没有意义，别开 3x/4x；60Hz 用 2x 或不开。
- RTX 4060 笔记本（8GB 显存）：建议先 3x；4x 如果出现显存不足/掉帧，退回 3x，或把游戏分辨率/画质调低。
- XeSSFG 预设是备选：画风和 DLSSFG 略有不同，DLSSFG 初始化失败或想对比时用。
- 3x 比 4x：中间帧更少、延迟更低、重影更少；4x 帧数更密，但每张生成帧间隔可能长一点。建议从 3x 开始。

验证是否真的生效
------------------------------------------------------------------------------
- Magpie 主页/浮窗会显示当前输出 FPS；4x 240Hz 预设正常应接近 240（受屏幕同步和 GPU 影响）。
- 肉眼：快速移动僵尸/阳光/子弹时，比原来的 60 或 2x 明显更连续；菜单和静态画面两者差不多。
- 也可以临时在效果组里把倍率从 3x 改 4x 重新开始缩放，对比输出 FPS 增加约 1/3。
- 注意：游戏逻辑和输入采样率仍由基础帧率决定（例如 4x-144 的基础是 36 帧），所以鼠标/键盘响应
  不会变成 144 次；它提升的是画面流畅度。植物大战僵尸点击节奏慢，一般没明显问题。

和现有 DLSS5 / 引擎桥接叠放顺序
------------------------------------------------------------------------------
1) 游戏内：ReShade + DLSS5_Feed / Restore + engine-bridge.addon64 + DLSS5EngineBridge.dll（照旧）。
2) 游戏画面输出到窗口 -> Magpie 捕获窗口 -> DLSSFG 多帧 -> 全屏显示（Magpie 会自动加 Bicubic 铺满）。
3) 不要在本模块的预设里再手动加 DLSSNR 或第二个补帧效果（每组只允许一个补帧，叠两个会失败或更糊）。
4) 如果以后停用游戏内 Feeder，只开 Magpie DLSSFG 也能用，只是没有游戏内 AI 画面重塑，画质交给原有画面。

常见问题
------------------------------------------------------------------------------
Q: 提示“需要 RTX 40/50 / DLSSFG 初始化失败”？
A: 确认独显在跑、驱动更新到最新；Magpie 设置里渲染显卡选 RTX 4060 后重启 Magpie；游戏用无边框窗口；
   仍失败就换 XeSSFG 预设（同一合集里已带 3x/4x）。

Q: 画面全黑、捕获不到、或只能看到桌面？
A: 游戏切无边框窗口，不要独占全屏；主页捕获选窗口 PlantsVsZombiesRH.exe，不要选整个显示器；
   Magpie 若提示捕获方式，优先 Graphics Capture；窗口先别最小化。

Q: 有重影/糊字/UI 抖？
A: 先换 3x（比 4x 轻）；或换 XeSSFG 预设对比；静态 HUD 通常没问题，飞行的数字/弹幕边缘可能有轻微重影，
   这是外部捕获补帧的固有边界。把游戏内 Restore 保持开启可保住文字细节。

Q: 输出帧率只有目标的一半（例如选了 4x-240 只到 120）？
A: 多半是游戏本身锁了 30 帧/开启了半刷新或垂直同步。先在游戏设置和 NVIDIA 控制面板里解除锁帧，
   让游戏能真正出 60 帧；再确认 Magpie 浮窗显示的基础内容帧率。若游戏确实只能 30 帧，输出就是 30×倍数。

Q: 掉帧、显存爆了、风扇狂转？
A: 用 3x 预设；把游戏分辨率降到 1080p；关闭后台吃显存的浏览器/录制；4x 在 2K 以上对 8GB 卡更吃紧。
   补帧本身会多占一份帧缓存，4060 笔记本优先 3x 稳定。

Q: 能和 Smooth Motion 一起开吗？
A: 不要。先运行“关闭插帧-NVIDIA-SmoothMotion.bat”；本模块的 DLSSFG 已经包含 2x/3x/4x。
   Smooth Motion 的调试彩条也记得关（“插帧调试条-关闭.bat”）。

Q: 会不会改游戏文件 / 封号？
A: 本模块不改游戏目录、不注入游戏进程，所有文件在 %LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental；
   仅用于单机改版，别带去联机/反作弊场景。

Q: 怎么停 / 怎么卸载？
A: 停止：再按一次 Magpie 缩放快捷键，或托盘右键退出 Magpie。
   卸载：双击 “卸载多帧生成-Magpie.bat”，会删除下载的 Magpie Experimental 和缓存；
   包里的预设 JSON 和 Smooth Motion 脚本不受影响。

文件清单（本目录）
------------------------------------------------------------------------------
安装多帧生成-DLSS5-MFG.bat       一键下载/校验/安装 Magpie Experimental 并复制预设
Install-MultiFrame.ps1           安装脚本本体（UTF-8 BOM）
启动Magpie多帧生成.bat           已安装后的一键启动
卸载多帧生成-Magpie.bat          删除下载的 Magpie Experimental（不改游戏和驱动）
Uninstall-MultiFrame.ps1         卸载脚本本体
PvZ_DLSS5_MFG_预设合集.json      13 个多帧预设（导入 Magpie 的“效果组”页）
README_多帧生成_zh.txt           本说明

来源与许可（重要）
------------------------------------------------------------------------------
- Magpie Experimental v0.7.1（SAOG0721/Magpie，GPLv3）：
  https://github.com/SAOG0721/Magpie/releases/tag/v0.7.1-experimental
  压缩包 SHA256: a043ab5af2629f0f87e7dcf69492789b2af63a4f4881b70f1ea5ad634e6a306c
  大小: 610,128,940 字节（约 582 MB）
- DLSSFG 兼容运行库来自包内 runtimes/dlssg_sm86（sdli1995/dlssg_for_sm86 0.4.0）。
- 本包不重新打包、不上传 Magpie 或 NVIDIA 的二进制文件；安装脚本只从上面的官方 Release 下载并校验哈希，
  因此不改变上游许可；Magpie GPLv3 全文和第三方声明随上游压缩包一起解压到安装目录。
- 这是社区试验模块，不是 NVIDIA 官方 DLSS 5 SDK；官方 DLSS 5 的 6x 多帧仍需要 RTX 50 系 + 游戏接入
  Streamline。这里做到的是不改游戏的前提下、RTX 40 系能拿到的最接近官方的 DLSS 多帧（最高 4x）。
- 说明：本包在云主机上制作并做了源码/配置/脚本校验，未在真实 RTX 4060 笔记本上跑过画面验收；
  首次打开若 Magpie 报 DLSSFG 初始化失败，请直接换合集里的 XeSSFG 3x/4x 预设，并把 Magpie 日志
  （%LOCALAPPDATA%\Magpie\logs 或 Magpie 主页诊断卡片）发给豆包，后续按日志再调。