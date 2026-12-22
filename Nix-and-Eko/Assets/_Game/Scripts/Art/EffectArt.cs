using System.Collections.Generic;
using UnityEngine;
using static NixAndEko.Art.Glowroot;

namespace NixAndEko.Art
{
    /// <summary>Short-lived shapes: blade smears, the catch star and rings, light streaks, glows.</summary>
    public static class EffectArt
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        static Sprite Once(string key, System.Func<Sprite> make)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            return Cache[key] = make();
        }

        // ------------------------------------------------------------------ melee
        /// <summary>Strike smear, centred on Nix's body. Ironwood red and bone, never spirit light,
        /// so it can't be mistaken for Eko. <paramref name="step"/> 0 = active hit, 1 = thin trail.</summary>
        public static Sprite Smear(int hit, int step, float reach) => Once($"smear{hit}.{step}.{reach:0.00}", () =>
        {
            const int m = 64;
            float r = reach * PPU;
            var c = new PixelCanvas(m * 2, m * 2);
            if (hit == 1) { Lunge(c, m, m, r, step); return c.ToSprite(m, m); }
            float grow = hit == 2 ? 3 : 0;
            if (step == 0) Crescent(c, m + 4, m - 5, r * .56f - grow, r - 2 + grow, -118 - grow * 6, 12 + grow * 4, Sand[4], Blood[3], Blood[2]);
            else Crescent(c, m + 4, m - 5, r * .66f, r - 6 + grow, -60, 14 + grow * 4, Blood[4], Blood[3], Blood[2]);
            return c.ToSprite(m, m);
        });

        static void Crescent(PixelCanvas c, float cx, float cy, float r0, float r1, float a0, float a1,
                             Color32 rim, Color32 body, Color32 tail)
        {
            for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy * 1.2544f);
                float u = (Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - a0) / (a1 - a0);
                if (u < 0 || u > 1 || d > r1) continue;
                float inner = r1 - (r1 - r0) * Mathf.Pow(u, .8f) * Mathf.Sqrt(Mathf.Clamp01((1 - u) * 7));
                if (d >= inner) c.Set(x, y, d < inner + 1.6f ? tail : d > r1 - 2 ? rim : body);
            }
        }

        static void Lunge(PixelCanvas c, int cx, int cy, float r, int step)
        {
            int x0 = cx + (step == 0 ? 6 : 16), x1 = cx + (int)r + 3;
            for (int x = x0; x <= x1; x++)
            {
                float u = (x - x0) / (float)(x1 - x0), half = (step == 0 ? 4.2f : 1.6f) * Mathf.Pow(u, .7f) * Mathf.Clamp01((1 - u) * 5);
                for (int y = Mathf.RoundToInt(-half); y <= Mathf.RoundToInt(half); y++)
                    c.Set(x, cy - 5 + y, step == 1 ? Blood[3] : Mathf.Abs(y) < half * .4f ? Sand[4] : y < 0 ? Blood[4] : Blood[3]);
            }
        }

        // ------------------------------------------------------------------ the catch
        /// <summary>Frames 0-1: a white star. Frames 2-4: a ring breaking up as it widens.</summary>
        public static Sprite Catch(int frame) => Once("catch" + frame, () =>
        {
            const int m = 56;
            var c = new PixelCanvas(m * 2, m * 2);
            if (frame < 2)
            {
                int r = frame == 0 ? 16 : 9;
                c.Rect(m - r, m, r * 2 + 1, 1, Spirit[2]); c.Rect(m, m - r, 1, r * 2 + 1, Spirit[2]);
                c.Rect(m - 1, m - 1, 3, 3, Spirit[2]);
            }
            else
            {
                float w = 10 + frame * 10;
                for (int y = 0; y < m * 2; y++)
                for (int x = 0; x < m * 2; x++)
                {
                    float dx = x - m, dy = y - m;
                    int seg = Mathf.FloorToInt(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg / 6f);
                    if (Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - w) < .8f && ((seg % (frame + 1)) + frame + 1) % (frame + 1) == 0)
                        c.Set(x, y, Spirit[1]);
                }
            }
            var rng = new System.Random(8);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, z = (5 + frame * 12) * (.5f + .5f * (float)rng.NextDouble());
                c.Dot(m + z * Mathf.Cos(a), m + z * Mathf.Sin(a) * .8f, i % 3 != 0 ? Spirit[2] : Spirit[0]);
            }
            return c.ToSprite(m, m);
        });

        // ------------------------------------------------------------------ arrows
        /// <summary>Eko's shot: a white streak with a barbed tip, cooling along its tail.</summary>
        public static Sprite Streak() => Once("streak", () =>
        {
            const int w = 44, y = 4;
            var c = new PixelCanvas(w, 9);
            for (int x = 0; x < w; x++)
            {
                float u = (w - 1 - x) / (float)w;
                c.Set(x, y, u < .45f ? Spirit[2] : u < .75f ? Spirit[1] : Spirit[0]);
                if (u < .6f && x % 2 == 1) c.Set(x, y - 1, Spirit[0]);
                if (u < .35f) c.Set(x, y + 1, Spirit[1]);
            }
            for (int q = 1; q < 4; q++) { c.Set(w - 2 - q, y - q, Spirit[2]); c.Set(w - 2 - q, y + q, Spirit[2]); }
            return c.ToSprite(w - 10, y + .5f);
        });

        /// <summary>Nix's own arrow: pale wood, steel head, Eko's light in the fletching.</summary>
        public static Sprite Arrow() => Once("arrow", () =>
        {
            const int w = 18, y = 3;
            var c = new PixelCanvas(w, 7);
            c.Rect(1, y, w - 1, 1, Sand[4]);
            for (int s = -1; s <= 1; s += 2)
            {
                c.Rect(0, y + s, 3, 1, Spirit[0]); c.Set(0, y + 2 * s, Spirit[1]);
                c.Set(w - 3, y + s, Stone[4]); c.Set(w - 4, y + 2 * s, Stone[4]); c.Set(w - 4, y + s, Stone[4]);
            }
            c.Set(w - 1, y, Spirit[2]); c.Set(w - 2, y, Stone[4]);
            return c.ToSprite(w * .1f, y + .5f);
        });

        // ------------------------------------------------------------------ light
        /// <summary>A round light stepped into six flat bands. White; tint it with the renderer.</summary>
        public static Sprite Glow(int radius) => Once("glow" + radius, () =>
        {
            var c = new PixelCanvas(radius * 2, radius * 2);
            for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                float d = new Vector2(x + .5f - radius, y + .5f - radius).magnitude / radius;
                float v = Mathf.Clamp(Mathf.Floor(Mathf.Clamp01(1 - d) * 6 + (Bayer(x, y) - .5f) * .5f), 0, 6) / 6f;
                c.Set(x, y, new Color32(255, 255, 255, (byte)(255 * Mathf.Pow(v, 1.4f))));
            }
            return c.ToSprite();
        });
    }
}
