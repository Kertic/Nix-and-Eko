using System.Collections.Generic;
using UnityEngine;
using NixAndEko.Util;

namespace NixAndEko.Environment
{
    /// <summary>
    /// Faerie-forest backdrop, generated in code. Spawns:
    ///
    /// <list type="bullet">
    /// <item>A vertical sky gradient that always fills the camera view (deep indigo → warmer
    /// violet) with pinprick stars scattered through.</item>
    /// <item>Several depth-sorted layers of procedurally generated trees. Each layer holds a small
    /// pool of unique trunks — twisting, branching stalks with variable colour, thickness and
    /// crown shape — instanced across a horizontal band. Layers scroll at different fractions of
    /// the camera speed, and trees that fall off one side of the band wrap to the other so the
    /// forest never runs out.</item>
    /// <item>A field of drifting bioluminescent motes (fireflies) that float and blink in the mid
    /// distance so the world has visible life beyond the platforms and enemies.</item>
    /// </list>
    ///
    /// Trees pull from the game palette (deep plum bark, indigo shadows, mint / violet foliage)
    /// and get scattered cyan and magenta pinprick highlights inside their crowns — the same
    /// glow language the level tiles use, so the backdrop reads as part of the world.
    /// </summary>
    public class Scenery : MonoBehaviour
    {
        public Camera cam;
        public Transform followTarget;   // usually the camera or the player

        [Header("Sky")]
        [Tooltip("Colour at the top of the sky (near-black midnight).")]
        public Color skyTop = new Color(0.02f, 0.03f, 0.12f);
        [Tooltip("Colour at the horizon (rich indigo with a hint of violet).")]
        public Color skyBottom = new Color(0.10f, 0.09f, 0.28f);
        [Tooltip("Colour of the pinprick stars scattered through the gradient.")]
        public Color starColor = new Color(0.85f, 0.92f, 1f, 0.9f);
        [Tooltip("Stars per 128×128 tile, roughly.")]
        [Range(0, 200)] public int starDensity = 55;

        [Header("Parallax trees")]
        [Tooltip("Half-width of the horizontal band around the camera trees live within. Trees " +
                 "wrap to the opposite side once they drift past this from the camera, so the " +
                 "forest keeps up with any level width.")]
        public float wrapHalfWidth = 90f;
        [Tooltip("Cyan glow tucked into tree crowns as pinprick highlights.")]
        public Color highlightCyan = Palette.Blue;
        [Tooltip("Magenta glow tucked into tree crowns as pinprick highlights.")]
        public Color highlightMagenta = Palette.Red;

        [System.Serializable]
        public struct TreeLayer
        {
            public string name;
            [Tooltip("0 = layer stays put in the world (fastest apparent scroll), " +
                     "1 = layer sticks to the camera (no apparent scroll = infinite distance).")]
            [Range(0f, 1f)] public float parallax;
            [Tooltip("Trunk-height range in world units.")]
            public Vector2 heightRange;
            [Tooltip("How many unique trees to bake for this layer.")]
            public int poolSize;
            [Tooltip("How many tree instances to sprinkle across the band.")]
            public int instances;
            [Tooltip("Depth mixing: 0 pulls colours all the way toward the sky (distance haze), " +
                     "1 keeps the full palette. Also drives how many cyan/magenta glow highlights " +
                     "get sprinkled in (nearer layers are brighter).")]
            [Range(0f, 1f)] public float depthMix;
            [Tooltip("World Y the base of trees in this layer sits at.")]
            public float baseY;
            [Tooltip("Sprite sorting order. Lower = drawn further back.")]
            public int sortingOrder;
            [Tooltip("Sprite Z, purely for gizmo/scene clarity.")]
            public float z;
        }

        public TreeLayer[] treeLayers = new[]
        {
            new TreeLayer { name = "Trees_Far",     parallax = 0.85f, heightRange = new Vector2( 4f,  7f),
                            poolSize = 6, instances = 22, depthMix = 0.15f, baseY = -2f, sortingOrder = -90, z = 18f },
            new TreeLayer { name = "Trees_MidFar",  parallax = 0.65f, heightRange = new Vector2( 6f, 10f),
                            poolSize = 6, instances = 16, depthMix = 0.35f, baseY = -3f, sortingOrder = -80, z = 15f },
            new TreeLayer { name = "Trees_MidNear", parallax = 0.40f, heightRange = new Vector2( 8f, 14f),
                            poolSize = 6, instances = 12, depthMix = 0.60f, baseY = -5f, sortingOrder = -70, z = 10f },
            new TreeLayer { name = "Trees_Near",    parallax = 0.18f, heightRange = new Vector2(10f, 18f),
                            poolSize = 6, instances =  8, depthMix = 0.85f, baseY = -7f, sortingOrder = -50, z =  6f },
        };

        [Header("Fireflies")]
        [Tooltip("Number of drifting motes spawned in the play area.")]
        public int fireflyCount = 40;
        [Tooltip("Half-width of the box around the camera the motes drift within, world units.")]
        public float fireflyHalfWidth = 28f;
        [Tooltip("Half-height of the box around the camera the motes drift within, world units.")]
        public float fireflyHalfHeight = 15f;

        SpriteRenderer _sky;
        Vector3 _startFollow;

        /// <summary>Runtime bookkeeping for a spawned parallax layer.</summary>
        class LiveLayer
        {
            public Transform root;
            public float parallax;
            public float yOffset;
            public Transform[] trees;
            public float[] homeX;   // x offset within the layer, wraps around wrapHalfWidth*2
        }

        readonly List<LiveLayer> _layers = new List<LiveLayer>();

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (followTarget == null && cam != null) followTarget = cam.transform;
        }

        void Start()
        {
            if (cam == null || followTarget == null) { enabled = false; return; }
            _startFollow = followTarget.position;

            BuildSky();
            for (int i = 0; i < treeLayers.Length; i++)
                _layers.Add(BuildTreeLayer(treeLayers[i], seed: 8000 + i * 31));
            BuildFireflies();
        }

        void LateUpdate()
        {
            if (cam == null) return;

            // Sky glues to the camera so it always fills the frame regardless of pan.
            if (_sky != null)
            {
                Vector3 p = cam.transform.position;
                _sky.transform.position = new Vector3(p.x, p.y, 20f);
            }

            if (followTarget == null) return;

            Vector3 delta = followTarget.position - _startFollow;
            float camX = followTarget.position.x;
            float period = wrapHalfWidth * 2f;
            if (period < 1f) period = 1f;

            for (int li = 0; li < _layers.Count; li++)
            {
                var layer = _layers[li];

                // Layer origin drifts with the camera at a fraction of the world speed. Y parallax
                // is deliberately weaker than X — vertical camera moves shouldn't lift the horizon.
                Vector3 layerPos = new Vector3(
                    delta.x * layer.parallax,
                    delta.y * layer.parallax * 0.4f + layer.yOffset,
                    layer.root.position.z);
                layer.root.position = layerPos;

                // Wrap each tree by whole periods so any that drifts off one side of the visible
                // band pops back on the opposite side, out of sight.
                for (int t = 0; t < layer.trees.Length; t++)
                {
                    float worldX = layer.homeX[t] + layerPos.x;
                    while (worldX < camX - wrapHalfWidth) { layer.homeX[t] += period; worldX += period; }
                    while (worldX > camX + wrapHalfWidth) { layer.homeX[t] -= period; worldX -= period; }
                    var lp = layer.trees[t].localPosition;
                    if (lp.x != layer.homeX[t])
                    {
                        lp.x = layer.homeX[t];
                        layer.trees[t].localPosition = lp;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ sky
        void BuildSky()
        {
            var go = new GameObject("Scenery_Sky");
            go.transform.SetParent(transform, false);
            _sky = go.AddComponent<SpriteRenderer>();
            _sky.sortingOrder = -100;
            _sky.sprite = BuildSkyGradientSprite(256, 256);
            _sky.drawMode = SpriteDrawMode.Sliced;
            _sky.size = new Vector2(160f, 90f);
        }

        Sprite BuildSkyGradientSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                Color c = Color.Lerp(skyBottom, skyTop, t);
                for (int x = 0; x < w; x++) pixels[y * w + x] = c;
            }

            var rng = new System.Random(1337);
            int stars = Mathf.RoundToInt(starDensity * (w * h) / (128f * 128f));
            for (int i = 0; i < stars; i++)
            {
                int sx = rng.Next(w);
                int sy = rng.Next(h / 2, h);
                float bright = (float)(0.4 + rng.NextDouble() * 0.6);
                Color s = starColor; s.a = bright;
                Color under = pixels[sy * w + sx];
                pixels[sy * w + sx] = Color.Lerp(under, s, s.a);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f,
                                 0, SpriteMeshType.FullRect);
        }

        // ------------------------------------------------------------------ tree layer
        LiveLayer BuildTreeLayer(TreeLayer cfg, int seed)
        {
            var root = new GameObject(string.IsNullOrEmpty(cfg.name) ? "Trees" : cfg.name).transform;
            root.SetParent(transform, false);
            root.position = new Vector3(0f, cfg.baseY, cfg.z);

            var rng = new System.Random(seed);
            int poolSize = Mathf.Max(1, cfg.poolSize);
            var pool = new Sprite[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                float h = Mathf.Lerp(cfg.heightRange.x, cfg.heightRange.y, (float)rng.NextDouble());
                pool[i] = TreeGenerator.Build(new System.Random(rng.Next()), h, cfg.depthMix,
                                              skyBottom, highlightCyan, highlightMagenta);
            }

            int instances = Mathf.Max(1, cfg.instances);
            var trees = new Transform[instances];
            var homeX = new float[instances];
            float period = wrapHalfWidth * 2f;
            for (int i = 0; i < instances; i++)
            {
                var sprite = pool[rng.Next(poolSize)];
                var go = new GameObject($"{root.name}_{i}");
                go.transform.SetParent(root, false);

                // Even spread across the band with a jitter, so we never see a rigid comb of trees.
                float slot = (i + 0.5f) / instances;
                float jitter = (float)(rng.NextDouble() - 0.5) * (period / instances) * 0.8f;
                float x = -wrapHalfWidth + slot * period + jitter;
                // Tiny y wobble so bases don't line up on a perfect ruler.
                float yWob = (float)(rng.NextDouble() - 0.5) * 0.6f;
                go.transform.localPosition = new Vector3(x, yWob, 0f);

                float scale = Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
                bool flip = rng.NextDouble() < 0.5;
                go.transform.localScale = new Vector3(flip ? -scale : scale, scale, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = cfg.sortingOrder;

                trees[i] = go.transform;
                homeX[i] = x;
            }

            return new LiveLayer
            {
                root = root,
                parallax = cfg.parallax,
                yOffset = cfg.baseY,
                trees = trees,
                homeX = homeX,
            };
        }

        // ------------------------------------------------------------------ fireflies
        void BuildFireflies()
        {
            var root = new GameObject("Fireflies").transform;
            root.SetParent(transform, false);

            for (int i = 0; i < fireflyCount; i++)
            {
                var go = new GameObject("Firefly");
                go.transform.SetParent(root, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.SolidRect(Color.white, 3, 3, Color.white);
                sr.sortingOrder = -40;
                sr.color = Color.Lerp(highlightCyan, new Color(0.7f, 0.5f, 1f, 1f), Random.value * 0.5f);

                var f = go.AddComponent<Firefly>();
                f.target = followTarget;
                f.halfWidth = fireflyHalfWidth;
                f.halfHeight = fireflyHalfHeight;
                f.Randomize();
            }
        }
    }

    // ------------------------------------------------------------------------
    /// <summary>
    /// Procedural tree sprite generator. Walks a trunk upward in short segments with a small
    /// random angular drift each step (that's the "twists and turns"), spawns recursive branches
    /// at random along the way, and paints a foliage clump at each branch tip. Colours are drawn
    /// from the game palette — deep plum / indigo bark and mint / violet crowns — and then
    /// blended toward the sky by <c>depthMix</c> to fake atmospheric perspective for far layers.
    /// Each finished tree gets a scatter of cyan and magenta pinprick highlights in its crown so
    /// they read as part of the game's bioluminescent glow language.
    /// </summary>
    public static class TreeGenerator
    {
        const int PPU = 10;

        // Deep, moody bark tones drawn from and around Palette.Brown / DarkBlue.
        static readonly Color[] BarkPalette =
        {
            Palette.Brown,
            Palette.DarkBlue,
            new Color(0.16f, 0.10f, 0.30f),
            new Color(0.22f, 0.11f, 0.28f),
            new Color(0.10f, 0.13f, 0.28f),
            new Color(0.28f, 0.16f, 0.38f),
        };

        // Crown tones — the mint / violet / dusk-blue mix Ardenweald leans on.
        static readonly Color[] FoliagePalette =
        {
            Palette.Green,
            Palette.Lavender,
            new Color(0.31f, 0.68f, 0.72f),      // muted teal
            new Color(0.42f, 0.30f, 0.62f),      // dusky violet
            new Color(0.24f, 0.42f, 0.60f),      // twilight blue
            new Color(0.55f, 0.42f, 0.72f),      // pale lilac
        };

        /// <summary>
        /// Bake a single tree sprite.
        /// </summary>
        /// <param name="rng">Deterministic seed so trees are stable across runs.</param>
        /// <param name="heightWorld">Trunk height in world units.</param>
        /// <param name="depthMix">0 = fully hazed toward <paramref name="haze"/> (far layer),
        /// 1 = full palette saturation (near layer). Also drives highlight density.</param>
        /// <param name="haze">Sky-tone colour palette entries fade toward for distant trees.</param>
        /// <param name="cyan">Cyan glow used for pinprick highlights.</param>
        /// <param name="magenta">Magenta glow used for pinprick highlights.</param>
        public static Sprite Build(System.Random rng, float heightWorld, float depthMix,
                                   Color haze, Color cyan, Color magenta)
        {
            // Canvas sized generously so twisting trunks and side branches never clip the edge.
            int H = Mathf.Max(32, Mathf.RoundToInt(heightWorld * PPU) + 24);
            int W = Mathf.Max(48, Mathf.RoundToInt(heightWorld * PPU * 1.5f));
            var px = new Color[W * H];
            // (already transparent — default Color is (0,0,0,0))

            // Pick palette entries and haze them toward the sky by (1 - depthMix).
            float hazeAmount = Mathf.Clamp01(1f - depthMix) * 0.75f;
            Color bark = HazedPick(BarkPalette, rng, haze, hazeAmount);
            Color leaf = HazedPick(FoliagePalette, rng, haze, hazeAmount * 0.85f);
            // Slightly darker bark shadow used as the underside of the trunk for subtle depth.
            Color barkShadow = Color.Lerp(bark, haze, 0.35f); barkShadow.a = 1f;

            // Start at the base, dead centre, aimed straight up.
            Vector2 basePos = new Vector2(W * 0.5f, 4f);
            Vector2 up = new Vector2(0f, 1f);

            float trunkThickness = Mathf.Max(2f, heightWorld * PPU * 0.06f);
            float trunkLenPx = heightWorld * PPU;

            DrawBranch(px, W, H, basePos, up, trunkLenPx, trunkThickness, depth: 3,
                       isTrunk: true, bark, barkShadow, leaf, cyan, magenta, depthMix, rng);

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), PPU,
                                 0, SpriteMeshType.FullRect);
        }

        static Color HazedPick(Color[] palette, System.Random rng, Color haze, float t)
        {
            Color pick = palette[rng.Next(palette.Length)];
            Color c = Color.Lerp(pick, haze, t);
            c.a = 1f;
            return c;
        }

        /// <summary>
        /// Recursive branch walk. Emits a tapering stroke of coloured discs, occasionally spawns a
        /// child branch, and paints a foliage clump at the tip when we're done recursing.
        /// </summary>
        static void DrawBranch(Color[] px, int W, int H, Vector2 pos, Vector2 dir,
                               float length, float thickness, int depth, bool isTrunk,
                               Color bark, Color barkShadow, Color leaf,
                               Color hi1, Color hi2, float depthMix, System.Random rng)
        {
            // Fine enough for smooth curves without overdrawing forever.
            int steps = Mathf.Max(6, Mathf.RoundToInt(length * 0.6f));
            float segLen = length / steps;

            // Twist strength: trunks are subtler than smaller branches (adult trees don't loop),
            // small branches feel more organic when they curl aggressively.
            float twistMag = isTrunk ? 0.10f : 0.22f;
            // A tiny bias per-tree so a trunk favours a curl direction rather than random walk
            // averaging to a stick.
            float twistBias = ((float)rng.NextDouble() - 0.5f) * 0.06f;

            Vector2 p = pos;
            Vector2 d = dir.normalized;

            // Number of side branches sprouted along this run (only when depth allows).
            int branchesLeft = depth > 0 ? (isTrunk ? 3 + rng.Next(3) : 1 + rng.Next(2)) : 0;
            // Schedule branches to fire in the upper 60% of the run.
            float nextBranchAt = 0.35f + (float)rng.NextDouble() * 0.15f;

            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;

                // Taper thickness from base to tip.
                float thick = Mathf.Lerp(thickness, Mathf.Max(1f, thickness * 0.35f), t);
                int r = Mathf.Max(1, Mathf.RoundToInt(thick));

                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);
                DrawDisc(px, W, H, cx, cy, r, bark);
                // Shadow shim on the leading edge to give a hint of volume (only on thicker parts).
                if (r >= 3)
                {
                    Vector2 nrm = new Vector2(-d.y, d.x) * (r * 0.45f);
                    DrawDisc(px, W, H, Mathf.RoundToInt(p.x + nrm.x), Mathf.RoundToInt(p.y + nrm.y),
                             Mathf.Max(1, r - 2), barkShadow);
                }

                // Advance with a per-step twist and a mild pull back toward vertical so trees don't
                // topple sideways over their length.
                float twist = twistBias + ((float)rng.NextDouble() - 0.5f) * twistMag;
                d = Rotate(d, twist);
                if (isTrunk)
                {
                    d = (d + new Vector2(0f, isTrunk ? 0.08f : 0.03f)).normalized;
                }
                p += d * segLen;

                // Spawn a branch?
                if (branchesLeft > 0 && t >= nextBranchAt)
                {
                    branchesLeft--;
                    nextBranchAt += (1f - nextBranchAt) * (0.3f + (float)rng.NextDouble() * 0.35f);

                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    // Fan out further from vertical near the base, tighter near the top.
                    float baseAngle = Mathf.Lerp(1.1f, 0.45f, t) * side;
                    float wobble = ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    Vector2 bd = Rotate(d, baseAngle + wobble);
                    float bLen = length * Mathf.Lerp(0.55f, 0.25f, t) * (0.8f + (float)rng.NextDouble() * 0.4f);
                    float bTh = Mathf.Max(1f, thick * 0.6f);
                    DrawBranch(px, W, H, p, bd, bLen, bTh, depth - 1, isTrunk: false,
                               bark, barkShadow, leaf, hi1, hi2, depthMix, rng);
                }
            }

            // Foliage: paint at the tip of every terminal branch. Trunks get one at the very top
            // as a crown, small branches get a smaller clump at their end.
            if (depth <= 0 || !isTrunk)
            {
                float clumpRadius = Mathf.Max(3f, thickness * 2.4f + length * 0.18f);
                if (isTrunk) clumpRadius *= 1.5f;
                DrawFoliage(px, W, H, p, clumpRadius, leaf, hi1, hi2, depthMix, rng);
            }
            if (isTrunk)
            {
                // Bigger crown right at the peak so the trunk has a signature silhouette.
                DrawFoliage(px, W, H, p, thickness * 3.2f + length * 0.22f,
                            leaf, hi1, hi2, depthMix, rng);
            }
        }

        static void DrawFoliage(Color[] px, int W, int H, Vector2 center, float radius,
                                Color leaf, Color hi1, Color hi2, float depthMix, System.Random rng)
        {
            if (radius < 2f) radius = 2f;
            int clumps = 4 + rng.Next(6);
            for (int i = 0; i < clumps; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = (float)rng.NextDouble() * radius * 0.75f;
                int cx = Mathf.RoundToInt(center.x + Mathf.Cos(ang) * dist);
                int cy = Mathf.RoundToInt(center.y + Mathf.Sin(ang) * dist);
                int rr = Mathf.Max(2, Mathf.RoundToInt(radius * (0.35f + (float)rng.NextDouble() * 0.55f)));
                DrawDisc(px, W, H, cx, cy, rr, leaf);
            }

            // Cyan / magenta pinpricks — more of them the closer the layer.
            int highlights = Mathf.RoundToInt(clumps * (0.4f + depthMix * 1.4f));
            for (int i = 0; i < highlights; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = (float)rng.NextDouble() * radius * 0.9f;
                int cx = Mathf.RoundToInt(center.x + Mathf.Cos(ang) * dist);
                int cy = Mathf.RoundToInt(center.y + Mathf.Sin(ang) * dist);
                if (cx < 0 || cx >= W || cy < 0 || cy >= H) continue;
                // Only place highlights where foliage already lives — a glow in empty air looks wrong.
                if (px[cy * W + cx].a < 0.1f) continue;

                Color hc = rng.NextDouble() < 0.5 ? hi1 : hi2;
                px[cy * W + cx] = hc;
                // 1-px soft halo blended over existing pixels only.
                for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (ox == 0 && oy == 0) continue;
                    int nx = cx + ox, ny = cy + oy;
                    if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
                    var under = px[ny * W + nx];
                    if (under.a < 0.05f) continue;
                    px[ny * W + nx] = Color.Lerp(under, hc, 0.4f);
                }
            }
        }

        static void DrawDisc(Color[] px, int W, int H, int cx, int cy, int r, Color c)
        {
            int r2 = r * r;
            int y0 = Mathf.Max(0, cy - r);
            int y1 = Mathf.Min(H - 1, cy + r);
            int x0 = Mathf.Max(0, cx - r);
            int x1 = Mathf.Min(W - 1, cx + r);
            for (int y = y0; y <= y1; y++)
            {
                int dy = y - cy;
                int dy2 = dy * dy;
                int rowStart = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx;
                    if (dx * dx + dy2 <= r2)
                        px[rowStart + x] = c;
                }
            }
        }

        static Vector2 Rotate(Vector2 v, float rad)
        {
            float ca = Mathf.Cos(rad);
            float sa = Mathf.Sin(rad);
            return new Vector2(v.x * ca - v.y * sa, v.x * sa + v.y * ca);
        }
    }

    // ------------------------------------------------------------------------
    /// <summary>A single drifting glow mote. Loops within a box around the camera so wandering
    /// off screen recycles it to a fresh spawn on the opposite side — the swarm feels persistent
    /// without needing to grow with the level.</summary>
    public class Firefly : MonoBehaviour
    {
        public Transform target;
        public float halfWidth = 20f;
        public float halfHeight = 12f;
        public float driftSpeed = 0.6f;
        public float blinkSpeed = 1.4f;

        Vector2 _velocity;
        Color _baseColor;
        SpriteRenderer _sr;
        float _phase;

        public void Randomize()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _baseColor = _sr.color;
            transform.localPosition = new Vector3(
                Random.Range(-halfWidth, halfWidth),
                Random.Range(-halfHeight, halfHeight),
                5f);
            _velocity = Random.insideUnitCircle * driftSpeed;
            _phase = Random.value * Mathf.PI * 2f;
            transform.localScale = Vector3.one * Random.Range(0.4f, 1.1f);
        }

        void Update()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            _phase += dt * blinkSpeed;

            _velocity += (Vector2)(Random.insideUnitSphere * dt * 0.3f);
            _velocity = Vector2.ClampMagnitude(_velocity, driftSpeed);
            Vector3 p = transform.position + (Vector3)(_velocity * dt);

            Vector3 t = target.position;
            if (p.x < t.x - halfWidth) p.x = t.x + halfWidth;
            if (p.x > t.x + halfWidth) p.x = t.x - halfWidth;
            if (p.y < t.y - halfHeight) p.y = t.y + halfHeight;
            if (p.y > t.y + halfHeight) p.y = t.y - halfHeight;
            transform.position = p;

            if (_sr != null)
            {
                Color c = _baseColor;
                c.a = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(_phase));
                _sr.color = c;
            }
        }
    }
}
