using System;
using System.Collections.Generic;
using System.IO;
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
    [BepInPlugin(Guid, "DLSS5 Engine Bridge - PvZ Fusion", "2.1.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.qw351784.dlss5.enginebridge.fusion";
        internal static ManualLogSource LogSource;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> MaskUiLayer;
        internal static ConfigEntry<bool> UseSpriteAlphaMask;
        internal static ConfigEntry<float> MotionScale;
        internal static ConfigEntry<float> ResolutionScale;

        public override void Load()
        {
            LogSource = Log;
            Enabled = Config.Bind("General", "Enabled", true, "Write engine guide buffer for the DLSS5 Engine Bridge addon.");
            MaskUiLayer = Config.Bind("General", "MaskUiLayer", true, "Mark UI/HUD sprites as HUD/unreliable in guide alpha.");
            UseSpriteAlphaMask = Config.Bind("General", "UseSpriteAlphaMask", true, "Use sprite texture alpha silhouette instead of rectangles (fewer edge halos).");
            MotionScale = Config.Bind("General", "MotionScale", 1.0f, "Multiplier for motion vector pixels (debug only).");
            ResolutionScale = Config.Bind("General", "ResolutionScale", 1.0f, "Guide buffer resolution scale vs screen (0.25-1.0). 1.0 = best edges; 0.5 cuts cost 4x.");
            AddComponent<GuideBehaviour>();
            Log.LogInfo("DLSS5 Engine Bridge plugin loaded v2.1.0 (Unity 2022.3 IL2CPP, Fusion 4.2).");
        }
    }

    public class GuideBehaviour : MonoBehaviour
    {
        private const string MapName = @"Local\QW351784_DLSS5_EngineGuide_v1";
        private const uint Magic = 0x51454731; // QEG1
        private const uint Version = 1;
        private const int HeaderSize = 48;
        private const int Bpp = 16; // RGBA32F
        private const int MaxW = 3840, MaxH = 2160;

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

        private class ObjectState
        {
            public Matrix4x4 l2w;
            public int frame;
            public bool flipX;
            public bool flipY;
        }

        private class MaskData
        {
            public int w, h, step, texW, texH;
            public byte[] alpha;
        }

        private class Entry
        {
            public SpriteRenderer sr;
            public int key;
            public int instanceId;
            public bool isUi;
        }

        private MemoryMappedFile _mmf;
        private MemoryMappedViewAccessor _view;
        private unsafe byte* _ptr;
        private bool _pointerAcquired;
        private int _w, _h;
        private bool _loggedAttach;
        private bool _loggedError;
        private int _frames;
        private int _maskLogCount;

        private readonly Dictionary<int, ObjectState> _prevState = new Dictionary<int, ObjectState>(4096);
        private readonly Dictionary<int, bool> _uiCache = new Dictionary<int, bool>(1024);
        private readonly Dictionary<int, MaskData> _masks = new Dictionary<int, MaskData>(64);
        private readonly HashSet<int> _failedMasks = new HashSet<int>();
        private readonly List<Entry> _entries = new List<Entry>(4096);
        private int _maskBuildsThisFrame;
        private int _frameIndex;

        private bool _hasPrevCam;
        private Matrix4x4 _prevViewProj = Matrix4x4.identity;
        private Vector3 _prevCamPos;
        private int _prevSw, _prevSh;
        private bool _uiLayerIdCached;
        private int _uiLayerId = -1;

        private unsafe void EnsureMapping(int w, int h)
        {
            if (_ptr != null)
            {
                _w = w; _h = h;
                return;
            }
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
                Plugin.LogSource?.LogInfo($"Engine guide mapping ready (capacity 4K, v2.1): current {w}x{h} RGBA32F @ {MapName}");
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
                _frameIndex++;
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
            bool ui = layer == 5;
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
            if (_maskBuildsThisFrame >= 2) return null; // build at most 2 atlases per frame to avoid hitches
            _maskBuildsThisFrame++;
            try
            {
                if (!tex.isReadable) { _failedMasks.Add(tid); return null; }
                int tw = tex.width, th = tex.height;
                if (tw <= 0 || th <= 0 || tw > 8192 || th > 8192) { _failedMasks.Add(tid); return null; }
                Color32[] px = tex.GetPixels32();
                if (px == null || px.Length < tw * th) { _failedMasks.Add(tid); return null; }
                const int step = 4;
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
                m = new MaskData { w = mw, h = mh, step = step, texW = tw, texH = th, alpha = alpha };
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

        private static float SampleMask(MaskData m, float tx, float ty)
        {
            int mx = (int)(tx / m.step), my = (int)(ty / m.step);
            if (mx < 0) mx = 0; else if (mx >= m.w) mx = m.w - 1;
            if (my < 0) my = 0; else if (my >= m.h) my = m.h - 1;
            return m.alpha[my * m.w + mx] * (1f / 255f);
        }

        private static bool MatApprox(Matrix4x4 a, Matrix4x4 b)
        {
            return Mathf.Abs(a.m00 - b.m00) <= 0.0002f && Mathf.Abs(a.m01 - b.m01) <= 0.0002f && Mathf.Abs(a.m02 - b.m02) <= 0.0002f && Mathf.Abs(a.m03 - b.m03) <= 0.0002f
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

        private unsafe void WriteGuide(int sw, int sh, int w, int h)
        {
            float* pix = (float*)(_ptr + HeaderSize);
            int count = w * h;
            Camera cam = FindCamera();

            // ---- camera delta -> base background motion vector (for panning/static 2D scenes) ----
            float bgMvX = 0f, bgMvY = 0f;
            bool camSame = true;
            Matrix4x4 curVp = Matrix4x4.identity;
            if (cam != null)
            {
                curVp = cam.projectionMatrix * cam.worldToCameraMatrix;
                if (_hasPrevCam)
                {
                    camSame = _prevSw == sw && _prevSh == sh && MatApprox(curVp, _prevViewProj);
                    if (!camSame)
                    {
                        Vector3 prevCamHere = cam.WorldToScreenPoint(_prevCamPos);
                        bgMvX = sw * 0.5f - prevCamHere.x;
                        bgMvY = prevCamHere.y - sh * 0.5f;
                        if (bgMvX * bgMvX + bgMvY * bgMvY > 250f * 250f) { bgMvX = 0; bgMvY = 0; }
                    }
                }
            }

            // ---- base guide: static trusted background, far reverse-Z depth, zero/bg motion ----
            uint bx = (uint)BitConverter.SingleToInt32Bits(bgMvX);
            uint by = (uint)BitConverter.SingleToInt32Bits(bgMvY);
            ulong lo = bx | ((ulong)by << 32);
            ulong hi = 0x3d4ccccdu | ((ulong)0x3f800000u << 32); // B=0.05f, A=1.0f
            ulong* p64 = (ulong*)pix;
            for (int i = 0; i < count; i++) { p64[i * 2] = lo; p64[i * 2 + 1] = hi; }

            _entries.Clear();
            bool useAlphaMask = Plugin.UseSpriteAlphaMask != null && Plugin.UseSpriteAlphaMask.Value;
            if (cam != null)
            {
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
                        _entries.Add(new Entry { sr = sr, key = key, instanceId = sr.GetInstanceID(), isUi = isUi });
                    }
                }
                _entries.Sort((a, b) => a.key.CompareTo(b.key));
                float range = Math.Max(1, maxKey - minKey);
                float scaleX = w / (float)sw, scaleY = h / (float)sh;
                float mscale = Plugin.MotionScale != null ? Plugin.MotionScale.Value : 1f;

                if (_entries.Count == 0 && _frames > 0) { /* keep base */ }

                // cleanup stale states periodically
                if ((_frameIndex & 127) == 0 && _prevState.Count > 4096)
                {
                    var stale = new List<int>();
                    foreach (var kv in _prevState) if (kv.Value.frame < _frameIndex - 4) stale.Add(kv.Key);
                    for (int i = 0; i < stale.Count; i++) _prevState.Remove(stale[i]);
                }

                for (int i = 0; i < _entries.Count; i++)
                {
                    Entry e = _entries[i];
                    SpriteRenderer sr = e.sr;
                    Transform tr = sr.transform;
                    Sprite sprite = sr.sprite;
                    Bounds sb = sprite.bounds;

                    Vector3 worldCenter = tr.position;
                    Vector3 centerS = cam.WorldToScreenPoint(worldCenter);
                    if (centerS.z <= 0f) { _prevState.Remove(e.instanceId); continue; }
                    float zDist = centerS.z;
                    Vector2 curTl = new Vector2(centerS.x, sh - centerS.y);

                    // current local-to-world; previous state (may be missing on first appearance)
                    Matrix4x4 curL2W = tr.localToWorldMatrix;
                    Matrix4x4 curInv = curL2W.inverse;
                    _prevState.TryGetValue(e.instanceId, out ObjectState prev);
                    bool hasPrev = prev != null;
                    Vector2 centerMv = Vector2.zero;
                    if (hasPrev)
                    {
                        Vector3 prevCenter = prev.l2w.MultiplyPoint3x4(curInv.MultiplyPoint3x4(worldCenter));
                        float psx, psyTl;
                        if (camSame)
                        {
                            Vector3 ps = cam.WorldToScreenPoint(prevCenter);
                            psx = ps.x; psyTl = sh - ps.y;
                        }
                        else
                        {
                            ProjectPrev(_prevViewProj, _prevSw, _prevSh, prevCenter, out float psx0, out float psy0);
                            psx = psx0; psyTl = _prevSh - psy0;
                        }
                        centerMv = new Vector2(psx - curTl.x, psyTl - curTl.y);
                        if (centerMv.x * centerMv.x + centerMv.y * centerMv.y > 250f * 250f) centerMv = Vector2.zero;
                    }
                    if (mscale != 1f) centerMv *= mscale;

                    // detect rotation / scale change (linear part) -> per-pixel motion needed
                    bool affineChanged = hasPrev && !AffineApprox(prev.l2w, curL2W);
                    Matrix4x4 rel = Matrix4x4.identity;
                    if (affineChanged && hasPrev) rel = prev.l2w * curInv;

                    // screen-space AABB from the sprite quad corners (handles rotation)
                    Vector3 lc0 = new Vector3(sb.min.x, sb.min.y, 0f);
                    Vector3 lc1 = new Vector3(sb.max.x, sb.min.y, 0f);
                    Vector3 lc2 = new Vector3(sb.min.x, sb.max.y, 0f);
                    Vector3 lc3 = new Vector3(sb.max.x, sb.max.y, 0f);
                    float minSx = float.MaxValue, maxSx = float.MinValue, minSy = float.MaxValue, maxSy = float.MinValue;
                    bool behind = false;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 wc = tr.TransformPoint(c == 0 ? lc0 : c == 1 ? lc1 : c == 2 ? lc2 : lc3);
                        Vector3 sc = cam.WorldToScreenPoint(wc);
                        if (sc.z <= 0f) { behind = true; break; }
                        if (sc.x < minSx) minSx = sc.x; if (sc.x > maxSx) maxSx = sc.x;
                        if (sc.y < minSy) minSy = sc.y; if (sc.y > maxSy) maxSy = sc.y;
                    }
                    if (behind) { _prevState[e.instanceId] = new ObjectState { l2w = curL2W, frame = _frameIndex, flipX = sr.flipX, flipY = sr.flipY }; continue; }

                    int x0 = Mathf.Clamp((int)Mathf.Floor(minSx * scaleX), 0, w);
                    int x1 = Mathf.Clamp((int)Mathf.Ceil(maxSx * scaleX), 0, w);
                    int y0 = Mathf.Clamp((int)Mathf.Floor((sh - maxSy) * scaleY), 0, h);
                    int y1 = Mathf.Clamp((int)Mathf.Ceil((sh - minSy) * scaleY), 0, h);
                    if (x1 <= x0 || y1 <= y0) { _prevState[e.instanceId] = new ObjectState { l2w = curL2W, frame = _frameIndex, flipX = sr.flipX, flipY = sr.flipY }; continue; }

                    // world plane basis for orthographic screen->world mapping
                    Vector3 screenBottomLeft = new Vector3(minSx, minSy, zDist);
                    Vector3 w00 = cam.ScreenToWorldPoint(screenBottomLeft);
                    Vector3 w10 = cam.ScreenToWorldPoint(new Vector3(maxSx, minSy, zDist));
                    Vector3 w01 = cam.ScreenToWorldPoint(new Vector3(minSx, maxSy, zDist));
                    float invDw = maxSx > minSx ? 1f / (maxSx - minSx) : 0f;
                    float invDh = maxSy > minSy ? 1f / (maxSy - minSy) : 0f;

                    bool isUi = e.isUi;
                    float alpha = isUi ? 0.5f : 1f;
                    float depth = isUi ? 1f : Mathf.Clamp01(0.10f + 0.85f * ((e.key - minKey) / range));

                    // texture alpha silhouette
                    MaskData mask = null;
                    if (useAlphaMask && sr.drawMode == SpriteDrawMode.Simple)
                    {
                        bool packOk = !sprite.packed || sprite.packingRotation == SpritePackingRotation.None
                                      || sprite.packingRotation == SpritePackingRotation.FlipHorizontal
                                      || sprite.packingRotation == SpritePackingRotation.FlipVertical
                                      || sprite.packingRotation == SpritePackingRotation.Rotate180;
                        if (packOk) mask = GetMask(sprite);
                    }
                    Rect trTex = sprite.textureRect;
                    bool flipX = sr.flipX, flipY = sr.flipY;
                    if (sprite.packed)
                    {
                        if (sprite.packingRotation == SpritePackingRotation.FlipHorizontal) flipX = !flipX;
                        else if (sprite.packingRotation == SpritePackingRotation.FlipVertical) flipY = !flipY;
                        else if (sprite.packingRotation == SpritePackingRotation.Rotate180) { flipX = !flipX; flipY = !flipY; }
                    }
                    bool uvDirect = !sprite.packed || sprite.packingRotation == SpritePackingRotation.None;

                    float vx = isUi ? 0f : centerMv.x;
                    float vy = isUi ? 0f : centerMv.y;
                    bool perPixelMv = !isUi && affineChanged && hasPrev && !camSame ? true : (!isUi && affineChanged && hasPrev);
                    // even with static camera, rotation/scale changes need per-pixel vectors
                    bool camStatic = camSame || !_hasPrevCam;
                    float invScaleX = 1f / scaleX, invScaleY = 1f / scaleY;

                    for (int y = y0; y < y1; y++)
                    {
                        float syTop = (y + 0.5f) * invScaleY;
                        float syBottom = sh - syTop;
                        float fv = (syBottom - minSy) * invDh;
                        float* row = pix + ((long)y * w + x0) * 4;
                        for (int x = x0; x < x1; x++, row += 4)
                        {
                            float sx = (x + 0.5f) * invScaleX;
                            float fu = (sx - minSx) * invDw;
                            Vector3 wp = w00 + (w10 - w00) * fu + (w01 - w00) * fv;
                            Vector3 lp = curInv.MultiplyPoint3x4(wp);
                            float nx = (lp.x - sb.min.x) / sb.size.x;
                            float ny = (lp.y - sb.min.y) / sb.size.y;
                            if (nx < 0f || nx > 1f || ny < 0f || ny > 1f) continue;
                            if (flipX) nx = 1f - nx;
                            if (flipY) ny = 1f - ny;
                            if (mask != null)
                            {
                                float tx = trTex.x + nx * trTex.width;
                                float ty = trTex.y + ny * trTex.height;
                                if (SampleMask(mask, tx, ty) < 0.35f) continue;
                            }
                            else if (sr.drawMode != SpriteDrawMode.Simple)
                            {
                                // fallback: rectangular region
                            }
                            float pxv = vx, pyv = vy;
                            if (perPixelMv)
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
                                    ProjectPrev(_prevViewProj, _prevSw, _prevSh, prevWp, out float psx0, out float psy0);
                                    psx = psx0; psyTl = _prevSh - psy0;
                                }
                                float mpx = psx - sx, mpy = psyTl - syTop;
                                if (mpx * mpx + mpy * mpy > 250f * 250f) { mpx = 0; mpy = 0; }
                                pxv = mpx * mscale; pyv = mpy * mscale;
                            }
                            row[0] = pxv; row[1] = pyv; row[2] = depth; row[3] = alpha;
                        }
                    }

                    _prevState[e.instanceId] = new ObjectState { l2w = curL2W, frame = _frameIndex, flipX = sr.flipX, flipY = sr.flipY };
                }

                // ---- dynamic effect renderers: mark unknown regions untrusted (alpha=0) so DLSS prefers current colour ----
                IEffectOverlay<ParticleSystemRenderer>(cam, sw, sh, w, h, pix, scaleX, scaleY);
                IEffectOverlay<LineRenderer>(cam, sw, sh, w, h, pix, scaleX, scaleY);
                IEffectOverlay<TrailRenderer>(cam, sw, sh, w, h, pix, scaleX, scaleY);
            }

            GuideHeader* hd = (GuideHeader*)_ptr;
            hd->width = w; hd->height = h;
            Interlocked.Increment(ref *(uint*)(_ptr + 20)); // frame at offset 20
            Thread.MemoryBarrier();
            _frames++;
            _hasPrevCam = cam != null;
            if (cam != null)
            {
                _prevViewProj = curVp;
                _prevCamPos = cam.transform.position;
                _prevSw = sw; _prevSh = sh;
            }
        }

        private unsafe void IEffectOverlay<T>(Camera cam, int sw, int sh, int w, int h, float* pix, float scaleX, float scaleY) where T : Renderer
        {
            T[] arr = null;
            try { arr = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None); }
            catch { try { arr = UnityEngine.Object.FindObjectsOfType<T>(); } catch { return; } }
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                Renderer r = arr[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.gameObject.layer == 5) continue;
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
                if (x1 <= x0 || y1 <= y0) continue;
                for (int y = y0; y < y1; y++)
                {
                    float* row = pix + ((long)y * w + x0) * 4;
                    for (int x = x0; x < x1; x++, row += 4)
                    {
                        row[0] = 0f; row[1] = 0f; row[2] = 0f; row[3] = 0f;
                    }
                }
            }
        }
    }
}
