using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace DLSS5EngineBridge
{
    [BepInPlugin(Guid, "DLSS5 Engine Bridge - PvZ Fusion", "2.4.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.qw351784.dlss5.enginebridge.fusion";
        internal static ManualLogSource LogSource;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> MaskUiLayer;
        internal static ConfigEntry<bool> UseSpriteAlphaMask;
        internal static ConfigEntry<bool> MarkDynamicEffects;
        internal static ConfigEntry<bool> MarkMovingMeshes;
        internal static ConfigEntry<string> UiLayers;
        internal static HashSet<int> UiLayerSet;
        internal static ConfigEntry<float> MotionScale;
        internal static ConfigEntry<float> ResolutionScale;

        public override void Load()
        {
            LogSource = Log;
            Enabled = Config.Bind("General", "Enabled", true, "Write engine guide buffer for the DLSS5 Engine Bridge addon.");
            MaskUiLayer = Config.Bind("General", "MaskUiLayer", true, "Mark UI/HUD sprites as HUD/unreliable in guide alpha.");
            UseSpriteAlphaMask = Config.Bind("General", "UseSpriteAlphaMask", true, "Use sprite texture alpha silhouette instead of rectangles (fewer edge halos).");
            MarkDynamicEffects = Config.Bind("General", "MarkDynamicEffects", true, "Mark particle/line/trail renderer regions as dynamic (bias current frame + hardware depth).");
            MarkMovingMeshes = Config.Bind("General", "MarkMovingMeshes", true, "Mark moving MeshRenderer regions as dynamic so they never smear; static meshes stay trusted.");
            UiLayers = Config.Bind("General", "UiLayers", "5", "Comma-separated Unity layer indices treated as HUD/UI (default 5). Canvas-parent UI is also detected.");
            UiLayerSet = new HashSet<int>();
            if (UiLayers.Value != null)
            {
                foreach (string part in UiLayers.Value.Split(','))
                {
                    if (int.TryParse(part.Trim(), out int lv)) UiLayerSet.Add(lv);
                }
            }
            if (UiLayerSet.Count == 0) UiLayerSet.Add(5);
            MotionScale = Config.Bind("General", "MotionScale", 1.0f, "Multiplier for motion vector pixels (debug only).");
            ResolutionScale = Config.Bind("General", "ResolutionScale", 1.0f, "Guide buffer resolution scale vs screen (0.25-1.0). 1.0 = best edges; 0.5 cuts cost 4x.");
            AddComponent<GuideBehaviour>();
            Log.LogInfo("DLSS5 Engine Bridge plugin loaded v2.4.0 (Unity 2022.3 IL2CPP, Fusion 4.2).");
        }
    }

    public class GuideBehaviour : MonoBehaviour
    {
        private const string MapName = @"Local\QW351784_DLSS5_EngineGuide_v1";
        private const uint Magic = 0x51454731; // QEG1
        private const uint Version = 4;        // v4: RG16F motion + R16 info, 6 bytes/pixel
        private const int InfoBytes = 2;
        private const int HeaderSize = 48;
        private const int Bpp = 6;             // 4 bytes RG16F + 2 bytes R16 info per pixel
        private const int MaxW = 3840, MaxH = 2160;
        private const int TileShift = 5;
        private const int TileSize = 1 << TileShift;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct GuideHeader
        {
            public uint magic;
            public uint version;
            public int width;
            public int height;
            public uint bpp;
            public uint frame;
            public uint producerPid;
            public uint flags;
            public ulong reserved0;
            public ulong reserved1;
        }

        private struct RectI
        {
            public int x0, y0, x1, y1;
            public bool Empty { get { return x1 <= x0 || y1 <= y0; } }
            public bool Same(RectI o) { return x0 == o.x0 && y0 == o.y0 && x1 == o.x1 && y1 == o.y1; }
        }

        private class ObjectState
        {
            public Matrix4x4 l2w;
            public bool flipX, flipY;
            public SpriteDrawMode drawMode;
            public int spriteId, key;
            public bool isUi, usedMask;
            public RectI rect;
            public int seenTick;
        }

        private class MeshState
        {
            public RectI rect;
            public Vector3 center;
            public int seenTick;
            public bool untrusted;
        }

        private class MaskData
        {
            public int w, h, step;
            public byte[] alpha;
        }

        private class Entry
        {
            public SpriteRenderer sr;
            public int instanceId, key, spriteId;
            public bool isUi, visible, hasPrev, affineChanged, perPixelMv, camStatic, usedMask;
            public bool flipX, flipY;
            public SpriteDrawMode drawMode;
            public Matrix4x4 curInv, rel;
            public Bounds sb;
            public Rect texRect;
            public MaskData mask;
            public Vector3 w00, d10, d01;
            public float minSx, maxSx, minSy, maxSy, invDw, invDh, zDist;
            public float invScaleX, invScaleY, sh;
            public float depth, alpha, mscale;
            public Vector2 centerMv;
            public int x0, y0, x1, y1;
            public uint packedMv;
            public ushort infoVal;
            public float sortY;
        }

        private MemoryMappedFile _mmf;
        private MemoryMappedViewAccessor _view;
        private unsafe byte* _ptr;
        private bool _pointerAcquired;
        private int _w, _h;
        private bool _loggedAttach;
        private bool _loggedError;
        private int _maskLogCount;

        private readonly Dictionary<int, ObjectState> _states = new Dictionary<int, ObjectState>(4096);
        private readonly Dictionary<int, MeshState> _meshStates = new Dictionary<int, MeshState>(512);
        private readonly List<int> _meshRemoveIds = new List<int>(64);
        private readonly Dictionary<int, Entry> _entryPool = new Dictionary<int, Entry>(4096);
        private readonly Dictionary<int, bool> _uiCache = new Dictionary<int, bool>(1024);
        private readonly Dictionary<int, MaskData> _masks = new Dictionary<int, MaskData>(64);
        private readonly HashSet<int> _failedMasks = new HashSet<int>();
        private readonly List<Entry> _entries = new List<Entry>(4096);
        private readonly List<RectI> _effectRects = new List<RectI>(128);
        private readonly List<RectI> _prevEffectRects = new List<RectI>(128);
        private readonly List<int> _removeIds = new List<int>(128);
        private bool[] _dirtyTiles = new bool[1];
        private int _tilesW, _tilesH;
        private bool _anyDirty;
        private int _maskBuildsThisFrame;
        private int _tick;

        private int _lastW, _lastH;
        private float _lastMscale = float.NaN;
        private bool _hasPrevCam;
        private Matrix4x4 _prevViewProj = Matrix4x4.identity;
        private Vector3 _prevCamPos;
        private int _prevSw, _prevSh;
        private bool _uiLayerIdCached;
        private int _uiLayerId = -1;

        private unsafe void EnsureMapping(int w, int h)
        {
            if (_ptr != null) { _w = w; _h = h; return; }
            long total = HeaderSize + (long)MaxW * MaxH * Bpp;
            _mmf = MemoryMappedFile.CreateOrOpen(MapName, total, MemoryMappedFileAccess.ReadWrite);
            _view = _mmf.CreateViewAccessor(0, total, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            _view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            _ptr = p + _view.PointerOffset;
            _pointerAcquired = true;
            _w = w; _h = h;
            GuideHeader* hd = (GuideHeader*)_ptr;
            hd->magic = Magic; hd->version = Version; hd->width = w; hd->height = h; hd->bpp = Bpp;
            hd->frame = 0; hd->producerPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; hd->flags = 0;
            if (!_loggedAttach)
            {
                Plugin.LogSource?.LogInfo($"Engine guide mapping ready (capacity 4K RG16F+R16, v2.4): {w}x{h} @ {MapName}");
                _loggedAttach = true;
            }
        }

        private unsafe void ReleaseMapping()
        {
            if (_view != null)
            {
                if (_pointerAcquired) { _view.SafeMemoryMappedViewHandle.ReleasePointer(); _pointerAcquired = false; }
                _view.Dispose(); _view = null;
            }
            if (_mmf != null) { _mmf.Dispose(); _mmf = null; }
            _ptr = null; _w = 0; _h = 0;
        }

        private void OnDestroy() => ReleaseMapping();

        // IEEE 754 float -> half (round to nearest even), no System.Half dependency.
        private static ushort F2H(float f)
        {
            uint bits = (uint)BitConverter.SingleToInt32Bits(f);
            uint sign = (bits >> 16) & 0x8000u;
            uint exp = (bits >> 23) & 0xffu;
            uint mant = bits & 0x7fffffu;
            if (exp == 0xffu) return (ushort)(sign | 0x7c00u | (mant != 0 ? 0x0200u : 0u));
            int e = (int)exp - 127 + 15;
            if (e >= 0x1f) return (ushort)(sign | 0x7c00u);
            if (e <= 0)
            {
                if (e < -10) return (ushort)sign;
                mant |= 0x800000u;
                int shift = 14 - e;
                uint half = mant >> shift;
                uint rem = mant & ((1u << shift) - 1u);
                uint mid = 1u << (shift - 1);
                if (rem > mid || (rem == mid && (half & 1u) != 0)) half++;
                return (ushort)(sign | half);
            }
            uint h = ((uint)e << 10) | (mant >> 13);
            uint rem2 = mant & 0x1fffu;
            if (rem2 > 0x1000u || (rem2 == 0x1000u && (h & 1u) != 0)) h++;
            return (ushort)(sign | h);
        }

        private static uint PackMV(float x, float y)
        {
            return (uint)F2H(x) | ((uint)F2H(y) << 16);
        }

        // info ushort: bits 15..2 = 14-bit reverse-Z depth (0..16383), bits 1..0 = state
        // state 0 = unknown/dynamic, 1 = HUD, 2 = trusted world/background.
        private static ushort PackInfo(float depth, int state)
        {
            int dq = Mathf.Clamp(Mathf.RoundToInt(depth * 16383f), 0, 16383);
            return (ushort)((dq << 2) | (state & 3));
        }

        private void LateUpdate()
        {
            if (Plugin.Enabled == null || !Plugin.Enabled.Value) return;
            int sw = Screen.width, sh = Screen.height;
            if (sw <= 0 || sh <= 0) return;
            float scale = Plugin.ResolutionScale != null ? Plugin.ResolutionScale.Value : 1.0f;
            scale = Mathf.Clamp(scale, 0.25f, 1.0f);
            if (sw > MaxW) sw = MaxW;
            if (sh > MaxH) sh = MaxH;
            int w = Math.Max(1, (int)Math.Round(sw * scale));
            int h = Math.Max(1, (int)Math.Round(sh * scale));
            if (w > MaxW) w = MaxW;
            if (h > MaxH) h = MaxH;
            try
            {
                EnsureMapping(w, h);
                _maskBuildsThisFrame = 0;
                _tick++;
                unsafe { WriteGuide(sw, sh, w, h); }
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    Plugin.LogSource?.LogError("Engine guide write failed: " + ex);
                    _loggedError = true;
                }
            }
        }

        private static Camera FindCamera()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam;
            Camera[] all = Camera.allCameras;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].enabled) return all[i];
            }
            return null;
        }

        private bool IsUi(SpriteRenderer sr, int layer)
        {
            if (Plugin.MaskUiLayer == null || !Plugin.MaskUiLayer.Value) return false;
            int id = sr.GetInstanceID();
            if (_uiCache.TryGetValue(id, out bool cached)) return cached;
            bool ui = Plugin.UiLayerSet != null ? Plugin.UiLayerSet.Contains(layer) : layer == 5;
            if (!ui && sr.sortingLayerID != 0)
            {
                if (!_uiLayerIdCached)
                {
                    _uiLayerIdCached = true;
                    try { _uiLayerId = SortingLayer.NameToID("UI"); } catch { _uiLayerId = -1; }
                }
                if (_uiLayerId != 0 && sr.sortingLayerID == _uiLayerId) ui = true;
            }
            if (!ui)
            {
                try { ui = sr.GetComponentInParent<Canvas>() != null; } catch { }
            }
            if (_uiCache.Count < 32768) _uiCache[id] = ui;
            return ui;
        }

        private MaskData GetMask(Sprite sprite)
        {
            Texture2D tex = sprite.texture;
            if (tex == null) return null;
            int tid = tex.GetInstanceID();
            if (_masks.TryGetValue(tid, out MaskData m)) return m;
            if (_failedMasks.Contains(tid)) return null;
            if (_maskBuildsThisFrame >= 2) return null;
            _maskBuildsThisFrame++;
            try
            {
                if (!tex.isReadable) { _failedMasks.Add(tid); return null; }
                int tw = tex.width, th = tex.height;
                if (tw <= 0 || th <= 0 || tw > 8192 || th > 8192) { _failedMasks.Add(tid); return null; }
                Color32[] px = tex.GetPixels32();
                if (px == null || px.Length < tw * th) { _failedMasks.Add(tid); return null; }
                const int step = 2;
                int mw = (tw + step - 1) / step, mh = (th + step - 1) / step;
                int[] sums = new int[mw * mh];
                for (int y = 0; y < th; y++)
                {
                    int row = y * tw;
                    int mrow = (y / step) * mw;
                    for (int x = 0; x < tw; x++)
                        sums[mrow + x / step] += px[row + x].a;
                }
                byte[] alpha = new byte[mw * mh];
                for (int i = 0; i < alpha.Length; i++) alpha[i] = (byte)(sums[i] / (step * step));
                m = new MaskData { w = mw, h = mh, step = step, alpha = alpha };
                _masks[tid] = m;
                if (_maskLogCount < 4)
                {
                    Plugin.LogSource?.LogInfo($"Sprite alpha mask cached: tex {tw}x{th} -> {mw}x{mh}");
                    _maskLogCount++;
                }
                return m;
            }
            catch (Exception ex)
            {
                _failedMasks.Add(tid);
                if (_maskLogCount < 4)
                {
                    Plugin.LogSource?.LogWarning("Sprite alpha mask unavailable, using quad fallback: " + ex.GetType().Name);
                    _maskLogCount++;
                }
                return null;
            }
        }

        private static float MaskAt(MaskData m, int x, int y)
        {
            if (x < 0) x = 0; else if (x >= m.w) x = m.w - 1;
            if (y < 0) y = 0; else if (y >= m.h) y = m.h - 1;
            return m.alpha[y * m.w + x] * (1f / 255f);
        }

        private static float SampleMask(MaskData m, float tx, float ty)
        {
            // bilinear over the 2x downsampled alpha cache -> crisp but smooth silhouette edges
            float fx = tx / m.step - 0.5f, fy = ty / m.step - 0.5f;
            int x0 = (int)Mathf.Floor(fx), y0 = (int)Mathf.Floor(fy);
            float ax = fx - x0, ay = fy - y0;
            float a00 = MaskAt(m, x0, y0), a10 = MaskAt(m, x0 + 1, y0);
            float a01 = MaskAt(m, x0, y0 + 1), a11 = MaskAt(m, x0 + 1, y0 + 1);
            return (a00 * (1f - ax) + a10 * ax) * (1f - ay) + (a01 * (1f - ax) + a11 * ax) * ay;
        }

        private static bool MatApprox(Matrix4x4 a, Matrix4x4 b)
        {
            return Mathf.Abs(a.m00 - b.m00) <= 0.0002f && Mathf.Abs(a.m01 - b.m01) <= 0.0002f && Mathf.Abs(a.m02 - b.m02) <= 0.0002f && Mathf.Abs(a.m03 - b.m03) <= 0.0004f
                && Mathf.Abs(a.m10 - b.m10) <= 0.0002f && Mathf.Abs(a.m11 - b.m11) <= 0.0002f && Mathf.Abs(a.m12 - b.m12) <= 0.0002f && Mathf.Abs(a.m13 - b.m13) <= 0.0002f
                && Mathf.Abs(a.m20 - b.m20) <= 0.0002f && Mathf.Abs(a.m21 - b.m21) <= 0.0002f && Mathf.Abs(a.m22 - b.m22) <= 0.0002f && Mathf.Abs(a.m23 - b.m23) <= 0.0002f
                && Mathf.Abs(a.m30 - b.m30) <= 0.0002f && Mathf.Abs(a.m31 - b.m31) <= 0.0002f && Mathf.Abs(a.m32 - b.m32) <= 0.0002f && Mathf.Abs(a.m33 - b.m33) <= 0.0002f;
        }

        private static bool AffineApprox(Matrix4x4 a, Matrix4x4 b)
        {
            return Mathf.Abs(a.m00 - b.m00) <= 0.0005f && Mathf.Abs(a.m01 - b.m01) <= 0.0005f && Mathf.Abs(a.m02 - b.m02) <= 0.0005f
                && Mathf.Abs(a.m10 - b.m10) <= 0.0005f && Mathf.Abs(a.m11 - b.m11) <= 0.0005f && Mathf.Abs(a.m12 - b.m12) <= 0.0005f
                && Mathf.Abs(a.m20 - b.m20) <= 0.0005f && Mathf.Abs(a.m21 - b.m21) <= 0.0005f && Mathf.Abs(a.m22 - b.m22) <= 0.0005f;
        }

        private static void ProjectPrev(Matrix4x4 prevVp, int prevSw, int prevSh, Vector3 w, out float sx, out float sy)
        {
            float x = prevVp.m00 * w.x + prevVp.m01 * w.y + prevVp.m02 * w.z + prevVp.m03;
            float y = prevVp.m10 * w.x + prevVp.m11 * w.y + prevVp.m12 * w.z + prevVp.m13;
            float cw = prevVp.m30 * w.x + prevVp.m31 * w.y + prevVp.m32 * w.z + prevVp.m33;
            if (Mathf.Abs(cw) < 1e-6f) { sx = -1e6f; sy = -1e6f; return; }
            float nx = x / cw, ny = y / cw;
            sx = (nx * 0.5f + 0.5f) * prevSw;
            sy = (ny * 0.5f + 0.5f) * prevSh;
        }

        private void MarkRectDirty(RectI r)
        {
            if (r.Empty) return;
            int tx0 = Math.Max(0, r.x0 >> TileShift), ty0 = Math.Max(0, r.y0 >> TileShift);
            int tx1 = Math.Min(_tilesW, (r.x1 + TileSize - 1) >> TileShift), ty1 = Math.Min(_tilesH, (r.y1 + TileSize - 1) >> TileShift);
            for (int ty = ty0; ty < ty1; ty++)
            {
                int row = ty * _tilesW;
                for (int tx = tx0; tx < tx1; tx++) _dirtyTiles[row + tx] = true;
            }
            _anyDirty = true;
        }

        private void MarkAllDirty()
        {
            for (int i = 0; i < _dirtyTiles.Length; i++) _dirtyTiles[i] = true;
            _anyDirty = true;
        }

        private void CollectEffectRects<T>(Camera cam, int sw, int sh, int w, int h, float scaleX, float scaleY) where T : Renderer
        {
            T[] arr = null;
            try { arr = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None); }
            catch { try { arr = UnityEngine.Object.FindObjectsOfType<T>(); } catch { return; } }
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                Renderer r = arr[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (Plugin.UiLayerSet != null && Plugin.UiLayerSet.Contains(r.gameObject.layer)) continue;
                Bounds b = r.bounds;
                bool any = false;
                float minSx = float.MaxValue, maxSx = float.MinValue, minSy = float.MaxValue, maxSy = float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 sc = cam.WorldToScreenPoint(corner);
                    if (sc.z <= 0f) continue;
                    any = true;
                    if (sc.x < minSx) minSx = sc.x; if (sc.x > maxSx) maxSx = sc.x;
                    if (sc.y < minSy) minSy = sc.y; if (sc.y > maxSy) maxSy = sc.y;
                }
                if (!any) continue;
                int x0 = Mathf.Clamp((int)Mathf.Floor(minSx * scaleX), 0, w);
                int x1 = Mathf.Clamp((int)Mathf.Ceil(maxSx * scaleX), 0, w);
                int y0 = Mathf.Clamp((int)Mathf.Floor((sh - maxSy) * scaleY), 0, h);
                int y1 = Mathf.Clamp((int)Mathf.Ceil((sh - minSy) * scaleY), 0, h);
                if (x1 > x0 && y1 > y0) _effectRects.Add(new RectI { x0 = x0, y0 = y0, x1 = x1, y1 = y1 });
            }
        }

        private void CollectMovingMeshRects(Camera cam, int sw, int sh, int w, int h, float scaleX, float scaleY)
        {
            MeshRenderer[] arr = null;
            try { arr = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None); }
            catch { try { arr = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(); } catch { return; } }
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    MeshRenderer mr = arr[i];
                    if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    int layer = mr.gameObject.layer;
                    if (Plugin.UiLayerSet != null && Plugin.UiLayerSet.Contains(layer)) continue;
                    bool uiCanvas = false;
                    try { uiCanvas = mr.GetComponentInParent<Canvas>() != null; } catch { }
                    if (uiCanvas) continue;
                    Bounds b = mr.bounds;
                    float minSx = float.MaxValue, maxSx = float.MinValue, minSy = float.MaxValue, maxSy = float.MinValue;
                    bool any = false;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                        Vector3 sc = cam.WorldToScreenPoint(corner);
                        if (sc.z <= 0f) continue;
                        any = true;
                        if (sc.x < minSx) minSx = sc.x; if (sc.x > maxSx) maxSx = sc.x;
                        if (sc.y < minSy) minSy = sc.y; if (sc.y > maxSy) maxSy = sc.y;
                    }
                    if (!any) continue;
                    int x0 = Mathf.Clamp((int)Mathf.Floor(minSx * scaleX), 0, w);
                    int x1 = Mathf.Clamp((int)Mathf.Ceil(maxSx * scaleX), 0, w);
                    int y0 = Mathf.Clamp((int)Mathf.Floor((sh - maxSy) * scaleY), 0, h);
                    int y1 = Mathf.Clamp((int)Mathf.Ceil((sh - minSy) * scaleY), 0, h);
                    if (x1 <= x0 || y1 <= y0) continue;
                    RectI cur = new RectI { x0 = x0, y0 = y0, x1 = x1, y1 = y1 };
                    int id = mr.GetInstanceID();
                    if (!_meshStates.TryGetValue(id, out MeshState st))
                    {
                        st = new MeshState { rect = cur, center = b.center, seenTick = _tick, untrusted = true };
                        _meshStates[id] = st;
                        MarkRectDirty(cur);
                        _effectRects.Add(cur);
                        continue;
                    }
                    st.seenTick = _tick;
                    bool moved = (b.center - st.center).sqrMagnitude > 0.000001f || !st.rect.Same(cur);
                    if (moved)
                    {
                        MarkRectDirty(st.rect);
                        MarkRectDirty(cur);
                        st.rect = cur; st.center = b.center; st.untrusted = true;
                        _effectRects.Add(cur);
                    }
                    else if (st.untrusted)
                    {
                        // settled: clear the temporary untrusted overlay once
                        MarkRectDirty(st.rect);
                        st.untrusted = false;
                    }
                }
            }
            _meshRemoveIds.Clear();
            foreach (var kv in _meshStates)
            {
                if (kv.Value.seenTick != _tick)
                {
                    MarkRectDirty(kv.Value.rect);
                    _meshRemoveIds.Add(kv.Key);
                }
            }
            for (int i = 0; i < _meshRemoveIds.Count; i++) _meshStates.Remove(_meshRemoveIds[i]);
        }

        private Entry GetEntry(int id)
        {
            if (!_entryPool.TryGetValue(id, out Entry e)) { e = new Entry { instanceId = id }; _entryPool[id] = e; }
            return e;
        }

        private unsafe void WriteGuide(int sw, int sh, int w, int h)
        {
            uint* mvPix = (uint*)(_ptr + HeaderSize);
            ushort* infoPix = (ushort*)(_ptr + HeaderSize + (long)w * h * 4);
            Camera cam = FindCamera();
            if (cam == null) return;

            // prepare dirty tile grid
            int tw = (w + TileSize - 1) >> TileShift, th = (h + TileSize - 1) >> TileShift;
            if (_dirtyTiles.Length < tw * th) _dirtyTiles = new bool[tw * th];
            if (_tilesW != tw || _tilesH != th) { _tilesW = tw; _tilesH = th; Array.Clear(_dirtyTiles, 0, _dirtyTiles.Length); }
            else Array.Clear(_dirtyTiles, 0, _dirtyTiles.Length);
            _tilesW = tw; _tilesH = th;
            _anyDirty = false;

            // ---- camera & background motion ----
            Matrix4x4 curVp = cam.projectionMatrix * cam.worldToCameraMatrix;
            bool camSame = _hasPrevCam && _prevSw == sw && _prevSh == sh && MatApprox(curVp, _prevViewProj);
            float bgMvX = 0f, bgMvY = 0f;
            if (_hasPrevCam && !camSame)
            {
                Vector3 prevCamHere = cam.WorldToScreenPoint(_prevCamPos);
                bgMvX = sw * 0.5f - prevCamHere.x;
                bgMvY = prevCamHere.y - sh * 0.5f;
                if (bgMvX * bgMvX + bgMvY * bgMvY > 250f * 250f) { bgMvX = 0; bgMvY = 0; }
            }
            uint baseMv = PackMV(bgMvX, bgMvY);
            ushort baseInfo = PackInfo(0.05f, 2);
            ulong baseInfoFill = (ulong)baseInfo * 0x0001000100010001UL;

            float scaleX = w / (float)sw, scaleY = h / (float)sh;
            float invScaleX = 1f / scaleX, invScaleY = 1f / scaleY;
            float mscale = Plugin.MotionScale != null ? Plugin.MotionScale.Value : 1f;
            bool useAlphaMask = Plugin.UseSpriteAlphaMask != null && Plugin.UseSpriteAlphaMask.Value;

            if (_lastW != w || _lastH != h || _lastMscale != mscale) MarkAllDirty();
            _lastW = w; _lastH = h; _lastMscale = mscale;
            if (_hasPrevCam && !camSame) MarkAllDirty();

            // ---- enumerate sprites ----
            _entries.Clear();
            SpriteRenderer[] all = null;
            try { all = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None); }
            catch { all = UnityEngine.Object.FindObjectsOfType<SpriteRenderer>(); }
            int minKey = int.MaxValue, maxKey = int.MinValue;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    SpriteRenderer sr = all[i];
                    if (sr == null || !sr.enabled || sr.sprite == null) continue;
                    if (!sr.gameObject.activeInHierarchy) continue;
                    bool isUi = IsUi(sr, sr.gameObject.layer);
                    int layerVal = 0;
                    try { layerVal = SortingLayer.GetLayerValueFromID(sr.sortingLayerID); } catch { }
                    float z = sr.transform.position.z;
                    int key = layerVal * 100000 + sr.sortingOrder * 10 + Mathf.Clamp(Mathf.RoundToInt(-z * 100f), -5000, 5000);
                    if (!isUi)
                    {
                        if (key < minKey) minKey = key;
                        if (key > maxKey) maxKey = key;
                    }
                    int id = sr.GetInstanceID();
                    Entry e = GetEntry(id);
                    e.sr = sr; e.instanceId = id; e.key = key; e.isUi = isUi; e.sortY = sr.bounds.center.y;
                    _entries.Add(e);
                }
            }
            _entries.Sort((a, b) =>
            {
                int c = a.key.CompareTo(b.key);
                if (c != 0) return c;
                // same sorting key: lower on screen draws in front (classic 2D Y-sort tie-break)
                int yc = b.sortY.CompareTo(a.sortY);
                if (yc != 0) return yc;
                return a.instanceId.CompareTo(b.instanceId);
            });
            float range = Math.Max(1, maxKey - minKey);

            // ---- prepare each sprite, detect changes, mark dirty ----
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                SpriteRenderer sr = e.sr;
                Transform tr = sr.transform;
                Sprite sprite = sr.sprite;
                e.visible = false;
                e.x0 = e.y0 = e.x1 = e.y1 = 0;
                e.mask = null; e.usedMask = false;
                e.flipX = sr.flipX; e.flipY = sr.flipY; e.drawMode = sr.drawMode;
                e.spriteId = sprite.GetInstanceID();
                e.texRect = sprite.textureRect;
                e.sb = sprite.bounds;

                _states.TryGetValue(e.instanceId, out ObjectState prev);
                Matrix4x4 curL2W = tr.localToWorldMatrix;
                Matrix4x4 prevL2W = prev != null ? prev.l2w : Matrix4x4.identity;
                e.hasPrev = prev != null;

                Vector3 worldCenter = tr.position;
                Vector3 centerS = cam.WorldToScreenPoint(worldCenter);
                RectI curRect = new RectI();
                bool behind = centerS.z <= 0f;
                float zDist = behind ? 0f : centerS.z;
                Vector2 curTl = new Vector2(centerS.x, sh - centerS.y);
                float minSx = 0, maxSx = 0, minSy = 0, maxSy = 0;

                if (!behind)
                {
                    Vector3 lc0 = new Vector3(e.sb.min.x, e.sb.min.y, 0f);
                    Vector3 lc1 = new Vector3(e.sb.max.x, e.sb.min.y, 0f);
                    Vector3 lc2 = new Vector3(e.sb.min.x, e.sb.max.y, 0f);
                    Vector3 lc3 = new Vector3(e.sb.max.x, e.sb.max.y, 0f);
                    minSx = float.MaxValue; maxSx = float.MinValue; minSy = float.MaxValue; maxSy = float.MinValue;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 wc = tr.TransformPoint(c == 0 ? lc0 : c == 1 ? lc1 : c == 2 ? lc2 : lc3);
                        Vector3 sc = cam.WorldToScreenPoint(wc);
                        if (sc.z <= 0f) { behind = true; break; }
                        if (sc.x < minSx) minSx = sc.x; if (sc.x > maxSx) maxSx = sc.x;
                        if (sc.y < minSy) minSy = sc.y; if (sc.y > maxSy) maxSy = sc.y;
                    }
                    if (!behind)
                    {
                        int x0 = Mathf.Clamp((int)Mathf.Floor(minSx * scaleX), 0, w);
                        int x1 = Mathf.Clamp((int)Mathf.Ceil(maxSx * scaleX), 0, w);
                        int y0 = Mathf.Clamp((int)Mathf.Floor((sh - maxSy) * scaleY), 0, h);
                        int y1 = Mathf.Clamp((int)Mathf.Ceil((sh - minSy) * scaleY), 0, h);
                        if (x1 > x0 && y1 > y0) curRect = new RectI { x0 = x0, y0 = y0, x1 = x1, y1 = y1 };
                    }
                }

                // build alpha mask (at most 2 new atlases/frame)
                MaskData mask = null;
                if (!behind && useAlphaMask && sr.drawMode == SpriteDrawMode.Simple)
                {
                    bool packOk = !sprite.packed || sprite.packingRotation == SpritePackingRotation.None
                                  || sprite.packingRotation == SpritePackingRotation.FlipHorizontal
                                  || sprite.packingRotation == SpritePackingRotation.FlipVertical
                                  || sprite.packingRotation == SpritePackingRotation.Rotate180;
                    if (packOk) mask = GetMask(sprite);
                }
                e.mask = mask; e.usedMask = mask != null;

                bool changed;
                if (prev == null) changed = !curRect.Empty;
                else
                {
                    changed = !MatApprox(prevL2W, curL2W)
                        || prev.flipX != e.flipX || prev.flipY != e.flipY || prev.drawMode != e.drawMode
                        || prev.spriteId != e.spriteId || prev.key != e.key || prev.isUi != e.isUi
                        || prev.usedMask != e.usedMask || !prev.rect.Same(curRect);
                }
                if (changed)
                {
                    if (prev != null) MarkRectDirty(prev.rect);
                    MarkRectDirty(curRect);
                }

                // update or create state for next frame
                ObjectState st = prev ?? new ObjectState();
                st.l2w = curL2W; st.flipX = e.flipX; st.flipY = e.flipY; st.drawMode = e.drawMode;
                st.spriteId = e.spriteId; st.key = e.key; st.isUi = e.isUi; st.usedMask = e.usedMask;
                st.rect = curRect; st.seenTick = _tick;
                if (prev == null) _states[e.instanceId] = st;

                if (curRect.Empty) continue;

                e.visible = true;
                e.x0 = curRect.x0; e.y0 = curRect.y0; e.x1 = curRect.x1; e.y1 = curRect.y1;
                e.minSx = minSx; e.maxSx = maxSx; e.minSy = minSy; e.maxSy = maxSy;
                e.zDist = zDist; e.sh = sh; e.invScaleX = invScaleX; e.invScaleY = invScaleY;
                e.invDw = maxSx > minSx ? 1f / (maxSx - minSx) : 0f;
                e.invDh = maxSy > minSy ? 1f / (maxSy - minSy) : 0f;
                e.curInv = curL2W.inverse;

                // per-pixel MV only when rotation/scale/flip geometry changes
                e.affineChanged = prev != null && !AffineApprox(prevL2W, curL2W);
                e.perPixelMv = !e.isUi && e.affineChanged && prev != null;
                e.camStatic = camSame || !_hasPrevCam;
                e.mscale = mscale;
                e.centerMv = Vector2.zero;
                if (prev != null && !behind)
                {
                    Vector3 prevCenter = prevL2W.MultiplyPoint3x4(e.curInv.MultiplyPoint3x4(worldCenter));
                    float psx, psyTl;
                    if (e.camStatic)
                    {
                        Vector3 ps = cam.WorldToScreenPoint(prevCenter);
                        psx = ps.x; psyTl = sh - ps.y;
                    }
                    else
                    {
                        ProjectPrev(_prevViewProj, _prevSw, _prevSh, prevCenter, out float psx0, out float psy0);
                        psx = psx0; psyTl = _prevSh - psy0;
                    }
                    e.centerMv = new Vector2(psx - curTl.x, psyTl - curTl.y);
                    if (e.centerMv.x * e.centerMv.x + e.centerMv.y * e.centerMv.y > 250f * 250f) e.centerMv = Vector2.zero;
                }
                if (e.affineChanged && prev != null) e.rel = prevL2W * e.curInv; else e.rel = Matrix4x4.identity;

                // plane basis for screen->world at sprite depth
                Vector3 w00 = cam.ScreenToWorldPoint(new Vector3(minSx, minSy, zDist));
                Vector3 w10 = cam.ScreenToWorldPoint(new Vector3(maxSx, minSy, zDist));
                Vector3 w01 = cam.ScreenToWorldPoint(new Vector3(minSx, maxSy, zDist));
                e.w00 = w00; e.d10 = w10 - w00; e.d01 = w01 - w00;

                e.alpha = e.isUi ? 0.5f : 1f;
                e.depth = e.isUi ? 1f : Mathf.Clamp01(0.10f + 0.85f * ((e.key - minKey) / range));
                float vx = e.isUi ? 0f : e.centerMv.x * mscale;
                float vy = e.isUi ? 0f : e.centerMv.y * mscale;
                e.packedMv = PackMV(vx, vy);
                e.infoVal = PackInfo(e.depth, e.isUi ? 1 : 2);
                e.sortY = sr.bounds.center.y;
            }

            // remove destroyed/disabled sprites: clear their old tiles
            _removeIds.Clear();
            foreach (var kv in _states)
            {
                if (kv.Value.seenTick != _tick)
                {
                    MarkRectDirty(kv.Value.rect);
                    _removeIds.Add(kv.Key);
                }
            }
            for (int i = 0; i < _removeIds.Count; i++)
            {
                _states.Remove(_removeIds[i]);
                _entryPool.Remove(_removeIds[i]);
            }

            // ---- dynamic effect renderers + moving meshes (safe current-frame bias) ----
            _effectRects.Clear();
            if (Plugin.MarkDynamicEffects == null || Plugin.MarkDynamicEffects.Value)
            {
                CollectEffectRects<ParticleSystemRenderer>(cam, sw, sh, w, h, scaleX, scaleY);
                CollectEffectRects<LineRenderer>(cam, sw, sh, w, h, scaleX, scaleY);
                CollectEffectRects<TrailRenderer>(cam, sw, sh, w, h, scaleX, scaleY);
            }
            if (Plugin.MarkMovingMeshes == null || Plugin.MarkMovingMeshes.Value)
                CollectMovingMeshRects(cam, sw, sh, w, h, scaleX, scaleY);
            for (int i = 0; i < _prevEffectRects.Count; i++) MarkRectDirty(_prevEffectRects[i]);
            for (int i = 0; i < _effectRects.Count; i++) MarkRectDirty(_effectRects[i]);
            _prevEffectRects.Clear();
            for (int i = 0; i < _effectRects.Count; i++) _prevEffectRects.Add(_effectRects[i]);

            // ---- early out: nothing changed, no header increment, addon skips upload ----
            if (!_anyDirty)
            {
                _hasPrevCam = true; _prevViewProj = curVp; _prevCamPos = cam.transform.position; _prevSw = sw; _prevSh = sh;
                return;
            }

            // ---- redraw only dirty tiles: base -> sprites (sorted) -> dynamic-effect zeros ----
            for (int ty = 0; ty < th; ty++)
            {
                int tileRow = ty * tw;
                for (int tx = 0; tx < tw; tx++)
                {
                    if (!_dirtyTiles[tileRow + tx]) continue;
                    int x0 = tx << TileShift, y0 = ty << TileShift;
                    int x1 = Math.Min(w, x0 + TileSize), y1 = Math.Min(h, y0 + TileSize);

                    // base background: RG16F motion plane + R8 info plane
                    for (int y = y0; y < y1; y++)
                    {
                        uint* mvRow = mvPix + (long)y * w;
                        for (int x = x0; x < x1; x++) mvRow[x] = baseMv;
                        ushort* infoRow = infoPix + (long)y * w + x0;
                        int n = x1 - x0;
                        int fx = 0;
                        // align to 8 bytes then fill 4 pixels per 64-bit store
                        while (fx < n && (((ulong)(infoRow + fx)) & 7UL) != 0UL) { infoRow[fx] = baseInfo; fx++; }
                        ulong* info64 = (ulong*)(infoRow + fx);
                        int n64 = (n - fx) >> 2;
                        for (int k = 0; k < n64; k++) info64[k] = baseInfoFill;
                        fx += n64 << 2;
                        for (; fx < n; fx++) infoRow[fx] = baseInfo;
                    }
                    // sprites intersecting this tile, in sorted order
                    for (int i = 0; i < _entries.Count; i++)
                    {
                        Entry e = _entries[i];
                        if (!e.visible) continue;
                        if (e.x1 <= x0 || e.x0 >= x1 || e.y1 <= y0 || e.y0 >= y1) continue;
                        int dx0 = Math.Max(x0, e.x0), dx1 = Math.Min(x1, e.x1);
                        int dy0 = Math.Max(y0, e.y0), dy1 = Math.Min(y1, e.y1);
                        DrawSpriteRect(e, cam, mvPix, infoPix, w, dx0, dy0, dx1, dy1);
                    }
                    // dynamic effects overlay: unknown state, zero vector (HW depth fallback)
                    for (int i = 0; i < _effectRects.Count; i++)
                    {
                        RectI r = _effectRects[i];
                        if (r.x1 <= x0 || r.x0 >= x1 || r.y1 <= y0 || r.y0 >= y1) continue;
                        int dx0 = Math.Max(x0, r.x0), dx1 = Math.Min(x1, r.x1);
                        int dy0 = Math.Max(y0, r.y0), dy1 = Math.Min(y1, r.y1);
                        for (int y = dy0; y < dy1; y++)
                        {
                            uint* mvRow = mvPix + (long)y * w;
                            ushort* infoRow = infoPix + (long)y * w;
                            for (int x = dx0; x < dx1; x++) { mvRow[x] = 0u; infoRow[x] = 0; }
                        }
                    }
                }
            }

            GuideHeader* hd = (GuideHeader*)_ptr;
            hd->width = w; hd->height = h;
            Interlocked.Increment(ref *(uint*)(_ptr + 20)); // frame at offset 20 -> addon re-uploads
            Thread.MemoryBarrier();

            _hasPrevCam = true; _prevViewProj = curVp; _prevCamPos = cam.transform.position; _prevSw = sw; _prevSh = sh;
        }

        private unsafe void DrawSpriteRect(Entry e, Camera cam, uint* mvPix, ushort* infoPix, int w, int x0, int y0, int x1, int y1)
        {
            bool flipX = e.flipX, flipY = e.flipY;
            if (e.mask != null)
            {
                // packingRotation flips compensated in prepare via texRect; packing handled by flags below
                Sprite sp = e.sr.sprite;
                if (sp != null && sp.packed)
                {
                    if (sp.packingRotation == SpritePackingRotation.FlipHorizontal) flipX = !flipX;
                    else if (sp.packingRotation == SpritePackingRotation.FlipVertical) flipY = !flipY;
                    else if (sp.packingRotation == SpritePackingRotation.Rotate180) { flipX = !flipX; flipY = !flipY; }
                }
            }
            Bounds sb = e.sb;
            float invSx = e.invScaleX, invSy = e.invScaleY, sh = e.sh;
            float invDw = e.invDw, invDh = e.invDh;
            float sbMinX = sb.min.x, sbMinY = sb.min.y, invSizeX = sb.size.x != 0f ? 1f / sb.size.x : 0f, invSizeY = sb.size.y != 0f ? 1f / sb.size.y : 0f;
            Vector3 w00 = e.w00, d10 = e.d10, d01 = e.d01;
            Matrix4x4 curInv = e.curInv, rel = e.rel;
            MaskData mask = e.mask;
            Rect trTex = e.texRect;
            bool perPixel = e.perPixelMv;
            bool camStatic = e.camStatic;
            float mscale = e.mscale;
            Matrix4x4 prevVp = _prevViewProj; int prevSw = _prevSw, prevSh = _prevSh;
            uint packedMv = e.packedMv;
            ushort infoVal = e.infoVal;

            for (int y = y0; y < y1; y++)
            {
                float syTop = (y + 0.5f) * invSy;
                float syBottom = sh - syTop;
                float fv = (syBottom - e.minSy) * invDh;
                uint* mvRow = mvPix + (long)y * w;
                ushort* infoRow = infoPix + (long)y * w;
                for (int x = x0; x < x1; x++)
                {
                    float sx = (x + 0.5f) * invSx;
                    float fu = (sx - e.minSx) * invDw;
                    Vector3 wp = w00 + d10 * fu + d01 * fv;
                    Vector3 lp = curInv.MultiplyPoint3x4(wp);
                    float nx = (lp.x - sbMinX) * invSizeX;
                    float ny = (lp.y - sbMinY) * invSizeY;
                    if (nx < 0f || nx > 1f || ny < 0f || ny > 1f) continue;
                    if (flipX) nx = 1f - nx;
                    if (flipY) ny = 1f - ny;
                    if (mask != null)
                    {
                        float tx = trTex.x + nx * trTex.width;
                        float ty = trTex.y + ny * trTex.height;
                        if (SampleMask(mask, tx, ty) < 0.35f) continue;
                    }
                    if (!perPixel)
                    {
                        mvRow[x] = packedMv;
                        infoRow[x] = infoVal;
                    }
                    else
                    {
                        Vector3 prevWp = rel.MultiplyPoint3x4(wp);
                        float psx, psyTl;
                        if (camStatic)
                        {
                            Vector3 ps = cam.WorldToScreenPoint(prevWp);
                            psx = ps.x; psyTl = sh - ps.y;
                        }
                        else
                        {
                            ProjectPrev(prevVp, prevSw, prevSh, prevWp, out float psx0, out float psy0);
                            psx = psx0; psyTl = prevSh - psy0;
                        }
                        float mpx = psx - sx, mpy = psyTl - syTop;
                        if (mpx * mpx + mpy * mpy > 250f * 250f) { mpx = 0; mpy = 0; }
                        mvRow[x] = PackMV(mpx * mscale, mpy * mscale);
                        infoRow[x] = infoVal;
                    }
                }
            }
        }
    }
}
