// DLSS5 Engine Bridge addon v2.3: binds compact engine guide textures to DLSS5_Feed.fx:
//   ENGINE_GUIDE_MV   RG16F (motion vector in screen pixels, prev - cur)
//   ENGINE_GUIDE_INFO R8    ((depth6 << 2) | state; 0=unknown, 1=HUD, 2=trusted world)
// 5 bytes/pixel total (RGBA32F=16, RGBA16F=8): guide VRAM at 1080p ~10.4MB, at 4K ~41.5MB.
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
constexpr uint32_t kVersion = 3;

#pragma pack(push, 1)
struct GuideHeader {
    uint32_t magic;
    uint32_t version;
    int32_t  width;
    int32_t  height;
    uint32_t bpp;          // 5 (4 MV + 1 info)
    uint32_t frame;        // incremented only when guide content changed
    uint32_t producer_pid;
    uint32_t flags;
    uint64_t reserved0;
    uint64_t reserved1;
};
#pragma pack(pop)
static_assert(sizeof(GuideHeader) == 48, "header size");

HANDLE g_map = nullptr;
const uint8_t* g_view = nullptr;
reshade::api::resource g_tex_mv = {}, g_tex_info = {};
reshade::api::resource_view g_srv_mv = {}, g_srv_info = {};
uint32_t g_w = 0, g_h = 0, g_last_frame = 0;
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
    if (h->magic != kMagic || h->version != kVersion || h->bpp != 5) {
        Log("[engine-bridge] mapping mismatch: magic=%08X v%u bpp=%u (need v3 bpp=5)", h->magic, h->version, h->bpp);
        CloseMap(); return false;
    }
    Log("[engine-bridge] attached to guide mapping %dx%d (v3 RG16F+R8)", h->width, h->height);
    return true;
}

void DestroyTex(reshade::api::device* dev) {
    if (dev) {
        if (g_srv_mv.handle) { dev->destroy_resource_view(g_srv_mv); g_srv_mv = {}; }
        if (g_srv_info.handle) { dev->destroy_resource_view(g_srv_info); g_srv_info = {}; }
        if (g_tex_mv.handle) { dev->destroy_resource(g_tex_mv); g_tex_mv = {}; }
        if (g_tex_info.handle) { dev->destroy_resource(g_tex_info); g_tex_info = {}; }
    }
    g_w = g_h = 0;
}

bool CreateOne(reshade::api::device* dev, uint32_t w, uint32_t h, reshade::api::format fmt,
               reshade::api::resource* tex, reshade::api::resource_view* srv, const char* tag) {
    reshade::api::resource_desc desc(w, h, 1, 1, fmt, 1,
        reshade::api::memory_heap::gpu_only,
        reshade::api::resource_usage::shader_resource | reshade::api::resource_usage::copy_dest);
    if (!dev->create_resource(desc, nullptr, reshade::api::resource_usage::shader_resource, tex)) {
        Log("[engine-bridge] create_resource %s %ux%u failed", tag, w, h);
        return false;
    }
    reshade::api::resource_view_desc vd(fmt);
    if (!dev->create_resource_view(*tex, reshade::api::resource_usage::shader_resource, vd, srv)) {
        Log("[engine-bridge] create_resource_view %s failed", tag);
        dev->destroy_resource(*tex); *tex = {};
        return false;
    }
    return true;
}

bool EnsureTex(reshade::api::device* dev, uint32_t w, uint32_t h) {
    if (g_tex_mv.handle && g_tex_info.handle && g_w == w && g_h == h) return true;
    DestroyTex(dev);
    if (!CreateOne(dev, w, h, reshade::api::format::r16g16_float, &g_tex_mv, &g_srv_mv, "MV")) { DestroyTex(dev); return false; }
    if (!CreateOne(dev, w, h, reshade::api::format::r8_unorm, &g_tex_info, &g_srv_info, "INFO")) { DestroyTex(dev); return false; }
    g_w = w; g_h = h;
    Log("[engine-bridge] guide textures created %ux%u: RG16F (%u KB) + R8 (%u KB), total 5 B/px",
        w, h, (w * h * 4u) / 1024u, (w * h) / 1024u);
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
    if (!EnsureTex(dev, w, hh)) return;
    if (h->frame != g_last_frame) {
        const size_t n = static_cast<size_t>(w) * hh;
        reshade::api::subresource_data mv = {};
        mv.data = const_cast<uint8_t*>(g_view + sizeof(GuideHeader));
        mv.row_pitch = w * 4;
        reshade::api::subresource_data info = {};
        info.data = const_cast<uint8_t*>(g_view + sizeof(GuideHeader) + n * 4);
        info.row_pitch = w;
        if (cmd_list) {
            cmd_list->update_texture_region(mv, g_tex_mv, 0, nullptr);
            cmd_list->update_texture_region(info, g_tex_info, 0, nullptr);
        } else {
            dev->update_texture_region(mv, g_tex_mv, 0, nullptr);
            dev->update_texture_region(info, g_tex_info, 0, nullptr);
        }
        g_last_frame = h->frame;
    }
    rt->update_texture_bindings("ENGINE_GUIDE_MV", g_srv_mv, g_srv_mv);
    rt->update_texture_bindings("ENGINE_GUIDE_INFO", g_srv_info, g_srv_info);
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
        Log("[engine-bridge] addon loaded (v2.3 RG16F+R8)");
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
