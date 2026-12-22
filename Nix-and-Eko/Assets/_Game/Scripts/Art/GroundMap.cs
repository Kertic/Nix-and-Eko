using System.Collections.Generic;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// Where solid ground and turf platforms are, so each block can be painted from what surrounds
    /// it: litter where there is air above, a rock face where there is air beside, and plain solid
    /// earth where neighbours cover it. The level builder fills this before drawing. In the editor it
    /// refreshes itself whenever terrain is added, moved, resized or removed.
    /// </summary>
    public static class GroundMap
    {
        /// <summary>How far, in pixels, a block looks past its own edges.</summary>
        public const int Reach = 40;

        static readonly List<RectInt> Ground = new List<RectInt>();
        static readonly List<RectInt> Turf = new List<RectInt>();

        public static void Clear() { Ground.Clear(); Turf.Clear(); }
        public static void Add(Rect r) => Ground.Add(Pixels(r));
        public static void AddTurf(Rect r) => Turf.Add(Pixels(r));

        /// <summary>Solidity of a pixel window; (left, top) is its top-left corner in world pixels, y up.</summary>
        public static bool[] Window(int left, int top, int w, int h)
        {
            var m = new bool[w * h];
            foreach (var r in Ground)
            {
                int x0 = Mathf.Max(0, r.xMin - left), x1 = Mathf.Min(w, r.xMax - left);
                int y0 = Mathf.Max(0, top - r.yMax), y1 = Mathf.Min(h, top - r.yMin);
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) m[y * w + x] = true;
            }
            return m;
        }

        /// <summary>The whole run of level, touching turf that a platform belongs to, and whether each
        /// end of the run butts against solid ground.</summary>
        public static (int left, int right, bool leftHeld, bool rightHeld) TurfRun(int left, int right, int top)
        {
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var t in Turf)
                {
                    if (t.yMax != top || t.xMax < left || t.xMin > right) continue;
                    if (t.xMin < left) { left = t.xMin; grew = true; }
                    if (t.xMax > right) { right = t.xMax; grew = true; }
                }
            }
            return (left, right, Window(left - 1, top, 1, 1)[0], Window(right, top, 1, 1)[0]);
        }

        /// <summary>Fingerprint of the terrain around a block. While it is unchanged the block's
        /// painting is still right.</summary>
        public static int Context(Rect block)
        {
            RectInt b = Pixels(block);
            var near = new RectInt(b.xMin - Reach, b.yMin - Reach, b.width + Reach * 2, b.height + Reach * 2);
            int sum = 17;
            foreach (var r in Ground) if (r.Overlaps(near)) sum += System.HashCode.Combine(1, r.xMin, r.yMin, r.width, r.height);
            foreach (var r in Turf) if (r.Overlaps(near)) sum += System.HashCode.Combine(2, r.xMin, r.yMin, r.width, r.height);
            return sum;
        }

        /// <summary>Read the terrain in the open scene, then repaint every block whose surroundings
        /// have changed since it was painted.</summary>
        public static void FromScene()
        {
            var all = Object.FindObjectsByType<ProceduralSprite>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Clear();
            foreach (var p in all)
            {
                if (!p.IsShown) continue;
                if (p.shape == ProceduralSprite.Shape.Earth) Add(p.Footprint);
                else if (p.shape == ProceduralSprite.Shape.Plank) AddTurf(p.Footprint);
            }
            foreach (var p in all) p.RefreshContext();
        }

#if UNITY_EDITOR
        static bool _queued;

        /// <summary>Terrain changed in the editor: refresh once, after the current batch of edits.</summary>
        public static void Touch()
        {
            if (_queued || Application.isPlaying) return;
            _queued = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                _queued = false;
                if (!Application.isPlaying) FromScene();
            };
        }
#endif

        public static int Px(float world) => Mathf.RoundToInt(world * Glowroot.PPU);

        static RectInt Pixels(Rect r)
        {
            int x = Px(r.xMin), y = Px(r.yMin);
            return new RectInt(x, y, Px(r.xMax) - x, Px(r.yMax) - y);
        }
    }
}
