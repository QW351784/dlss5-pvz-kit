// DLSS5 Engine Bridge addon: binds the game-engine guide texture (shared memory) to
// DLSS5_Feed.fx texture semantic ENGINE_GUIDE (provider 6).
#include <windows.h>
static const GUID g_engine_bridge_null_guid = {};
#undef __uuidof
#define __uuidof(x) g_engine_bridge_null_guid
#include <reshade.hpp>
#include <cstdint>
#include <cstdio>
#include <cstring>

namespace {
constexpr wchar_t kMapName[] = L"Local\\QW351784_DLSS5_EngineGuide_v1";
constexpr uint32_t kMagic = 0x51454731; // "QEG1"
constexpr uint32_t kVersion = 2; // v2: RGBA16F guide (bpp 8)

#pragma pack(push, 1)
struct GuideHeader {
    uint32_t magic;
    uint32_t version;
    int32_t  width;
    int32_t  height;
    uint32_t bpp;          // bytes per pixel (16)
    uint32_t frame;        // incremented after each completed frame
    uint32_t producer_pid;
    uint32_t flags;
    uint64_t reserved0;
    uint64_t reserved1;
};
#pragma pack(pop)
static_assert(sizeof(GuideHeader) == 48, "header size");

HANDLE g_map = nullptr;
const uint8_t* g_view = nullptr;
reshade::api::resource g_tex = {};
reshade::api::resource_view g_srv = {};
uint32_t g_w = 0, g_h = 0, g_bpp = 0, g_last_frame = 0;
bool g_warned = false;
FILE* g_log = nullptr;

void Log(const char* fmt, ...) {
    if (!g_log) {
        char path[MAX_PATH];
        HMODULE mod = nullptr;
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, (LPCSTR)&Log, &mod);
        GetModuleFileNameA(mod, path, MAX_PATH);
        if (char* slash = strrchr(path, '\\')) strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "engine-bridge.log");
        if (fopen_s(&g_log, path, "a") != 0) g_log = nullptr;
    }
    if (!g_log) return;
    va_list ap; va_start(ap, fmt); vfprintf(g_log, fmt, ap); va_end(ap);
    fputc('\n', g_log); fflush(g_log);
}

void CloseMap() {
    if (g_view) { UnmapViewOfFile(g_view); g_view = nullptr; }
    if (g_map) { CloseHandle(g_map); g_map = nullptr; }
}

bool OpenMap() {
    if (g_view) return true;
    g_map = OpenFileMappingW(FILE_MAP_READ, FALSE, kMapName);
    if (!g_map) return false;
    g_view = static_cast<const uint8_t*>(MapViewOfFile(g_map, FILE_MAP_READ, 0, 0, 0));
    if (!g_view) { CloseHandle(g_map); g_map = nullptr; return false; }
    const auto* h = reinterpret_cast<const GuideHeader*>(g_view);
    if (h->magic != kMagic || h->version != kVersion) {
        Log("[engine-bridge] shared mapping has bad magic/version (%08X v%u)", h->magic, h->version);
        CloseMap(); return false;
    }
    Log("[engine-bridge] attached to guide mapping %dx%d", h->width, h->height);
    return true;
}

void DestroyTex(reshade::api::device* dev) {
    if (dev) {
        if (g_srv.handle) { dev->destroy_resource_view(g_srv); g_srv = {}; }
        if (g_tex.handle) { dev->destroy_resource(g_tex); g_tex = {}; }
    }
    g_w = g_h = g_bpp = 0;
}

bool EnsureTex(reshade::api::device* dev, uint32_t w, uint32_t h, uint32_t bpp) {
    if (g_tex.handle && g_w == w && g_h == h && g_bpp == bpp) return true;
    DestroyTex(dev);
    const bool half = bpp == 8;
    if (bpp != 8 && bpp != 16) { Log("[engine-bridge] unsupported bpp %u", bpp); return false; }
    const auto fmt = half ? reshade::api::format::r16g16b16a16_float : reshade::api::format::r32g32b32a32_float;
    reshade::api::resource_desc desc(w, h, 1, 1, fmt, 1,
        reshade::api::memory_heap::gpu_only,
        reshade::api::resource_usage::shader_resource | reshade::api::resource_usage::copy_dest);
    if (!dev->create_resource(desc, nullptr, reshade::api::resource_usage::shader_resource, &g_tex)) {
        Log("[engine-bridge] create_resource %ux%u failed", w, h); return false;
    }
    reshade::api::resource_view_desc vd(fmt);
    if (!dev->create_resource_view(g_tex, reshade::api::resource_usage::shader_resource, vd, &g_srv)) {
        Log("[engine-bridge] create_resource_view failed"); DestroyTex(dev); return false;
    }
    g_w = w; g_h = h; g_bpp = bpp;
    Log("[engine-bridge] guide texture created %ux%u %s (bpp %u)", w, h, half ? "RGBA16F" : "RGBA32F", bpp);
    return true;
}

void OnBeginEffects(reshade::api::effect_runtime* rt, reshade::api::command_list* cmd_list, reshade::api::resource_view, reshade::api::resource_view) {
    if (!rt) return;
    auto* dev = rt->get_device();
    if (!dev || dev->get_api() != reshade::api::device_api::d3d11) return;
    if (!OpenMap()) return;
    const auto* h = reinterpret_cast<const GuideHeader*>(g_view);
    if (h->width <= 0 || h->height <= 0 || h->width > 16384 || h->height > 16384) return;
    const uint32_t w = static_cast<uint32_t>(h->width), hh = static_cast<uint32_t>(h->height);
    const uint32_t bpp = h->bpp;
    if (!EnsureTex(dev, w, hh, bpp)) return;
    if (h->frame != g_last_frame) {
        reshade::api::subresource_data data = {};
        data.data = const_cast<uint8_t*>(g_view + sizeof(GuideHeader));
        data.row_pitch = w * bpp;
        data.slice_pitch = 0;
        if (cmd_list) cmd_list->update_texture_region(data, g_tex, 0, nullptr);
        else dev->update_texture_region(data, g_tex, 0, nullptr);
        g_last_frame = h->frame;
    }
    rt->update_texture_bindings("ENGINE_GUIDE", g_srv, g_srv);
}

void OnDestroyDevice(reshade::api::device* dev) {
    DestroyTex(dev);
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(module);
        if (!reshade::register_addon(module)) return FALSE;
        reshade::register_event<reshade::addon_event::reshade_begin_effects>(OnBeginEffects);
        reshade::register_event<reshade::addon_event::destroy_device>(OnDestroyDevice);
        Log("[engine-bridge] addon loaded");
    } else if (reason == DLL_PROCESS_DETACH) {
        reshade::unregister_event<reshade::addon_event::reshade_begin_effects>(OnBeginEffects);
        reshade::unregister_event<reshade::addon_event::destroy_device>(OnDestroyDevice);
        CloseMap();
        if (g_log) { fclose(g_log); g_log = nullptr; }
        reshade::unregister_addon(module);
    }
    return TRUE;
}
}
