# DLSS5 Engine Bridge (v2.5.0-beta, PvZ Fusion 4.2)

Engine-side bridge for DLSS5-Feeder, plus NVIDIA Smooth Motion 2x AI frame generation one-click setup:

1. `EngineBridgePlugin/` — BepInEx 6 IL2CPP plugin for `PlantsVsZombiesRH.exe` (Unity 2022.3.62f1c1). Enumerates `SpriteRenderer`s, computes screen-space motion vectors from transform deltas, layer depth from sorting order, and UI trust mask.
2. `EngineBridgeAddon/` — ReShade add-on that reads the shared guide mapping (`Local\QW351784_DLSS5_EngineGuide_v1`, RG16F MV + R16 info, protocol v4) and binds it to `ENGINE_GUIDE_MV` / `ENGINE_GUIDE_INFO` via `update_texture_bindings`.
3. `shaders/DLSS5_Feed.fx` — Feeder 2.0.0 shader with `DLSS5_MV_PROVIDER=6` (engine guide: true motion vectors + depth; bypasses optical-flow validation).
4. `package/*SmoothMotion*.ps1` / `开启插帧-NVIDIA-SmoothMotion.bat` — driver-level Smooth Motion 2x AI frame generation for RTX 40/50 (DX11), configured via bundled NVIDIA Profile Inspector v3.0.2.1 with read-back verification, plus debug-bars verification.

Install: run the main v1.5.0 kit installer, then drag the Fusion 4.2 folder onto `package/一键安装-引擎桥接-融合版4.2.bat`. Close the game and run `package/开启插帧-NVIDIA-SmoothMotion.bat` for AI frame generation.

Prebuilt package: `DLSS5_PvZ_EngineBridge_Fusion_v2.5.0-beta.zip` in the v2.5.0-beta release.

Scope: Fusion 4.2 only for now; Godot remake / 32-bit classic mods need their own engine producers. Smooth Motion is NVIDIA's driver AI interpolation (2x); this is a community prototype, not NVIDIA's official DLSS 5 SDK.
