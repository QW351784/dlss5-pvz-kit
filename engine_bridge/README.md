# DLSS5 Engine Bridge (v2.6.0-beta, PvZ Fusion 4.2)

Engine-side bridge for DLSS5-Feeder, plus AI frame generation:
- Smooth Motion 2x one-click setup (driver-level), and
- real DLSS multi-frame generation (DLSSFG 2x/3x/4x) via Magpie Experimental v0.7.1 (external window capture, no game modification).

1. `EngineBridgePlugin/` — BepInEx 6 IL2CPP plugin for `PlantsVsZombiesRH.exe` (Unity 2022.3.62f1c1). Enumerates `SpriteRenderer`s, computes screen-space motion vectors from transform deltas, layer depth from sorting order, and UI trust mask.
2. `EngineBridgeAddon/` — ReShade add-on that reads the shared guide mapping (`Local\QW351784_DLSS5_EngineGuide_v1`, RG16F MV + R16 info, protocol v4) and binds it to `ENGINE_GUIDE_MV` / `ENGINE_GUIDE_INFO` via `update_texture_bindings`.
3. `shaders/DLSS5_Feed.fx` — Feeder 2.0.0 shader with `DLSS5_MV_PROVIDER=6` (engine guide: true motion vectors + depth; bypasses optical-flow validation).
4. `package/*SmoothMotion*.ps1` / `开启插帧-NVIDIA-SmoothMotion.bat` — driver-level Smooth Motion 2x AI frame generation for RTX 40/50 (DX11), configured via bundled NVIDIA Profile Inspector v3.0.2.1 with read-back verification, plus debug-bars verification.
5. `package/多帧生成-Magpie/` — multi-frame generation module: `安装多帧生成-DLSS5-MFG.bat` downloads & SHA256-verifies Magpie Experimental v0.7.1 from the upstream GitHub Release (`SAOG0721/Magpie`), extracts to `%LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental`, and copies 13 importable presets (`PvZ_DLSS5_MFG_预设合集.json`): DLSSFG 2x/3x/4x for 120/144/165/180/240Hz plus XeSSFG 3x/4x fallback. RTX 40 (SM 8.9) runs DLSSFG through the bundled `dlssg_sm86` compatibility runtime (NVIDIA DLSSG 310.9.16, NewerPtx route), ceiling 4x (3 generated frames). Magpie is GPLv3 and is downloaded from upstream, not repacked into this kit.

Install: run the main v1.5.0 kit installer, then drag the Fusion 4.2 folder onto `package/一键安装-引擎桥接-融合版4.2.bat`. For multi-frame: close the game, disable Smooth Motion if it was enabled (`关闭插帧-NVIDIA-SmoothMotion.bat`), run `package/多帧生成-Magpie/安装多帧生成-DLSS5-MFG.bat`, then import the preset JSON in Magpie's Scaling modes page and capture the `PlantsVsZombiesRH.exe` window (borderless/windowed).

Prebuilt package: `DLSS5_PvZ_EngineBridge_Fusion_v2.6.0-beta.zip` in the v2.6.0-beta release.

Scope: Fusion 4.2 only for now; Godot remake / 32-bit classic mods need their own engine producers. DLSSFG is NVIDIA's DLSS Frame Generation model running on a community compatibility runtime; capped at 4x on RTX 40; official DLSS 5 6x is RTX 50 + Streamline-integrated games only. This remains a community prototype, not NVIDIA's official DLSS 5 SDK. Do not enable Smooth Motion and DLSSFG together.