using System.Collections.Generic;
using UnityEngine;
using static NixAndEko.Art.Glowroot;

namespace NixAndEko.Art
{
    /// <summary>
    /// The forest behind play: a banded sky, three tree layers that loop sideways at their own
    /// parallax, light shafts, falling leaves, and a dark frame at the screen edge. Nothing is stored
    /// as an image: it is painted at start-up from a <see cref="BiomePalette"/> and the
    /// <see cref="Dither"/> formulas, then moved in whole native pixels.
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the camera has moved
    public class ForestBackdrop : MonoBehaviour
    {
        const int LoopW = 1280, LayerH = 520;
        /// <summary>Furthest a layer may slide vertically and still cover the screen.</summary>
        const float MaxDrift = 60f;
        const int LightX = 350, LightY = 128;

        [Tooltip("Which palette to paint from.")]
        public BiomeId biome;
        [Tooltip("Leaves in the air at once.")]
        public int leafCount = 32;

        Camera _cam;
        Transform _fixed;              // glued to the screen
        Vector2 _origin;

        struct Layer { public Transform a, b; public float parallax; }
        readonly List<Layer> _layers = new List<Layer>();

        // The finished layers are kept between scene loads; painting them is the expensive part.
        static BiomeId _painted;
        static Sprite _sky, _shafts, _vignette, _frame;
        static readonly Sprite[] Trees = new Sprite[3];

        void Start()
        {
            _cam = Camera.main;
            if (_cam == null) { enabled = false; return; }
            _origin = _cam.transform.position;

            Paint(biome);

            _fixed = new GameObject("Screen").transform;
            _fixed.SetParent(transform, false);
            Place("Sky", _sky, _fixed, -100);
            Place("Shafts", _shafts, _fixed, -60);
            Place("Vignette", _vignette, _fixed, 40);
            Place("Frame", _frame, _fixed, 41);

            string[] names = { "Far", "Mid", "Near" };
            float[] parallax = { .15f, .35f, .6f };
            for (int i = 0; i < 3; i++)
                _layers.Add(new Layer
                {
                    a = Place(names[i] + " A", Trees[i], transform, -90 + i * 10).transform,
                    b = Place(names[i] + " B", Trees[i], transform, -90 + i * 10).transform,
                    parallax = parallax[i],
                });
            LeafFall.Create(transform, BiomePalette.Get(biome).foliage, leafCount);
        }

        static SpriteRenderer Place(string name, Sprite s, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            Vector2 cam = _cam.transform.position;
            cam = new Vector2(Mathf.Round(cam.x * PPU), Mathf.Round(cam.y * PPU)) / PPU;
            _fixed.position = cam;

            foreach (var l in _layers)
            {
                float x = -Mathf.Repeat(Mathf.Round((cam.x - _origin.x) * PPU * l.parallax), LoopW);
                float rise = (cam.y - _origin.y) * PPU * l.parallax;
                float y = -Mathf.Round(MaxDrift * (float)System.Math.Tanh(rise / (MaxDrift * 3f)));
                // The left copy starts at the screen's left edge and the second follows it.
                Vector3 p = cam + new Vector2(x + LoopW / 2 - ScreenW / 2, y) / PPU;
                l.a.position = p;
                l.b.position = p + new Vector3(LoopW / (float)PPU, 0);
            }
        }

        // ------------------------------------------------------------------ screen layers
        static void Paint(BiomeId id)
        {
            if (_sky != null && _painted == id) return;
            foreach (var s in new[] { _sky, _shafts, _vignette, _frame, Trees[0], Trees[1], Trees[2] })
                if (s != null) { Destroy(s.texture); Destroy(s); }
            BiomePalette p = BiomePalette.Get(id);
            _painted = id;
            _sky = PaintSky(p); _shafts = PaintShafts(p); _vignette = PaintVignette(p); _frame = PaintFrame(p);
            Trees[0] = PaintFar(p); Trees[1] = PaintMid(p); Trees[2] = PaintNear(p);
        }

        static Sprite PaintSky(BiomePalette p)
        {
            const int pad = 8;
            var c = new PixelCanvas(ScreenW + pad * 2, ScreenH + pad * 2);
            for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                float dx = (x - pad - LightX) / 1.5f, dy = (y - pad - LightY) * 1.1f;
                float v = Mathf.Pow(Mathf.Clamp(1 - Mathf.Sqrt(dx * dx + dy * dy) / 313f, 0, .999f), 1.15f);
                c.Set(x, y, Dither.Pick(p.sky, v, x, y));
            }
            return c.ToSprite();
        }

        static Sprite PaintShafts(BiomePalette p)
        {
            var c = new PixelCanvas(ScreenW, ScreenH);
            float[] off = { -120, -59, 0, 77 }, wide = { 23, 12, 32, 13 }, power = { .13f, .1f, .15f, .09f };
            for (int y = 0; y < ScreenH; y++)
            for (int x = 0; x < ScreenW; x++)
            {
                float v = 0;
                for (int i = 0; i < 4; i++)
                {
                    float q = Dither.Band(1 - Mathf.Abs(x - (LightX + off[i] - y * .42f + 53)) / wide[i], x, y) * Mathf.Clamp01(1 - y / 333f);
                    v += Mathf.Floor(q * 5) / 5 * power[i];
                }
                if (v > 0) c.Set(x, y, new Color32(p.shaft.r, p.shaft.g, p.shaft.b, (byte)(Mathf.Min(.4f, v) * 255)));
            }
            return c.ToSprite();
        }

        static Sprite PaintVignette(BiomePalette p)
        {
            var c = new PixelCanvas(ScreenW, ScreenH);
            for (int y = 0; y < ScreenH; y++)
            for (int x = 0; x < ScreenW; x++)
            {
                float u = (x - ScreenW / 2f) / 333f, v = Mathf.Clamp01((y - 260) / 107f);
                float a = .28f * Dither.Band(u * u * .8f + v * .5f, x, y);
                if (a > 0) c.Set(x, y, new Color32(p.vignette.r, p.vignette.g, p.vignette.b, (byte)(a * 255)));
            }
            return c.ToSprite();
        }

        /// <summary>Pure silhouette round the outermost edge. It never reaches anything playable.</summary>
        static Sprite PaintFrame(BiomePalette p)
        {
            var m = new Mask(ScreenW, ScreenH, false);
            for (int y = 0; y < ScreenH; y++)
            {
                float l = 9 + 5 * Mathf.Sin(y / 62f) + 2 * Mathf.Sin(y / 17f) + Mathf.Max(0, y - 310) * .4f;
                float r = ScreenW - 9 + 4 * Mathf.Sin(y / 55f + 2) + 2 * Mathf.Sin(y / 15f) - Mathf.Max(0, y - 310) * .4f;
                for (int x = 0; x < l; x++) m.Set(x, y);
                for (int x = Mathf.CeilToInt(r); x < ScreenW; x++) m.Set(x, y);
            }
            var rng = new System.Random(4);
            foreach (int x in new[] { 6, 44, 80, 582, 622 }) Crown(m, rng, x, -4, 34, 18, 6);
            var c = new PixelCanvas(ScreenW, ScreenH);
            m.Fill(c, p.frame);
            return c.ToSprite();
        }

        // ------------------------------------------------------------------ tree layers
        static float R(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        static Sprite PaintFar(BiomePalette p)
        {
            var rng = new System.Random(5);
            Mask t = new Mask(LoopW, LayerH, true), c = new Mask(LoopW, LayerH, true);
            const int n = 17;
            for (int i = 0; i < n; i++)
            {
                var path = Trunk(t, rng, (i + R(rng, -.25f, .25f)) * LoopW / n, R(rng, 92, 128), R(rng, 2.6f, 4.4f), R(rng, -24, 24), 2, out var tips);
                Vector3 top = path[path.Count - 1];
                Crown(c, rng, top.x, top.y + 5, 45, 27, 4);
                foreach (var q in tips) Crown(c, rng, q.x, q.y, 20, 11, 4);
            }
            var o = new PixelCanvas(LoopW, LayerH);
            t.Fill(o, p.farTrunk);
            c.Fill(o, p.farCrown);
            Dabs(o, rng, c, p.farCrownLit, .05f);
            return o.ToSprite();
        }

        static Sprite PaintMid(BiomePalette p)
        {
            var rng = new System.Random(12);
            Mask t = new Mask(LoopW, LayerH, true), c = new Mask(LoopW, LayerH, true);
            var paths = new List<List<Vector3>>();
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                var path = Trunk(t, rng, (i + R(rng, -.3f, .3f)) * LoopW / n, R(rng, 75, 106), R(rng, 6.6f, 9.3f), R(rng, -36, 36), 4, out var tips);
                paths.Add(path);
                Vector3 top = path[path.Count - 1];
                Crown(c, rng, top.x, top.y + 2, 75, 35, 5);
                foreach (var q in tips) Crown(c, rng, q.x, q.y, 29, 15, 5);
            }
            var o = new PixelCanvas(LoopW, LayerH);
            t.Fill(o, p.midTrunk);
            Rim(o, t, p.rim, rng, .7f);
            if (p.veins != null) foreach (var path in paths) Veins(o, rng, path, p.veins[0], p.veins[1], .8f);
            c.Fill(o, p.foliage[1]);
            Dabs(o, rng, c, p.foliage[2], .10f);
            for (int y = 300; y < LayerH; y++)                       // ground mist
            for (int x = 0; x < LoopW; x++)
                if (Dither.Cover(Mathf.Clamp((y - 325) / 147f, 0, .4f), x, y)) o.Set(x, y, p.mist);
            return o.ToSprite();
        }

        static Sprite PaintNear(BiomePalette p)
        {
            var rng = new System.Random(21);
            Mask t = new Mask(LoopW, LayerH, true), c = new Mask(LoopW, LayerH, true);
            var paths = new List<List<Vector3>>();
            // Few and far between: Nix is dark, so a near trunk behind her must stay the exception.
            foreach (var (x, w) in new[] { (90f, 17f), (640f, 20f) })
            {
                paths.Add(Trunk(t, rng, x, 40, w, R(rng, -30, 30), 5, out var tips));
                foreach (var q in tips) Crown(c, rng, q.x, q.y, 40, 19, 6);
            }
            for (int x = 0; x < LoopW; x += 36)
            {
                float open = .5f + .5f * Mathf.Cos((x - 365) / (float)LoopW * Mathf.PI * 4);    // gaps between the trunks
                Crown(c, rng, x, 20, 44, 40, 6);
                if (open < .75f) Crown(c, rng, x, R(rng, 70, 92) - open * 24, 44, 34 - open * 12, 6);
            }
            var o = new PixelCanvas(LoopW, LayerH);
            t.Fill(o, p.nearTrunk);
            Rim(o, t, p.rim, rng, .9f);
            if (p.veins != null) foreach (var path in paths) Veins(o, rng, path, p.veins[1], p.veins[2], 1.1f);
            c.Fill(o, p.foliage[2]);
            for (int y = 0; y < LayerH; y++)                         // undersides fall into shade
            for (int x = 0; x < LoopW; x++)
                if (c.Get(x, y) && !c.Get(x, y + 9) && rng.NextDouble() < .75) o.Set(x, y, p.foliage[1]);
            Dabs(o, rng, c, p.foliage[3], .16f);
            Dabs(o, rng, c, p.foliage[4], .02f);
            return o.ToSprite();
        }

        /// <summary>Tapering S-curved trunk with arching limbs, running off the bottom of the layer.
        /// Returns its centreline as (x, y, radius).</summary>
        static List<Vector3> Trunk(Mask m, System.Random rng, float x, float top, float w, float lean, int limbs, out List<Vector2> tips)
        {
            float ph = R(rng, 0, 6.28f), amp = R(rng, 5, 12);
            var path = new List<Vector3>();
            for (int y = LayerH; y > (int)top; y--)
            {
                float t = (LayerH - y) / (LayerH - top), r = w * (1 - .45f * t);
                float cx = x + lean * t + amp * (Mathf.Sin(ph + t * 4.2f) - Mathf.Sin(ph));
                m.Disc(cx, y, r);
                path.Add(new Vector3(cx, y, r));
            }
            tips = new List<Vector2>();
            for (int i = 0; i < limbs; i++)
            {
                Vector3 p = path[(int)(path.Count * R(rng, .62f, .93f))];
                float s = i % 2 == 0 ? 1 : -1, a = -Mathf.PI / 2 + s * R(rng, .5f, 1f), len = R(rng, 60, 113), cx = p.x, cy = p.y;
                for (int j = 0; j < len; j++)
                {
                    m.Disc(cx, cy, Mathf.Max(.7f, p.z * .42f * (1 - .8f * j / len)));
                    cx += Mathf.Cos(a); cy += Mathf.Sin(a); a += s * .006f;
                    if (j > len * .35f && rng.NextDouble() < .05)
                        Limb(m, rng, cx, cy, a + (rng.Next(2) * 2 - 1) * .8f, len * .3f, Mathf.Max(1, p.z * .18f));
                }
                tips.Add(new Vector2(cx, cy));
            }
            return path;
        }

        static void Limb(Mask m, System.Random rng, float x, float y, float a, float len, float w)
        {
            float k = R(rng, -.03f, .03f);
            for (int i = 0; i < len; i++)
            {
                m.Disc(x, y, Mathf.Max(.5f, w * (1 - .8f * i / len)));
                x += Mathf.Cos(a); y += Mathf.Sin(a); k = (k + R(rng, -.004f, .004f)) * .97f; a += k;
            }
        }

        /// <summary>Leaf mass built from many small pointed leaves; ragged, never round.</summary>
        static void Crown(Mask m, System.Random rng, float cx, float cy, float rx, float ry, int s)
        {
            for (int n = (int)(rx * ry / (s * 2.2f)); n > 0; n--)
            {
                float a = R(rng, 0, 6.28f), d = Mathf.Pow((float)rng.NextDouble(), .45f);
                float x = cx + Mathf.Cos(a) * d * rx, y = cy + Mathf.Sin(a) * d * ry * (Mathf.Sin(a) < 0 ? 1 : .7f);
                int l = rng.Next(s, s * 2 + 1), q = rng.Next(2) * 2 - 1;
                for (int j = 0; j < l; j++)
                {
                    int half = (int)(s * .62f * Mathf.Sin(Mathf.PI * (j + .6f) / (l + .4f)) + .5f);
                    int yy = (int)(y + j * .6f), xx = Mathf.FloorToInt(x + q * j * .8f);
                    for (int i = -half; i <= half; i++) m.Set(xx + i, yy);
                }
            }
        }

        /// <summary>Leaf-shaped highlights along the crown edges that face the light.</summary>
        static void Dabs(PixelCanvas o, System.Random rng, Mask m, Color32 col, float share)
        {
            var pts = new List<int>();
            for (int i = 0; i < m.Bits.Length; i++) if (m.Bits[i]) pts.Add(i);
            for (int n = (int)(pts.Count * share); n > 0; n--)
            {
                int i = pts[rng.Next(pts.Count)], y = i / m.W, x = i % m.W, q = rng.Next(2) * 2 - 1;
                if (m.Get(x, y + 5) && m.Get(x + q * 5, y)) continue;
                for (int j = 0; j < 3; j++)
                    if (m.Get(x + q * j, y + j / 2)) o.Set((x + q * j + m.W) % m.W, y + j / 2, col);
            }
        }

        /// <summary>Sap veins: broken, wandering 1 px lines that follow the grain.</summary>
        static void Veins(PixelCanvas o, System.Random rng, List<Vector3> path, Color32 dark, Color32 bright, float dens)
        {
            for (int v = Mathf.Max(1, (int)(path[0].z / 3.2f * dens)); v > 0; v--)
            {
                float off = R(rng, -.65f, .65f), ph = R(rng, 0, 6);
                bool on = true;
                for (int i = 0; i < path.Count; i++)
                {
                    if (rng.NextDouble() < .045) on = !on;
                    if (!on) continue;
                    Vector3 p = path[i];
                    int x = Mathf.FloorToInt(p.x + p.z * (off + .22f * Mathf.Sin(ph + i / 9f)));
                    o.Set((x + LoopW) % LoopW, (int)p.y, Mathf.Sin(ph + i / 14f) > .55f ? bright : dark);
                }
            }
        }

        static void Rim(PixelCanvas o, Mask m, Color32 col, System.Random rng, float share)
        {
            for (int y = 0; y < m.H; y++)
            for (int x = 0; x < m.W; x++)
                if (m.Get(x, y) && !m.Get(x + 1, y) && rng.NextDouble() < share) o.Set(x, y, col);
        }

        /// <summary>One-bit silhouette, optionally wrapping left to right so a layer tiles.</summary>
        class Mask
        {
            public readonly int W, H;
            public readonly bool[] Bits;
            readonly bool _wrap;

            public Mask(int w, int h, bool wrap) { W = w; H = h; _wrap = wrap; Bits = new bool[w * h]; }

            public void Set(int x, int y)
            {
                if (y < 0 || y >= H) return;
                if (_wrap) x = ((x % W) + W) % W;
                else if (x < 0 || x >= W) return;
                Bits[y * W + x] = true;
            }

            public bool Get(int x, int y)
            {
                if (y < 0 || y >= H) return false;
                if (_wrap) x = ((x % W) + W) % W;
                else if (x < 0 || x >= W) return false;
                return Bits[y * W + x];
            }

            public void Disc(float cx, float cy, float r)
            {
                for (int y = Mathf.FloorToInt(cy - r); y <= cy + r + 1; y++)
                for (int x = Mathf.FloorToInt(cx - r); x <= cx + r + 1; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(x, y);
            }

            public void Fill(PixelCanvas c, Color32 col)
            {
                for (int i = 0; i < Bits.Length; i++) if (Bits[i]) c.Px[i] = col;
            }
        }
    }
}
