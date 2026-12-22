using System.Collections.Generic;
using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// A small pixel buffer with y running DOWN, matching the style kit's drawing code.
    /// Everything lands on whole pixels; nothing is anti-aliased.
    /// </summary>
    public class PixelCanvas
    {
        public readonly int W, H;
        public readonly Color32[] Px;

        public PixelCanvas(int w, int h) { W = Mathf.Max(1, w); H = Mathf.Max(1, h); Px = new Color32[W * H]; }

        public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        public void Set(int x, int y, Color32 c) { if (In(x, y)) Px[y * W + x] = c; }
        public Color32 Get(int x, int y) => In(x, y) ? Px[y * W + x] : default;
        public bool Solid(int x, int y) => In(x, y) && Px[y * W + x].a > 0;

        /// <summary>Plot at a fractional position, rounded half-up.</summary>
        public void Dot(float x, float y, Color32 c) =>
            Set(Mathf.FloorToInt(x + .5f), Mathf.FloorToInt(y + .5f), c);

        public void Rect(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Set(i, j, c);
        }

        public void Line(Vector2 p, Vector2 q, Color32 c, int w = 1)
        {
            int n = (int)(Mathf.Max(Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y)) * 2) + 1;
            float o = (w - 1) / 2f;
            for (int i = 0; i <= n; i++)
            {
                Vector2 v = Vector2.Lerp(p, q, i / (float)n);
                for (int j = 0; j < w; j++) Dot(v.x - o + j, v.y, c);
            }
        }

        public void Poly(Color32 c, params Vector2[] pts)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in pts) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
            var xs = new List<float>();
            for (int y = Mathf.FloorToInt(lo); y <= Mathf.CeilToInt(hi); y++)
            {
                xs.Clear();
                for (int i = 0; i < pts.Length; i++)
                {
                    Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
                    if ((a.y <= y && y < b.y) || (b.y <= y && y < a.y))
                        xs.Add(a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y));
                }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2)
                    for (int x = Mathf.RoundToInt(xs[i]); x <= Mathf.RoundToInt(xs[i + 1]); x++) Set(x, y, c);
            }
        }

        public void Disc(float cx, float cy, float r, Color32 c)
        {
            for (int y = Mathf.FloorToInt(cy - r); y <= cy + r + 1; y++)
            for (int x = Mathf.FloorToInt(cx - r); x <= cx + r + 1; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(x, y, c);
        }

        /// <summary>Upload to a texture, flipping to Unity's bottom-up rows.</summary>
        public void CopyTo(Texture2D tex, int x0 = 0, int y0 = 0)
        {
            int w = tex.width, h = tex.height;
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                o[(h - 1 - y) * w + x] = Get(x + x0, y + y0);
            tex.SetPixels32(o);
            tex.Apply(false);
        }

        public static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        /// <summary>Sprite with its pivot at pixel edge (<paramref name="px"/>, <paramref name="py"/>),
        /// measured from the top left of the region.</summary>
        public Sprite ToSprite(float px, float py, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
        {
            if (w <= 0) w = W;
            if (h <= 0) h = H;
            var tex = NewTexture(w, h);
            CopyTo(tex, x0, y0);
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, w, h), new Vector2(px / w, 1f - py / h),
                                 Glowroot.PPU, 0, SpriteMeshType.FullRect);
        }

        public Sprite ToSprite() => ToSprite(W / 2f, H / 2f);
    }
}
