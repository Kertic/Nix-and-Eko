using UnityEngine;
using static NixAndEko.Art.Glowroot;

namespace NixAndEko.Art
{
    /// <summary>
    /// Everything on the gameplay plane, painted per block at its real size rather than tiled:
    /// leaf litter over earth, floating turf, hewn wooden lifts, brick gates, crystal and thorns.
    /// Terrain takes its colours from the <see cref="BiomePalette"/>. Things that mean something do
    /// not: hazards are always tipped in ember, and anything the player can use always carries a
    /// spark of spirit light, so they read the same in every biome.
    /// </summary>
    public static class ForestTiles
    {
        const int Blade = 8;      // room above a surface for litter to stand up in

        static float N(int x, int y, int seed) => Util.PixelArt.Noise(x, y, seed);

        // ------------------------------------------------------------------ earth
        const int Tile = 16;      // shading stops one tile in, so a surrounded tile is plain solid
        const int Face = 7;       // how deep a rock face reaches into an exposed side

        /// <summary>Earth body, painted from what surrounds it: soil under open air, a rock face on each
        /// open side, flat dark wherever a full tile of ground covers it, and roots where there is sap.
        /// Everything is keyed to world position, so a mass looks the same however it is cut into blocks.</summary>
        public static Sprite Earth(BiomePalette p, Vector2 centre, Vector2 size)
        {
            const int pad = GroundMap.Reach;
            int w = GroundMap.Px(size.x), h = GroundMap.Px(size.y);
            int left = GroundMap.Px(centre.x - size.x / 2), top = GroundMap.Px(centre.y + size.y / 2);
            int W = w + pad * 2, H = h + pad * 2;
            bool[] solid = GroundMap.Window(left - pad, top + pad, W, H);
            for (int y = pad; y < pad + h; y++) for (int x = pad; x < pad + w; x++) solid[y * W + x] = true;

            int[] dist = Depth(solid, W, H);
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int gx = left + x, gy = top - y, d = dist[(y + pad) * W + x + pad];
                float n = N(Mathf.FloorToInt(gx / 4f), Mathf.FloorToInt(gy / 3f), 11);
                Color32 k = Void[1];
                if (d <= 11 || (d <= Tile && n > .25f)) k = p.earth[0];
                if (d <= 11 && n > .45f) k = p.earth[1];
                if (d <= 7 && n > .72f) k = p.earth[2];
                c.Set(x, y, k);
            }
            Stones(c, p.earth, left, top, dist, W, pad);
            if (p.veins != null) Roots(c, p.veins, left, top, solid, W, H, pad);
            Walls(c, p.earth, left, top, solid, W, pad);
            return c.ToSprite(w / 2f, h / 2f);
        }

        /// <summary>Rock face on every side that meets open air: stacked slabs with a lit rim, dark
        /// seams and chipped corners.</summary>
        static void Walls(PixelCanvas c, Color32[] earth, int left, int top, bool[] solid, int W, int pad)
        {
            for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                int i = (y + pad) * W + x + pad, s = 1, side = 0;
                for (; s <= Face; s++)
                {
                    if (!solid[i - s]) { side = -1; break; }
                    if (!solid[i + s]) { side = 1; break; }
                }
                if (side == 0) continue;
                // Slabs come in pairs of uneven height, 13 px to the pair.
                int gy = top - y, pair = Mathf.FloorToInt(gy / 13f), at = gy - pair * 13;
                int split = 5 + (int)(N(pair, side, 61) * 4), slab = pair * 2 + (at < split ? 0 : 1);
                int deep = 4 + (int)(N(slab, side, 62) * (Face - 3));
                if (s > deep) continue;
                bool seam = at == 0 || at == split, lit = N(slab, side, 63) > .35f;
                if (seam) { c.Set(x, y, s == 1 && solid[i - W] && solid[i + W] ? default : earth[0]); continue; }
                c.Set(x, y, s == 1 ? earth[lit ? 3 : 2] : s == deep ? earth[0] : s <= deep / 2 ? earth[2] : earth[1]);
            }
        }

        /// <summary>Steps to open air. Undersides count triple, so ceilings get a thin lit lip only.</summary>
        static int[] Depth(bool[] solid, int W, int H)
        {
            var d = new int[W * H];
            for (int i = 0; i < d.Length; i++) d[i] = solid[i] ? 99 : 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < H; y++)
                {
                    int r = y * W;
                    for (int x = 0; x < W; x++)
                    {
                        if (y > 0) d[r + x] = Mathf.Min(d[r + x], d[r + x - W] + 1);
                        if (x > 0) d[r + x] = Mathf.Min(d[r + x], d[r + x - 1] + 1);
                    }
                    for (int x = W - 2; x >= 0; x--) d[r + x] = Mathf.Min(d[r + x], d[r + x + 1] + 1);
                }
                for (int y = H - 2; y >= 0; y--)
                    for (int x = 0; x < W; x++) d[y * W + x] = Mathf.Min(d[y * W + x], d[(y + 1) * W + x] + 3);
            }
            return d;
        }

        static void Stones(PixelCanvas c, Color32[] earth, int left, int top, int[] dist, int W, int pad)
        {
            for (int cy = Mathf.FloorToInt((top - c.H) / 22f) - 1; cy <= Mathf.FloorToInt(top / 22f) + 1; cy++)
            for (int cx = Mathf.FloorToInt(left / 34f) - 1; cx <= Mathf.FloorToInt((left + c.W) / 34f) + 1; cx++)
            {
                if (N(cx, cy, 5) < .35f) continue;
                int x0 = cx * 34 + (int)(N(cx, cy, 6) * 26) - left, y0 = top - (cy * 22 + (int)(N(cx, cy, 7) * 16));
                int len = 3 + (int)(N(cx, cy, 8) * 3);
                for (int y = y0; y < y0 + 2; y++)
                for (int x = x0; x < x0 + len; x++)
                {
                    // Pebbles belong to the shaded band; past it the earth is plain solid.
                    if (c.In(x, y) && dist[(y + pad) * W + x + pad] <= Tile - 2)
                        c.Set(x, y, y == y0 && x < x0 + len - 1 ? earth[2] : earth[1]);
                }
            }
        }

        /// <summary>Sap roots hanging from open surfaces, including ones that start in a block above or beside.</summary>
        static void Roots(PixelCanvas c, Color32[] sap, int left, int top, bool[] solid, int W, int H, int pad)
        {
            for (int row = 1; row < H; row++)
            for (int col = 0; col < W; col++)
            {
                if (!solid[row * W + col] || solid[(row - 1) * W + col]) continue;
                int gx = left + col - pad, gy = top - (row - pad);
                if (N(gx, gy, 21) < .975f) continue;
                float x = col - pad, y = row - pad + 3, a = Mathf.PI / 2 + (N(gx, 1, 22) - .5f) * 1.4f;
                int len = 14 + (int)(N(gx, 2, 22) * 20);
                for (int j = 0; j < len; j++)
                {
                    int px = Mathf.FloorToInt(x), py = Mathf.FloorToInt(y);
                    if (c.In(px, py)) c.Set(px, py, j % 7 < 4 ? sap[1] : sap[0]);
                    x += Mathf.Cos(a); y += Mathf.Sin(a); a += (N(gx, j, 23) - .5f) * .7f;
                }
            }
        }

        /// <summary>The biome's ground cover, only where there is air above, hanging lower over open
        /// corners. The object sits on the top edge itself.</summary>
        public static Sprite Litter(BiomePalette p, Vector2 edge, float width)
        {
            const int m = 3;
            int w = GroundMap.Px(width), left = GroundMap.Px(edge.x - width / 2), top = GroundMap.Px(edge.y), W = w + m * 2;
            bool[] map = GroundMap.Window(left - m, top + 1, W, 2);      // the row above, then the top row
            for (int x = 0; x < w; x++) map[W + m + x] = true;
            var c = new PixelCanvas(w + 2, Blade + 12);                  // a spare column each side for leaning blades
            for (int x = 0; x < w; x++)
            {
                if (map[m + x]) continue;
                int hang = 0;
                for (int j = 1; j <= m; j++) if (!map[W + m + x - j] || !map[W + m + x + j]) { hang = m + 1 - j; break; }
                Cover(c, p.foliage, x + 1, Blade, left + x, top, 12, hang);
            }
            return c.ToSprite(w / 2f + 1, Blade);
        }

        /// <summary>One column of cover: 1 px highlight, 2 px mid, then drips, with blades standing on it.</summary>
        static void Cover(PixelCanvas c, Color32[] leaf, int x, int y, int gx, int gy, int maxDrop, int hang = 0)
        {
            int drop = Mathf.Min(maxDrop, 3 + Mathf.Max(0, (int)(2.5f + 2 * Mathf.Sin(gx / 2.3f) + N(gx, gy, 31) * 2.5f)) + hang);
            for (int j = 0; j < drop; j++) c.Set(x, y + j, j == 0 ? leaf[3] : j < 3 ? leaf[2] : leaf[1]);
            if (N(gx / 2, gy, 32) < .3f) c.Set(x, y, leaf[4]);
            if (N(gx, gy, 33) > .3f) return;
            int tall = 2 + (int)(N(gx, gy, 34) * 4), lean = (int)(N(gx, gy, 35) * 3) - 1;
            for (int j = 1; j <= tall; j++) c.Set(x + (j > tall * .6f ? lean : 0), y - j, j < tall ? leaf[1] : leaf[2]);
        }

        // ------------------------------------------------------------------ platforms
        /// <summary>Floating turf you can jump up through: ragged underside, litter on top. Its ends taper
        /// in open air, and run straight on into touching turf or ground.</summary>
        public static Sprite Turf(BiomePalette p, Vector2 centre, Vector2 size)
        {
            int w = GroundMap.Px(size.x), left = GroundMap.Px(centre.x - size.x / 2), top = GroundMap.Px(centre.y + size.y / 2);
            var c = new PixelCanvas(w, Blade + 17);
            var deep = new int[w];
            bool[] above = GroundMap.Window(left, top + 1, w, 1);
            var run = GroundMap.TurfRun(left, left + w, top);
            int span = run.right - run.left;
            if (run.leftHeld) run.left -= span;
            if (run.rightHeld) run.right += span;
            float half = (run.right - run.left) / 2f;
            bool held = run.leftHeld && run.rightHeld;
            for (int x = 0; x < w; x++)
            {
                float u = held ? 0 : (left + x + .5f - run.left - half) / half;
                deep[x] = (int)(5 + 9 * Mathf.Sqrt(Mathf.Max(0, 1 - u * u)) + 2 * Mathf.Sin((left + x) / 3.1f));
            }
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < deep[x]; y++)
                {
                    float n = N((left + x) >> 2, (top - y) / 3, 41);
                    c.Set(x, Blade + y, n > .72f ? p.earth[2] : n > .45f ? p.earth[1] : p.earth[0]);
                }
                if (!above[x]) Cover(c, p.foliage, x, Blade, left + x, top, Mathf.Max(3, deep[x] - 2));
            }
            return c.ToSprite(w / 2f, Blade + size.y * PPU / 2f);
        }

        /// <summary>A hewn beam that travels: flat-ended, veined where there is sap, lit studs at both ends.</summary>
        public static Sprite Lift(BiomePalette p, Vector2 size, int seed)
        {
            int w = GroundMap.Px(size.x), h = Mathf.Max(8, GroundMap.Px(size.y));
            var c = new PixelCanvas(w, h);
            c.Rect(0, 0, w, h, Stone[0]);
            c.Rect(0, h - 2, w, 2, Void[1]);
            if (p.veins != null) Veins(c, p.veins, 2, w - 2, 2, h - 3, seed);
            c.Rect(0, 0, w, 1, Stone[3]); c.Rect(0, 1, w, 1, Stone[1]);
            foreach (int x in new[] { 0, w - 6 })
            {
                c.Rect(x, 1, 6, h - 1, Stone[1]); c.Rect(x, 0, 6, 1, Stone[4]); c.Rect(x, h - 1, 6, 1, Void[2]);
                c.Rect(x + 2, h / 2 - 1, 2, 2, Spirit[0]);
            }
            return c.ToSprite(w / 2f, GroundMap.Px(size.y) / 2f);
        }

        static void Veins(PixelCanvas c, Color32[] sap, int x0, int x1, int y0, int y1, int seed)
        {
            for (int v = 0; v < 2; v++)
            for (int x = x0; x < x1; x++)
            {
                if (N(x / 9, v, seed) < .3f) continue;
                float mid = (y0 + y1) / 2f, amp = (y1 - y0) / 2f;
                int y = Mathf.RoundToInt(mid + amp * Mathf.Sin(x / 9f + v * 2.6f + seed));
                c.Set(x, y, Mathf.Sin(x / 14f + v) > .4f ? sap[2] : sap[1]);
            }
        }

        // ------------------------------------------------------------------ gates and walls
        /// <summary>Ruin brickwork with a lit rune: opened by a switch.</summary>
        public static Sprite Gate(Vector2 size, int seed)
        {
            int w = GroundMap.Px(size.x), h = GroundMap.Px(size.y);
            var c = new PixelCanvas(w, h);
            Bricks(c, seed);
            int cx = w / 2, cy = h / 2;
            c.Rect(cx - 3, cy - 8, 6, 16, Void[1]);
            c.Rect(cx - 1, cy - 6, 2, 12, Spirit[0]);
            c.Rect(cx - 2, cy - 3, 4, 1, Spirit[0]); c.Rect(cx - 2, cy + 2, 4, 1, Spirit[0]);
            c.Rect(cx - 1, cy - 1, 2, 2, Spirit[1]);
            return c.ToSprite(w / 2f, h / 2f);
        }

        static void Bricks(PixelCanvas c, int seed)
        {
            for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                int row = y / 8, bx = x + (row % 2) * 8;
                float n = N(bx / 16, row, seed);
                c.Set(x, y, y % 8 == 0 || bx % 16 == 0 ? Void[1] : n < .3f ? Stone[0] : n < .8f ? Stone[1] : Stone[2]);
            }
            c.Rect(0, 0, c.W, 1, Stone[4]);
            c.Rect(c.W - 1, 0, 1, c.H, Stone[3]);
        }

        /// <summary>Cracked crystal: shatters when shot. Chipped outline, bright fracture.</summary>
        public static Sprite Crystal(Vector2 size, int seed)
        {
            int w = GroundMap.Px(size.x), h = GroundMap.Px(size.y);
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int cut = (int)(N(0, y / 6, seed) * 3), cut2 = (int)(N(1, y / 6, seed) * 3);
                if (x < cut || x >= w - cut2) continue;
                int facet = Mathf.FloorToInt((x + y * .6f) / 7f) + Mathf.FloorToInt((x - y * .45f) / 11f);
                float n = N(facet, seed, 51);
                c.Set(x, y, n > .75f ? Tide[3] : n > .35f ? Tide[2] : Tide[1]);
                if (x == cut) c.Set(x, y, Tide[4]);
            }
            float fx = w / 2f;
            for (int y = 0; y < h; y++)
            {
                fx = Mathf.Clamp(fx + (N(y / 4, 9, seed) > .5f ? .8f : -.8f), 3, w - 4);
                c.Set((int)fx, y, Spirit[0]);
                if (y % 9 == 4) for (int j = 1; j < 5; j++) c.Set((int)fx + (y % 2 == 0 ? j : -j), y + j / 2, Spirit[0]);
            }
            return c.ToSprite(w / 2f, h / 2f);
        }

        // ------------------------------------------------------------------ hazards
        /// <summary>Briars with burning tips. Ember, not red, or they would vanish into the forest.</summary>
        public static Sprite Thorns(Vector2 size, int seed)
        {
            int w = GroundMap.Px(size.x), h = Mathf.Max(8, GroundMap.Px(size.y)), up = 4;
            var c = new PixelCanvas(w, h + up);
            for (int row = 0; row * 8 < h; row++)
            {
                int foot = c.H - row * 8;
                for (int s = 0; s * 6 < w; s++)
                {
                    int cx = s * 6 + 3 + (row % 2) * 2, tall = Mathf.Min(foot, 9 + (int)(N(s, row, seed) * 5));
                    int lean = (int)(N(s, row, seed + 1) * 3) - 1;
                    for (int j = 0; j < tall; j++)
                    {
                        float u = j / (float)tall;
                        int half = u < .35f ? 2 : u < .7f ? 1 : 0, x = cx + (int)(lean * u * 2);
                        Color32 k = u > .85f ? Ember[1] : u > .65f ? Ember[0] : Soil[0];
                        for (int i = -half; i <= half; i++) c.Set(x + i, foot - 1 - j, k);
                        if (u <= .65f) c.Set(x + half, foot - 1 - j, Soil[2]);
                    }
                }
            }
            for (int x = 0; x < w; x++)
            {
                int y = c.H - 3 + Mathf.RoundToInt(1.5f * Mathf.Sin((x + seed) / 3.4f));
                c.Set(x, y, Soil[2]); c.Set(x, y + 1, Soil[1]);
            }
            return c.ToSprite(w / 2f, up + GroundMap.Px(size.y) / 2f);
        }

        // ------------------------------------------------------------------ interactables
        /// <summary>Checkpoint: a stone lantern holding a drop of spirit light.</summary>
        public static Sprite Shrine(Vector2 size)
        {
            int w = Mathf.Max(16, GroundMap.Px(size.x)), h = Mathf.Max(24, GroundMap.Px(size.y)), m = w / 2;
            var c = new PixelCanvas(w, h);
            c.Rect(m - 6, h - 4, 12, 4, Stone[1]); c.Rect(m - 6, h - 4, 12, 1, Stone[3]);
            c.Rect(m - 3, h - 13, 6, 9, Stone[1]); c.Rect(m + 2, h - 13, 1, 9, Stone[3]); c.Rect(m - 3, h - 13, 1, 9, Stone[0]);
            c.Rect(m - 6, h - 15, 12, 2, Stone[2]); c.Rect(m - 6, h - 15, 12, 1, Stone[4]);
            c.Rect(m - 6, h - 24, 2, 9, Stone[1]); c.Rect(m + 4, h - 24, 2, 9, Stone[2]);
            for (int i = 0; i < 4; i++) c.Rect(m - 7 + i * 2, h - 25 - i, 14 - i * 4, 1, i == 0 ? Stone[2] : Stone[1]);
            c.Disc(m - .5f, h - 19.5f, 2.6f, Spirit[0]);
            c.Rect(m - 1, h - 21, 2, 3, Spirit[1]); c.Rect(m - 1, h - 20, 2, 1, Spirit[2]);
            return c.ToSprite(w / 2f, h / 2f);
        }

        /// <summary>Doorway: a brick arch full of moving water-light.</summary>
        public static Sprite Door(Vector2 size, int seed)
        {
            int w = GroundMap.Px(size.x), h = GroundMap.Px(size.y);
            var c = new PixelCanvas(w, h);
            Bricks(c, seed);
            float r = w / 2f, inner = r - 4;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + .5f - r, dy = Mathf.Min(0, y + .5f - r);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > r) { c.Set(x, y, default); continue; }
                if (d > inner) { if (d > r - 1) c.Set(x, y, Stone[3]); continue; }
                float ey = y - h * .55f, e = Mathf.Sqrt(dx * dx * 3 + ey * ey * .55f);
                float swirl = e + 2.2f * Mathf.Sin(Mathf.Atan2(ey, dx) * 2 + e * .35f);
                c.Set(x, y, swirl < 3 ? Spirit[1] : swirl < 7 ? Spirit[0] : swirl < 12 ? Tide[3] : swirl < 18 ? Tide[2] : Tide[1]);
            }
            return c.ToSprite(w / 2f, h / 2f);
        }

        static readonly Sprite[] Eye = new Sprite[2];

        /// <summary>Shootable eye. Shut with an ember slit when off; wide open and lit when on, so
        /// the state never rests on colour alone.</summary>
        public static Sprite Switch(bool on)
        {
            int k = on ? 1 : 0;
            if (Eye[k] != null) return Eye[k];
            var c = new PixelCanvas(18, 18);
            c.Disc(8.5f, 8.5f, 8.6f, Stone[1]); c.Disc(8.5f, 9.2f, 7.2f, Stone[2]); c.Disc(8.5f, 8.5f, 6.2f, Void[1]);
            for (int x = 5; x < 13; x++) c.Set(x, 0, Stone[4]);
            if (on)
            {
                c.Disc(8.5f, 8.5f, 4.6f, Spirit[0]); c.Disc(8.5f, 8.5f, 2.9f, Spirit[1]); c.Rect(8, 8, 2, 2, Spirit[2]);
            }
            else
            {
                c.Rect(3, 8, 12, 2, Ember[0]); c.Rect(5, 7, 8, 1, Ember[0]); c.Rect(5, 10, 8, 1, Ember[0]); c.Rect(7, 8, 4, 2, Ember[2]);
            }
            return Eye[k] = c.ToSprite();
        }
    }
}
