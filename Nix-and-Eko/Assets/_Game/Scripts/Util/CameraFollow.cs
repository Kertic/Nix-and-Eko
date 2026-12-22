using System.Collections;
using NixAndEko.Player;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// Smoothly tracks the archer. The level is much larger than one screen, so the camera
    /// follows rather than sitting still. Finds the player automatically if no target is set.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        [Tooltip("Seconds for the camera to catch up (0 = instant).")]
        public float smoothTime = 0.18f;
        public Vector2 offset = new Vector2(0f, 1.5f);
        [Tooltip("Look ahead in the direction of travel, in units per unit/sec of speed.")]
        public float lookAhead = 0.12f;

        Vector3 _velocity;
        Coroutine _pan;

        void Start()
        {
            if (target == null)
            {
                var player = FindAnyObjectByType<PlayerController>();
                if (player != null) target = player.transform;
            }
            if (target != null) transform.position = Desired(Vector2.zero, target);
        }

        /// <summary>Point at <paramref name="newTarget"/> and jump the camera onto it immediately —
        /// no smoothing. Used for teleport-style handoffs; the phantom flow uses
        /// <see cref="PanToTarget"/> instead so the shift reads as motion, not a cut.</summary>
        public void SnapToTarget(Transform newTarget)
        {
            CancelPan();
            target = newTarget;
            if (target == null) return;
            transform.position = Desired(Vector2.zero, target);
            _velocity = Vector3.zero;
        }

        /// <summary>
        /// Ease the camera to <paramref name="newTarget"/> over <paramref name="duration"/> using
        /// unscaled time (so it works during the phantom's frozen-time aim). While the pan runs
        /// the normal follow is suspended; when it finishes, <paramref name="newTarget"/> becomes
        /// the follow target and smooth-follow resumes. Called twice for a phantom shot: once to
        /// pan out to Eko when the morph starts, once to pan back to Nix on release.
        /// </summary>
        public void PanToTarget(Transform newTarget, float duration)
        {
            if (newTarget == null) return;
            if (duration <= 0f) { SnapToTarget(newTarget); return; }
            CancelPan();
            _pan = StartCoroutine(PanRoutine(newTarget, duration));
        }

        void CancelPan()
        {
            if (_pan != null) { StopCoroutine(_pan); _pan = null; }
        }

        IEnumerator PanRoutine(Transform newTarget, float duration)
        {
            Vector3 start = transform.position;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                // Sample the destination fresh each frame — the "target" during a phantom pan is
                // the frozen phantom (or Nix on the way back), but sampling fresh lets a moving
                // target still be tracked cleanly during the ease-in.
                Vector3 end = Desired(Vector2.zero, newTarget);
                transform.position = Vector3.Lerp(start, end, u);
                yield return null;
            }
            target = newTarget;
            _velocity = Vector3.zero;
            _pan = null;
        }

        void LateUpdate()
        {
            if (_pan != null) return;        // pan coroutine drives the camera exclusively
            if (target == null) return;

            Vector2 vel = Vector2.zero;
            var rb = target.GetComponent<Rigidbody2D>();
            if (rb != null) vel = rb.linearVelocity;

            transform.position = Vector3.SmoothDamp(
                transform.position, Desired(vel, target), ref _velocity, smoothTime);
        }

        Vector3 Desired(Vector2 targetVelocity, Transform t)
        {
            if (t == null) return transform.position;
            Vector2 ahead = new Vector2(targetVelocity.x * lookAhead, 0f);
            Vector2 p = (Vector2)t.position + offset + ahead;
            return new Vector3(p.x, p.y, transform.position.z);
        }
    }
}
