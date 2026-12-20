DLSS5 引擎桥接优化版 v2.4.0-beta（融合版 4.2 / Unity 2022.3.62 IL2CPP 64 位）
====================================================================

这版改了什么（效果 + 功能，资源先放一边）
----------------------------------------
效果：
1) 深度从 6 位升到 14 位（R16_UNORM，16384 级）：重叠精灵/层级深度分离更细，不再出现同层台阶；协议 v4，引导 6 B/px（1080p 12.4MB / 4K 49.8MB）。
2) 精灵 alpha 剪影缓存从 4x 降到 2x，并改为双线性采样：轮廓边缘更准、透明边更少锯齿。
3) 同一 sortingOrder 的精灵加入 Y 轴排序 tie-break（屏幕下方优先盖在上面）+ instanceId 稳定排序，重叠绘制顺序更接近 2D 游戏直觉，guide 覆盖顺序更稳定。
功能：
4) 动态 MeshRenderer 安全区：移动中的 Mesh 区域自动偏置当前帧（不拖影）；停下后自动恢复可信静态。
5) 可配置 UI 层：BepInEx 配置 UiLayers（默认 "5"，可写 "5,13"），同时保留 sortingLayer "UI" 和 Canvas 父级识别。
6) 动态特效开关 MarkDynamicEffects；动态 Mesh 开关 MarkMovingMeshes。
7) 保留并继续生效：HUD alpha=0.5 写入 DLSS5_Hud -> Restore 专门 HUD 细节保护；alpha=0 动态区当前帧偏置 + 硬件深度回退；静止帧零上传 + 32×32 脏块局部重绘。

v2.3 的降显存规则仍然保留
-------------------------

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
- BepInEx\LogOutput.log：应出现 “Engine guide mapping ready (capacity 4K RG16F+R16, v2.4)” 和 “DLSS5 Engine Bridge plugin loaded v2.4.0”。
- 游戏目录 engine-bridge.log：应出现 “guide textures created ... RG16F ... + R16 ...”。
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
