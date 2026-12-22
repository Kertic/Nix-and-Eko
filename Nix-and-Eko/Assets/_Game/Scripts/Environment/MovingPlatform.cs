using System.Collections.Generic;
using UnityEngine;

namespace NixAndEko.Environment
{
    /// <summary>
    /// Kinematic platform that patrols between waypoints and carries anything riding on top.
    /// Riders are moved by the platform's per-step delta, which plays nicely with the player's
    /// manually-driven velocity (no reliance on physics friction).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour
    {
        [Tooltip("World-space waypoints. If empty, uses start position +/- localOffset.")]
        public Transform[] waypoints;
        [Tooltip("Used when no waypoints are assigned: patrol between start and start+offset.")]
        public Vector2 localOffset = new Vector2(4f, 0f);
        public float speed = 3f;
        [Tooltip("Seconds paused at each endpoint.")]
        public float waitTime = 0.4f;
        public bool pingPong = true;

        Rigidbody2D _rb;
        Collider2D _col;
        Vector2[] _points;
        int _index;
        int _dir = 1;
        float _waitTimer;
        Vector2 _prevPos;
        readonly HashSet<Rigidbody2D> _riders = new HashSet<Rigidbody2D>();
        static readonly Collider2D[] _overlapBuf = new Collider2D[8];

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _col = GetComponent<Collider2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (waypoints != null && waypoints.Length >= 2)
            {
                _points = new Vector2[waypoints.Length];
                for (int i = 0; i < waypoints.Length; i++) _points[i] = waypoints[i].position;
            }
            else
            {
                Vector2 start = transform.position;
                _points = new[] { start, start + localOffset };
            }
            _prevPos = _rb.position;
        }

        void FixedUpdate()
        {
            if (_points == null || _points.Length < 2) return;

            Vector2 target = _points[_index];
            Vector2 next = _rb.position;

            if (_waitTimer > 0f)
            {
                _waitTimer -= Time.fixedDeltaTime;
            }
            else
            {
                next = Vector2.MoveTowards(_rb.position, target, speed * Time.fixedDeltaTime);
                if (Vector2.Distance(next, target) < 0.001f)
                    Advance();
            }

            _rb.MovePosition(next);

            // Refresh the rider set from an overlap sweep just above the top surface. Collision
            // events are unreliable on a horizontal ride: the platform and its rider both live
            // exactly on the touch line, and a fixed-step teleport can slip below Unity's
            // contact-generation threshold for a step at a time — the rider vanishes from
            // _riders and stops being carried. Sweeping the same strip every FixedUpdate keeps
            // the set correct regardless of whether collision events happened to fire.
            RefreshRidersFromOverlap();

            // Carry riders by our delta.
            Vector2 delta = next - _prevPos;
            if (delta.sqrMagnitude > 0f)
                foreach (var r in _riders)
                    if (r != null) r.position += delta;

            _prevPos = next;
        }

        void RefreshRidersFromOverlap()
        {
            _riders.Clear();
            if (_col == null) return;

            Vector2 halfSize = _col.bounds.extents;
            // Strip a hair above the top edge — thin enough that jumping past doesn't get you
            // caught, thick enough that a resting foot always overlaps.
            Vector2 center = _rb.position + new Vector2(0f, halfSize.y + 0.06f);
            Vector2 size = new Vector2(halfSize.x * 2f - 0.04f, 0.15f);

            var filter = new ContactFilter2D { useTriggers = false };
            filter.NoFilter();
            int n = Physics2D.OverlapBox(center, size, 0f, filter, _overlapBuf);
            for (int i = 0; i < n; i++)
            {
                var hit = _overlapBuf[i];
                if (hit == null || hit == _col) continue;
                var rb = hit.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
                    _riders.Add(rb);
            }
        }

        void Advance()
        {
            if (pingPong)
            {
                if (_index + _dir >= _points.Length || _index + _dir < 0) _dir = -_dir;
                _index += _dir;
            }
            else
            {
                _index = (_index + 1) % _points.Length;
            }
            _waitTimer = waitTime;
        }

        // Collision-event rider registration was replaced by RefreshRidersFromOverlap above —
        // the overlap sweep is authoritative each FixedUpdate, so an off-frame collision event
        // (or a missed one during a fast horizontal ride) can't leave the rider set stale.

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            if (waypoints != null && waypoints.Length >= 2)
            {
                for (int i = 0; i < waypoints.Length - 1; i++)
                    if (waypoints[i] && waypoints[i + 1])
                        Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
            }
            else
            {
                Vector3 s = Application.isPlaying ? (Vector3)_points[0] : transform.position;
                Gizmos.DrawLine(s, s + (Vector3)localOffset);
            }
        }
    }
}
