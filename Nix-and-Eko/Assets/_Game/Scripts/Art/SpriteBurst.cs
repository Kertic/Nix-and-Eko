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
        Transform _follow;
        int _followFrames;
        Vector3 _offset;

        /// <param name="until">Age in seconds at which each frame ends.</param>
        /// <param name="unscaled">Keep playing through a hit-stop.</param>
        /// <param name="follow">Stay attached to this for the first <paramref name="followFrames"/> frames.</param>
        public static void Play(Vector3 at, int facing, int order, Func<int, Sprite> frame, float[] until, bool unscaled = false,
                                Transform follow = null, int followFrames = 0)
        {
            var go = new GameObject("SpriteBurst");
            go.transform.SetParent(Particle.FxContainer(), false);
            go.transform.position = at;
            go.transform.localScale = new Vector3(facing < 0 ? -1 : 1, 1, 1);
            var b = go.AddComponent<SpriteBurst>();
            b._sr = go.AddComponent<SpriteRenderer>();
            b._sr.sortingOrder = order;
            b._frame = frame; b._until = until; b._unscaled = unscaled;
            b._follow = follow; b._followFrames = followFrames;
            if (follow != null) b._offset = at - follow.position;
            b.Show();
        }

        void LateUpdate()
        {
            _age += _unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            Show();
        }

        void Show()
        {
            for (int i = 0; i < _until.Length; i++)
                if (_age < _until[i])
                {
                    if (_follow != null && i < _followFrames) transform.position = _follow.position + _offset;
                    _sr.sprite = _frame(i);
                    return;
                }
            Destroy(gameObject);
        }
    }
}
