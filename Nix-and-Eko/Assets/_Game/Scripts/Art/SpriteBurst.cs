using System;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>Plays a few drawn frames in place, then removes itself.</summary>
    public class SpriteBurst : MonoBehaviour
    {
        Func<int, Sprite> _frame;
        float[] _until;
        bool _unscaled;
        float _age;
        SpriteRenderer _sr;

        /// <param name="until">Age in seconds at which each frame ends.</param>
        /// <param name="unscaled">Keep playing through a hit-stop.</param>
        public static void Play(Vector3 at, int facing, int order, Func<int, Sprite> frame, float[] until, bool unscaled = false)
        {
            var go = new GameObject("SpriteBurst");
            go.transform.SetParent(Particle.FxContainer(), false);
            go.transform.position = at;
            go.transform.localScale = new Vector3(facing < 0 ? -1 : 1, 1, 1);
            var b = go.AddComponent<SpriteBurst>();
            b._sr = go.AddComponent<SpriteRenderer>();
            b._sr.sortingOrder = order;
            b._frame = frame; b._until = until; b._unscaled = unscaled;
            b.Show();
        }

        void Update()
        {
            _age += _unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            Show();
        }

        void Show()
        {
            for (int i = 0; i < _until.Length; i++)
                if (_age < _until[i]) { _sr.sprite = _frame(i); return; }
            Destroy(gameObject);
        }
    }
}
