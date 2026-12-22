using UnityEngine;
using static NixAndEko.Art.Glowroot;

namespace NixAndEko.Art
{
    public enum BowHold { Ready, Strike, Draw }
    public enum ArrowHold { None, Nocked, Held }

    /// <summary>One authored pose. Joints are in layout units around the feet, facing right, y down;
    /// <see cref="NixRig"/> fits them to Nix's small proportions when drawing.</summary>
    public struct NixPose
    {
        public Vector2 hip, chest, head, frontFoot, backFoot, near, far, capeBack, capeFront;
        public BowHold bow;
        public float bowValue;      // Ready/Strike: stave angle in degrees. Draw: 0..1 pull.
        public ArrowHold arrow;
        public float arrowDeg;      // when Held
        public bool smile;
        public bool tucked;         // rolling ball instead of a jointed body
        public float tuckDeg;
    }

    /// <summary>
    /// Nix, redrawn from joints every frame: no sprite is ever rotated or scaled. A direct port of
    /// the style kit's <c>nix.py</c>, extended so the drawn bow can point anywhere and so she can
    /// tuck into a roll. The FAR hand always holds the bow; the NEAR hand draws, catches and holds.
    /// </summary>
    public static class NixRig
    {
        const int Size = 128, OX = 64, OY = 96;
        /// <summary>Exported cell: 96x72 with the feet at (48, 66).</summary>
        public const int CellW = 96, CellH = 72, FootX = 48, FootY = 66;
        /// <summary>Pixels from the feet up to the centre of the player's collider (0.9 units tall).</summary>
        public const int BodyCentre = 7;
        const float Tall = .62f, Wide = .74f;

        static readonly string[] Hood =
        {
            "....dd........", "...dmmd.......", "...dmmmdd.....", "..ddmmmmmd....", "..dmmmmmmmdr..",
            ".ddmmmmmmddrr.", ".dddmmmmddroR.", ".ddddddddroooR", "sddddddddro12R", "sdddddddsr122R",
            "s.dddddddr12R.", "..edddddddrr..", "..eerrrrrrre..",
        };

        /// <summary>Convert a finished canvas into a sprite centred on the player's body.</summary>
        public static Sprite ToSprite(PixelCanvas a) =>
            a.ToSprite(FootX, FootY - BodyCentre, OX - FootX, OY - FootY, CellW, CellH);

        public static void CopyTo(PixelCanvas a, Texture2D tex) => a.CopyTo(tex, OX - FootX, OY - FootY);

        /// <param name="lit">Trim lit: she is holding Eko's arrow in the air.</param>
        /// <param name="aimDeg">For <see cref="BowHold.Draw"/>: aim elevation, up positive, 0 = ahead.</param>
        public static PixelCanvas Draw(NixPose p, bool lit = false, float aimDeg = 0f, int frame = 0)
        {
            var a = new PixelCanvas(Size, Size);
            if (p.tucked) { DrawTucked(a, p.tuckDeg, lit); return a; }

            Vector2 o = new Vector2(OX, OY);
            Vector2 Fit(Vector2 v) => new Vector2(v.x * Wide, v.y * Tall) + o;
            Vector2 hip = Fit(p.hip), ch = Fit(p.chest), ff = Fit(p.frontFoot), fb = Fit(p.backFoot);
            Vector2 nr = Fit(p.near), fr = Fit(p.far), b = Fit(p.capeBack), q = Fit(p.capeFront);
            Vector2 hd = ch + new Vector2((p.head.x - p.chest.x) * .8f, (p.head.y - p.chest.y) * .72f);

            // Drawn bow: both hands sit on the aim line through the shoulder.
            float rad = -aimDeg * Mathf.Deg2Rad;
            Vector2 aim = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            if (p.bow == BowHold.Draw)
            {
                Vector2 s = ch + new Vector2(Mathf.Abs(aim.y) * 3f, 0f);
                fr = s + aim * 9f;
                nr = s + aim * (p.arrow == ArrowHold.Nocked ? Mathf.Lerp(4.4f, -5.2f, p.bowValue) : -7f);
            }

            Vector2 tipA = default, tipB = default;
            switch (p.bow)
            {
                case BowHold.Draw:
                    Bow(a, fr, -aimDeg - 90f, -10, 13, 3.5f + p.bowValue * 3f, p.bowValue <= .05f, out tipA, out tipB); break;
                case BowHold.Strike: Bow(a, fr, p.bowValue, -5, 18, 4.5f, true, out _, out _); break;
                default: Bow(a, fr, p.bowValue, -8, 13, 3.6f, true, out _, out _); break;
            }

            Arm(a, ch + new Vector2(1, 2), fr, false);
            Leg(a, hip + new Vector2(-1, 0), fb, false);
            Leg(a, hip + new Vector2(1, 0), ff, true);

            a.Poly(Void[3], ch + new Vector2(-2, 0), ch + new Vector2(3, 0), hip + new Vector2(2, 1), hip + new Vector2(-2, 1));
            a.Line(hip + new Vector2(-1, 0), hip + new Vector2(2, 0), Soil[3]);
            a.Dot(hip.x + 2, hip.y, Sand[3]);

            Vector2 mid = new Vector2((b.x + q.x) / 2, Mathf.Max(b.y, q.y) + 1);
            a.Poly(Tide[0], ch + new Vector2(-3, -1), ch + new Vector2(3, -1),
                   new Vector2((ch.x + 2 + q.x) / 2 + 1, (q.y + ch.y) / 2), q, mid, b);
            a.Line(ch + new Vector2(-1, 1), new Vector2((b.x + mid.x) / 2 + 1, (b.y + mid.y) / 2 - 1), Tide[1]);
            a.Line(ch + new Vector2(2, 1), new Vector2((q.x + mid.x) / 2, (q.y + mid.y) / 2 - 2), Void[2]);
            a.Line(ch + new Vector2(-3, 0), b, Void[2]);
            a.Line(b, mid, Tide[1]);
            a.Line(mid, q, Tide[1]);

            DrawHood(a, Mathf.RoundToInt(hd.x) - 7, Mathf.RoundToInt(hd.y) - 7, lit, p.smile, frame);

            if (p.bow == BowHold.Draw && p.bowValue > .05f)
            {
                a.Line(tipA, nr, Sand[4]);
                a.Line(tipB, nr, Sand[4]);
            }
            if (p.bow == BowHold.Draw && p.arrow == ArrowHold.Nocked)
                Arrow(a, nr, fr + aim * 9f, aim, lit);

            Arm(a, ch + new Vector2(2, 2), nr, true);
            if (p.arrow == ArrowHold.Held)
            {
                float t = p.arrowDeg * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                Arrow(a, nr - d * 7f, nr + d * 9f, d, true);
                for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) a.Dot(nr.x + i, nr.y + j, Skin[2]);
            }
            return a;
        }

        static void DrawHood(PixelCanvas a, int x, int y, bool lit, bool smile, int frame)
        {
            Color32 dim = lit ? Spirit[0] : Tide[1], edge = lit ? Spirit[1] : Tide[2];
            for (int j = 0; j < Hood.Length; j++)
            for (int i = 0; i < 14; i++)
            {
                char c = Hood[j][i];
                if (c == '.') continue;
                Color32 k = c switch
                {
                    'd' => Tide[0], 'm' => Tide[1], 's' => Void[2], 'r' => edge, 'R' => lit ? edge : dim,
                    'e' => dim, 'o' => Void[0], '1' => Skin[0], '2' => Skin[1], _ => Skin[2],
                };
                if (lit && c == 'r' && (i * 3 + j * 5 + frame) % 11 == 0) k = Spirit[2];
                a.Set(x + i, y + j, k);
            }
            if (!smile) return;
            a.Set(x + 10, y + 10, Soil[1]); a.Set(x + 11, y + 10, Soil[1]); a.Set(x + 12, y + 9, Soil[1]);
        }

        static Vector2 Joint(Vector2 p, Vector2 q, float len, float side)
        {
            Vector2 d = q - p;
            float m = Mathf.Max(.01f, d.magnitude), h = Mathf.Sqrt(Mathf.Max(0, len * len - m * m / 4));
            return new Vector2((p.x + q.x) / 2 - d.y / m * h * side, (p.y + q.y) / 2 + d.x / m * h * side);
        }

        static void Leg(PixelCanvas a, Vector2 h, Vector2 f, bool front)
        {
            Color32 c = front ? Sand[1] : Sand[0], wrap = front ? Sand[2] : Sand[1];
            Vector2 ankle = new Vector2(f.x, f.y - 2), k = Joint(h, ankle, 3.7f, -1);
            a.Line(h, k, c, 2);
            a.Line(k, ankle, c, 2);
            int n = Mathf.Max(3, (int)(ankle - k).magnitude);
            for (int i = 0; i < n; i += 2)
            {
                Vector2 v = Vector2.Lerp(k, ankle, i / (float)n);
                a.Dot(v.x - .5f, v.y, wrap); a.Dot(v.x + .5f, v.y, wrap);
            }
            a.Line(new Vector2(f.x - .5f, f.y - 2), new Vector2(f.x + .5f, f.y - 2), front ? Soil[3] : Soil[2]);
            a.Line(new Vector2(f.x - .5f, f.y - 1), new Vector2(f.x + 1.6f, f.y - 1), front ? Soil[2] : Soil[1]);
        }

        static void Arm(PixelCanvas a, Vector2 s, Vector2 h, bool near)
        {
            Vector2 k = Joint(s, h, 4.5f, h.y > s.y - 4 ? -1 : 1);
            Color32 c = near ? Tide[1] : Void[2];
            a.Line(s, k, c, 2);
            a.Line(k, h, c, 2);
            if (near) a.Line(new Vector2(s.x, s.y - 1), new Vector2(k.x, k.y - 1), Tide[1]);
            a.Dot(h.x, h.y, near ? Skin[2] : Skin[1]);
            a.Dot(h.x + 1, h.y, near ? Skin[2] : Skin[1]);
            a.Dot(h.x, h.y + 1, near ? Skin[1] : Skin[0]);
        }

        /// <summary>Ironwood recurve at any angle, redrawn; the string runs tip to tip unless pulled.</summary>
        static void Bow(PixelCanvas a, Vector2 g, float deg, float lo, float hi, float belly, bool strung,
                        out Vector2 tipLo, out Vector2 tipHi)
        {
            float t = deg * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(t), Mathf.Sin(t)), n = new Vector2(-d.y, d.x);
            float mid = (lo + hi) / 2, hw = (hi - lo) / 2;
            float Curve(float q) => belly * (1 - Mathf.Pow(Mathf.Abs((q - mid) / hw), 2.2f))
                                  - belly * (1 - Mathf.Pow(Mathf.Abs(mid / hw), 2.2f));
            Vector2 At(float q, float off = 0) => g + d * q + n * (Curve(q) + off);

            tipLo = At(lo); tipHi = At(hi);
            if (strung) a.Line(tipLo, tipHi, Sand[2]);
            for (float q = lo; q <= hi; q += .35f)
            {
                float r = Mathf.Abs(q - mid) / hw;
                Vector2 v = At(q, -1), w = At(q);
                if (r < .8f) a.Dot(v.x, v.y, Blood[2]);
                a.Dot(w.x, w.y, r > .9f ? Blood[4] : Mathf.Abs(q) < 2.2f ? Sand[1] : Blood[3]);
            }
            Vector2 e = At(lo - .8f, .6f), f = At(hi + .8f, .6f);
            a.Dot(e.x, e.y, Blood[4]); a.Dot(f.x, f.y, Blood[4]);
        }

        static void Arrow(PixelCanvas a, Vector2 nock, Vector2 tip, Vector2 d, bool ekos)
        {
            // Eko's arrow is pure light. Her own is pale wood with a spark of Eko in the fletching.
            Color32 shaft = ekos ? Spirit[2] : Sand[4], head = ekos ? Spirit[1] : Stone[4], fletch = Spirit[0];
            a.Line(nock, tip, shaft);
            Vector2 n = new Vector2(d.y, -d.x);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int j = 0; j < 3; j++) { Vector2 v = nock + n * s - d * (j - 2); a.Dot(v.x, v.y, fletch); }
                Vector2 h1 = tip - d * 2 + n * s, h2 = tip - d * 3 + n * (2 * s);
                a.Dot(h1.x, h1.y, head); a.Dot(h2.x, h2.y, head);
            }
        }

        /// <summary>Rolled up in her cloak: hood tip, trim and bow orbit a round body.</summary>
        static void DrawTucked(PixelCanvas a, float deg, bool lit)
        {
            Vector2 c = new Vector2(OX, OY - 8);
            Vector2 Dir(float off) { float t = (deg + off) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(t), Mathf.Sin(t)); }

            for (float s = -62; s <= 62; s += 4)            // bow hugged round her back
            {
                Vector2 v = c + Dir(180 + s) * 9f;
                a.Dot(v.x, v.y, Mathf.Abs(s) > 52 ? Blood[4] : Blood[3]);
            }
            a.Poly(Tide[0], c + Dir(-122) * 6.5f, c + Dir(-92) * 11.5f, c + Dir(-62) * 6.5f);   // hood tip
            a.Disc(c.x, c.y, 7.2f, Tide[0]);
            for (float s = -110; s <= -20; s += 6)                                                // folds
            {
                Vector2 v = c + Dir(s) * 5f, w = c + Dir(s + 150) * 5.5f;
                a.Dot(v.x, v.y, Tide[1]); a.Dot(v.x, v.y + 1, Tide[1]); a.Dot(w.x, w.y, Void[2]);
            }
            for (float s = -8; s <= 48; s += 7)
            {
                Vector2 v = c + Dir(s) * 5.4f;
                a.Dot(v.x, v.y, lit ? Spirit[1] : Tide[2]);
            }
            for (float s = 8; s <= 34; s += 13) { Vector2 v = c + Dir(s) * 4.2f; a.Dot(v.x, v.y, s < 20 ? Skin[1] : Skin[0]); }
            Vector2 b1 = c + Dir(82) * 6.3f, b2 = c + Dir(100) * 6.3f;
            a.Line(b1, b2, Soil[3], 2);
        }

        // ------------------------------------------------------------------ Eko's copy
        static readonly Color32[] Light = { Tide[0], Tide[2], Tide[3], Spirit[0], Spirit[1], Spirit[2] };

        /// <summary>Nix's exact pose in gathered light, legs trailing off because Eko is severed.</summary>
        public static PixelCanvas Phantom(PixelCanvas src)
        {
            var o = new PixelCanvas(Size, Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color32 c = src.Px[y * Size + x];
                if (c.a == 0) continue;
                long h = ((x * 73856093L) ^ (y * 19349663L)) % 97;
                if (h / 97f < Mathf.Clamp01((y - (OY - 8)) / 8f) * .88f) continue;
                float lum = c.r * .3f + c.g * .59f + c.b * .11f;
                o.Px[y * Size + x] = Light[lum >= 185 ? 5 : lum >= 110 ? 4 : lum >= 75 ? 3 : lum >= 42 ? 2 : lum >= 14 ? 1 : 0];
            }
            Core(o, OX, OY - 11);
            return o;
        }

        static void Core(PixelCanvas o, int x, int y)
        {
            o.Rect(x, y, 2, 2, Spirit[2]); o.Set(x, y - 1, Spirit[2]); o.Set(x - 1, y, Spirit[2]);
        }

        /// <summary>Every pixel of the copy flies out of Eko's core into place as t runs 0..1.</summary>
        public static PixelCanvas Gather(PixelCanvas phantom, float t, float phase)
        {
            var o = new PixelCanvas(Size, Size);
            var rng = new System.Random(3);
            float cx = OX, cy = OY - 11;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color32 c = phantom.Px[y * Size + x];
                if (c.a == 0) continue;
                float u = (float)rng.NextDouble(), s = (float)rng.NextDouble() * Mathf.PI * 2;
                float q = Mathf.Clamp01(t * 1.5f - u * .5f);
                q = q * q * (3 - 2 * q);
                float sw = Mathf.Sin(q * Mathf.PI) * 9f;
                o.Dot(cx + (x - cx) * q + Mathf.Cos(s) * sw, cy + (y - cy) * q + Mathf.Sin(s) * sw, c);
            }
            EkoArt.Draw(o, cx, cy, phase, .8f, .4f, Mathf.Max(.25f, 1 - t));
            return o;
        }
    }

    /// <summary>Eko: a bright point with light pooling around it. Blobs merge, stretch and drift back.</summary>
    public static class EkoArt
    {
        const int Frames = 24, Cell = 40;
        static Sprite[] _loop;

        static readonly float[] Turn = { 1, 1, 2, 1, 2, 1 };
        static readonly float[] Reach = { 2.8f, 4.2f, 5.8f, 7.6f, 9.4f, 10.8f };
        static readonly float[] Mass = { 2.2f, 1.95f, 1.7f, 1.45f, 1.25f, 1.05f };

        public static void Draw(PixelCanvas a, float cx, float cy, float phase, float scale, float pull = 0f, float r = 1f)
        {
            for (int y = 0; y < a.H; y++)
            for (int x = 0; x < a.W; x++)
            {
                float X = (x - cx) / scale, Y = (y - cy) / scale;
                if (X * X + Y * Y > 700) continue;
                float v = 2.7f * r * 2.7f * r / (X * X + Y * 1.08f * Y * 1.08f + .5f);
                for (int i = 0; i < 6; i++)
                {
                    float q = phase * Turn[i] * (i % 2 == 0 ? 1 : -1) + i * 2.4f, R = Reach[i] * (1 + pull), s = Mass[i] * r;
                    float dx = X - Mathf.Cos(q) * R, dy = Y - Mathf.Sin(q) * R * .86f - (i == 5 ? 1 : 0);
                    v += s * s / (dx * dx + dy * dy + .35f);
                }
                if (v > 2.6f) a.Set(x, y, Spirit[1]);
                else if (v > 1.25f) a.Set(x, y, Spirit[0]);
                else if (v > .92f) a.Set(x, y, Tide[3]);
            }
            int ix = Mathf.RoundToInt(cx), iy = Mathf.RoundToInt(cy);
            a.Rect(ix - 1, iy, 3, 1, Spirit[2]); a.Rect(ix, iy - 1, 1, 3, Spirit[2]);
        }

        /// <summary>Eko's looping resting form at the given time (seconds).</summary>
        public static Sprite At(float time)
        {
            if (_loop == null || _loop[0] == null)
            {
                _loop = new Sprite[Frames];
                for (int i = 0; i < Frames; i++)
                {
                    var c = new PixelCanvas(Cell, Cell);
                    Draw(c, Cell / 2, Cell / 2, i * Mathf.PI * 2 / Frames, .62f, -.1f);
                    _loop[i] = c.ToSprite(Cell / 2, Cell / 2);
                }
            }
            return _loop[(int)(time * 12f) % Frames];
        }
    }
}
