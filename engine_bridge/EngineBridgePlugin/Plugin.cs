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
    [BepInPlugin(Guid, "DLSS5 Engine Bridge - PvZ Fusion", "2.0.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.qw351784.dlss5.enginebridge.fusion";
        internal static ManualLogSource LogSource;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> MaskUiLayer;
        internal static ConfigEntry<float> MotionScale;
        internal static ConfigEntry<float> ResolutionScale;

        public override void Load()
        {
            LogSource = Log;
            Enabled = Config.Bind("General", "Enabled", true, "Write engine guide buffer for the DLSS5 Engine Bridge addon.");
            MaskUiLayer = Config.Bind("General", "MaskUiLayer", true, "Mark UI layer (layer 5) sprites as HUD/unreliable in guide alpha.");
            MotionScale = Config.Bind("General", "MotionScale", 1.0f, "Multiplier for motion vector pixels (debug only).");
            ResolutionScale = Config.Bind("General", "ResolutionScale", 0.5f, "Guide buffer resolution scale vs screen (0.25-1.0). 0.5 cuts CPU/upload cost 4x.");
            AddComponent<GuideBehaviour>();
            Log.LogInfo("DLSS5 Engine Bridge plugin loaded (Unity 2022.3 IL2CPP, Fusion 4.2).");
        }
    }

    public class GuideBehaviour : MonoBehaviour
    {
        private const string MapName = @"Local\QW351784_DLSS5_EngineGuide_v1";
        private const uint Magic = 0x51454731; // QEG1
        private const uint Version = 1;
        private const int HeaderSize = 48;
        private const int Bpp = 16; // RGBA32F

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

        private struct Entry
        {
            public SpriteRenderer sr;
            public int order;
            public int layer;
        }

        private MemoryMappedFile _mmf;
        private MemoryMappedViewAccessor _view;
        private unsafe byte* _ptr;
        private bool _pointerAcquired;
        private int _w, _h;
        private uint _frame;
        private bool _loggedAttach;
        private bool _loggedError;
        private readonly Dictionary<int, Vector2> _prevScreen = new Dictionary<int, Vector2>(2048);
        private readonly List<Entry> _entries = new List<Entry>(2048);
        private float _lastLogTime;
        private int _frames;

        private unsafe void EnsureMapping(int w, int h)
        {
            if (_ptr != null)
            {
                // Fixed-capacity mapping (4K) so window/display changes never recreate the named mapping.
                _w = w; _h = h;
                return;
            }
            const int maxW = 3840, maxH = 2160;
            if (w > maxW) w = maxW;
            if (h > maxH) h = maxH;
            long total = HeaderSize + (long)maxW * maxH * Bpp;
            _mmf = MemoryMappedFile.CreateOrOpen(MapName, total, MemoryMappedFileAccess.ReadWrite);
            _view = _mmf.CreateViewAccessor(0, total, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            _view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            _ptr = p + _view.PointerOffset;
            _pointerAcquired = true;
            _w = w; _h = h; _frame = 0;
            GuideHeader* hd = (GuideHeader*)_ptr;
            hd->magic = Magic; hd->version = Version; hd->width = w; hd->height = h; hd->bpp = Bpp;
            hd->frame = 0; hd->producerPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; hd->flags = 0;
            if (!_loggedAttach)
            {
                Plugin.LogSource?.LogInfo($"Engine guide mapping ready (capacity 4K): current {w}x{h} RGBA32F @ {MapName}");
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
            float scale = Plugin.ResolutionScale != null ? Plugin.ResolutionScale.Value : 0.5f;
            scale = Mathf.Clamp(scale, 0.25f, 1.0f);
            int w = Math.Min(3840, Math.Max(1, (int)Math.Round(sw * scale)));
            int h = Math.Min(2160, Math.Max(1, (int)Math.Round(sh * scale)));
            if (sw > 3840 || sh > 2160) { sw = Math.Min(sw, 3840); sh = Math.Min(sh, 2160); }
            try
            {
                EnsureMapping(w, h);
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

        private unsafe void WriteGuide(int sw, int sh, int w, int h)
        {
            float* pix = (float*)(_ptr + HeaderSize);
            int count = w * h;
            // Base guide: static world background, far depth (reverse-Z: far=0.05), trusted.
            for (int i = 0; i < count; i++)
            {
                float* p = pix + i * 4;
                p[0] = 0f; p[1] = 0f; p[2] = 0.05f; p[3] = 1f;
            }

            Camera cam = FindCamera();
            _entries.Clear();
            SpriteRenderer[] all = UnityEngine.Object.FindObjectsOfType<SpriteRenderer>();
            int minOrder = int.MaxValue, maxOrder = int.MinValue;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    SpriteRenderer sr = all[i];
                    if (sr == null) continue;
                    if (!sr.enabled) continue;
                    if (sr.sprite == null) continue;
                    int order = sr.sortingOrder;
                    if (order < minOrder) minOrder = order;
                    if (order > maxOrder) maxOrder = order;
                    _entries.Add(new Entry { sr = sr, order = order, layer = sr.gameObject.layer });
                }
            }
            _entries.Sort((a, b) => a.order.CompareTo(b.order));
            if (_prevScreen.Count > 16384) _prevScreen.Clear();

            if (cam != null)
            {
                float scaleX = w / (float)sw, scaleY = h / (float)sh;
                float range = Math.Max(1, maxOrder - minOrder);
                float mscale = Plugin.MotionScale != null ? Plugin.MotionScale.Value : 1f;
                for (int i = 0; i < _entries.Count; i++)
                {
                    Entry e = _entries[i];
                    SpriteRenderer sr = e.sr;
                    int id = sr.GetInstanceID();
                    Vector3 world = sr.transform.position;
                    Vector3 s = cam.WorldToScreenPoint(world);
                    if (s.z <= 0f) { _prevScreen.Remove(id); continue; }
                    Vector2 curTl = new Vector2(s.x, sh - s.y);
                    Vector2 mv = Vector2.zero;
                    if (_prevScreen.TryGetValue(id, out Vector2 prevTl))
                    {
                        mv = prevTl - curTl;
                        if (mv.x * mv.x + mv.y * mv.y > 250f * 250f) mv = Vector2.zero; // teleport/respawn
                    }
                    _prevScreen[id] = curTl;
                    if (mscale != 1f) mv *= mscale;

                    Bounds b = sr.bounds;
                    Vector3 p0 = cam.WorldToScreenPoint(new Vector3(b.min.x, b.min.y, b.center.z));
                    Vector3 p1 = cam.WorldToScreenPoint(new Vector3(b.min.x, b.max.y, b.center.z));
                    Vector3 p2 = cam.WorldToScreenPoint(new Vector3(b.max.x, b.min.y, b.center.z));
                    Vector3 p3 = cam.WorldToScreenPoint(new Vector3(b.max.x, b.max.y, b.center.z));
                    float minSx = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
                    float maxSx = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
                    float minSy = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
                    float maxSy = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
                    int x0 = Mathf.Clamp((int)Mathf.Floor(minSx * scaleX), 0, w);
                    int x1 = Mathf.Clamp((int)Mathf.Ceil(maxSx * scaleX), 0, w);
                    int y0 = Mathf.Clamp((int)Mathf.Floor((sh - maxSy) * scaleY), 0, h);
                    int y1 = Mathf.Clamp((int)Mathf.Ceil((sh - minSy) * scaleY), 0, h);
                    if (x1 <= x0 || y1 <= y0) continue;

                    bool isUi = Plugin.MaskUiLayer != null && Plugin.MaskUiLayer.Value && e.layer == 5;
                    float alpha = isUi ? 0f : 1f;
                    float depth = isUi ? 1f : 0.15f + 0.80f * ((e.order - minOrder) / range);
                    // Store screen-pixel delta (not guide pixels): shader converts with BUFFER_PIXEL_SIZE.
                    float vx = isUi ? 0f : mv.x;
                    float vy = isUi ? 0f : mv.y;
                    for (int y = y0; y < y1; y++)
                    {
                        float* row = pix + ((long)y * w + x0) * 4;
                        for (int x = x0; x < x1; x++)
                        {
                            row[0] = vx; row[1] = vy; row[2] = depth; row[3] = alpha;
                            row += 4;
                        }
                    }
                }
            }

            GuideHeader* hd = (GuideHeader*)_ptr;
            hd->width = w; hd->height = h;
            Interlocked.Increment(ref *(uint*)(_ptr + 20)); // frame at offset 20
            Thread.MemoryBarrier();
            _frames++;
        }
    }
}
