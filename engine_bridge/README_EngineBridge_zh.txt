DLSS5 引擎桥接优化版 v2.2.0-beta（融合版 4.2 / Unity 2022.3.62 IL2CPP 64 位）
====================================================================

这版改了什么（性能 + 画质）
--------------------------
性能：
1) 引导缓冲从 RGBA32F 改为 RGBA16F（半精度浮点）：显存/共享内存和每帧上传带宽直接减半。
2) 引入 32x32 脏块局部重绘：只有新出现、移动、旋转/缩放、销毁的精灵或动态特效所在块才重算；全屏静态时每帧跳过重绘并跳过纹理上传（插件不改 frame 计数，addon 不 update_texture_region）。
3) 常驻矢量精灵一次打包成 64 位半精度像素写入（每像素一次 64 位存储），不再每帧全屏清 16 字节/像素。
画质：
4) HUD 精灵（alpha 0.5）现在会写入 DLSS5_Hud 标记：Restore 走专门 HUD 路径保留文字细节，HUD 不参与历史验证，不会被当火焰/烟雾处理。
5) 保留 v2.1 的 alpha 剪影、逐像素旋转缩放运动矢量、相机背景矢量、sortingLayer+sortingOrder+Z 层级深度、UI/特效分流。

v2.1 原有的功能
---------------
1) 精灵轮廓遮罩：从 Sprite 贴图 alpha 生成剪影（4x 下采样缓存），不再整块矩形写入；透明边不会再带运动矢量，明显减少拖影和白边。
2) 逐像素运动矢量：除平移外，旋转/缩放/翻转也按“上一帧矩阵 -> 当前帧矩阵”逐像素计算；相机位移时背景与精灵都有对应矢量。
3) 层级深度：按 sortingLayer + sortingOrder + Z 排序（UI 不参与世界范围归一化），避免一个高层 UI 把整屏世界深度压扁。
4) 更稳的 UI 识别：layer 5 + sortingLayer “UI” + Canvas 父级三类判断。
5) 动态特效安全处理：ParticleSystemRenderer / LineRenderer / TrailRenderer 覆盖区域标记为“未知/动态”，shader 里直接偏置当前帧（不拿 0 矢量去拖影）；深度回退硬件深度。
6) 引导图默认 1:1 屏幕分辨率（原 0.5），边缘最准；配置里可降回 0.5 省 CPU/显存带宽。
7) shader provider 6 改为可信度分流：A=1 世界精灵/静态背景用引擎真矢量与引擎深度；A=0.5 HUD 和 A=0 动态区强制当前帧偏置。

安装
----
前置：先安装 v1.5.0 主包（ReShade + Feeder + OptiScaler 链路已工作），并关闭游戏。
把融合版 4.2 目录拖到“一键安装-引擎桥接-融合版4.2.bat”上：
- 安装/保留 BepInEx 6 IL2CPP be.794；
- 放置 Unity 2022.3.62 离线基础库；
- 复制 DLSS5EngineBridge.dll 到 BepInEx\plugins\；
- 复制 engine-bridge.addon64 到游戏根目录；
- 复制 provider 6 版 DLSS5_Feed.fx 到 reshade-shaders\Shaders\（原版备份为 .before-enginebridge）；
- ReShadePreset.ini 设 DLSS5_MV_PROVIDER=6，并保证 DLSS5_Feed_Restore 在 DLSS5_Feed 之后。

首次启动会由 BepInEx 生成 interop（约 10-30 秒）。成功后检查：
- BepInEx\LogOutput.log：应出现 “Engine guide mapping ready (capacity 4K RGBA16F, v2.2)” 和 “DLSS5 Engine Bridge plugin loaded v2.2.0”。
- 游戏目录 engine-bridge.log：应出现 “guide texture created ... RGBA16F (bpp 8)”。
- ReShade 的 Motion vector provider 应显示 “Engine bridge (true motion vectors + depth)”。

可调项（BepInEx\config\com.qw351784.dlss5.enginebridge.fusion.cfg）
-----------------------------------------------------------------
ResolutionScale：默认 1.0（最精确）；降到 0.5 明显省 CPU/带宽，边缘略粗。
UseSpriteAlphaMask：默认 true；贴图不可读时自动退回四边形。
MaskUiLayer：默认 true；HUD 偏置当前帧并交给 Restore 保细节。
MotionScale：默认 1.0，仅调试用。

仍然存在的边界
--------------
- 只处理 SpriteRenderer + 特效包围盒；Spine 网格、任意自定义 Shader 网格没有真实矢量，会按“动态未知区”偏置当前帧（不拖影，但也不会被神经渲染充分增强）。
- 深度是 2D 画家排序层级，不是硬件 Z-buffer；同一 sortingOrder 内的细微遮挡仍靠光流/历史验证。
- 相机背景矢量是 2D 平移近似；大幅旋转/透视相机变化会有偏差。
- 仍只适配融合版 4.2；其他改版需各自接引擎数据源。
- 不是 NVIDIA 官方 DLSS 5 SDK，不含官方模型权重；目标是消除明显拖影/边缘糊/HUD 烂，不是宣称逐像素等同官方。

问题反馈
--------
发 BepInEx\LogOutput.log、engine-bridge.log，并说明用的是哪个改版/分辨率。
