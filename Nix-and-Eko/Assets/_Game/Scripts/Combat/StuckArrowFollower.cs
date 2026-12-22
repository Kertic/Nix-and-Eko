using UnityEngine;

namespace NixAndEko.Combat
{
    /// <summary>
    /// Rides Nix's stuck arrow along with whatever it embedded in — a moving platform, an
    /// opening gate, a patrolling enemy — by copying the surface's per-frame position delta.
    ///
    /// It deliberately does NOT parent the arrow to the surface: Nix's normal arrow is a
    /// walk-over pickup once it lands, and parenting would take the pickup down with a dying
    /// enemy or a despawned block. When the surface is destroyed the follower removes itself
    /// and the arrow stays where it last was, safe to collect.
    /// </summary>
    public class StuckArrowFollower : MonoBehaviour
    {
        Transform _surface;
        Vector3 _lastSurfacePos;

        public void Follow(Transform surface)
        {
            _surface = surface;
            if (_surface != null) _lastSurfacePos = _surface.position;
        }

        void LateUpdate()
        {
            // Surface gone (enemy killed, gate deleted, etc.) — orphan the arrow in place.
            if (_surface == null) { Destroy(this); return; }

            Vector3 pos = _surface.position;
            Vector3 delta = pos - _lastSurfacePos;
            if (delta.sqrMagnitude > 0f) transform.position += delta;
            _lastSurfacePos = pos;
        }
    }
}
