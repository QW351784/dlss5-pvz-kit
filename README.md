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
0225a2b368430dc585962639d1d6368b44bc06e15df938dd68bff896dbeaaade  DLSS5_植物大战僵尸改版_多显卡试验包.zip
```