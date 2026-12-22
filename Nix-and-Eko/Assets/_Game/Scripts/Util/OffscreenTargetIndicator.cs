using NixAndEko.Combat;
using NixAndEko.Player;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// Smash-Bros-style edge markers: for each tracked target that has left the camera's view,
    /// draws a coloured triangle at the screen edge pointing back toward it — so the player
    /// always knows where Nix and their arrows went, even when a phantom shot has framed the
    /// camera on Eko and left everyone else offscreen.
    ///
    /// <para><b>What gets a marker:</b></para>
    /// <list type="bullet">
    /// <item><b>Nix</b> — drawn only while the phantom is out (aim time is when she matters
    /// most, and outside phantom mode the camera is already on her).</item>
    /// <item><b>Every live Arrow</b> — in-flight or stuck. Blue for spectral / beam shots,
    /// warm gold for Nix's own shafts, so the two ammo types stay legible off-screen.</item>
    /// </list>
    ///
    /// Rendered via IMGUI so it needs no Canvas plumbing; sampled via FindObjectsByType each
    /// paint (cheap next to layout, same pattern <see cref="PlayerStateLabel"/> uses).
    /// </summary>
    public class OffscreenTargetIndicator : MonoBehaviour
    {
        [Tooltip("Pixels from the screen edge to plant the triangle's tip.")]
        public float edgeMargin = 28f;
        [Tooltip("Triangle size in pixels along its longest edge.")]
        public float triangleSize = 22f;
        [Tooltip("Distance beyond which an arrow's marker fades — a shot that's already miles " +
                 "away doesn't need to be tracked forever.")]
        public float arrowFadeDistance = 60f;

        public Color nixColor = new Color(1f, 0.85f, 0.35f, 1f);
        public Color arrowColor = new Color(0.85f, 0.7f, 0.35f, 1f);
        public Color beamColor = new Color(0.4f, 0.85f, 1f, 1f);
        public Color outlineColor = new Color(0f, 0f, 0f, 0.85f);

        Camera _cam;
        static Texture2D _pixel;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (_cam == null || !_cam.isActiveAndEnabled)
                _cam = Camera.main != null ? Camera.main : Camera.allCameras.Length > 0 ? Camera.allCameras[0] : null;
            if (_cam == null) return;
            EnsurePixel();

            // Nix (only while the phantom is out — the rest of the time the camera IS on her).
            var players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            EkoSummoner summoner = null;
            Transform nix = null;
            foreach (var p in players)
            {
                var s = p.GetComponent<EkoSummoner>();
                if (s != null) { summoner = s; nix = p.transform; break; }
            }
            if (summoner != null && summoner.PhantomOut && nix != null)
                DrawIfOffscreen(nix.position, nixColor);

            // Every live arrow.
            var arrows = FindObjectsByType<Arrow>(FindObjectsSortMode.None);
            foreach (var a in arrows)
            {
                if (a == null || !a.isActiveAndEnabled) continue;
                Color c = a.blue ? beamColor : arrowColor;
                DrawIfOffscreen(a.transform.position, c, fadeAtDistance: arrowFadeDistance);
            }
        }

        /// <summary>Project <paramref name="worldPos"/> to the screen; if it's off, draw the
        /// triangle at the clipped edge pointing back at it. Distance-fade optional (arrows use
        /// it so far-flung shots don't shout forever).</summary>
        void DrawIfOffscreen(Vector3 worldPos, Color color, float fadeAtDistance = 0f)
        {
            Vector3 vp = _cam.WorldToViewportPoint(worldPos);
            bool behind = vp.z < 0f;
            // Behind the camera: mirror through the middle so the marker still points the right way.
            if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }

            bool onScreen = !behind && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
            if (onScreen) return;

            float alpha = 1f;
            if (fadeAtDistance > 0f)
            {
                float dist = Vector3.Distance(_cam.transform.position, worldPos);
                alpha = 1f - Mathf.InverseLerp(fadeAtDistance * 0.7f, fadeAtDistance, dist);
                if (alpha <= 0.02f) return;
            }

            // Clip the (camera-center → target) ray to the viewport rectangle to find the edge point.
            Vector2 center = new Vector2(0.5f, 0.5f);
            Vector2 dir = new Vector2(vp.x, vp.y) - center;
            if (dir.sqrMagnitude < 1e-6f) return;
            float t = Mathf.Min(
                Mathf.Abs(dir.x) > 1e-4f ? 0.5f / Mathf.Abs(dir.x) : float.PositiveInfinity,
                Mathf.Abs(dir.y) > 1e-4f ? 0.5f / Mathf.Abs(dir.y) : float.PositiveInfinity);
            Vector2 edgeVp = center + dir * t;

            float sx = edgeVp.x * Screen.width;
            float sy = (1f - edgeVp.y) * Screen.height;
            // Pull the marker inside the edge by the margin so the triangle's whole body is visible.
            Vector2 normal = -dir.normalized;
            sx += normal.x * edgeMargin;
            sy -= normal.y * edgeMargin;   // flip Y for GUI space

            color.a *= alpha;
            DrawTriangle(new Vector2(sx, sy), -dir.normalized, triangleSize, color);
        }

        /// <summary>Cheap IMGUI triangle: draw the axis-aligned bounding rect as a shadow, then
        /// three thin rects rotated toward <paramref name="dirScreen"/> to fake a triangle. Cheap
        /// and readable at any size; a fancier vector approach isn't worth pulling in here.</summary>
        void DrawTriangle(Vector2 tip, Vector2 dirScreen, float size, Color fill)
        {
            // Compute the three triangle vertices: tip in the direction of the target, base
            // perpendicular. Screen Y is flipped so multiply the y-component of dir accordingly.
            Vector2 d = new Vector2(dirScreen.x, -dirScreen.y).normalized;
            Vector2 perp = new Vector2(-d.y, d.x);

            Vector2 v0 = tip;
            Vector2 v1 = tip - d * size + perp * (size * 0.55f);
            Vector2 v2 = tip - d * size - perp * (size * 0.55f);

            // Outline first (slightly enlarged), then fill.
            var outline = outlineColor;
            outline.a *= fill.a;
            FillTriangle(v0, v1, v2, outline, expand: 1.5f);
            FillTriangle(v0, v1, v2, fill,    expand: 0f);
        }

        /// <summary>Rasterises a triangle by scanning horizontal spans — a couple hundred pixels
        /// per marker, well within IMGUI's per-frame budget for the handful drawn each paint.</summary>
        void FillTriangle(Vector2 a, Vector2 b, Vector2 c, Color color, float expand)
        {
            if (expand > 0f)
            {
                Vector2 centroid = (a + b + c) / 3f;
                a += (a - centroid).normalized * expand;
                b += (b - centroid).normalized * expand;
                c += (c - centroid).normalized * expand;
            }

            float minX = Mathf.Floor(Mathf.Min(a.x, b.x, c.x));
            float maxX = Mathf.Ceil (Mathf.Max(a.x, b.x, c.x));
            float minY = Mathf.Floor(Mathf.Min(a.y, b.y, c.y));
            float maxY = Mathf.Ceil (Mathf.Max(a.y, b.y, c.y));

            var oldCol = GUI.color;
            GUI.color = color;
            for (float y = minY; y <= maxY; y++)
            {
                // For each scan line, find the min/max x that lies inside the triangle by intersecting
                // with each edge. Cheap enough for a ~22px triangle.
                float xL = float.PositiveInfinity, xR = float.NegativeInfinity;
                IntersectEdge(a, b, y, ref xL, ref xR);
                IntersectEdge(b, c, y, ref xL, ref xR);
                IntersectEdge(c, a, y, ref xL, ref xR);
                if (xR < xL) continue;
                GUI.DrawTexture(new Rect(xL, y, xR - xL + 1f, 1f), _pixel);
            }
            GUI.color = oldCol;
        }

        static void IntersectEdge(Vector2 p, Vector2 q, float y, ref float xL, ref float xR)
        {
            if ((y < p.y && y < q.y) || (y > p.y && y > q.y)) return;
            if (Mathf.Approximately(p.y, q.y))
            {
                xL = Mathf.Min(xL, Mathf.Min(p.x, q.x));
                xR = Mathf.Max(xR, Mathf.Max(p.x, q.x));
                return;
            }
            float t = (y - p.y) / (q.y - p.y);
            float x = Mathf.Lerp(p.x, q.x, t);
            if (x < xL) xL = x;
            if (x > xR) xR = x;
        }

        static void EnsurePixel()
        {
            if (_pixel != null) return;
            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();
        }
    }
}
