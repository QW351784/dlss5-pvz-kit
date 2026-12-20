# DLSS5 Engine Bridge (v2.0.0-alpha, PvZ Fusion 4.2)

Engine-side bridge for DLSS5-Feeder:

1. `EngineBridgePlugin/` — BepInEx 6 IL2CPP plugin for `PlantsVsZombiesRH.exe` (Unity 2022.3.62f1c1). Enumerates `SpriteRenderer`s, computes screen-space motion vectors from transform deltas, layer depth from sorting order, and UI trust mask from layer 5.
2. `EngineBridgeAddon/` — ReShade add-on that reads the shared guide mapping (`Local\QW351784_DLSS5_EngineGuide_v1`, RGBA32F) and binds it to `ENGINE_GUIDE` via `update_texture_bindings`.
3. `shaders/DLSS5_Feed.fx` — Feeder 2.0.0 shader with `DLSS5_MV_PROVIDER=6` (engine guide: true motion vectors + depth; bypasses optical-flow validation).

Install: run the main v1.5.0 kit installer, then drag the Fusion 4.2 folder onto `package/一键安装-引擎桥接-融合版4.2.bat`.

Prebuilt package: `DLSS5_PvZ_EngineBridge_Fusion_v2.0.0-alpha.zip` in the v2.0.0-alpha release (bundles BepInEx 6 IL2CPP be.794 + Unity 2022.3.62 base libs + addon + plugin + patched shader).

Scope: Fusion 4.2 only for now; Godot remake / 32-bit classic mods need their own engine producers. This is a community prototype, not NVIDIA's official DLSS 5 SDK.
