using System.Collections.Generic;
using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// Where solid ground is, so each block can be painted knowing its neighbours: earth shades
    /// down from real surfaces only, and litter never grows along a buried seam. Filled by the
    /// level builder before any block is drawn; empty means every block stands alone.
    /// </summary>
    public static class GroundMap
    {
        static readonly List<Rect> Rects = new List<Rect>();

        public static void Clear() => Rects.Clear();
        public static void Add(Rect r) => Rects.Add(r);

        /// <summary>Solidity of a pixel window; (left, top) is its top-left corner in world pixels, y up.</summary>
        public static bool[] Window(int left, int top, int w, int h)
        {
            var m = new bool[w * h];
            foreach (var r in Rects)
            {
                int x0 = Mathf.Max(0, Px(r.xMin) - left), x1 = Mathf.Min(w, Px(r.xMax) - left);
                int y0 = Mathf.Max(0, top - Px(r.yMax)), y1 = Mathf.Min(h, top - Px(r.yMin));
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) m[y * w + x] = true;
            }
            return m;
        }

        /// <summary>Register every earth block already in the scene, then repaint them now that each
        /// can see its neighbours. For levels that live as scene objects.</summary>
        public static void FromScene()
        {
            var all = Object.FindObjectsByType<Util.ProceduralSprite>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Clear();
            foreach (var p in all)
                if (p.shape == Util.ProceduralSprite.Shape.Earth && p.GetComponent<SpriteRenderer>().enabled)
                    Add(new Rect((Vector2)p.transform.position - p.tiledSize / 2, p.tiledSize));
            foreach (var p in all)
                if (p.shape == Util.ProceduralSprite.Shape.Earth || p.shape == Util.ProceduralSprite.Shape.GrassCap) p.Rebuild();
        }

        public static int Px(float world) => Mathf.RoundToInt(world * Glowroot.PPU);
    }
}
