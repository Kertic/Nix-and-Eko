using System.Collections.Generic;
using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// Leaves drifting down past the camera, turning edge-on as they drop. Coloured entirely by the
    /// ramp it is given: pass a biome's foliage, or any five-step ramp for petals, ash or spores.
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the camera has moved
    public class LeafFall : MonoBehaviour
    {
        const float HalfW = 21f, HalfH = 12f;     // the wrap-around box, just past the screen edge

        struct Leaf { public SpriteRenderer sr; public Vector2 pos; public float phase, fall, turn; public int size; }

        // One set of drawings per ramp, shared by everything using that ramp.
        static readonly Dictionary<Color32[], Sprite[]> Art = new Dictionary<Color32[], Sprite[]>();

        Camera _cam;
        Leaf[] _leaves;
        Sprite[] _art;

        /// <param name="ramp">Dark to light. Steps 2 and 3 are the leaf turned away and face-on.</param>
        public static LeafFall Create(Transform parent, Color32[] ramp, int count)
        {
            var go = new GameObject("Leaves");
            go.transform.SetParent(parent, false);
            var fall = go.AddComponent<LeafFall>();
            fall._cam = Camera.main;
            fall._art = Draw(ramp);
            Vector2 at = fall._cam != null ? (Vector2)fall._cam.transform.position : Vector2.zero;
            fall._leaves = new Leaf[count];
            for (int i = 0; i < count; i++)
            {
                var leaf = new GameObject("Leaf");
                leaf.transform.SetParent(go.transform, false);
                var sr = leaf.AddComponent<SpriteRenderer>();
                sr.sprite = fall._art[0];
                sr.sortingOrder = i % 4 == 0 ? 4 : -50;      // one in four passes in front of the ground
                fall._leaves[i] = new Leaf
                {
                    sr = sr,
                    pos = at + new Vector2(Random.Range(-HalfW, HalfW), Random.Range(-HalfH, HalfH)),
                    phase = Random.value * 6.28f, fall = Random.Range(.8f, 1.7f), turn = Random.Range(1.4f, 2.8f),
                    size = Random.Range(2, 4),
                };
            }
            return fall;
        }

        /// <summary>Four drawings, edge-on to face-on.</summary>
        static Sprite[] Draw(Color32[] ramp)
        {
            if (Art.TryGetValue(ramp, out var art) && art[0] != null) return art;
            art = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                var c = new PixelCanvas(4, 3);
                if (i == 0) c.Set(1, 1, ramp[2]);
                else for (int j = 0; j <= i; j++) c.Set(j, 1 + (j > 1 ? 0 : i > 2 ? 1 : 0), i > 1 ? ramp[3] : ramp[2]);
                art[i] = c.ToSprite(2, 1);
            }
            return Art[ramp] = art;
        }

        void LateUpdate()
        {
            if (_cam == null || _leaves == null) return;
            Vector2 cam = _cam.transform.position;
            for (int i = 0; i < _leaves.Length; i++)
            {
                var l = _leaves[i];
                l.pos.y -= l.fall * Time.deltaTime;
                l.pos.x = cam.x + Mathf.Repeat(l.pos.x - cam.x + HalfW, HalfW * 2) - HalfW;
                l.pos.y = cam.y + Mathf.Repeat(l.pos.y - cam.y + HalfH, HalfH * 2) - HalfH;
                float q = Time.time * l.turn + l.phase;
                l.sr.transform.position = new Vector3(Snap(l.pos.x + .55f * Mathf.Sin(q)), Snap(l.pos.y), 0);
                l.sr.sprite = _art[Mathf.RoundToInt(l.size * Mathf.Abs(Mathf.Cos(q)))];
                l.sr.flipX = Mathf.Sin(q) > 0;
                _leaves[i] = l;
            }
        }

        static float Snap(float v) => Mathf.Round(v * Glowroot.PPU) / Glowroot.PPU;
    }
}
